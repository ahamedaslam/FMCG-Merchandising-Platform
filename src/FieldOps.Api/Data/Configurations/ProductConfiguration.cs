using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Sku).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Brand).HasMaxLength(100);
        builder.Property(p => p.Category).HasMaxLength(100);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.Property(p => p.ImageKey).HasMaxLength(200);

        builder.HasIndex(p => p.Sku).IsUnique().HasDatabaseName("ux_products_sku");

        // Imports are never deleted; the index serves "products from import N".
        builder.HasOne(p => p.Import)
            .WithMany()
            .HasForeignKey(p => p.ImportId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.ImportId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_products_sku_not_blank", "length(btrim(sku)) > 0");
            t.HasCheckConstraint("ck_products_name_not_blank", "length(btrim(name)) > 0");
        });
    }
}
