using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class AppScreen
{
    public string Key { get; set; } = "";
    public string Path { get; set; } = "";
    public string Title { get; set; } = "";
    public bool RequiresAccount { get; set; }
}
public sealed class UserScreenRule
{
    public Guid UserId { get; set; }
    public string ScreenKey { get; set; } = "";
    public bool Allowed { get; set; }
    public bool Visible { get; set; }
}

// O cadastro é versionado por migração, sem inserir uma cópia de cada tela para cada nova conta.
public sealed class ScreenConfiguration : IEntityTypeConfiguration<AppScreen>, IEntityTypeConfiguration<UserScreenRule>
{
    public void Configure(EntityTypeBuilder<AppScreen> b)
    {
        b.ToTable("AppScreens"); b.HasKey(s => s.Key);
        b.Property(s=>s.Key).HasMaxLength(32); b.Property(s=>s.Path).HasMaxLength(120); b.Property(s=>s.Title).HasMaxLength(80);
        b.HasIndex(s=>s.Path).IsUnique();
        static AppScreen S(string key,string path,string title,bool account=false) => new(){Key=key,Path=path,Title=title,RequiresAccount=account};
        b.HasData(S("admin","/admin","Administração",true),S("home","/","Início"),S("catalog","/catalogo","Catálogo"),S("movie","/filme/:id/:slug?","Filme"),
            S("publicProfile","/perfil/:id","Perfil público"),S("terms","/termos","Termos de uso"),
            S("privacy","/privacidade","Privacidade"),S("cookies","/cookies","Cookies"),S("login","/login","Entrar"),
            S("register","/cadastro","Cadastro"),S("notFound","*","Página não encontrada"),
            S("profile","/perfil","Meu perfil",true),S("favorites","/favoritos","Favoritos",true),
            S("lists","/listas","Listas personalizadas",true),S("following","/seguindo","Seguindo",true),
            S("watchlist","/quero-assistir","Quero assistir",true),S("activity","/perfil/atividade","Minha atividade",true),
            S("preferences","/preferencias","Preferências",true),S("settings","/configuracoes","Configurações da conta",true));
    }
    public void Configure(EntityTypeBuilder<UserScreenRule> b)
    {
        b.ToTable("UserScreenRules", t=>t.HasCheckConstraint("CK_UserScreenRules_Visibility","[Allowed] = 1 OR [Visible] = 0"));
        b.HasKey(x=>new{x.UserId,x.ScreenKey});
        b.HasOne<User>().WithMany().HasForeignKey(x=>x.UserId);
        b.HasOne<AppScreen>().WithMany().HasForeignKey(x=>x.ScreenKey);
    }
}

public sealed class ScreenDirectory(CineCatalogDbContext db) : IScreenAccess
{
    // O LEFT JOIN mantém as telas sem exceção individual, inclusive para visitantes.
    private IQueryable<ScreenAccess> Effective(Guid? userId, string? key = null) =>
        from screen in db.Set<AppScreen>().AsNoTracking()
        where key == null || screen.Key == key
        join rule in db.Set<UserScreenRule>().Where(r => r.UserId == userId)
            on screen.Key equals rule.ScreenKey into rules
        from rule in rules.DefaultIfEmpty()
        // A regra individual pode restringir a administração, nunca promover uma conta.
        // Consultar o nível no banco aplica a revogação inclusive em sessões já abertas.
        let permitted = userId.HasValue && (rule.ScreenKey == null || rule.Allowed)
        let allowed = screen.Key == "admin"
            ? permitted && db.Users.Any(u => u.Id == userId && u.IsActive && u.AccessLevel != AccountLevel.Standard)
            : !screen.RequiresAccount || permitted
        select new ScreenAccess(screen.Key, screen.Path, screen.Title, allowed,
            allowed && (rule.ScreenKey == null || rule.Visible));

    public Task<List<ScreenAccess>> ForSessionAsync(Guid? userId, CancellationToken ct) =>
        Effective(userId).ToListAsync(ct);

    public Task<AccountLevel> LevelAsync(Guid id, CancellationToken ct) =>
        db.Users.Where(u => u.Id == id && u.IsActive).Select(u => u.AccessLevel).SingleOrDefaultAsync(ct);

    public async Task<bool> AllowsAsync(Guid userId, string key, CancellationToken ct) =>
        (await Effective(userId, key).SingleOrDefaultAsync(ct))?.Allowed == true;
}
