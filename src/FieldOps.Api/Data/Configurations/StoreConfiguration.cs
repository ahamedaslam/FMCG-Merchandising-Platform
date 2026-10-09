using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name).HasMaxLength(150).IsRequired();
        builder.Property(s => s.Address).HasMaxLength(300).IsRequired();
        builder.Property(s => s.City).HasMaxLength(100).IsRequired();
        builder.Property(s => s.ContactName).HasMaxLength(100);
        builder.Property(s => s.ContactPhone).HasMaxLength(30);
        builder.Property(s => s.IsActive).HasDefaultValue(true);

        builder.HasIndex(s => s.City);

        // The case-insensitive unique index ux_stores_name_city_address uses lower(...)
        // expressions, which EF Core cannot model. It is added with raw SQL in the
        // initial migration (see docs: Phase 3, migration strategy).

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_stores_name_not_blank", "length(btrim(name)) > 0");
            t.HasCheckConstraint("ck_stores_address_not_blank", "length(btrim(address)) > 0");
            t.HasCheckConstraint("ck_stores_city_not_blank", "length(btrim(city)) > 0");
        });
    }
}
