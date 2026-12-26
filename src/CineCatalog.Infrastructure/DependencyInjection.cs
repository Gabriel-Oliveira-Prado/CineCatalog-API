using System.Globalization;
using System.Security.Claims;
using System.Text;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.ExternalServices.Tmdb;
using CineCatalog_API.Infrastructure.Repositories;
using CineCatalog_API.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CineCatalog_API.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtOptions = CreateJwtTokenOptions(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        var messaging = configuration.GetValue<bool>("Kafka:Enabled");
        if (messaging) services.AddHostedService<Messaging.MovieActivityPublisher>();
        services.AddDbContext<CineCatalogDbContext>(options =>
        {
            if (messaging) options.AddInterceptors(new Messaging.MovieActivityInterceptor());
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(CineCatalogDbContext).Assembly.FullName));
        });
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<CineCatalogDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBehaviorSamples, BehaviorSamples>();
        services.AddHostedService<BehaviorRetention>();
        services.AddScoped<IProfileCoverStore, ProfileCoverStore>();
        services.AddScoped<IProfilePhotoStore, ProfilePhotoStore>();
        services.AddScoped<ISocialProfiles, SocialProfiles>();
        services.AddScoped<IPlaylistRepository, PlaylistRepository>();
        services.AddScoped<ICommunity, Community>();
        services.AddScoped<IDiscussions, Discussions>();
        services.AddScoped<IAccountActivity, AccountActivity>();
        services.AddScoped<IViewingHistory, ViewingHistory>();
        services.AddScoped<IFilmPage, FilmPage>();
        services.AddHttpClient<ICatalogIndex, CatalogIndex>(http =>
        {
            if (Uri.TryCreate(configuration["Search:Url"], UriKind.Absolute, out var endpoint)
                && !string.IsNullOrWhiteSpace(configuration["Search:Key"]))
            {
                http.BaseAddress = endpoint;
                http.DefaultRequestHeaders.Authorization = new("Bearer", configuration["Search:Key"]);
            }
        });
        services.AddScoped<IModeration, Moderation>();
        services.AddScoped<IServiceMonitor, Administration.ServiceMonitor>();
        services.AddScoped<IScreenAccess, ScreenDirectory>();
        services.AddScoped<IMovieRepository, MovieRepository>();
        if (configuration["Cache:Redis"] is string redis && !string.IsNullOrWhiteSpace(redis))
            services.AddSingleton(_ => new Catalog.RedisCatalog(redis));
        services.AddSingleton<ICatalogCache, Catalog.CatalogCache>();
        services.AddScoped<IPopularCatalog, Catalog.PopularCatalog>();
        services.AddScoped<IGenreRepository, GenreRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IWatchlistRepository, WatchlistRepository>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton(jwtOptions);
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<TokenService>();
        services.AddScoped<IAccessTokenIssuer>(provider => provider.GetRequiredService<TokenService>());
        services.AddScoped<IRefreshTokenGenerator>(provider => provider.GetRequiredService<TokenService>());
        services.AddScoped<ITokenDigest, TokenDigest>();

        services.Configure<TmdbSettings>(configuration.GetSection("Tmdb"));
        var resilienceSettings = configuration
            .GetSection(TmdbResilienceSettings.SectionName)
            .Get<TmdbResilienceSettings>() ?? new TmdbResilienceSettings();
        services.AddHttpClient<IExternalMovieCatalog, TmdbClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                MaxConnectionsPerServer = 8,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = System.Net.DecompressionMethods.All
            })
            .AddTmdbResilienceHandler(resilienceSettings);

        AddAuthenticationAndAuthorization(services, jwtOptions);
        return services;
    }

    private static void AddAuthenticationAndAuthorization(
        IServiceCollection services,
        JwtTokenOptions jwtOptions)
    {
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        }).AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = true;
            options.SaveToken = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var authorization = context.Request.Headers.Authorization.ToString();
                    if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                        && context.Request.Cookies.TryGetValue(AuthCookieNames.AccessToken, out var accessToken))
                    {
                        context.Token = accessToken;
                    }

                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var userIdValue = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                    var sessionHash = context.Principal?.FindFirst(AuthClaimNames.SessionHash)?.Value;
                    if (!Guid.TryParse(userIdValue, out var userId) || string.IsNullOrEmpty(sessionHash))
                    {
                        context.Fail("Invalid session.");
                        return;
                    }

                    var userRepository = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                    var clock = context.HttpContext.RequestServices.GetRequiredService<IClock>();
                    var user = await userRepository.GetByIdAsync(userId);
                    if (user is null || !user.HasActiveSession(sessionHash, clock.UtcNow))
                    {
                        context.Fail("Session revoked.");
                    }
                }
            };
        });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });
    }

    private static JwtTokenOptions CreateJwtTokenOptions(IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
        {
            throw new InvalidOperationException(
                "JWT Secret Key 'Jwt:Key' must contain at least 32 bytes and come from a secret store.");
        }

        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be configured.");
        }

        var configuredDuration = configuration["Jwt:DurationInMinutes"] ?? "15";
        if (!double.TryParse(
                configuredDuration,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var accessTokenDurationMinutes)
            || accessTokenDurationMinutes <= 0)
        {
            throw new InvalidOperationException("Jwt:DurationInMinutes must be a positive number.");
        }

        return new JwtTokenOptions
        {
            Key = key,
            Issuer = issuer,
            Audience = audience,
            AccessTokenDurationMinutes = accessTokenDurationMinutes
        };
    }
}
