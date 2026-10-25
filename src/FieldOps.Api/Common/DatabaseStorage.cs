using System.Xml.Linq;
using FieldOps.Api.Data;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FieldOps.Api.Common;

/// <summary>
/// Files in the database (Storage:Provider = Database): for hosts with no permanent disk.
/// Same keys as the other storages ("products/12/3f2a….webp").
/// </summary>
public class DatabaseFileStorage(AppDbContext db, TimeProvider clock) : IFileStorage
{
    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        var bytes = new MemoryStream();
        await content.CopyToAsync(bytes, ct);
        // Saved on its own, straight away, like the other storages (the caller saves its row afterwards).
        await db.StoredFiles.Where(f => f.Key == key).ExecuteDeleteAsync(ct);
        var entry = db.StoredFiles.Add(new StoredFile { Key = key, Content = bytes.ToArray(), ContentType = contentType, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        entry.State = EntityState.Detached; // done with it: don't keep the bytes, or the key, tracked
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        var content = await db.StoredFiles.AsNoTracking()
            .Where(f => f.Key == key)
            .Select(f => f.Content)
            .SingleOrDefaultAsync(ct);
        return content is null ? null : new MemoryStream(content, writable: false);
    }

    public async Task DeleteAsync(string key, CancellationToken ct) =>
        await db.StoredFiles.Where(f => f.Key == key).ExecuteDeleteAsync(ct);
}

/// <summary>
/// Keeps the sign-in cookie's encryption keys in the database (DataProtection:StoreInDatabase), so
/// signed-in users stay signed in when the app restarts on a host without a permanent disk.
/// Like the file-system option, the keys are stored unencrypted (see project-summary, limitations).
/// </summary>
public class DatabaseXmlRepository(IServiceScopeFactory scopes) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.DataProtectionKeys.AsNoTracking().Select(k => k.Xml).ToList()
            .Select(xml => XElement.Parse(xml)).ToList();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DataProtectionKeys.Add(new DataProtectionKeyRow { FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        db.SaveChanges();
    }
}
