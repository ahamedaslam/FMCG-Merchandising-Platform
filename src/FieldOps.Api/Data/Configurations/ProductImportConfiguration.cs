using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class ProductImportConfiguration : IEntityTypeConfiguration<ProductImport>
{
    public void Configure(EntityTypeBuilder<ProductImport> builder)
    {
        builder.HasKey(i => i.Id);

        builder.Property(i => i.FileName).HasMaxLength(255);

        // The domain doesn't reference ApplicationUser, so the foreign key has no navigation property.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(i => i.ImportedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(i => i.ImportedAt); // the history list is newest first

        builder.ToTable(t => t.HasCheckConstraint("ck_product_imports_row_count", "row_count > 0"));
    }
}
