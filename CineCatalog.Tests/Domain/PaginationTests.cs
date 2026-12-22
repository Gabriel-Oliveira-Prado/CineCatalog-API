using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class PaginationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void QueryParameters_ShouldClampPageNumberToOne(int value)
    {
        var query = new MovieQueryParameters { PageNumber = value };

        query.PageNumber.Should().Be(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(int.MinValue, 1)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(51, 50)]
    [InlineData(int.MaxValue, 50)]
    public void QueryParameters_ShouldClampPageSizeBetweenOneAndFifty(int value, int expected)
    {
        var query = new MovieQueryParameters { PageSize = value };

        query.PageSize.Should().Be(expected);
    }

    [Fact]
    public void PagedResult_DefaultState_ShouldNeverDivideByZero()
    {
        var result = new PagedResult<int>();

        result.PageNumber.Should().Be(1);
        result.PageSize.Should().Be(1);
        result.TotalCount.Should().Be(0);
        result.TotalPages.Should().Be(0);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-10, -20, 1, 1)]
    [InlineData(2, 51, 2, 50)]
    public void PagedResult_ShouldNormalizePagination(
        int pageNumber,
        int pageSize,
        int expectedPageNumber,
        int expectedPageSize)
    {
        var result = new PagedResult<int>(Array.Empty<int>(), 10, pageNumber, pageSize);

        result.PageNumber.Should().Be(expectedPageNumber);
        result.PageSize.Should().Be(expectedPageSize);
        result.TotalPages.Should().Be((int)Math.Ceiling(10d / expectedPageSize));
    }
}
