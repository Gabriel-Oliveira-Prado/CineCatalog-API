using ArchUnitNET.Loader;
using ArchUnitNET.Fluent;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Catalog;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Testcontainers.Redis;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace CineCatalog.Tests.Integration;

public sealed class PlatformTests
{
    [Fact]
    public void Dependencias_apontam_para_o_nucleo()
    {
        var architecture = new ArchLoader().LoadAssemblies(typeof(User).Assembly,typeof(ICatalogCache).Assembly,
            typeof(CatalogCache).Assembly,typeof(Program).Assembly).Build();
        var domain = Types().That().ResideInAssembly(typeof(User).Assembly);
        var application = Types().That().ResideInAssembly(typeof(ICatalogCache).Assembly);
        var adapters = Types().That().ResideInAssembly(typeof(CatalogCache).Assembly,typeof(Program).Assembly);
        Assert.True(Types().That().Are(domain).Should().NotDependOnAny(application).HasNoViolations(architecture));
        Assert.True(Types().That().Are(domain).Should().NotDependOnAny(adapters).HasNoViolations(architecture));
        Assert.True(Types().That().Are(application).Should().NotDependOnAny(adapters).HasNoViolations(architecture));
    }

    private sealed class DockerFactAttribute : FactAttribute
    {
        public DockerFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("CINECATALOG_CONTAINERS") != "1")
                Skip = "Defina CINECATALOG_CONTAINERS=1 para executar com o Docker.";
        }
    }

    [DockerFact]
    public async Task Redis_compartilha_fichas_e_invalida_as_duas_replicas()
    {
        await using var server = new RedisBuilder("redis:8.6").Build();
        await server.StartAsync();
        using var node1 = new RedisCatalog(server.GetConnectionString());
        using var node2 = new RedisCatalog(server.GetConnectionString());
        using var a = new CatalogCache(node1);
        using var b = new CatalogCache(node2);
        var ttl = TimeSpan.FromMinutes(1);
        var key = ("filme",Guid.NewGuid());
        Assert.Equal(1,await a.ReadAsync(key,ttl,()=>Task.FromResult(1)));
        Assert.Equal(1,await b.ReadAsync(key,ttl,()=>Task.FromResult(2)));
        Assert.Equal(1,b.Stats.DistributedHits);
        a.Invalidate();
        Assert.Equal(2,await b.ReadAsync(key,ttl,()=>Task.FromResult(2)));
    }

    [DockerFact]
    public async Task Sql_limpo_recebe_migracoes_e_restringe_historico()
    {
        await using var server = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await server.StartAsync();
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(server.GetConnectionString())
        { InitialCatalog="CineCatalogIsolated" };
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlServer(builder.ConnectionString).Options);
        await db.Database.MigrateAsync();
        var account = User.Register(Guid.NewGuid(),"Teste Local",
            CineCatalog_API.Domain.ValueObjects.EmailAddress.Create("teste@example.org"),"hash",DateTime.UtcNow);
        db.Add(account);
        await db.SaveChangesAsync();
        var history = new ViewingHistory(db);
        await history.Remember(account.Id,"Filme",default);
        await history.Remember(account.Id," FILME ",default);
        Assert.Single(await history.Searches(account.Id,default));
        Assert.Empty(await history.Searches(Guid.NewGuid(),default));
        await history.Clear(account.Id,default);
        Assert.Empty(await history.Searches(account.Id,default));

        // SQL Server e SQLite não comparam GUIDs da mesma forma. O desempate deve ocorrer no banco.
        var instant = DateTime.UtcNow;
        var movie = Persistence.DomainPersistenceTests.CreateMovie(Guid.NewGuid(), instant);
        db.Add(movie);
        for (var i = 0; i < 21; i++)
            db.Add(new ActivityEntry { UserId=account.Id, MovieId=movie.Id, ActivityAt=instant, Kind="opened" });
        await db.SaveChangesAsync();
        var activity = new AccountActivity(db);
        var first = await activity.HistoryAsync(account.Id,"films",null,default);
        var rest = await activity.HistoryAsync(account.Id,"films",first.NextCursor,default);
        Assert.Equal(20,first.Items.Count);
        Assert.Single(rest.Items);
        Assert.Equal(21,first.Items.Concat(rest.Items).Select(e=>e.Id).Distinct().Count());
        Assert.Null(rest.NextCursor);
    }
}
