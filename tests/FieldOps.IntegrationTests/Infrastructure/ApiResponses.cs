using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FieldOps.IntegrationTests.Infrastructure;

/// <summary>Response shapes as the frontend sees them (deliberately independent of the API's own DTO types).</summary>
public record Paged<T>(List<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public record StoreResponse(
    int Id, string Name, string Address, string City, string? ContactName, string? ContactPhone,
    bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public record DeactivateStoreResult(StoreResponse Store, int OpenVisitCount);

public record ProductResponse(
    int Id, string Sku, string Name, string? Brand, string? Category,
    bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, int? ImportId, string? ImportFileName,
    string? ImageUrl);

public record ImportResponse(int Created, int ImportId);

public record ProductImportResponse(
    int Id, string? FileName, int RowCount, DateTimeOffset ImportedAt, Guid ImportedById, string ImportedByName);

public record EmployeeResponse(
    Guid Id, string FullName, string Email, string? PhoneNumber,
    bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public record EmployeeDetailsResponse(EmployeeResponse Employee, int OpenVisitCount, int SubmittedVisitCount);

public record DeactivateEmployeeResult(EmployeeResponse Employee, int OpenVisitCount);

public record VisitSummaryResponse(
    int Id, DateOnly PlannedDate, string Status, string State,
    int StoreId, string StoreName, string StoreCity, bool StoreIsActive,
    Guid EmployeeId, string EmployeeName, bool EmployeeIsActive,
    int ProductCount, int CheckedProductCount, DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt);

public record VisitPersonResponse(Guid Id, string FullName, string? Email, string? PhoneNumber);

public record VisitDetailsResponse(
    int Id, DateOnly PlannedDate, string Status, string State, string? Instructions, string? EmployeeNotes,
    VisitStoreResponse Store, VisitPersonResponse Employee,
    DateTimeOffset? StartedAt, DateTimeOffset? SubmittedAt,
    VisitCancellationResponse? Cancellation,
    VisitPersonResponse CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    List<ProductCheckResponse> ProductChecks, List<VisitIssueResponse> Issues);

public record VisitStoreResponse(int Id, string Name, string Address, string City, string? ContactName, string? ContactPhone, bool IsActive);

public record VisitCancellationResponse(DateTimeOffset CancelledAt, string Reason, VisitPersonResponse CancelledBy);

public record ProductCheckResponse(int ProductId, string Sku, string ProductName, string? StockStatus, string? Note, DateTimeOffset? CheckedAt);

public record VisitIssueResponse(int Id, string Category, int? ProductId, string? ProductName, string Description, DateTimeOffset CreatedAt);

public record DashboardResponse(
    DateOnly Today, VisitCountsResponse Visits, StockCountsResponse Stock, int IssueCount,
    List<IssueCategoryCountResponse> IssuesByCategory, List<ProductOutOfStockResponse> TopOutOfStockProducts,
    List<EmployeeCompletionResponse> EmployeeCompletion);

public record VisitCountsResponse(int Total, int Pending, int InProgress, int Overdue, int Submitted, int Cancelled);
public record StockCountsResponse(int Available, int LowStock, int OutOfStock);
public record IssueCategoryCountResponse(string Category, int Count);
public record ProductOutOfStockResponse(int ProductId, string Sku, string Name, int OutOfStockCount);
public record EmployeeCompletionResponse(Guid EmployeeId, string EmployeeName, int DueVisits, int Submitted, int Overdue, decimal? CompletionRate);

public record ReportSummaryResponse(
    int VisitId, DateOnly PlannedDate, DateTimeOffset StartedAt, DateTimeOffset SubmittedAt,
    int StoreId, string StoreName, string StoreCity, Guid EmployeeId, string EmployeeName,
    int ProductCount, int LowStockCount, int OutOfStockCount, int IssueCount);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Options))!;

    /// <summary>The "errors" object of a 400 ValidationProblemDetails: field name → messages.</summary>
    public static async Task<Dictionary<string, string[]>> ValidationErrorsAsync(this HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>(Options)!;
    }

    public static async Task<string?> TitleAsync(this HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("title").GetString();
    }

    /// <summary>
    /// Deep equality for response records. Records compare List members by reference, so two
    /// identical reports would look different; comparing their JSON compares every value.
    /// </summary>
    public static void AssertSame<T>(T expected, T actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected, Options), JsonSerializer.Serialize(actual, Options));

    /// <summary>A short unique token so tests sharing one database never see each other's rows.</summary>
    public static string Unique() => Guid.NewGuid().ToString("N")[..8];
}
