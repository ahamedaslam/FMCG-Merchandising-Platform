namespace FieldOps.Api.Common;

/// <summary>
/// The single source of "now" and "today" for business rules.
/// "Today" is today in the business time zone (Asia/Riyadh), not the server's time zone:
/// a server in UTC would otherwise flip to "tomorrow" at 3 AM Riyadh time.
/// Tests replace the underlying TimeProvider to freeze the clock.
/// </summary>
public interface IBusinessClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly Today { get; }
}

public class BusinessClock : IBusinessClock
{
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    public BusinessClock(TimeProvider time, IConfiguration config)
    {
        _time = time;
        // .NET 6+ accepts IANA zone ids on Windows and Linux alike.
        _zone = TimeZoneInfo.FindSystemTimeZoneById(config["Business:TimeZone"] ?? "Asia/Riyadh");
    }

    public DateTimeOffset UtcNow => _time.GetUtcNow();

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(UtcNow, _zone).DateTime);
}
