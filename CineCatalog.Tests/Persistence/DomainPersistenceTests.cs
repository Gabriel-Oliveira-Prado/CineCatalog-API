using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CineCatalog.Tests.Persistence;

public sealed class DomainPersistenceTests
{
    [Fact]
    public async Task Administracao_exige_equipe_ativa_e_respeita_restricoes_da_tela()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var admin = User.Register(Guid.NewGuid(), "Admin", EmailAddress.Create("admin@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Outro", EmailAddress.Create("other@example.org"), "hash", now);
        db.AddRange(admin, other);
        await db.SaveChangesAsync();
        var access = new ScreenDirectory(db);
        (await access.AllowsAsync(admin.Id, "admin", default)).Should().BeFalse();
        db.Entry(admin).Property(u => u.AccessLevel).CurrentValue = AccountLevel.Administrator;
        await db.SaveChangesAsync();
        (await access.AllowsAsync(admin.Id, "admin", default)).Should().BeTrue();
        (await access.AllowsAsync(other.Id, "admin", default)).Should().BeFalse();
        var moderation = new Moderation(db);
        await Assert.ThrowsAsync<ForbiddenException>(() => moderation.SetActiveAsync(other.Id, admin.Id, false, default));

        var rule = new UserScreenRule { UserId = admin.Id, ScreenKey = "admin", Allowed = true, Visible = false };
        db.Add(rule);
        await db.SaveChangesAsync();
        (await access.ForSessionAsync(admin.Id, default)).Single(s => s.Key == "admin")
            .Should().Match<CineCatalog_API.Application.Ports.ScreenAccess>(s => s.Allowed && !s.Visible);
        rule.Allowed = false;
        await db.SaveChangesAsync();
        (await access.AllowsAsync(admin.Id, "admin", default)).Should().BeFalse();
        db.Remove(rule);
        admin.SetActive(false, now);
        await db.SaveChangesAsync();
        (await access.AllowsAsync(admin.Id, "admin", default)).Should().BeFalse();
        foreach (var role in new[] { AccountLevel.Moderator, AccountLevel.Support })
        {
            other.ChangeTeamRole(role,now);
            await db.SaveChangesAsync();
            (await access.AllowsAsync(other.Id,"admin",default)).Should().BeTrue();
        }
        Assert.Throws<DomainValidationException>(() => other.ChangeTeamRole(AccountLevel.Administrator,now));
        db.Entry(other).Property(u => u.AccessLevel).CurrentValue = (AccountLevel)5;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Comentarios_do_perfil_paginam_em_quatro_sem_misturar_autores_ou_perder_spoilers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var author = User.Register(Guid.NewGuid(), "Autor", EmailAddress.Create("author@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Outro", EmailAddress.Create("other@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        db.AddRange(author, other);
        for (var n = 1; n <= 6; n++)
        {
            var movie = CreateMovie(Guid.NewGuid(), now, $"Filme {n}", genre);
            movie.AddReview(Guid.NewGuid(), n == 6 ? other.Id : author.Id, ReviewScore.From(4),
                $"Texto {n}", now.AddMinutes(n), n == 1);
            db.Add(movie);
        }
        await db.SaveChangesAsync();
        var repo = new SocialProfiles(db);
        var profile = await repo.ReadAsync(author.Id, 1, 1, default, stars: 5);
        profile!.HasMoreComments.Should().BeTrue();
        profile.RecentComments.Select(c => c.Comment).Should().Equal("Texto 5", "Texto 4", "Texto 3", "Texto 2");
        var last = await repo.CommentsAsync(author.Id, 2, default);
        last.HasNextPage.Should().BeFalse();
        last.Items.Should().ContainSingle(c => c.Comment == "Texto 1" && c.HasSpoiler);
        var first = await repo.CommentsAsync(author.Id, 1, default, oldest:true);
        first.Items.Select(c => c.Comment).Should().Equal("Texto 1","Texto 2","Texto 3","Texto 4");
        var mod = new Moderation(db);
        (await mod.CommentsAsync(null, 1, default)).Items.Should().BeEmpty();
        var authors = await mod.AuthorsAsync("au", 1, default);
        authors.Items.Should().ContainSingle(x => x.Id == author.Id);
        authors.Items.Single().GetType().GetProperties().Select(p => p.Name).Should().BeEquivalentTo("Id", "Title", "Image");
        var messages = await mod.CommentsAsync(author.Id, 1, default);
        messages.Items.Should().HaveCount(5).And.NotContain(x => x.Text == "Texto 6");
        await Assert.ThrowsAsync<BadRequestException>(() => mod.AuthorsAsync(" ", 1, default));
    }

    [Fact]
    public async Task Destaques_respeitam_ordem_limite_visibilidade_e_remocao_do_favorito()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var owner = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("cinema@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        var movies = Enumerable.Range(1, 5).Select(n => CreateMovie(Guid.NewGuid(), now, $"Filme {n}", genre)).ToArray();
        db.Add(owner);
        db.AddRange(movies);
        db.AddRange(movies.Take(4).Select(m => Favorite.Create(owner.Id, m.Id)));
        await db.SaveChangesAsync();
        var community = new Community(db);
        var ids = movies.Select(m => m.Id).Reverse().ToArray();
        await Assert.ThrowsAsync<DomainValidationException>(() => community.SetHighlightsAsync(owner.Id, ids, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => community.SetHighlightsAsync(owner.Id, [ids[0]], default));
        await Assert.ThrowsAsync<DomainValidationException>(() => community.SetHighlightsAsync(owner.Id, [ids[1], ids[1]], default));
        await community.SetHighlightsAsync(owner.Id, ids[1..], default);
        var profiles = new SocialProfiles(db);
        (await profiles.ReadAsync(owner.Id, 1, 1, default))!.Highlights.Should().BeEmpty();
        (await profiles.ReadAsync(owner.Id, 1, 1, default, own:true))!.Highlights.Select(m => m.Id).Should().Equal(ids[1..]);
        owner.UpdateProfile(owner.Name, owner.Email, null, now, true);
        db.Remove(await db.Favorites.SingleAsync(f => f.MovieId == ids[1]));
        await db.SaveChangesAsync();
        (await profiles.ReadAsync(owner.Id, 1, 1, default))!.Highlights.Select(m => m.Id).Should().Equal(ids[2..]);
    }

    [Fact]
    public async Task Seguindo_so_exibe_avaliacoes_de_autores_seguidos_e_mantem_aviso_de_spoiler()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var author = User.Register(Guid.NewGuid(), "Autor", EmailAddress.Create("author@example.org"), "hash", now);
        var viewer = User.Register(Guid.NewGuid(), "Leitor", EmailAddress.Create("reader@example.org"), "hash", now);
        var movie = CreateMovie(Guid.NewGuid(), now);
        movie.AddReview(Guid.NewGuid(), author.Id, ReviewScore.From(4), "Reviravolta", now, true);
        movie.AddReview(Guid.NewGuid(), viewer.Id, ReviewScore.From(3), "Gostei", now);
        db.AddRange(author, viewer, movie);
        await db.SaveChangesAsync();
        var community = new Community(db);
        await Assert.ThrowsAsync<DomainValidationException>(() => community.SetFollowAsync(viewer.Id, viewer.Id, true, default));
        await community.SetFollowAsync(viewer.Id, author.Id, true, default);
        await community.SetFollowAsync(viewer.Id, author.Id, true, default);
        var feed = await community.FeedAsync(viewer.Id, 1, default);
        feed.Items.Should().ContainSingle(r => r.Author.Id == author.Id && r.HasSpoiler);
        var profile = await new SocialProfiles(db).ReadAsync(author.Id, 1, 1, default);
        profile!.RecentComments.Single().HasSpoiler.Should().BeTrue();
        profile.Followers.Should().Be(1);
        await community.SetFollowAsync(viewer.Id, author.Id, false, default);
        (await community.FeedAsync(viewer.Id, 1, default)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Filtro_de_nota_separa_F_de_nao_avaliados_e_arredonda_empate_para_S()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var owner = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("cinema@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Outro", EmailAddress.Create("other@example.org"), "hash", now);
        var movie = CreateMovie(Guid.NewGuid(), now);
        db.AddRange(owner, other, movie);
        await db.SaveChangesAsync();
        var low = CreateMovie(Guid.NewGuid(), now, "Nota F", movie.Genres.Single());
        var high = CreateMovie(Guid.NewGuid(), now, "Entre A e S", movie.Genres.Single());
        low.AddReview(Guid.NewGuid(), owner.Id, ReviewScore.From(1), "", now);
        high.AddReview(Guid.NewGuid(), owner.Id, ReviewScore.From(6), "", now);
        high.AddReview(Guid.NewGuid(), other.Id, ReviewScore.From(5), "", now);
        db.AddRange(low, high);
        await db.SaveChangesAsync();
        var catalog = new MovieRepository(db);
        var f = await catalog.GetFilteredAndPaginatedAsync(null, null, null, null, null, null, 1, 10, null, false, grade: 1);
        f.Movies.Should().ContainSingle(m => m.Id == low.Id);
        var top = await catalog.GetFilteredAndPaginatedAsync(null, null, null, null, null, null, 1, 10, null, false, grade: 6);
        top.Movies.Should().ContainSingle(m => m.Id == high.Id);
        var profiles = new SocialProfiles(db);
        var personal = (await profiles.ReadAsync(owner.Id, 1, 1, default, own: true))!;
        var topReview = personal.Tiers.Single(t => t.Rating == 6).Items.Single();
        topReview.Rating.Should().Be(6);
        topReview.AverageRating.Should().Be(5.5);
        topReview.ReviewsCount.Should().Be(2);
        (await profiles.ReadAsync(owner.Id, 1, 1, default, 6))!.Reviews.Items.Should().ContainSingle(r => r.MovieId == high.Id);
        (await profiles.ReadAsync(owner.Id, 1, 1, default, 1))!.Reviews.Items.Should().ContainSingle(r => r.MovieId == low.Id);
    }

    [Fact]
    public async Task Faixas_do_perfil_incluem_notas_fora_da_primeira_pagina_e_limitam_cartazes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var author = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("test@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Visitante", EmailAddress.Create("other@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        db.AddRange(author, other);
        for (var i = 0; i < 14; i++)
        {
            var movie = CreateMovie(Guid.NewGuid(), now, $"Filme {i}", genre);
            movie.AddReview(Guid.NewGuid(), author.Id, ReviewScore.From(i == 0 ? 1 : 6), "Excelente", now.AddMinutes(i));
            movie.AddReview(Guid.NewGuid(), other.Id, ReviewScore.From(2), "", now);
            db.Add(movie);
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var profiles = new SocialProfiles(db);
        var profile = (await profiles.ReadAsync(author.Id, 1, 1, default))!;
        profile.Tiers.Select(t => t.Rating).Should().Equal(6, 1);
        var tier = profile.Tiers.First();
        tier.TotalCount.Should().Be(13);
        tier.Items.Should().HaveCount(8);
        tier.Items.First().MovieTitle.Should().Be("Filme 13");
        tier.Items.First().AverageRating.Should().Be(4);
        profile.Tiers.Last().Items.Single().MovieTitle.Should().Be("Filme 0");
        var page = (await profiles.ReadAsync(author.Id, 1, 2, default, 6))!;
        page.Reviews.Items.Single().MovieTitle.Should().Be("Filme 1");
        page.Reviews.Items.Single().AverageRating.Should().Be(4);
        page.Tiers.Should().BeEmpty();
    }

    [Fact]
    public async Task Listas_sao_privadas_e_incluir_o_mesmo_filme_duas_vezes_nao_duplica()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var owner = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("cinema@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Outro", EmailAddress.Create("other@example.org"), "hash", now);
        var movie = CreateMovie(Guid.NewGuid(), now);
        db.AddRange(owner, other, movie);
        await db.SaveChangesAsync();
        var community = new Community(db);
        var playlists = new CineCatalog_API.Application.Services.PlaylistService(new PlaylistRepository(db), new MovieRepository(db), db);
        var id = await playlists.CreateAsync(owner.Id, "  Sábado  ", movie.Id, default);
        db.ChangeTracker.Clear();
        var list = (await community.ListsAsync(owner.Id, default)).Single();
        list.Name.Should().Be("Sábado");
        list.IsPublic.Should().BeFalse();
        var profiles = new SocialProfiles(db);
        (await profiles.PublicListAsync(owner.Id, id, 1, default)).Items.Should().BeEmpty();
        await Assert.ThrowsAsync<NotFoundException>(() => community.SetVisibilityAsync(other.Id, id, true, default));
        await community.SetVisibilityAsync(owner.Id, id, true, default);
        db.ChangeTracker.Clear();
        (await profiles.ReadAsync(owner.Id, 1, 1, default))!.Lists.Should().ContainSingle(l => l.Id == id && l.Count == 1);
        (await profiles.PublicListAsync(other.Id, id, 1, default)).Items.Should().BeEmpty();
        (await profiles.PublicListAsync(owner.Id, id, 1, default)).Items.Should().ContainSingle(m => m.Id == movie.Id);
        await community.SetVisibilityAsync(owner.Id, id, false, default);
        (await profiles.ReadAsync(owner.Id, 1, 1, default))!.Lists.Should().BeEmpty();
        (await profiles.PublicListAsync(owner.Id, id, 1, default)).Items.Should().BeEmpty();
        list.Movies.Should().ContainSingle(m => m.Id == movie.Id);
        (await community.ListsAsync(other.Id, default)).Should().BeEmpty();
        await Assert.ThrowsAsync<NotFoundException>(() => community.DeleteListAsync(other.Id, id, default));
        await Assert.ThrowsAsync<NotFoundException>(() => community.SetMembershipAsync(other.Id, id, movie.Id, false, default));
        await community.SetMembershipAsync(owner.Id, id, movie.Id, true, default);
        (await community.ListsAsync(owner.Id, default)).Single().Movies.Should().ContainSingle();
        await community.SetMembershipAsync(owner.Id, id, movie.Id, false, default);
        (await community.ListsAsync(owner.Id, default)).Single().Movies.Should().BeEmpty();
        await community.DeleteListAsync(owner.Id, id, default);
        (await db.Movies.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task SocialProfile_ProjectsOnlyPublicData_AndRespectsFavoriteVisibility()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).AddInterceptors(new CineCatalog_API.Infrastructure.Messaging.MovieActivityInterceptor()).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var user = User.Register(Guid.NewGuid(), "Cinéfilo", EmailAddress.Create("private@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Outro", EmailAddress.Create("other@example.org"), "hash", now);
        var movie = CreateMovie(Guid.NewGuid(), now);
        db.AddRange(user, other, movie);
        await db.SaveChangesAsync();
        db.Add(Favorite.Create(user.Id, movie.Id));
        movie.AddReview(Guid.NewGuid(), user.Id, ReviewScore.From(4), "Gostei", now);
        await db.SaveChangesAsync();
        var profiles = new SocialProfiles(db);
        var before = await profiles.ReadAsync(user.Id, 1, 1, default);
        before!.Favorites.Should().BeNull();
        before.Reviews.Items.Should().ContainSingle(r => r.Comment == "Gostei" && r.Rating == 4);
        (await profiles.ReadAsync(user.Id, 1, 1, default, 5))!.Reviews.TotalCount.Should().Be(0);
        (await profiles.ReadAsync(user.Id, 1, 1, default, 4))!.Reviews.Items.Should().ContainSingle(r => r.ImageUrl == movie.ImageUrl);
        var activity = new AccountActivity(db);
        await activity.RecordOpenAsync(user.Id, movie.Id, default);
        await activity.RecordOpenAsync(user.Id, movie.Id, default);
        var events = await activity.ListAsync(user.Id, 1, default);
        events.Items.Select(e => e.Kind).Should().BeEquivalentTo(new[]{"reviewed","favorited","opened"});
        (await activity.ListAsync(other.Id, 1, default)).TotalCount.Should().Be(0);
        var users = new UserRepository(db);
        (await users.IsNameTakenAsync("  CINÉFILO  ", other.Id)).Should().BeTrue();
        (await users.IsNameTakenAsync("cinéfilo", user.Id)).Should().BeFalse();
        (await profiles.ReadAsync(other.Id, 1, 1, default))!.Reviews.Items.Should().BeEmpty();
        (await profiles.ReadAsync(Guid.NewGuid(), 1, 1, default)).Should().BeNull();
        user.UpdateProfile(user.Name, user.Email, null, now, true);
        await db.SaveChangesAsync();
        var shared = await profiles.ReadAsync(user.Id, 1, 1, default);
        shared!.Favorites!.Items.Should().ContainSingle(x => x.Id == movie.Id);
        System.Text.Json.JsonSerializer.Serialize(shared).Should().NotContain("Email").And.NotContain("Password").And.NotContain("Watchlist");
        user.UpdateProfile(user.Name, user.Email, null, now, false);
        await db.SaveChangesAsync();
        (await profiles.ReadAsync(user.Id, 1, 1, default))!.Favorites.Should().BeNull();
        (await db.ActivityOutbox.SingleAsync()).MovieId.Should().Be(movie.Id);
    }

    [Fact]
    public async Task Perfil_separa_favoritos_privados_de_estatisticas_e_sugestoes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var user = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("screen@example.org"), "hash", now);
        var drama = Genre.Create(Guid.NewGuid(), "Drama");
        var comedy = Genre.Create(Guid.NewGuid(), "Comédia");
        var watched = CreateMovie(Guid.NewGuid(), now, "Já avaliado", drama);
        var saved = CreateMovie(Guid.NewGuid(), now, "Favorito privado", comedy);
        var recommendation = CreateMovie(Guid.NewGuid(), now, "Novo", drama);
        var other = CreateMovie(Guid.NewGuid(), now, "Outra sugestão", comedy);
        watched.AddReview(Guid.NewGuid(), user.Id, ReviewScore.From(5), "Texto público", now);
        db.AddRange(user, watched, saved, recommendation, other, Favorite.Create(user.Id, saved.Id));
        await db.SaveChangesAsync();
        var profile = await new SocialProfiles(db).ReadAsync(user.Id, 1, 1, default, 1);
        profile!.Favorites.Should().BeNull();
        profile.Reviews.TotalCount.Should().Be(0);
        profile.Stats.Minutes.Should().Be(120);
        db.Add(Favorite.Create(user.Id, watched.Id));
        await db.SaveChangesAsync();
        var profiles = new SocialProfiles(db);
        await profiles.RecommendAsync(user.Id, [recommendation.Id, other.Id], default);
        await Assert.ThrowsAsync<DomainValidationException>(() => profiles.RecommendAsync(user.Id, [other.Id, other.Id], default));
        var own = await profiles.ReadAsync(user.Id, 1, 1, default, own:true);
        own!.Stats.Minutes.Should().Be(240);
        own.Stats.DistinctMovies.Should().Be(2);
        own.Activity.Sum(d => d.Count).Should().Be(3);
        var guest = await profiles.ReadAsync(user.Id, 1, 1, default);
        guest!.Stats.Minutes.Should().Be(120);
        guest.Activity.Sum(d => d.Count).Should().Be(1);
        guest.Recommendations.Select(p => p.Id).Should().Equal(recommendation.Id, other.Id);
        await profiles.RecommendAsync(user.Id, [], default);
        (await profiles.ReadAsync(user.Id, 1, 1, default))!.Recommendations.Should().BeEmpty();
        profile.Stats.Genres.Should().Equal("Drama");
        profile.RecentComments.Should().ContainSingle(c => c.Comment == "Texto público" && !c.Edited);
        var repo = new MovieRepository(db);
        (await repo.RecommendAsync(user.Id, default)).Select(m => m.Id).Should()
            .BeEquivalentTo(new[] { other.Id, recommendation.Id });
        (await repo.RecommendAsync(Guid.NewGuid(), default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Filtro_de_plataforma_usa_id_exato_antes_da_paginacao()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var genre = Genre.Create(Guid.NewGuid(), "Animação");
        foreach (var id in new[] { 8, 80, 8 })
        {
            var movie = CreateMovie(Guid.NewGuid(), DateTime.UtcNow, $"Filme {id}", genre);
            movie.ReplaceStreamingCatalog(StreamingCatalog.Create([StreamingOffer.Create(id, "Canal", "Assinatura", null, null)]), DateTime.UtcNow);
            db.Add(movie);
        }
        await db.SaveChangesAsync();
        var result = await new MovieRepository(db).GetFilteredAndPaginatedAsync(
            "filme", "Animação", null, null, null, null, 2, 1, "relevance", false, providerId: 8);
        result.TotalCount.Should().Be(2);
        result.Movies.Single().Title.Should().Be("Filme 8");
    }

    [Fact]
    public async Task Watchlist_ShouldBePrivateAndIndependentOfFavorites()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var user = User.Register(Guid.NewGuid(), "Viewer", EmailAddress.Create("viewer@example.org"), "hash", now);
        var movie = CreateMovie(Guid.NewGuid(), now);
        db.AddRange(user, movie);
        await db.SaveChangesAsync();
        var list = new WatchlistRepository(db);
        list.Add(WatchlistEntry.Create(user.Id, movie.Id, now));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        (await list.ListAsync(user.Id)).Should().ContainSingle(m => m.Id == movie.Id && m.Genres.Count > 0);
        (await list.ListAsync(Guid.NewGuid())).Should().BeEmpty();
        (await db.Favorites.AnyAsync()).Should().BeFalse();
        db.Favorites.Add(Favorite.Create(user.Id, movie.Id));
        await db.SaveChangesAsync();
        list.Remove((await list.FindAsync(user.Id, movie.Id))!);
        await db.SaveChangesAsync();
        (await list.ListAsync(user.Id)).Should().BeEmpty();
        (await db.Favorites.SingleAsync()).MovieId.Should().Be(movie.Id);
    }

    [Fact]
    public async Task RichDomainModel_ShouldRoundTripThroughRelationalProvider()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new CineCatalogDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var now = new DateTime(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();
        var genreId = Guid.NewGuid();
        var movieId = Guid.NewGuid();
        var reviewId = Guid.NewGuid();
        const string email = "persistence.user@example.com";

        var user = User.Register(
            userId,
            "Persistence User",
            EmailAddress.Create(email),
            "persisted-password-hash",
            now);
        var genre = Genre.Create(genreId, "Drama");
        var streamingCatalog = StreamingCatalog.Create(new[]
        {
            StreamingOffer.Create(
                8,
                "Netflix",
                "Assinatura",
                "https://www.netflix.com/title/example",
                "/netflix-logo.png"),
            StreamingOffer.Create(
                337,
                "Disney Plus",
                "Assinatura",
                "https://www.disneyplus.com/movies/example",
                "/disney-logo.png")
        });
        var metadata = MovieMetadata.ForManual(
            "Persistence Movie",
            "Relational persistence test",
            "A movie used to exercise the rich domain model.",
            "Test Director",
            "Test Actor",
            2026,
            120,
            "12",
            "https://images.example.com/poster.jpg",
            "https://images.example.com/backdrop.jpg",
            "https://videos.example.com/trailer",
            2026);
        var movie = Movie.CreateManual(movieId, metadata, new[] { genre }, streamingCatalog, now);
        context.AddRange(user, movie);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        movie = await context.Movies.Include(item => item.Reviews).SingleAsync(item => item.Id == movieId);
        movie.AddReview(
            reviewId,
            userId,
            ReviewScore.From(4),
            "Persisted review",
            now.AddMinutes(1));

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var reloadedMovie = await context.Movies
            .Include(candidate => candidate.Genres)
            .Include(candidate => candidate.Reviews)
                .ThenInclude(review => review.User)
            .SingleAsync(candidate => candidate.Id == movieId);

        reloadedMovie.Should().NotBeSameAs(movie);
        reloadedMovie.Genres.Should().ContainSingle();
        var reloadedGenre = reloadedMovie.Genres.Single();
        reloadedGenre.Id.Should().Be(genreId);
        reloadedGenre.Name.Should().Be("Drama");
        reloadedGenre.Movies.Should().ContainSingle(candidate => candidate.Id == movieId);

        reloadedMovie.Reviews.Should().ContainSingle();
        var reloadedReview = reloadedMovie.Reviews.Single();
        reloadedReview.Should().NotBeSameAs(movie.Reviews.Single());
        reloadedReview.Id.Should().Be(reviewId);
        reloadedReview.Rating.Should().Be(ReviewScore.From(4));
        reloadedReview.Comment.Should().Be("Persisted review");
        reloadedMovie.AverageRating.Should().Be(4);
        reloadedMovie.ReviewsCount.Should().Be(1);
        var repository = new ReviewRepository(context);
        var activity = await repository.GetActivityAsync(userId, 1, 12);
        activity.Items.Should().ContainSingle(item => item.MovieId == movieId
            && item.MovieTitle == reloadedMovie.Title && item.Rating == 4 && item.Comment == "Persisted review");
        (await repository.GetActivityAsync(Guid.NewGuid(), 1, 12)).Items.Should().BeEmpty();

        reloadedReview.User.Should().NotBeSameAs(user);
        reloadedReview.User.Id.Should().Be(userId);
        reloadedReview.User.Email.Should().Be(EmailAddress.Create(email));
        reloadedReview.User.Reviews.Should().ContainSingle(candidate => candidate.Id == reviewId);

        reloadedMovie.StreamingCatalog.Should().NotBeSameAs(streamingCatalog);
        reloadedMovie.StreamingCatalog.Offers.Should().HaveCount(2);
        reloadedMovie.StreamingCatalog.Offers.Should().ContainEquivalentOf(
            StreamingOffer.Create(
                8,
                "Netflix",
                "Assinatura",
                "https://www.netflix.com/title/example",
                "/netflix-logo.png"));
        reloadedMovie.StreamingCatalog.Offers.Should().ContainEquivalentOf(
            StreamingOffer.Create(
                337,
                "Disney Plus",
                "Assinatura",
                "https://www.disneyplus.com/movies/example",
                "/disney-logo.png"));
    }

    [Fact]
    public async Task ConcurrentMovieUpdate_ShouldBeTranslatedToConflictException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection)
            .Options;
        var movieId = Guid.NewGuid();
        var originalTimestamp = new DateTime(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

        await using (var setupContext = new CineCatalogDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.Movies.Add(CreateMovie(movieId, originalTimestamp));
            await setupContext.SaveChangesAsync();
        }

        await using var firstContext = new CineCatalogDbContext(options);
        await using var secondContext = new CineCatalogDbContext(options);
        var firstCopy = await firstContext.Movies.SingleAsync(movie => movie.Id == movieId);
        var staleCopy = await secondContext.Movies.SingleAsync(movie => movie.Id == movieId);

        firstCopy.AssociateExternalCatalog(101, posterUrl: null, originalTimestamp.AddMinutes(1));
        await firstContext.SaveChangesAsync();

        staleCopy.AssociateExternalCatalog(102, posterUrl: null, originalTimestamp.AddMinutes(2));
        Func<Task> act = () => secondContext.SaveChangesAsync();

        var exception = await act.Should().ThrowAsync<ConflictException>();
        exception.Which.Message.Should().Be(
            "O registro foi alterado por outra operação. Recarregue os dados e tente novamente.");
        exception.Which.InnerException.Should().BeOfType<DbUpdateConcurrencyException>();

        await using var verificationContext = new CineCatalogDbContext(options);
        var persistedMovie = await verificationContext.Movies.SingleAsync(movie => movie.Id == movieId);
        persistedMovie.ExternalCatalogId.Should().Be(101);
        persistedMovie.UpdatedAt.Should().Be(originalTimestamp.AddMinutes(1));
    }

    [Fact]
    public async Task NonSqlServerDbUpdateException_ShouldNotBeTranslatedToConflictException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new CineCatalogDbContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Genres.AddRange(
            Genre.Create(Guid.NewGuid(), "Drama"),
            Genre.Create(Guid.NewGuid(), "Drama"));

        Func<Task> act = () => context.SaveChangesAsync();

        await act.Should().ThrowExactlyAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Busca_encontra_titulo_parcial_com_ou_sem_hifen_e_respeita_os_filtros()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var movie = CreateMovie(Guid.NewGuid(), DateTime.UtcNow, "Homem-Aranha: Um Novo Dia");
        db.Movies.Add(movie);
        await db.SaveChangesAsync();
        var repository = new MovieRepository(db);
        foreach (var term in new[] { "homem ara", "  HoMeM   ARAN ", "homem-ara", "homemaranha", "aranha um", "test director" })
        {
            var result = await repository.GetFilteredAndPaginatedAsync(term, null, null, 2026, null, null, 1, 10, "title", false);
            result.Movies.Should().ContainSingle(m => m.Id == movie.Id);
        }
        var excluded = await repository.GetFilteredAndPaginatedAsync("homem ara", null, null, 2001, null, null, 1, 10, null, false);
        excluded.TotalCount.Should().Be(0);
    }

    [Theory]
    [InlineData("homem aranha", null)]
    [InlineData("homem ara", "relevance")]
    [InlineData("Homem-Aranha", "relevance")]
    public async Task Busca_prioriza_original_e_continuacoes_antes_da_paginacao(string term, string? sort)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var genre = Genre.Create(Guid.NewGuid(), "Aventura");
        var titles = new[] { "Homem-Aranha 2: Bastidores", "O Espetacular Homem-Aranha", "Homem-Aranha 3",
            "Homem-Aranha 2", "Homem-Aranha" };
        db.Movies.AddRange(titles.Select(title => CreateMovie(Guid.NewGuid(), DateTime.UtcNow, title, genre)));
        await db.SaveChangesAsync();
        var repository = new MovieRepository(db);
        var first = await repository.GetFilteredAndPaginatedAsync(term, "Aventura", null, null, null, null, 1, 3, sort, true);
        first.TotalCount.Should().Be(5);
        first.Movies.Select(m => m.Title).Should().Equal("Homem-Aranha", "Homem-Aranha 2", "Homem-Aranha 3");
        first.Movies.Should().OnlyContain(m => m.Genres.Count == 1);
        var manual = await repository.GetFilteredAndPaginatedAsync(term, null, null, null, null, null, 1, 1, "title", true);
        manual.Movies.Single().Title.Should().Be("O Espetacular Homem-Aranha");
    }

    [Fact]
    public async Task Populares_preserva_ordem_e_generos_mesmo_apos_atualizacao_vazia()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        var first = CreateMovie(Guid.NewGuid(), now, "Estreia", genre);
        var second = CreateMovie(Guid.NewGuid(), now.AddDays(-1), "Clássico", genre);
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var ranking = new CineCatalog_API.Infrastructure.Catalog.PopularCatalog(db);
        (await ranking.ReadAsync(default)).Select(x => x.Id).Should().Equal(first.Id, second.Id);
        await ranking.PublishAsync(new[] { second.Id, first.Id }, now, default);
        await ranking.PublishAsync(Array.Empty<Guid>(), now.AddHours(1), default);
        db.ChangeTracker.Clear();
        var result = await ranking.ReadAsync(default);
        result.Select(x => x.Id).Should().Equal(second.Id, first.Id);
        result.Should().OnlyContain(x => x.Genres.Count == 1);
    }

    [Fact]
    public async Task Assistido_independe_da_nota_e_nao_aparece_para_outra_conta()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var viewer = User.Register(Guid.NewGuid(),"Cinéma",EmailAddress.Create("viewer@example.org"),"hash",now);
        var movie = CreateMovie(Guid.NewGuid(),now);
        db.AddRange(viewer,movie);
        await db.SaveChangesAsync();
        var history = new ViewingHistory(db);
        await history.Mark(viewer.Id,movie.Id,true,default);
        await history.Mark(viewer.Id,movie.Id,true,default);
        (await history.Watched(viewer.Id,1,default)).TotalCount.Should().Be(1);
        (await history.Seen(Guid.NewGuid(),movie.Id,default)).Should().BeFalse();
        (await db.Reviews.CountAsync()).Should().Be(0);
        await history.Mark(viewer.Id,movie.Id,false,default);
        (await history.Seen(viewer.Id,movie.Id,default)).Should().BeFalse();
    }

    [Fact]
    public async Task Ordem_manual_e_persistente_inclusive_no_perfil_e_protegida_por_titular_e_versao()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var owner = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("cinema@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        var first = CreateMovie(Guid.NewGuid(), now, "Primeiro", genre);
        var second = CreateMovie(Guid.NewGuid(), now, "Segundo", genre);
        var extra = CreateMovie(Guid.NewGuid(), now, "Adicionado", genre);
        db.AddRange(owner, first, second, extra);
        await db.SaveChangesAsync();
        var community = new Community(db);
        var playlists = new CineCatalog_API.Application.Services.PlaylistService(new PlaylistRepository(db), new MovieRepository(db), db);
        var id = await playlists.CreateAsync(owner.Id, "Sábado", first.Id, default);
        await community.SetMembershipAsync(owner.Id, id, second.Id, true, default);
        await community.SetVisibilityAsync(owner.Id, id, true, default);
        var version = (await community.ListsAsync(owner.Id, default)).Single().OrderVersion;
        Guid[] order = [second.Id, first.Id];
        await Assert.ThrowsAsync<NotFoundException>(() => community.ReorderAsync(Guid.NewGuid(), id, version, order, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => community.ReorderAsync(owner.Id, id, version, [second.Id, second.Id], default));
        await Assert.ThrowsAsync<DomainValidationException>(() => community.ReorderAsync(owner.Id, id, version, [first.Id, extra.Id], default));
        await community.ReorderAsync(owner.Id, id, version, order, default);
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<ConflictException>(() => community.ReorderAsync(owner.Id, id, version, order, default));
        await community.SetMembershipAsync(owner.Id, id, extra.Id, true, default);
        db.ChangeTracker.Clear();
        var list = (await community.ListsAsync(owner.Id, default)).Single();
        list.Movies.Select(m => m.Id).Should().Equal(second.Id, first.Id, extra.Id);
        var published = await new SocialProfiles(db).PublicListAsync(owner.Id, id, 1, default);
        published.Items.Select(m => m.Id).Should().Equal(second.Id, first.Id, extra.Id);
        await community.SetMembershipAsync(owner.Id, id, first.Id, false, default);
        (await community.ListsAsync(owner.Id, default)).Single().Movies.Select(m => m.Id).Should().Equal(second.Id, extra.Id);
    }

    [Fact]
    public async Task Cursor_nao_repete_nem_perde_itens_com_mesma_data_e_separa_grupos_e_contas()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var user = User.Register(Guid.NewGuid(), "Cinema", EmailAddress.Create("cinema@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        db.Add(user);
        for (int i = 0; i < 40; i++)
        {
            var film = CreateMovie(Guid.NewGuid(), now, $"Sessão {i}", genre);
            film.AddReview(Guid.NewGuid(), user.Id, ReviewScore.From(4), "Bom", now);
            db.Add(film);
            db.Add(new FilmView { UserId = user.Id, MovieId = film.Id, At = now });
            db.Add(new ActivityEntry { UserId = user.Id, MovieId = film.Id, Kind = "opened", ActivityAt = now });
        }
        await db.SaveChangesAsync();
        var activity = new AccountActivity(db);
        foreach (var group in new[] { "films", "comments", "watched" })
        {
            var first = await activity.HistoryAsync(user.Id, group, null, default);
            first.Items.Should().HaveCount(20);
            first.NextCursor.Should().NotBeNull();
            if (group == "films")
            {
                db.Add(new ActivityEntry { UserId = user.Id, MovieId = first.Items[0].MovieId, Kind = "opened", ActivityAt = now.AddSeconds(1) });
                await db.SaveChangesAsync();
            }
            var next = await activity.HistoryAsync(user.Id, group, first.NextCursor, default);
            first.Items.Concat(next.Items).Select(x => x.MovieId).Distinct().Should().HaveCount(40);
            next.NextCursor.Should().BeNull();
            (await activity.HistoryAsync(Guid.NewGuid(), group, first.NextCursor, default)).Items.Should().BeEmpty();
            await Assert.ThrowsAsync<BadRequestException>(() => activity.HistoryAsync(user.Id, "reviews", first.NextCursor, default));
        }
        await Assert.ThrowsAsync<BadRequestException>(() => activity.HistoryAsync(user.Id, "watched", "inválido", default));
    }

    internal static Movie CreateMovie(Guid id, DateTime now, string title = "Concurrent Movie", Genre? genre = null)
    {
        var metadata = MovieMetadata.ForManual(
            title,
            "Concurrency test",
            "A movie used to exercise optimistic concurrency.",
            "Test Director",
            "Test Actor",
            2026,
            120,
            "12",
            "https://images.example.com/poster.jpg",
            backdropUrl: null,
            "https://videos.example.com/trailer",
            2026);

        return Movie.CreateManual(
            id,
            metadata,
            new[] { genre ?? Genre.Create(Guid.NewGuid(), "Concurrency") },
            StreamingCatalog.Empty,
            now);
    }
}
