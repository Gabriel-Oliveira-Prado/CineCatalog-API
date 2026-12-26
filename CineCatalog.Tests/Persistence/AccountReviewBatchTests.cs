using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CineCatalog.Tests.Persistence;

public sealed class AccountReviewBatchTests
{
    [Fact]
    public async Task Cursor_carrega_apenas_as_avaliacoes_do_titular_sem_repetir_filmes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var owner = User.Register(Guid.NewGuid(), "Titular", EmailAddress.Create("owner@example.org"), "hash", now);
        var other = User.Register(Guid.NewGuid(), "Visitante", EmailAddress.Create("guest@example.org"), "hash", now);
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        db.AddRange(owner, other);
        for (var i = 0; i < 4; i++)
        {
            var movie = DomainPersistenceTests.CreateMovie(Guid.NewGuid(), now, $"Filme {i}", genre);
            movie.AddReview(Guid.NewGuid(), other.Id, ReviewScore.From(2), "Outro", now);
            if (i < 3) movie.AddReview(Guid.NewGuid(), owner.Id, ReviewScore.From(6), "Titular", now);
            db.Add(movie);
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var movies = new MovieRepository(db);
        var first = await movies.ReviewedByAsync(owner.Id, null, 2);
        first.Should().HaveCount(2);
        var second = await movies.ReviewedByAsync(owner.Id, first[^1].Id, 2);
        second.Should().ContainSingle();
        var all = first.Concat(second).ToList();
        all.Select(m => m.Id).Should().OnlyHaveUniqueItems();

        foreach (var movie in all)
        {
            var review = movie.Reviews.Single();
            review.UserId.Should().Be(owner.Id);
            movie.RemoveReview(review.Id, owner.Id, now.AddMinutes(1));
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        (await db.Reviews.ToListAsync()).Should().HaveCount(4).And.OnlyContain(r => r.UserId == other.Id);
        (await db.Movies.ToListAsync()).Should().OnlyContain(m => m.ReviewsCount == 1 && m.AverageRating == 2);
    }
}
