using FieldOps.Domain;
using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class VisitConfiguration : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> builder)
    {
        builder.HasKey(v => v.Id);

        builder.Property(v => v.PlannedDate).HasColumnType("date");
        builder.Property(v => v.Instructions).HasMaxLength(2000);
        builder.Property(v => v.EmployeeNotes).HasMaxLength(4000);
        builder.Property(v => v.CancellationReason).HasMaxLength(500);

        // Enum stored as readable text ('Assigned', 'InProgress', ...) rather than 0/1/2.
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);

        // PostgreSQL xmin system column as the optimistic concurrency token.
        builder.Property(v => v.Version).IsRowVersion();

        // ── Relationships ──
        builder.HasOne(v => v.Store)
            .WithMany()
            .HasForeignKey(v => v.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        // The domain doesn't reference ApplicationUser (it lives in the API project),
        // so these foreign keys are configured without navigation properties.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(v => v.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(v => v.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(v => v.CancelledById)
            .OnDelete(DeleteBehavior.Restrict);

        // Children belong to the visit. Visits are never deleted, so cascade only matters for tests.
        builder.HasMany(v => v.ProductChecks)
            .WithOne()
            .HasForeignKey(c => c.VisitId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(v => v.Issues)
            .WithOne()
            .HasForeignKey(i => i.VisitId)
            .OnDelete(DeleteBehavior.Cascade);

        // EF writes to the private backing fields (_productChecks, _issues).
        builder.Navigation(v => v.ProductChecks).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(v => v.Issues).UsePropertyAccessMode(PropertyAccessMode.Field);

        // ── Indexes ──
        // BR-3: one non-cancelled visit per employee + store + day (partial unique index).
        builder.HasIndex(v => new { v.EmployeeId, v.StoreId, v.PlannedDate })
            .IsUnique()
            .HasFilter("status <> 'Cancelled'")
            .HasDatabaseName("ux_visits_employee_store_date_active");

        builder.HasIndex(v => new { v.EmployeeId, v.PlannedDate });  // "my visits", employee filter
        builder.HasIndex(v => new { v.StoreId, v.PlannedDate });     // store filter
        builder.HasIndex(v => new { v.PlannedDate, v.Status });      // dashboard date range + status

        // ── Check constraints: the database's own guard on the state machine ──
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_visits_status",
                "status IN ('Assigned', 'InProgress', 'Submitted', 'Cancelled')");

            t.HasCheckConstraint("ck_visits_status_timestamps", """
                (status = 'Assigned'   AND started_at IS NULL     AND submitted_at IS NULL AND cancelled_at IS NULL)
             OR (status = 'InProgress' AND started_at IS NOT NULL AND submitted_at IS NULL AND cancelled_at IS NULL)
             OR (status = 'Submitted'  AND started_at IS NOT NULL AND submitted_at IS NOT NULL
                                       AND submitted_at >= started_at AND cancelled_at IS NULL)
             OR (status = 'Cancelled'  AND cancelled_at IS NOT NULL AND submitted_at IS NULL
                                       AND cancellation_reason IS NOT NULL AND length(btrim(cancellation_reason)) > 0
                                       AND cancelled_by_id IS NOT NULL)
             """);
        });
    }
}
