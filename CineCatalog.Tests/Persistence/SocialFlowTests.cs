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

using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;

public sealed class SocialFlowTests : IAsyncLifetime, IClock
{
    public DateTime UtcNow { get; } = DateTime.UtcNow;
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private CineCatalogDbContext db = null!;
    private User[] users = null!;
    private Movie movie = null!;

    [Fact]
    public void Ficha_publica_nao_inclui_avaliacoes_mesmo_se_ja_estao_carregadas()
    {
        movie.Reviews.Should().NotBeEmpty();
        var card = CineCatalog_API.Application.Mappings.EntityMapper.ToDetailResponse(movie);
        card.Reviews.Should().BeEmpty();
        card.ReviewsCount.Should().Be(movie.Reviews.Count);
    }

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        users = Enumerable.Range(0, 8).Select(i => User.Register(Guid.NewGuid(), $"Cinéfilo {i}",
            EmailAddress.Create($"person{i}@example.org"), "hash", UtcNow)).ToArray();
        movie = DomainPersistenceTests.CreateMovie(Guid.NewGuid(), UtcNow);
        foreach (var user in users)
            movie.AddReview(Guid.NewGuid(), user.Id, ReviewScore.From(3), "Comentário", UtcNow);
        db.AddRange(users);
        db.Add(movie);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Empates_nao_duplicam_avaliacoes_e_nota_do_visitante_vem_separada()
    {
        var page = new FilmPage(db);
        var viewer = users[0].Id;
        var first = await page.ReviewsAsync(movie.Id, viewer, null, default);
        first.Items.Should().HaveCount(4);
        first.ViewerReview!.UserId.Should().Be(viewer);
        first.NextCursor.Should().NotBeNull();
        var second = await page.ReviewsAsync(movie.Id, viewer, first.NextCursor, default);
        second.NextCursor.Should().BeNull();
        first.Items.Concat(second.Items).Select(r => r.UserId).Should().BeEquivalentTo(users.Skip(1).Select(u=>u.Id));
        (await page.ReviewsAsync(movie.Id, null, null, default)).ViewerReview.Should().BeNull();
    }

    [Fact]
    public async Task Respostas_e_mencoes_chegam_apenas_aos_destinatarios()
    {
        var service = new Discussions(db, this);
        var parent = movie.Reviews.Single(x => x.UserId == users[0].Id);
        var reply = await service.ReplyAsync(parent.Id, users[1].Id, "Que final!", true, users[2].Id, default);
        (await service.InboxAsync(users[0].Id, null, default)).Items.Single().Kind.Should().Be("reply");
        (await service.InboxAsync(users[2].Id, null, default)).Items.Single().Kind.Should().Be("mention");
        (await service.InboxAsync(users[3].Id, null, default)).Items.Should().BeEmpty();
        (await service.RepliesAsync(parent.Id, null, default)).Items.Single().HasSpoiler.Should().BeTrue();
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(reply, users[2].Id, default));
        await service.DeleteAsync(reply, users[0].Id, default);
        (await service.InboxAsync(users[2].Id, null, default)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Remover_seguidor_nao_desfaz_a_relacao_inversa()
    {
        var service = new Community(db);
        var a = users[0].Id;
        var b = users[1].Id;
        await service.SetFollowAsync(a,b,true,default);
        (await service.RelationAsync(b,a,default)).Should().Be(new Relation(false,true));
        (await service.PeopleAsync(b,"followers",null,null,default)).Items.Single().Id.Should().Be(a);
        await service.SetFollowAsync(b,a,true,default);
        await service.RemoveFollowerAsync(b,a,default);
        (await service.RelationAsync(b,a,default)).Should().Be(new Relation(true,false));
        (await service.FeedAsync(a,1,default)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Copia_exige_publicacao_e_nasce_privada()
    {
        var service = new Community(db);
        var playlists = new PlaylistService(new PlaylistRepository(db), new MovieRepository(db), db);
        var original = await playlists.CreateAsync(users[0].Id, "Cinema", movie.Id, default);
        await Assert.ThrowsAsync<NotFoundException>(() => playlists.CopyAsync(users[1].Id, original, "Minha", default));
        await service.SetVisibilityAsync(users[0].Id,original,true,default);
        var copy = await playlists.CopyAsync(users[1].Id, original, "Minha", default);
        await service.DeleteListAsync(users[0].Id,original,default);
        db.ChangeTracker.Clear();
        var result = (await service.ListsAsync(users[1].Id,default)).Single();
        result.Id.Should().Be(copy);
        result.IsPublic.Should().BeFalse();
        result.Movies.Should().HaveCount(1);
    }

    [Fact]
    public async Task Edicao_e_exclusao_carregam_so_a_avaliacao_alvo_sem_perder_a_soma()
    {
        var repository = new MovieRepository(db);
        var actor = users[0].Id;
        var selected = (await repository.ForReviewAsync(movie.Id, actor, null))!;
        var id = selected.Reviews.Single().Id;
        selected.EditReview(id, actor, ReviewScore.From(6), "Revi", UtcNow.AddSeconds(1));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        selected = (await repository.ForReviewAsync(movie.Id, actor, id))!;
        selected.Reviews.Should().HaveCount(1);
        selected.RatingTotal.Should().Be(27);
        selected.ReviewsCount.Should().Be(8);
        selected.RemoveReview(id, actor, UtcNow.AddSeconds(2));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var updated = await db.Movies.SingleAsync(m => m.Id == movie.Id);
        updated.RatingTotal.Should().Be(21);
        updated.ReviewsCount.Should().Be(7);
        updated.AverageRating.Should().Be(3);
    }

    [Fact]
    public async Task Nome_da_playlist_pertence_ao_titular_e_nao_se_repete_na_mesma_conta()
    {
        var playlists = new PlaylistService(new PlaylistRepository(db), new MovieRepository(db), db);
        var owner = users[0].Id;
        var first = await playlists.CreateAsync(owner, "Favoritos", null, default);
        await playlists.CreateAsync(users[1].Id, "Favoritos", null, default);
        await Assert.ThrowsAsync<NotFoundException>(() => playlists.RenameAsync(users[1].Id, first, "Outra", default));
        await playlists.RenameAsync(owner, first, "Sábado", default);
        await Assert.ThrowsAsync<ConflictException>(() => playlists.CreateAsync(owner, "  sábado  ", null, default));
        db.ChangeTracker.Clear();
        (await new Community(db).ListsAsync(owner, default)).Single().Name.Should().Be("Sábado");
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }
}
