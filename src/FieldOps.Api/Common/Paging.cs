using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Common;

/// <summary>Query-string paging parameters shared by every list endpoint (?page=1&amp;pageSize=20).</summary>
public class PageQuery
{
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>Converts the items (e.g. adding a value computed in C#) while keeping the paging numbers.</summary>
    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) =>
        new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}

public static class PagingExtensions
{
    /// <summary>
    /// Runs two queries: a COUNT for the total and a page of rows. The query must already be
    /// ordered, otherwise PostgreSQL may return rows in a different order per page.
    /// </summary>
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, PageQuery paging, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((paging.Page - 1) * paging.PageSize)
            .Take(paging.PageSize)
            .ToListAsync(ct);
        return new PagedResult<T>(items, paging.Page, paging.PageSize, total);
    }
}

public static class SearchPattern
{
    public const string EscapeCharacter = "\\";

    /// <summary>
    /// Builds an ILIKE "contains" pattern, escaping the user's % and _ so they match literally
    /// ("50%" searches for the text 50%, not "50 followed by anything").
    /// </summary>
    public static string Contains(string term) =>
        "%" + term.Trim()
            .Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter)
            .Replace("%", EscapeCharacter + "%")
            .Replace("_", EscapeCharacter + "_") + "%";
}
