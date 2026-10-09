namespace FieldOps.Domain.Entities;

public class Store : ITimestamped
{
    public int Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public string City { get; private set; } = null!;
    public string? ContactName { get; private set; }
    public string? ContactPhone { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    private Store() { } // for EF Core

    public Store(string name, string address, string city, string? contactName, string? contactPhone)
    {
        Update(name, address, city, contactName, contactPhone);
    }

    public void Update(string name, string address, string city, string? contactName, string? contactPhone)
    {
        Name = Required(name, nameof(name));
        Address = Required(address, nameof(address));
        City = Required(city, nameof(city));
        ContactName = Optional(contactName);
        ContactPhone = Optional(contactPhone);
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;

    private static string Required(string value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new BusinessRuleException($"Store {field} is required.")
            : value.Trim();

    private static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
