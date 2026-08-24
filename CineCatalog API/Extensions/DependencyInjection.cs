using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using CineCatalog_API.Domain.Interfaces;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using CineCatalog_API.Infrastructure.Security;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

namespace CineCatalog_API.Extensions
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Database Connection
            var connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
            
            services.AddDbContext<CineCatalogDbContext>(options =>
                options.UseSqlServer(connectionString));

            // Repositories
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IMovieRepository, MovieRepository>();
            services.AddScoped<IGenreRepository, GenreRepository>();
            services.AddScoped<IReviewRepository, ReviewRepository>();
            services.AddScoped<IFavoriteRepository, FavoriteRepository>();

            // Business Logic Services
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IMovieService, MovieService>();
            services.AddScoped<IGenreService, GenreService>();
            services.AddScoped<IFavoriteService, FavoriteService>();

            // TMDb Integration Services
            services.Configure<TmdbSettings>(configuration.GetSection("Tmdb"));
            var tmdbResilienceSettings = configuration
                .GetSection(TmdbResilienceSettings.SectionName)
                .Get<TmdbResilienceSettings>() ?? new TmdbResilienceSettings();

            services.AddHttpClient<ITmdbClient, TmdbClient>()
                .AddTmdbResilienceHandler(tmdbResilienceSettings);
            services.AddScoped<IMovieCatalogSyncService, MovieCatalogSyncService>();

            // Security Helpers
            services.AddScoped<IPasswordHasher, PasswordHasher>();
            services.AddScoped<ITokenService, TokenService>();

            // FluentValidation
            services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

            // JWT Authentication
            var keyString = configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(keyString) || Encoding.UTF8.GetByteCount(keyString) < 32)
            {
                throw new InvalidOperationException("JWT Secret Key 'Jwt:Key' must contain at least 32 bytes and come from a secret store.");
            }

            var key = Encoding.UTF8.GetBytes(keyString);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = true;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = configuration["Jwt:Audience"],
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
                        var user = await userRepository.GetByIdAsync(userId);
                        if (user == null || !user.IsActive || string.IsNullOrEmpty(user.RefreshToken)
                            || user.RefreshTokenExpiry is null || user.RefreshTokenExpiry <= DateTime.UtcNow
                            || !CryptographicOperations.FixedTimeEquals(
                                Encoding.UTF8.GetBytes(sessionHash),
                                Encoding.UTF8.GetBytes(user.RefreshToken)))
                        {
                            context.Fail("Session revoked.");
                        }
                    }
                };
            });

            // New endpoints are private unless they explicitly opt out with [AllowAnonymous].
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();
            });

            return services;
        }
    }
}
