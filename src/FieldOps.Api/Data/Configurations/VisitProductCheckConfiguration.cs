using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class VisitProductCheckConfiguration : IEntityTypeConfiguration<VisitProductCheck>
{
    public void Configure(EntityTypeBuilder<VisitProductCheck> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.StockStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Note).HasMaxLength(1000);

        builder.HasOne(c => c.Product)
            .WithMany()
            .HasForeignKey(c => c.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(c => c.IsChecked);
        builder.Ignore(c => c.NeedsNote);

        builder.HasIndex(c => new { c.VisitId, c.ProductId })
            .IsUnique()
            .HasDatabaseName("ux_vpc_visit_id_product_id");

        // Small partial index: dashboards only ever count the problem statuses.
        builder.HasIndex(c => c.StockStatus)
            .HasFilter("stock_status IN ('LowStock', 'OutOfStock')")
            .HasDatabaseName("ix_vpc_stock_status");

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_vpc_stock_status",
                "stock_status IS NULL OR stock_status IN ('Available', 'LowStock', 'OutOfStock')");
            t.HasCheckConstraint("ck_vpc_checked_consistency",
                "(stock_status IS NULL) = (checked_at IS NULL)");
        });
    }
}
