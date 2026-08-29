using CineCatalog_API.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class GenreTests
{
    [Fact]
    public void Movies_ShouldExposeReadOnlyWrapperInsteadOfBackingList()
    {
        var genre = Genre.Create(Guid.NewGuid(), "Drama");

        genre.Movies.Should().NotBeOfType<List<Movie>>();

        Action clear = () => ((ICollection<Movie>)genre.Movies).Clear();

        clear.Should().Throw<NotSupportedException>();
    }
}
