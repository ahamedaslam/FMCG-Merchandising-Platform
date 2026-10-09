using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using FieldOps.Api.Common;
using FieldOps.Domain.Entities;

namespace FieldOps.Api.Features.Stores;

public record StoreDto(
    int Id,
    string Name,
    string Address,
    string City,
    string? ContactName,
    string? ContactPhone,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Used inside EF queries, so it is translated to SQL (only the needed columns are read).</summary>
    public static readonly Expression<Func<Store, StoreDto>> Projection = s => new StoreDto(
        s.Id, s.Name, s.Address, s.City, s.ContactName, s.ContactPhone, s.IsActive, s.CreatedAt, s.UpdatedAt);

    private static readonly Func<Store, StoreDto> Map = Projection.Compile();

    public static StoreDto From(Store store) => Map(store);
}

/// <summary>Create and update share the same editable fields.</summary>
public record SaveStoreRequest
{
    [Required, MaxLength(150)]
    public string Name { get; init; } = "";

    [Required, MaxLength(300)]
    public string Address { get; init; } = "";

    [Required, MaxLength(100)]
    public string City { get; init; } = "";

    [MaxLength(100)]
    public string? ContactName { get; init; }

    /// <summary>Digits with optional leading + and spaces/dashes, e.g. +966 50 123 4567.</summary>
    [MaxLength(30), RegularExpression(@"^\+?[0-9][0-9 \-]{6,28}$", ErrorMessage = "Enter a valid phone number.")]
    public string? ContactPhone { get; init; }
}

public class StoreListQuery : PageQuery
{
    /// <summary>Matches name, address or contact name (case-insensitive, partial).</summary>
    [MaxLength(100)]
    public string? Search { get; init; }

    /// <summary>Exact city, case-insensitive.</summary>
    [MaxLength(100)]
    public string? City { get; init; }

    public bool? IsActive { get; init; }
}

/// <summary>
/// Returned on deactivation so the UI can warn the manager: these visits still point at the
/// store and must be cancelled or kept deliberately (Phase 1, edge cases).
/// </summary>
public record DeactivateStoreResponse(StoreDto Store, int OpenVisitCount);
