namespace FieldOps.Domain.Entities;

/// <summary>
/// Entities with created/updated timestamps. AppDbContext fills these in on save,
/// using the injected clock, so services never set them by hand.
/// </summary>
public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}
