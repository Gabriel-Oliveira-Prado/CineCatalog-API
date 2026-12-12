using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class ProfilePhoto
{
    public Guid UserId { get; set; }
    public Guid Version { get; set; }
    public byte[] Png { get; set; } = [];
}

public sealed class ProfilePhotoConfiguration : IEntityTypeConfiguration<ProfilePhoto>
{
    public void Configure(EntityTypeBuilder<ProfilePhoto> b)
    {
        b.ToTable("ProfilePhotos");
        b.HasKey(p=>p.UserId);
        b.HasOne<User>().WithOne().HasForeignKey<ProfilePhoto>(p=>p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProfilePhotoStore(CineCatalogDbContext db) : IProfilePhotoStore
{
    public async Task SetAsync(Guid userId, Guid version, byte[] png, CancellationToken ct)
    {
        var row = await db.Set<ProfilePhoto>().FindAsync([userId], ct);
        if (row is null) { row = new() { UserId = userId }; db.Add(row); }
        row.Version = version;
        row.Png = png;
    }

    public async Task RemoveAsync(Guid userId, CancellationToken ct)
    {
        var row = await db.Set<ProfilePhoto>().FindAsync([userId], ct);
        if (row is not null) db.Remove(row);
    }

    public Task<byte[]?> ReadAsync(Guid userId, Guid version, CancellationToken ct) =>
        db.Set<ProfilePhoto>().AsNoTracking().Where(p=>p.UserId==userId && p.Version==version)
            .Select(p=>(byte[]?)p.Png).SingleOrDefaultAsync(ct);
}
