using System;
using System.Collections.Generic;

namespace CineCatalog_API.Application.DTOs.Common
{
    public class PagedResult<T>
    {
        private const int MinPageSize = 1;
        private const int MaxPageSize = 50;
        private int _pageNumber = 1;
        private int _pageSize = MinPageSize;
        private int _totalCount;

        public IEnumerable<T> Items { get; set; } = new List<T>();
        public int PageNumber
        {
            get => _pageNumber;
            set => _pageNumber = Math.Max(1, value);
        }

        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = Math.Clamp(value, MinPageSize, MaxPageSize);
        }

        public int TotalCount
        {
            get => _totalCount;
            set => _totalCount = Math.Max(0, value);
        }

        public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
        public bool HasNextPage => PageNumber < TotalPages;
        public bool HasPreviousPage => PageNumber > 1;

        public PagedResult()
        {
        }

        public PagedResult(IEnumerable<T> items, int totalCount, int pageNumber, int pageSize)
        {
            Items = items ?? Array.Empty<T>();
            TotalCount = totalCount;
            PageNumber = pageNumber;
            PageSize = pageSize;
        }
    }
}
