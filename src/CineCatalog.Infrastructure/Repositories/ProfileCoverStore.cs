using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;
public sealed class ProfileCover
{
    public Guid UserId { get; set; }
    public Guid Version { get; set; }
    public byte[] Png { get; set; }=[];
}
public sealed class ProfileCoverConfiguration : IEntityTypeConfiguration<ProfileCover>
{
    public void Configure(EntityTypeBuilder<ProfileCover> b)
    {
        b.ToTable("ProfileCovers"); b.HasKey(p=>p.UserId);
        b.HasOne<User>().WithOne().HasForeignKey<ProfileCover>(p=>p.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
public sealed class ProfileCoverStore(CineCatalogDbContext db) : IProfileCoverStore
{
    public async Task<Guid?> WriteAsync(Guid userId,byte[]? png,CancellationToken ct)
    {
        var row=await db.Set<ProfileCover>().FindAsync([userId],ct);
        if(png is null){if(row is not null) db.Remove(row);}
        else {
            if(row is null){row=new(){UserId=userId};db.Add(row);}
            row.Version=Guid.NewGuid(); row.Png=png;
        }
        await db.SaveChangesAsync(ct);
        return png is null?null:row!.Version;
    }
    public Task<byte[]?> ReadAsync(Guid userId,Guid version,CancellationToken ct)=>
        db.Set<ProfileCover>().Where(p=>p.UserId==userId && p.Version==version).Select(p=>(byte[]?)p.Png).SingleOrDefaultAsync(ct);
}
