namespace FieldOps.Api.Common;

public static class Roles
{
    public const string Manager = "Manager";
    public const string Employee = "Employee";
}

public static class Policies
{
    public const string ManagerOnly = nameof(ManagerOnly);
    public const string EmployeeOnly = nameof(EmployeeOnly);
}
