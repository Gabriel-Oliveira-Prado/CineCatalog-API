using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.HasKey(review => review.Id);
        builder.HasOne(r => r.Mention).WithMany().HasForeignKey(r => r.MentionId).OnDelete(DeleteBehavior.NoAction);
        // The Movie aggregate assigns the id before EF discovers the new review.
        builder.Property(review => review.Id).ValueGeneratedNever();
        builder.Property(review => review.Comment).HasMaxLength(Review.MaxCommentLength);
        builder.Property(review => review.Rating)
            .HasConversion(score => score.Value, value => ReviewScore.From(value))
            .IsRequired();

        builder.HasOne(review => review.Movie)
            .WithMany(movie => movie.Reviews)
            .HasForeignKey(review => review.MovieId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(review => review.User)
            .WithMany(user => user.Reviews)
            .HasForeignKey(review => review.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(review => new { review.UserId, review.MovieId }).IsUnique();
        builder.HasIndex(r => new { r.MovieId, r.CreatedAt, r.Id }).IsDescending(false, true, true);
        // Índice de atividade também cobre comentários editados, sem ordenar o histórico inteiro.
        builder.Property<DateTime>("ActivityAt").HasComputedColumnSql("COALESCE([UpdatedAt], [CreatedAt])");
        builder.HasIndex(nameof(Review.UserId), "ActivityAt", nameof(Review.Id));
        builder.HasIndex(r => new { r.UserId, r.CreatedAt, r.Id })
            .IsDescending(false, true, false).HasFilter("[Comment] <> ''");
    }
}
