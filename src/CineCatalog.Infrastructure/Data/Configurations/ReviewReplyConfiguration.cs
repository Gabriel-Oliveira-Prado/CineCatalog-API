using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class ReviewReplyConfiguration : IEntityTypeConfiguration<ReviewReply>
{
    public void Configure(EntityTypeBuilder<ReviewReply> b)
    {
        b.ToTable("ReviewReplies");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.Comment).HasMaxLength(Review.MaxCommentLength);
        b.HasOne(r => r.Review).WithMany().HasForeignKey(r => r.ReviewId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(r => r.Author).WithMany().HasForeignKey(r => r.AuthorId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne(r => r.Mention).WithMany().HasForeignKey(r => r.MentionId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(r => new { r.ReviewId, r.CreatedAt, r.Id }).IsDescending(false, true, true);
        b.HasIndex(r => new { r.MentionId, r.CreatedAt, r.Id }).IsDescending(false, true, true);
    }
}
