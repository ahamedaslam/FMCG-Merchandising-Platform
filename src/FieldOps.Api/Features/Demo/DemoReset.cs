using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Features.Demo;

/// <summary>
/// One row per business day on which the demo data was reset. The day is the primary key, so when
/// two visitors sign in at the same moment only one of them can insert today's row and run the reset;
/// the other waits for that transaction to finish and then sees the fresh data.
/// </summary>
public class DemoReset
{
    public DateOnly Day { get; set; }
    public DateTimeOffset ResetAt { get; set; }
}

public class DemoResetConfiguration : IEntityTypeConfiguration<DemoReset>
{
    public void Configure(EntityTypeBuilder<DemoReset> builder)
    {
        builder.ToTable("demo_resets");
        builder.HasKey(r => r.Day);
    }
}
