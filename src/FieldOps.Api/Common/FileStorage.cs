using Microsoft.Extensions.Options;

namespace FieldOps.Api.Common;

/// <summary>
/// Where uploaded files (product images) are kept. Keys are created by the server only, never taken
/// from a request, e.g. "products/12/3f2a….webp". Swapping the implementation (local folder → S3)
/// changes nothing else in the app.
/// </summary>
public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct);

    /// <summary>The file's content, or null if it doesn't exist.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    /// <summary>Deleting a file that doesn't exist is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}

public class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>"Local" (default): a folder on this machine. "S3": an S3 bucket (AWS, or S3-compatible).</summary>
    public string Provider { get; set; } = "Local";

    /// <summary>The folder for "Local". Empty = App_Data/files under the app's content root.</summary>
    public string? LocalPath { get; set; }

    public S3StorageOptions S3 { get; set; } = new();
}

/// <summary>Storage:S3:*. The access key belongs in user-secrets or environment variables, never in appsettings.</summary>
public class S3StorageOptions
{
    /// <summary>A private bucket: files are only ever served through the API.</summary>
    public string? BucketName { get; set; }

    /// <summary>AWS region, e.g. "me-south-1". For S3-compatible services, the region they expect ("auto" for R2).</summary>
    public string? Region { get; set; }

    /// <summary>Only for S3-compatible services (Cloudflare R2, MinIO): their endpoint URL. Empty for AWS.</summary>
    public string? ServiceUrl { get; set; }

    /// <summary>Empty = the default AWS credential chain (environment variables, ~/.aws, or an IAM role on AWS).</summary>
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
}

/// <summary>Files in a folder. In Docker the folder is a volume, so files survive a redeploy.</summary>
public class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment env)
    {
        var path = options.Value.LocalPath;
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(path)
            ? Path.Combine(env.ContentRootPath, "App_Data", "files")
            : path);
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Write to a temporary name first, so a reader never sees half a file.
        var temp = path + ".tmp";
        await using (var file = File.Create(temp))
            await content.CopyToAsync(file, ct);
        File.Move(temp, path, overwrite: true);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        var path = PathFor(key);
        return Task.FromResult<Stream?>(File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        File.Delete(PathFor(key)); // no error if it's already gone
        return Task.CompletedTask;
    }

    /// <summary>Defence in depth: a key can never point outside the storage folder.</summary>
    private string PathFor(string key)
    {
        var path = Path.GetFullPath(Path.Combine(_root, key));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException($"Invalid storage key '{key}'.", nameof(key));
        return path;
    }
}
