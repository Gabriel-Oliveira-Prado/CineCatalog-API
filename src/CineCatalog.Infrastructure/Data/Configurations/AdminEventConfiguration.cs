using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Data.Configurations;

public sealed class AdminEventConfiguration : IEntityTypeConfiguration<AdminEvent>
{
    public void Configure(EntityTypeBuilder<AdminEvent> b)
    {
        b.ToTable("AdminEvents");
        b.HasKey(e => e.Id);
        b.Property(e => e.Operation).HasMaxLength(48);
        b.Property(e => e.Reason).HasMaxLength(180);
        b.HasIndex(e => new { e.CreatedAt, e.Id });
        b.HasIndex(e => new { e.TargetId, e.CreatedAt });
    }
}
