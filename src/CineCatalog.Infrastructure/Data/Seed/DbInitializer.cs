using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Infrastructure.Data.Seed
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var context = serviceProvider.GetRequiredService<CineCatalogDbContext>();

            // Apply migrations and seed idempotently. Startup must never delete user data.
            await context.Database.MigrateAsync();

            if (!await context.Genres.AnyAsync())
            {
                var genres = new List<Genre>
                {
                    Genre.Create(Guid.NewGuid(), "Ação"),
                    Genre.Create(Guid.NewGuid(), "Drama"),
                    Genre.Create(Guid.NewGuid(), "Ficção Científica"),
                    Genre.Create(Guid.NewGuid(), "Terror"),
                    Genre.Create(Guid.NewGuid(), "Romance"),
                    Genre.Create(Guid.NewGuid(), "Comédia")
                };

                await context.Genres.AddRangeAsync(genres);
                await context.SaveChangesAsync();
            }
        }
    }
}
