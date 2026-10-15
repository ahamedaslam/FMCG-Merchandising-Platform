using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace FieldOps.Api.Common;

/// <summary>
/// Files in an S3 bucket (Storage:Provider = S3). The bucket stays private: the API reads the file
/// and serves it, so only signed-in users can see it. Works with AWS S3 and S3-compatible services
/// (Cloudflare R2, MinIO) via Storage:S3:ServiceUrl.
/// </summary>
public class S3FileStorage(IAmazonS3 s3, IOptions<StorageOptions> options) : IFileStorage
{
    private readonly string _bucket = options.Value.S3.BucketName!;

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            UseChunkEncoding = false, // plain upload: understood by every S3-compatible service
        }, ct);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        try
        {
            using var response = await s3.GetObjectAsync(_bucket, key, ct);
            // Images are small (tens of KB); a copy lets the S3 response be released straight away.
            var copy = new MemoryStream();
            await response.ResponseStream.CopyToAsync(copy, ct);
            copy.Position = 0;
            return copy;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct) =>
        await s3.DeleteObjectAsync(_bucket, key, ct); // S3 answers success for a missing key too

    /// <summary>Builds the S3 client from Storage:S3. Missing settings fail at startup with a clear message.</summary>
    public static IAmazonS3 CreateClient(S3StorageOptions o)
    {
        if (string.IsNullOrWhiteSpace(o.BucketName))
            throw new InvalidOperationException("Storage:S3:BucketName is required when Storage:Provider is S3.");
        if (string.IsNullOrWhiteSpace(o.Region) && string.IsNullOrWhiteSpace(o.ServiceUrl))
            throw new InvalidOperationException("Storage:S3:Region (or ServiceUrl for an S3-compatible service) is required when Storage:Provider is S3.");
        if (string.IsNullOrWhiteSpace(o.AccessKeyId) != string.IsNullOrWhiteSpace(o.SecretAccessKey))
            throw new InvalidOperationException("Set both Storage:S3:AccessKeyId and Storage:S3:SecretAccessKey, or neither (to use the default AWS credentials).");

        var config = new AmazonS3Config();
        if (string.IsNullOrWhiteSpace(o.ServiceUrl))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(o.Region);
        }
        else
        {
            config.ServiceURL = o.ServiceUrl;
            config.ForcePathStyle = true; // bucket in the path, not the host name
            if (!string.IsNullOrWhiteSpace(o.Region))
                config.AuthenticationRegion = o.Region;
            // Newer AWS checksum headers are not understood by every S3-compatible service.
            config.RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED;
            config.ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED;
        }

        return string.IsNullOrWhiteSpace(o.AccessKeyId)
            ? new AmazonS3Client(config)
            : new AmazonS3Client(new BasicAWSCredentials(o.AccessKeyId, o.SecretAccessKey), config);
    }
}
