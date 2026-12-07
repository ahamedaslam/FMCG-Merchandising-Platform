namespace FieldOps.Api.Features.Demo;

/// <summary>
/// The "Demo" settings section. When <see cref="Enabled"/> is true the login page offers one-click
/// sign-in to two shared demo accounts, and the first demo sign-in of each business day replaces
/// ALL business data (stores, products, employees, visits) with a fresh sample. Manager accounts are kept.
/// Off by default. Turn it on only for a public showcase deployment, never where real data lives.
/// </summary>
public class DemoOptions
{
    public const string Section = "Demo";

    public bool Enabled { get; set; }
}

/// <summary>The role a visitor picks on the login page.</summary>
public enum DemoRole
{
    Manager,
    Employee
}

/// <summary>
/// The two shared demo accounts. They are found by email, get a random password nobody knows
/// (so they can only be used through the demo sign-in), and cannot be edited, deactivated or given
/// a new password while the demo is on.
/// </summary>
public static class DemoAccounts
{
    public const string ManagerEmail = "demo.manager@example.com";
    public const string ManagerName = "Demo Manager";

    public const string EmployeeEmail = "demo.employee@example.com";
    public const string EmployeeName = "Ahmed Al-Harbi";

    public static bool IsDemoAccount(string? email) =>
        string.Equals(email, ManagerEmail, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(email, EmployeeEmail, StringComparison.OrdinalIgnoreCase);
}
