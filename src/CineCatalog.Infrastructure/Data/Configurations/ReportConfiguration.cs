using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class ReportConfiguration : IEntityTypeConfiguration<ReviewReport>
{
    public void Configure(EntityTypeBuilder<ReviewReport> b)
    {
        b.ToTable("ReviewReports");
        b.HasIndex(x => new { x.Resolved, x.CreatedAt });
        b.Property(x => x.Resolved).IsConcurrencyToken();
        b.HasIndex(x => new { x.ReviewId, x.ReporterId }).IsUnique();
        b.Property(x => x.Reason).HasMaxLength(32);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.NoAction);
    }
}
