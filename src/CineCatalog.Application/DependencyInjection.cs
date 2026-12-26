using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CineCatalog_API.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        AuthSessionOptions authSessionOptions,
        CatalogSyncPolicy catalogSyncPolicy)
    {
        services.AddSingleton(authSessionOptions);
        services.AddSingleton(catalogSyncPolicy);

        services.AddScoped<PlaylistService>();
        services.AddScoped<BrowseCatalog>();
        services.AddScoped<MovieCreditsService>();
        services.AddScoped<MovieDiscoveryService>();
        services.AddScoped<ProfileAppearanceService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMovieService, MovieService>();
        services.AddScoped<IGenreService, GenreService>();
        services.AddScoped<IFavoriteService, FavoriteService>();
        services.AddScoped<IWatchlistService, WatchlistService>();
        services.AddScoped<IMovieCatalogSyncService, MovieCatalogSyncService>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
