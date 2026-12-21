using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class CommunityConfiguration : IEntityTypeConfiguration<MovieList>, IEntityTypeConfiguration<MovieListItem>,
    IEntityTypeConfiguration<FavoriteHighlight>, IEntityTypeConfiguration<Follow>,
    IEntityTypeConfiguration<ProfileRecommendation>
{
    public void Configure(EntityTypeBuilder<ProfileRecommendation> b)
    {
        b.ToTable("ProfileRecommendations", t => t.HasCheckConstraint("CK_Recommendation_Position", "[Position] BETWEEN 0 AND 7"));
        b.HasKey(x => new { x.UserId, x.Position });
        b.HasIndex(x => new { x.UserId, x.MovieId }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne(x => x.Movie).WithMany().HasForeignKey(x => x.MovieId);
    }

    public void Configure(EntityTypeBuilder<MovieList> b)
    {
        b.ToTable("MovieLists");
        b.HasKey(l => l.Id);
        b.Property(l => l.IsPublic).HasDefaultValue(false);
        b.Property(l => l.Name).HasMaxLength(80);
        b.HasIndex(l => new { l.UserId, l.Name }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(l => l.UserId);
        b.Property(l => l.OrderVersion).IsConcurrencyToken();
        b.HasMany(l => l.Items).WithOne().HasForeignKey(i => i.MovieListId);
        b.Navigation(l => l.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    public void Configure(EntityTypeBuilder<MovieListItem> b)
    {
        b.ToTable("MovieListItems");
        b.HasKey(i => new { i.MovieListId, i.MovieId });
        b.Property(i => i.MovieId).HasColumnName("MoviesId");
        b.HasOne(i => i.Movie).WithMany().HasForeignKey(i => i.MovieId);
        b.HasIndex(i => new { i.MovieListId, i.Position });
    }

    public void Configure(EntityTypeBuilder<FavoriteHighlight> b)
    {
        b.ToTable("FavoriteHighlights", t => t.HasCheckConstraint("CK_Highlight_Position", "[Position] BETWEEN 0 AND 3"));
        b.HasKey(h => new { h.UserId, h.Position });
        b.HasIndex(h => new { h.UserId, h.MovieId }).IsUnique();
        b.HasOne(h => h.Favorite).WithMany().HasForeignKey(h => new { h.UserId, h.MovieId }).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<Follow> b)
    {
        b.ToTable("Follows", t => t.HasCheckConstraint("CK_Follow_Self", "[FollowerId] <> [AuthorId]"));
        b.HasKey(f => new { f.FollowerId, f.AuthorId });
        b.HasOne<User>().WithMany().HasForeignKey(f => f.FollowerId);
        // O SQL Server não aceita dois caminhos de exclusão em cascata para a mesma conta.
        b.HasOne(f => f.Author).WithMany().HasForeignKey(f => f.AuthorId).OnDelete(DeleteBehavior.NoAction);
    }
}
