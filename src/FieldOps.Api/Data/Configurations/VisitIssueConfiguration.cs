using FieldOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data.Configurations;

public class VisitIssueConfiguration : IEntityTypeConfiguration<VisitIssue>
{
    public void Configure(EntityTypeBuilder<VisitIssue> builder)
    {
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Category).HasConversion<string>().HasMaxLength(30);
        builder.Property(i => i.Description).HasMaxLength(1000).IsRequired();

        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_issues_category",
                "category IN ('ShelfPlacement', 'PricingLabel', 'DamagedProduct', 'ExpiredProduct', 'PromotionNotExecuted', 'Other')");
            t.HasCheckConstraint("ck_issues_description_not_blank",
                "length(btrim(description)) > 0");
        });
    }
}
