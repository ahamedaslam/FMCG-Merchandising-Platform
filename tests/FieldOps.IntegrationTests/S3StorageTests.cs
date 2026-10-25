using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using FieldOps.Api.Common;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace FieldOps.IntegrationTests;

/// <summary>
/// A throwaway S3-compatible server (Adobe's S3Mock) in Docker, with an empty bucket. The real S3
/// code talks to it exactly as it would to AWS; nothing here touches a real AWS account.
/// </summary>
public sealed class S3MockFixture : IAsyncLifetime
{
    public const string Bucket = "fieldops-test-images";
    private const int Port = 9090;

    // Pinned version, so every run uses the same server. S3Mock accepts any access key.
    private readonly IContainer _container = new ContainerBuilder("adobe/s3mock:5.2.3")
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(Port).ForPath("/")))
        .Build();

    public S3StorageOptions Options => new()
    {
        BucketName = Bucket,
        Region = "us-east-1",
        ServiceUrl = $"http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}",
        AccessKeyId = "test",
        SecretAccessKey = "test",
    };

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        using var s3 = S3FileStorage.CreateClient(Options);
        await s3.PutBucketAsync(Bucket);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>Shares the API and database of the other tests; S3Mock is started once for this class.</summary>
[Collection(ApiCollection.Name)]
public class S3StorageTests(ApiFactory factory, S3MockFixture s3Mock) : IClassFixture<S3MockFixture>
{
    private S3FileStorage Storage() =>
        new(S3FileStorage.CreateClient(s3Mock.Options), Options.Create(new StorageOptions { Provider = "S3", S3 = s3Mock.Options }));

    [Fact]
    public async Task Saves_reads_and_deletes_a_file_in_the_bucket()
    {
        var storage = Storage();
        var key = $"tests/{Guid.NewGuid():N}.webp";

        await storage.SaveAsync(key, new MemoryStream([1, 2, 3, 4]), "image/webp", CancellationToken.None);
        await using (var read = await storage.OpenReadAsync(key, CancellationToken.None))
        {
            var copy = new MemoryStream();
            await read!.CopyToAsync(copy);
            Assert.Equal([1, 2, 3, 4], copy.ToArray());
        }

        await storage.DeleteAsync(key, CancellationToken.None);
        Assert.Null(await storage.OpenReadAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task A_missing_file_reads_as_null_and_deleting_it_is_fine()
    {
        var storage = Storage();

        Assert.Null(await storage.OpenReadAsync("tests/never-saved.webp", CancellationToken.None));
        await storage.DeleteAsync("tests/never-saved.webp", CancellationToken.None);
    }

    [Fact]
    public async Task The_API_stores_product_images_in_the_bucket_when_the_provider_is_S3()
    {
        // The same API, configured for S3 instead of the local folder.
        var s3Api = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Storage:Provider", "S3");
            b.UseSetting("Storage:S3:BucketName", s3Mock.Options.BucketName);
            b.UseSetting("Storage:S3:Region", s3Mock.Options.Region);
            b.UseSetting("Storage:S3:ServiceUrl", s3Mock.Options.ServiceUrl);
            b.UseSetting("Storage:S3:AccessKeyId", s3Mock.Options.AccessKeyId);
            b.UseSetting("Storage:S3:SecretAccessKey", s3Mock.Options.SecretAccessKey);
        });
        Assert.IsType<S3FileStorage>(s3Api.Services.GetRequiredService<IFileStorage>());

        var client = s3Api.CreateClient(new() { HandleCookies = true });
        client.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.HeaderName, "tests");
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.ManagerEmail, password = ApiFactory.ManagerPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var product = await (await client.PostAsJsonAsync("/api/products", new { sku = $"S3-{Json.Unique()}", name = "Stored in S3" }))
            .ReadAsync<ProductResponse>();

        using var bitmap = new SKBitmap(64, 32);
        bitmap.Erase(SKColors.SeaGreen);
        using var picture = SKImage.FromBitmap(bitmap);
        using var png = picture.Encode(SKEncodedImageFormat.Png, 100);
        var file = new ByteArrayContent(png.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var uploaded = await (await client.PutAsync($"/api/products/{product.Id}/image",
            new MultipartFormDataContent { { file, "file", "photo.png" } })).ReadAsync<ProductResponse>();

        // In the bucket, under the key the API chose …
        using var s3 = S3FileStorage.CreateClient(s3Mock.Options);
        var objects = await s3.ListObjectsV2Async(new() { BucketName = S3MockFixture.Bucket, Prefix = $"products/{product.Id}/" });
        var stored = Assert.Single(objects.S3Objects);
        Assert.EndsWith(".webp", stored.Key);
        // … and served back through the API.
        var image = await client.GetAsync(uploaded.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        using var served = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        Assert.Equal((64, 32), (served.Width, served.Height));
    }
}

/// <summary>Storage settings are checked at startup, so a typo fails loudly instead of on the first upload.</summary>
public class StorageSettingsTests
{
    private static IServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddFieldOpsStorage(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Unknown_provider_fails_at_startup()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(new() { ["Storage:Provider"] = "Dropbox" }));
        Assert.Contains("'Dropbox' is not supported", error.Message);
    }

    [Theory]
    [InlineData(null, "me-south-1", null, null, "BucketName is required")]
    [InlineData("images", null, null, null, "Region (or ServiceUrl")]
    [InlineData("images", "me-south-1", "AKIAEXAMPLE", null, "Set both Storage:S3:AccessKeyId")]
    public void Incomplete_S3_settings_fail_at_startup(string? bucket, string? region, string? keyId, string? secret, string expected)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(new()
        {
            ["Storage:Provider"] = "S3",
            ["Storage:S3:BucketName"] = bucket,
            ["Storage:S3:Region"] = region,
            ["Storage:S3:AccessKeyId"] = keyId,
            ["Storage:S3:SecretAccessKey"] = secret,
        }));
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void Database_provider_registers_database_storage()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:Provider"] = "Database" }).Build();
        var services = new ServiceCollection();

        services.AddFieldOpsStorage(configuration);

        var registration = Assert.Single(services, s => s.ServiceType == typeof(IFileStorage));
        Assert.Equal(typeof(DatabaseFileStorage), registration.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime); // one per request, like AppDbContext
    }

    [Fact]
    public void Complete_AWS_settings_use_S3_storage_in_that_region()
    {
        var provider = Build(new()
        {
            ["Storage:Provider"] = "s3",
            ["Storage:S3:BucketName"] = "fieldops-product-images",
            ["Storage:S3:Region"] = "me-south-1",
            ["Storage:S3:AccessKeyId"] = "AKIAEXAMPLE",
            ["Storage:S3:SecretAccessKey"] = "example-secret",
        });

        Assert.IsType<S3FileStorage>(provider.GetRequiredService<IFileStorage>());
        var s3 = provider.GetRequiredService<IAmazonS3>();
        Assert.Equal("me-south-1", s3.Config.RegionEndpoint.SystemName);
    }
}
