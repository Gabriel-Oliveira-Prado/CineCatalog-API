using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CineCatalog_API.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CineCatalog.Tests.Integration;

public class AuthenticationSecurityIntegrationTests
{
    private const string FrontendOrigin = "https://frontend.cinecatalog.test";
    private const string JwtKey = "Integration-Test-Only-JWT-Key-With-At-Least-32-Bytes";

    [Fact]
    public async Task Login_ShouldCreateHardenedCookies_AndAuthenticateProtectedRoute()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);

        using var login = await LoginAsync(client, credentials.Email, credentials.Password);

        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var setCookies = GetSetCookies(login);
        setCookies.Should().HaveCount(2);
        setCookies.Should().OnlyContain(cookie => IsHardenedCookie(cookie));
        setCookies.Should().Contain(cookie => cookie.StartsWith("__Host-CineCatalog.AccessToken=", StringComparison.Ordinal));
        setCookies.Should().Contain(cookie => cookie.StartsWith("__Host-CineCatalog.RefreshToken=", StringComparison.Ordinal));
        login.Headers.CacheControl?.NoStore.Should().BeTrue();

        using var sessionDocument = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        sessionDocument.RootElement.TryGetProperty("accessToken", out _).Should().BeFalse();
        sessionDocument.RootElement.TryGetProperty("refreshToken", out _).Should().BeFalse();
        sessionDocument.RootElement.GetProperty("accessTokenExpiresAt").GetDateTime().Should().BeAfter(DateTime.UtcNow);
        sessionDocument.RootElement.GetProperty("refreshTokenExpiresAt").GetDateTime().Should().BeAfter(DateTime.UtcNow);

        using var profile = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", CreateCookieHeader(setCookies));
        profile.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_ShouldRotateToken_RejectReplay_AndLogoutShouldRevokeSession()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var originalCookies = GetSetCookies(login);
        var originalCookieHeader = CreateCookieHeader(originalCookies);
        var originalRefreshToken = GetCookieValue(originalCookies, "__Host-CineCatalog.RefreshToken");

        using var refresh = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", originalCookieHeader);

        refresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotatedCookies = GetSetCookies(refresh);
        rotatedCookies.Should().HaveCount(2);
        rotatedCookies.Should().OnlyContain(cookie => IsHardenedCookie(cookie));
        GetCookieValue(rotatedCookies, "__Host-CineCatalog.RefreshToken").Should().NotBe(originalRefreshToken);

        using var replay = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", originalCookieHeader);
        replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var rotatedCookieHeader = CreateCookieHeader(rotatedCookies);
        using var profile = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", rotatedCookieHeader);
        profile.StatusCode.Should().Be(HttpStatusCode.OK);

        using var logout = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/logout", rotatedCookieHeader);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        GetSetCookies(logout).Should().OnlyContain(cookie =>
            IsHardenedCookie(cookie) && cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

        using var profileAfterLogout = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", rotatedCookieHeader);
        profileAfterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var refreshAfterLogout = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", rotatedCookieHeader);
        refreshAfterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ExpiredAccessToken_ShouldBeRejected_AndRefreshShouldRestoreSession()
    {
        await using var factory = CreateFactory(accessTokenDurationMinutes: "0.05");
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var originalCookieHeader = CreateCookieHeader(GetSetCookies(login));

        await Task.Delay(TimeSpan.FromSeconds(4));

        using var expiredProfile = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", originalCookieHeader);
        expiredProfile.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var refresh = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", originalCookieHeader);
        refresh.StatusCode.Should().Be(HttpStatusCode.OK);

        using var restoredProfile = await SendWithCookiesAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            CreateCookieHeader(GetSetCookies(refresh)));
        restoredProfile.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExpiredServerSession_ShouldRejectAccessTokenAndRefreshToken()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var cookieHeader = CreateCookieHeader(GetSetCookies(login));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
            var user = await database.Users.SingleAsync(candidate => candidate.Email == credentials.Email);
            user.RefreshTokenExpiry = DateTime.UtcNow.AddSeconds(-1);
            await database.SaveChangesAsync();
        }

        using var profile = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", cookieHeader);
        profile.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var refresh = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", cookieHeader);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("PUT", "/api/auth/me")]
    [InlineData("PUT", "/api/auth/change-password")]
    [InlineData("DELETE", "/api/auth/me")]
    [InlineData("GET", "/api/favorites")]
    [InlineData("POST", "/api/favorites/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/favorites/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/genres")]
    [InlineData("PUT", "/api/genres/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/genres/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/movies")]
    [InlineData("PUT", "/api/movies/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/movies/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/movies/00000000-0000-0000-0000-000000000001/reviews")]
    [InlineData("PUT", "/api/movies/00000000-0000-0000-0000-000000000001/reviews/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/movies/00000000-0000-0000-0000-000000000001/reviews/00000000-0000-0000-0000-000000000001")]
    public async Task ProtectedEndpoint_ShouldRejectAnonymousRequest(string method, string path)
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SecurityHeadersAndCors_ShouldUseRestrictiveDefaults()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        using var unauthorized = await client.GetAsync("/api/auth/me");
        unauthorized.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unauthorized.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        unauthorized.Headers.GetValues("X-Frame-Options").Should().ContainSingle("DENY");
        unauthorized.Headers.GetValues("Referrer-Policy").Should().ContainSingle("no-referrer");
        unauthorized.Headers.GetValues("Content-Security-Policy").Should().ContainSingle("default-src 'none'; frame-ancestors 'none'");
        unauthorized.Headers.Contains("Server").Should().BeFalse();

        using var rejectedPreflight = CreatePreflightRequest("https://attacker.example");
        using var rejectedResponse = await client.SendAsync(rejectedPreflight);
        rejectedResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        rejectedResponse.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();

        using var acceptedPreflight = CreatePreflightRequest(FrontendOrigin);
        using var acceptedResponse = await client.SendAsync(acceptedPreflight);
        acceptedResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
        acceptedResponse.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle(FrontendOrigin);
        acceptedResponse.Headers.GetValues("Access-Control-Allow-Credentials").Should().ContainSingle("true");
    }

    [Fact]
    public async Task AuthenticationEndpoints_ShouldRateLimitBurstRequests()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = string.Empty, password = string.Empty });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using var rateLimited = await client.PostAsJsonAsync("/api/auth/login", new { email = string.Empty, password = string.Empty });
        rateLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static WebApplicationFactory<Program> CreateFactory(string accessTokenDurationMinutes = "15")
    {
        var databaseName = $"CineCatalogSecurityTests-{Guid.NewGuid():N}";
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Server=unused-for-in-memory-tests",
                    ["Jwt:Key"] = JwtKey,
                    ["Jwt:Issuer"] = "CineCatalogAPI",
                    ["Jwt:Audience"] = "CineCatalogClient",
                    ["Jwt:DurationInMinutes"] = accessTokenDurationMinutes,
                    ["Jwt:RefreshTokenDurationInDays"] = "7",
                    ["FrontendUrl"] = FrontendOrigin
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<CineCatalogDbContext>();
                services.RemoveAll<DbContextOptions<CineCatalogDbContext>>();
                services.AddDbContext<CineCatalogDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        });
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory)
    {
        return factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
    }

    private static async Task<(string Email, string Password)> RegisterAsync(HttpClient client)
    {
        var credentials = ($"security.{Guid.NewGuid():N}@example.com", "StrongPass123!");
        using var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            name = "Security Test",
            email = credentials.Item1,
            password = credentials.Item2
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return credentials;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        return client.PostAsJsonAsync("/api/auth/login", new { email, password });
    }

    private static Task<HttpResponseMessage> SendWithCookiesAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string cookieHeader)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        return client.SendAsync(request);
    }

    private static HttpRequestMessage CreatePreflightRequest(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/me");
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "GET");
        return request;
    }

    private static string[] GetSetCookies(HttpResponseMessage response)
    {
        return response.Headers.GetValues("Set-Cookie").ToArray();
    }

    private static bool IsHardenedCookie(string cookie)
    {
        return cookie.Contains("path=/", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase)
            && cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase)
            && !cookie.Contains("domain=", StringComparison.OrdinalIgnoreCase);
    }

    private static string CreateCookieHeader(IEnumerable<string> setCookies)
    {
        return string.Join("; ", setCookies.Select(cookie => cookie.Split(';', 2)[0]));
    }

    private static string GetCookieValue(IEnumerable<string> setCookies, string cookieName)
    {
        var cookie = setCookies.Single(value => value.StartsWith(cookieName + "=", StringComparison.Ordinal));
        var pair = cookie.Split(';', 2)[0];
        return pair[(pair.IndexOf('=') + 1)..];
    }
}
