using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class MovieConfiguration : IEntityTypeConfiguration<Movie>
{
    public void Configure(EntityTypeBuilder<Movie> builder)
    {
        builder.HasKey(movie => movie.Id);
        builder.Property(movie => movie.Title).IsRequired().HasMaxLength(200);
        builder.HasIndex(movie => movie.Title);
        builder.HasIndex(movie => new { movie.CreatedAt, movie.Id }).IsDescending(true, false);

        builder.Property(movie => movie.ExternalCatalogId).HasColumnName("TmdbId");
        builder.HasIndex(movie => movie.ExternalCatalogId)
            .IsUnique()
            .HasDatabaseName("IX_Movies_TmdbId")
            .HasFilter("[TmdbId] IS NOT NULL");

        builder.Property(movie => movie.Description).HasMaxLength(1000);
        builder.Property(movie => movie.Synopsis).HasMaxLength(4000);
        builder.Property(movie => movie.Director).HasMaxLength(2000);
        builder.Property(movie => movie.Cast).HasMaxLength(2000);
        builder.Property(movie => movie.Rating).HasMaxLength(20);
        builder.Property(movie => movie.ImageUrl).HasMaxLength(1000);
        // Keep the existing nvarchar(max) schema; the domain object enforces the URL limit.
        builder.Property(movie => movie.BackdropUrl);
        builder.Property(movie => movie.TrailerUrl).HasMaxLength(1000);
        builder.Property(movie => movie.UpdatedAt).IsConcurrencyToken();

        var catalogConverter = new ValueConverter<StreamingCatalog, string>(
            catalog => StreamingCatalogJsonCodec.Serialize(catalog),
            json => StreamingCatalogJsonCodec.Deserialize(json));
        var catalogComparer = new ValueComparer<StreamingCatalog>(
            (left, right) => StreamingCatalogJsonCodec.Serialize(left) == StreamingCatalogJsonCodec.Serialize(right),
            catalog => StreamingCatalogJsonCodec.Serialize(catalog).GetHashCode(),
            catalog => StreamingCatalogJsonCodec.Deserialize(StreamingCatalogJsonCodec.Serialize(catalog)));

        builder.Property(movie => movie.StreamingCatalog)
            .HasColumnName("StreamingPlatforms")
            .HasConversion(catalogConverter)
            .Metadata.SetValueComparer(catalogComparer);

        builder.HasMany(movie => movie.Genres)
            .WithMany(genre => genre.Movies)
            .UsingEntity<Dictionary<string, object>>(
                "MovieGenre",
                join => join.HasOne<Genre>().WithMany().HasForeignKey("GenreId"),
                join => join.HasOne<Movie>().WithMany().HasForeignKey("MovieId"),
                join => join.HasKey("MovieId", "GenreId"));

        builder.Navigation(movie => movie.Genres).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(movie => movie.Reviews).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(movie => movie.Favorites).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
