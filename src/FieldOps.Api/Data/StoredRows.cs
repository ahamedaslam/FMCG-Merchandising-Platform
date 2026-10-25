using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldOps.Api.Data;

/// <summary>
/// An uploaded file kept in the database (Storage:Provider = Database). For hosts without a
/// permanent disk, e.g. Render's free plan. Images are small (tens of KB), so a table is fine.
/// </summary>
public class StoredFile
{
    public string Key { get; set; } = null!;
    public byte[] Content { get; set; } = null!;
    public string ContentType { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// One ASP.NET Core Data Protection key (the keys that encrypt the sign-in cookie), kept in the
/// database (DataProtection:StoreInDatabase = true) so sign-ins survive restarts without a disk.
/// </summary>
public class DataProtectionKeyRow
{
    public int Id { get; set; }
    public string? FriendlyName { get; set; }
    public string Xml { get; set; } = null!;
}

public class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("stored_files");
        builder.HasKey(f => f.Key);
        builder.Property(f => f.Key).HasMaxLength(200);
        builder.Property(f => f.ContentType).HasMaxLength(100).IsRequired();
    }
}

public class DataProtectionKeyRowConfiguration : IEntityTypeConfiguration<DataProtectionKeyRow>
{
    public void Configure(EntityTypeBuilder<DataProtectionKeyRow> builder)
    {
        builder.ToTable("data_protection_keys");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.FriendlyName).HasMaxLength(200);
    }
}
