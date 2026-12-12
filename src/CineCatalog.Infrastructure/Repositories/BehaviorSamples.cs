using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class BehaviorRow {
    public long Id {get;set;} public Guid Visit {get;set;} public int Step {get;set;}
    public string Page {get;set;}=""; public string Device {get;set;}=""; public string Action {get;set;}="";
    public int X {get;set;} public int Y {get;set;} public int Seconds {get;set;} public DateTime RecordedAt {get;set;}
}
public sealed class BehaviorConfiguration : IEntityTypeConfiguration<BehaviorRow> {
    public void Configure(EntityTypeBuilder<BehaviorRow> b){
        b.ToTable("BehaviorSamples");b.HasKey(r=>r.Id);b.HasIndex(r=>r.RecordedAt);
        b.Property(r=>r.Page).HasMaxLength(8);b.Property(r=>r.Device).HasMaxLength(8);b.Property(r=>r.Action).HasMaxLength(8);
    }
}
public sealed class BehaviorSamples(CineCatalogDbContext db) : IBehaviorSamples {
    public async Task AppendAsync(BehaviorPoint p,CancellationToken ct){
        db.Add(new BehaviorRow{Visit=p.Visit,Step=p.Step,Page=p.Page,Device=p.Device,Action=p.Action,X=p.X,Y=p.Y,Seconds=p.Seconds,RecordedAt=DateTime.UtcNow});
        await db.SaveChangesAsync(ct);
    }
}
public sealed class BehaviorRetention(IServiceScopeFactory scopes,ILogger<BehaviorRetention> logger):BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken ct){
        while(!ct.IsCancellationRequested){
            try {await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
                if(db.Database.IsRelational()){var cutoff=DateTime.UtcNow.AddDays(-7);await db.Set<BehaviorRow>().Where(r=>r.RecordedAt<cutoff).ExecuteDeleteAsync(ct);}
            }catch(Exception e) when(!ct.IsCancellationRequested){logger.LogWarning(e,"Não foi possível aplicar a retenção das amostras.");}
            await Task.Delay(TimeSpan.FromHours(1),ct);
        }
    }
}
