using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CineCatalog.Tests.Integration;

public class AuthenticationSecurityIntegrationTests
{
    private const string FrontendOrigin = "https://frontend.cinecatalog.test";
    private const string JwtKey = "Integration-Test-Only-JWT-Key-With-At-Least-32-Bytes";

    [Fact]
    public async Task Behavior_OnlyAcceptsCoarseEventsWithExplicitConsent()
    {
        await using var factory=CreateFactory();
        using var client=CreateClient(factory);
        var point=new BehaviorPoint(Guid.NewGuid(),1,"home","desktop","click",3,5,2);
        (await client.PostAsJsonAsync("/api/behavior",point)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        client.DefaultRequestHeaders.Add("X-Cine-Consent","behavior-v1");
        (await client.PostAsJsonAsync("/api/behavior",point with { Page="/perfil" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/behavior",point with { X=10 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/behavior",point)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using var scope=factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>().Set<BehaviorRow>().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Personalization_PersistsBioAndPhoto_AndRejectsInvalidChanges()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        const string path = "/api/profiles/me/appearance";
        (await client.PutAsJsonAsync(path,new { bio = "Anônimo" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var cookie = CreateCookieHeader(GetSetCookies(login));
        async Task<HttpResponseMessage> Save(object body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put,path){Content=JsonContent.Create(body)};
            request.Headers.Add("Cookie",cookie);
            return await client.SendAsync(request);
        }
        using var result = await Save(new { bio = "  Gosto de cinema.  ", photoRgb = new byte[192 * 192 * 3] });
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        var person = (await result.Content.ReadFromJsonAsync<ProfileIdentity>())!;
        person.Bio.Should().Be("Gosto de cinema.");
        using var image = await client.GetAsync(person.AvatarUrl);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await image.Content.ReadAsByteArrayAsync()).Take(8).Should().Equal(new byte[]{137,80,78,71,13,10,26,10});
        (await Save(new { bio = new string('a',161) })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Save(new { bio = "inválida", photoRgb = new byte[3] })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var profile = await client.GetFromJsonAsync<SocialProfile>($"/api/profiles/{person.Id}");
        profile!.Person.Should().Be(person);
        (await Save(new { bio = "", removePhoto = true })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync(person.AvatarUrl)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Team_permissions_are_checked_by_the_API_on_each_request()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var account = await RegisterAsync(client);
        using var login = await LoginAsync(client, account.Email, account.Password);
        var cookie = CreateCookieHeader(GetSetCookies(login));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
        var user = await db.Users.SingleAsync();
        foreach (var level in new[] { AccountLevel.Moderator,AccountLevel.Support,AccountLevel.Administrator })
        {
            db.Entry(user).Property(u => u.AccessLevel).CurrentValue = level;
            await db.SaveChangesAsync();
            async Task Check(string path,bool allowed)
            {
                using var response = await SendWithCookiesAsync(client,HttpMethod.Get,"/api/admin/"+path,cookie);
                response.StatusCode.Should().Be(allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
            }
            await Check("users",level != AccountLevel.Moderator);
            await Check("comments",level != AccountLevel.Support);
            await Check("comments/authors?q=Au",level != AccountLevel.Support);
            await Check("audit",level == AccountLevel.Administrator);
            await Check("operations/errors",level == AccountLevel.Administrator);
            await Check("users/"+user.Id+"/history",level == AccountLevel.Administrator);
        }
    }

    [Fact]
    public async Task ScreenRules_SeparateVisibilityFromAccess_AndDoNotChangeOtherAccounts()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var account = await RegisterAsync(client);
        using var login = await LoginAsync(client, account.Email, account.Password);
        var cookie = CreateCookieHeader(GetSetCookies(login));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
        var user = await db.Users.SingleAsync();
        db.Add(new UserScreenRule { UserId = user.Id, ScreenKey = "activity", Allowed = false, Visible = false });
        db.Add(new UserScreenRule { UserId = user.Id, ScreenKey = "favorites", Allowed = true, Visible = false });
        await db.SaveChangesAsync();
        var visitor = await client.GetFromJsonAsync<List<ScreenAccess>>("/api/screens");
        visitor!.Should().HaveCount(19);
        visitor!.Single(s=>s.Key=="admin").Allowed.Should().BeFalse();
        user.AccessLevel.Should().Be(AccountLevel.Standard);
        (await SendWithCookiesAsync(client,HttpMethod.Get,"/api/admin/users",cookie)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        db.Entry(user).Property(u => u.AccessLevel).CurrentValue = AccountLevel.Administrator;
        await db.SaveChangesAsync();
        (await SendWithCookiesAsync(client,HttpMethod.Get,"/api/admin/users",cookie)).StatusCode.Should().Be(HttpStatusCode.OK);
        using var dashboard = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/admin/overview", cookie);
        dashboard.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = await dashboard.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        summary.GetProperty("catalog").GetProperty("week").GetArrayLength().Should().Be(7);
        summary.GetProperty("cache").GetProperty("hits").GetInt64().Should().BeGreaterThanOrEqualTo(0);
        (await SendWithCookiesAsync(client, HttpMethod.Get, "/api/admin/audit", cookie)).StatusCode.Should().Be(HttpStatusCode.OK);
        visitor!.Single(s=>s.Key=="activity").Allowed.Should().BeFalse();
        using var response = await SendWithCookiesAsync(client,HttpMethod.Get,"/api/screens",cookie);
        var screens = await response.Content.ReadFromJsonAsync<List<ScreenAccess>>();
        screens!.Single(s=>s.Key=="admin").Should().Match<ScreenAccess>(s=>s.Allowed && s.Visible);
        screens!.Single(s=>s.Key=="favorites").Should().Match<ScreenAccess>(s=>s.Allowed && !s.Visible);
        screens!.Single(s=>s.Key=="activity").Allowed.Should().BeFalse();
        (await SendWithCookiesAsync(client,HttpMethod.Get,"/api/me/activity",cookie)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendWithCookiesAsync(client,HttpMethod.Get,"/api/favorites",cookie)).StatusCode.Should().Be(HttpStatusCode.OK);
        var directory = scope.ServiceProvider.GetRequiredService<IScreenAccess>();
        (await directory.AllowsAsync(Guid.NewGuid(),"activity",default)).Should().BeTrue();
        // O mesmo cookie deve perder acesso assim que o nível voltar a 1.
        db.Entry(user).Property(u => u.AccessLevel).CurrentValue = AccountLevel.Standard;
        db.Add(new UserScreenRule { UserId = user.Id, ScreenKey = "admin", Allowed = true, Visible = true });
        await db.SaveChangesAsync();
        (await SendWithCookiesAsync(client,HttpMethod.Get,"/api/admin/users",cookie)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await directory.ForSessionAsync(user.Id, default)).Single(s => s.Key == "admin").Visible.Should().BeFalse();
        (await SendWithCookiesAsync(client, HttpMethod.Get, "/api/admin/audit", cookie)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendWithCookiesAsync(client, HttpMethod.Get, "/api/admin/overview", cookie)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PublicProfile_IsReadableWithoutLogin_ButAccountAndPeopleSearchAreProtected()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var cookies = string.Join("; ", GetSetCookies(login).Select(c => c.Split(';')[0]));
        using var me = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", cookies);
        using var account = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        var id = account.RootElement.GetProperty("id").GetGuid();
        (await client.GetAsync("/api/profiles/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var mine = await SendWithCookiesAsync(client, HttpMethod.Get, $"/api/profiles/me?id={Guid.NewGuid()}&stars=4", cookies);
        mine.StatusCode.Should().Be(HttpStatusCode.OK);
        (await mine.Content.ReadFromJsonAsync<SocialProfile>())!.Person.Id.Should().Be(id);
        using var profile = await client.GetAsync($"/api/profiles/{id}");
        profile.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await profile.Content.ReadAsStringAsync();
        body.Should().NotContain(credentials.Email).And.NotContain("watchlist").And.NotContain("token");
        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("favorites").ValueKind.Should().Be(JsonValueKind.Null);
        (await client.GetAsync("/api/me/activity")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendWithCookiesAsync(client, HttpMethod.Get, "/api/me/activity", cookies)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/profiles/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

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
    public async Task DeleteAccount_ShouldRemoveOwnedReviewsAndRecalculateMovieRating()
    {
        await using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var cookieHeader = CreateCookieHeader(GetSetCookies(login));
        var now = DateTime.UtcNow;
        var movieId = Guid.NewGuid();
        Guid deletedUserId;
        Guid remainingUserId;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
            var registeredUsers = await database.Users.ToListAsync();
            var deletedUser = registeredUsers.Single(user => user.Email.Value == credentials.Email);
            deletedUserId = deletedUser.Id;
            remainingUserId = Guid.NewGuid();
            var remainingUser = User.Register(
                remainingUserId,
                "Remaining User",
                EmailAddress.Create($"remaining.{Guid.NewGuid():N}@example.com"),
                "remaining-user-password-hash",
                now);
            var metadata = MovieMetadata.ForManual(
                "Account deletion movie",
                "Integration test",
                "A movie used to verify aggregate consistency after account deletion.",
                "Test Director",
                "Test Cast",
                now.Year,
                120,
                "12",
                "https://images.example.com/poster.jpg",
                backdropUrl: null,
                "https://videos.example.com/trailer",
                now.Year);
            var movie = Movie.CreateManual(
                movieId,
                metadata,
                new[] { Genre.Create(Guid.NewGuid(), "Drama") },
                StreamingCatalog.Empty,
                now);
            movie.AddReview(Guid.NewGuid(), deletedUserId, ReviewScore.From(4), "Removed", now.AddMinutes(1));
            movie.AddReview(Guid.NewGuid(), remainingUserId, ReviewScore.From(2), "Kept", now.AddMinutes(2));

            database.Users.Add(remainingUser);
            database.Movies.Add(movie);
            await database.SaveChangesAsync();
        }

        using var delete = await SendWithCookiesAsync(client, HttpMethod.Delete, "/api/auth/me", cookieHeader);

        delete.StatusCode.Should().Be(HttpStatusCode.OK);
        await using var verificationScope = factory.Services.CreateAsyncScope();
        var verificationDatabase = verificationScope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
        var persistedMovie = await verificationDatabase.Movies
            .Include(movie => movie.Reviews)
            .SingleAsync(movie => movie.Id == movieId);
        persistedMovie.Reviews.Should().ContainSingle(review => review.UserId == remainingUserId);
        persistedMovie.ReviewsCount.Should().Be(1);
        persistedMovie.AverageRating.Should().Be(2);
        (await verificationDatabase.Users.AnyAsync(user => user.Id == deletedUserId)).Should().BeFalse();
        (await verificationDatabase.Users.AnyAsync(user => user.Id == remainingUserId)).Should().BeTrue();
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
        var clock = new TestClock(DateTime.UtcNow);
        await using var factory = CreateFactory(clock: clock);
        using var client = CreateClient(factory);
        var credentials = await RegisterAsync(client);
        using var login = await LoginAsync(client, credentials.Email, credentials.Password);
        var cookieHeader = CreateCookieHeader(GetSetCookies(login));

        clock.Advance(TimeSpan.FromDays(8));

        using var profile = await SendWithCookiesAsync(client, HttpMethod.Get, "/api/auth/me", cookieHeader);
        profile.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var refresh = await SendWithCookiesAsync(client, HttpMethod.Post, "/api/auth/refresh", cookieHeader);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("GET", "/api/movies/me/reviews")]
    [InlineData("GET", "/api/me/activity/history?group=films")]
    [InlineData("PUT", "/api/me/lists/00000000-0000-0000-0000-000000000001/order")]
    [InlineData("PUT", "/api/auth/me")]
    [InlineData("PUT", "/api/auth/change-password")]
    [InlineData("DELETE", "/api/auth/me")]
    [InlineData("GET", "/api/favorites")]
    [InlineData("GET", "/api/watchlist")]
    [InlineData("PUT", "/api/watchlist/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/watchlist/00000000-0000-0000-0000-000000000001")]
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

    [Fact]
    public async Task Swagger_documenta_apenas_acesso_protegido_sem_inventar_contato()
    {
        await using var factory = CreateFactory();
        var provider = factory.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>();
        var api = provider.GetSwagger("v1");

        api.Info.Contact.Should().BeNull();
        api.Components.SecuritySchemes["Bearer"].Scheme.Should().Be("bearer");
        api.Paths["/api/Auth/login"].Operations[Microsoft.OpenApi.Models.OperationType.Post].Security.Should().BeEmpty();
        api.Paths["/api/Auth/me"].Operations[Microsoft.OpenApi.Models.OperationType.Get].Security.Should().ContainSingle();
        api.Components.Schemas.Should().NotContainKey("TokenResponse");
    }

    [Fact]
    public async Task Swagger_distingue_as_projecoes_do_painel_e_nao_divulga_credenciais()
    {
        await using var factory = CreateFactory();
        var provider = factory.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>();
        var api = provider.GetSwagger("v1");
        var routes = new Dictionary<string, string>
        {
            ["users"] = "AdminAccount",
            ["movies"] = "AdminMovie",
            ["comments/authors"] = "CommentAuthor",
            ["comments"] = "AdminComment",
            ["reports"] = "AdminReport",
            ["audit"] = "AdminAuditEntry"
        };
        foreach (var (route, itemType) in routes)
        {
            var operation = api.Paths["/api/admin/" + route].Operations[Microsoft.OpenApi.Models.OperationType.Get];
            operation.Security.Should().ContainSingle();
            var page = operation.Responses["200"].Content["application/json"].Schema.Reference.Id;
            var items = api.Components.Schemas[page].Properties["items"];
            items.Items.Reference.Id.Should().Be(itemType);
            var names = api.Components.Schemas[itemType].Properties.Keys;
            names.Should().NotIntersectWith(new[] { "email", "passwordHash", "refreshToken", "reporterId" });
        }
        api.Components.Schemas["CommentAuthor"].Properties.Keys.Should().BeEquivalentTo("id", "title", "image");
    }

    private static WebApplicationFactory<Program> CreateFactory(
        string accessTokenDurationMinutes = "15",
        TestClock? clock = null)
    {
        var databaseName = $"CineCatalogSecurityTests-{Guid.NewGuid():N}";
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused-for-in-memory-tests");
            builder.UseSetting("Jwt:Key", JwtKey);
            builder.UseSetting("Jwt:Issuer", "CineCatalogAPI");
            builder.UseSetting("Jwt:Audience", "CineCatalogClient");
            builder.UseSetting("Jwt:DurationInMinutes", accessTokenDurationMinutes);
            builder.UseSetting("Jwt:RefreshTokenDurationInDays", "7");
            builder.UseSetting("FrontendUrl", FrontendOrigin);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<CineCatalogDbContext>();
                services.RemoveAll<DbContextOptions<CineCatalogDbContext>>();
                services.AddDbContext<CineCatalogDbContext>(options => options.UseInMemoryDatabase(databaseName));

                if (clock is not null)
                {
                    services.RemoveAll<IClock>();
                    services.AddSingleton<IClock>(clock);
                }
            });
        });
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>().Database.EnsureCreated();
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

    private sealed class TestClock : IClock
    {
        public TestClock(DateTime utcNow)
        {
            UtcNow = utcNow;
        }

        public DateTime UtcNow { get; private set; }

        public void Advance(TimeSpan duration)
        {
            UtcNow = UtcNow.Add(duration);
        }
    }
}
