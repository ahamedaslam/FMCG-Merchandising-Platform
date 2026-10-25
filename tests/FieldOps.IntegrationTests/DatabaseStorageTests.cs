using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FieldOps.Api.Common;
using FieldOps.Api.Data;
using FieldOps.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace FieldOps.IntegrationTests;

/// <summary>
/// Hosts with no permanent disk (Render's free plan): product images and the sign-in keys live in
/// the database. A "restart" is simulated by a second, brand-new API instance on the same database.
/// </summary>
[Collection(ApiCollection.Name)]
public class DatabaseStorageTests(ApiFactory factory)
{
    private WebApplicationFactory<Program> DiskFreeApi() => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Storage:Provider", "Database");
        b.UseSetting("DataProtection:StoreInDatabase", "true");
    });

    private static HttpClient Client(WebApplicationFactory<Program> api, CookieContainer cookies)
    {
        var client = api.CreateDefaultClient(new CookieHandler(cookies));
        client.DefaultRequestHeaders.Add(CsrfHeaderMiddleware.HeaderName, "tests");
        return client;
    }

    private static MultipartFormDataContent Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Goldenrod);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var file = new ByteArrayContent(png.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent { { file, "file", "photo.png" } };
    }

    [Fact]
    public async Task Images_and_sign_ins_survive_a_restart_when_kept_in_the_database()
    {
        var cookies = new CookieContainer();
        string imageUrl;
        int productId;

        await using (var first = DiskFreeApi())
        {
            Assert.IsType<DatabaseFileStorage>(first.Services.CreateScope().ServiceProvider.GetRequiredService<IFileStorage>());
            var client = Client(first, cookies);
            var login = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.ManagerEmail, password = ApiFactory.ManagerPassword });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var product = await (await client.PostAsJsonAsync("/api/products", new { sku = $"DB-IMG-{Json.Unique()}", name = "Kept in the database" }))
                .ReadAsync<ProductResponse>();
            productId = product.Id;
            imageUrl = (await (await client.PutAsync($"/api/products/{productId}/image", Png(300, 150))).ReadAsync<ProductResponse>()).ImageUrl!;
        }

        // A brand-new instance: nothing in memory or on disk carries over, only the database.
        await using var second = DiskFreeApi();
        var afterRestart = Client(second, cookies);

        Assert.Equal(HttpStatusCode.OK, (await afterRestart.GetAsync("/api/auth/me")).StatusCode); // still signed in
        var image = await afterRestart.GetAsync(imageUrl);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        using (var bitmap = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync()))
            Assert.Equal((300, 150), (bitmap.Width, bitmap.Height));

        // Stored as a row, not as a file; removing the image removes the row.
        await factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.StoredFiles.CountAsync(f => f.Key.StartsWith($"products/{productId}/"))));
        Assert.Equal(HttpStatusCode.OK, (await afterRestart.DeleteAsync($"/api/products/{productId}/image")).StatusCode);
        await factory.WithDbAsync(async db =>
            Assert.Equal(0, await db.StoredFiles.CountAsync(f => f.Key.StartsWith($"products/{productId}/"))));
        Assert.Empty(Directory.Exists(Path.Combine(factory.StoragePath, "products", productId.ToString()))
            ? Directory.GetFiles(Path.Combine(factory.StoragePath, "products", productId.ToString())) : []);
    }

    [Fact]
    public async Task Database_storage_saves_reads_replaces_and_deletes()
    {
        await using var api = DiskFreeApi();
        using var scope = api.Services.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var key = $"tests/{Guid.NewGuid():N}.webp";

        await storage.SaveAsync(key, new MemoryStream([1, 2, 3]), "image/webp", CancellationToken.None);
        await storage.SaveAsync(key, new MemoryStream([4, 5]), "image/webp", CancellationToken.None); // same key: replaced
        await using (var read = await storage.OpenReadAsync(key, CancellationToken.None))
        {
            var copy = new MemoryStream();
            await read!.CopyToAsync(copy);
            Assert.Equal([4, 5], copy.ToArray());
        }

        await storage.DeleteAsync(key, CancellationToken.None);
        await storage.DeleteAsync(key, CancellationToken.None); // already gone: fine
        Assert.Null(await storage.OpenReadAsync(key, CancellationToken.None));
    }

    /// <summary>Keeps cookies across clients (the test server's own cookie handling is per client).</summary>
    private sealed class CookieHandler(CookieContainer cookies) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var header = cookies.GetCookieHeader(request.RequestUri!);
            if (!string.IsNullOrEmpty(header)) request.Headers.Add("Cookie", header);
            var response = await base.SendAsync(request, ct);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
                foreach (var setCookie in setCookies) cookies.SetCookies(request.RequestUri!, setCookie);
            return response;
        }
    }
}
