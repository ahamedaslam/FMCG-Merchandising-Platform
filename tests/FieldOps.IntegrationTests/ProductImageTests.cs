using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FieldOps.Api.Features.Products;
using FieldOps.IntegrationTests.Infrastructure;
using SkiaSharp;

namespace FieldOps.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ProductImageTests(ApiFactory factory)
{
    private static byte[] Picture(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.OrangeRed);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static MultipartFormDataContent Form(byte[] bytes, string fileName = "photo.png", string contentType = "image/png")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task<ProductResponse> CreateProductAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/products", new { sku = $"IMG-{Json.Unique()}", name = "Pictured product" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<ProductResponse>();
    }

    private string[] StoredFiles(int productId)
    {
        var folder = Path.Combine(factory.StoragePath, "products", productId.ToString());
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    [Fact]
    public async Task Upload_shrinks_the_image_to_600px_WebP_and_the_URL_serves_it_with_long_caching()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);
        Assert.Null(product.ImageUrl);

        var response = await client.PutAsync($"/api/products/{product.Id}/image", Form(Picture(1200, 800)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadAsync<ProductResponse>();
        Assert.StartsWith($"/api/products/{product.Id}/image?v=", updated.ImageUrl);

        var image = await client.GetAsync(updated.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/webp", image.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", image.Headers.CacheControl?.ToString());
        using var bitmap = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        Assert.Equal((600, 400), (bitmap.Width, bitmap.Height)); // same 3:2 shape, longest side 600

        // Every endpoint that returns the product shows the same URL.
        var fetched = await client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}", Json.Options);
        Assert.Equal(updated.ImageUrl, fetched!.ImageUrl);
        Assert.Single(StoredFiles(product.Id));
    }

    [Fact]
    public async Task A_small_JPEG_is_not_enlarged()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);

        var updated = await (await client.PutAsync($"/api/products/{product.Id}/image",
            Form(Picture(120, 80, SKEncodedImageFormat.Jpeg), "small.jpg", "image/jpeg"))).ReadAsync<ProductResponse>();

        using var bitmap = SKBitmap.Decode(await client.GetByteArrayAsync(updated.ImageUrl));
        Assert.Equal((120, 80), (bitmap.Width, bitmap.Height));
    }

    [Fact]
    public async Task Replacing_gives_a_new_URL_and_deletes_the_old_file()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);
        var first = await (await client.PutAsync($"/api/products/{product.Id}/image", Form(Picture(300, 300)))).ReadAsync<ProductResponse>();

        var second = await (await client.PutAsync($"/api/products/{product.Id}/image", Form(Picture(200, 100)))).ReadAsync<ProductResponse>();

        Assert.NotEqual(first.ImageUrl, second.ImageUrl);
        Assert.Single(StoredFiles(product.Id));
        // An old URL still answers with the current image, but must not be cached for good.
        var old = await client.GetAsync(first.ImageUrl);
        Assert.Equal(HttpStatusCode.OK, old.StatusCode);
        Assert.Contains("no-cache", old.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Removing_clears_the_URL_and_the_file_and_is_fine_when_there_is_no_image()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);
        var withImage = await (await client.PutAsync($"/api/products/{product.Id}/image", Form(Picture(50, 50)))).ReadAsync<ProductResponse>();

        var removed = await client.DeleteAsync($"/api/products/{product.Id}/image");
        var again = await client.DeleteAsync($"/api/products/{product.Id}/image");

        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Null((await removed.ReadAsync<ProductResponse>()).ImageUrl);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Empty(StoredFiles(product.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(withImage.ImageUrl)).StatusCode);
    }

    [Theory]
    [InlineData("notes.png", "image/png", "just text pretending to be a picture")]
    [InlineData("empty.png", "image/png", "")]
    public async Task A_file_that_is_not_a_real_image_is_400_on_field_file_and_saves_nothing(string fileName, string contentType, string content)
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);

        var response = await client.PutAsync($"/api/products/{product.Id}/image",
            Form(System.Text.Encoding.UTF8.GetBytes(content), fileName, contentType));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file", (await response.ValidationErrorsAsync()).Keys);
        Assert.Empty(StoredFiles(product.Id));
    }

    [Fact]
    public async Task A_file_over_5_MB_is_refused()
    {
        var client = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(client);

        var response = await client.PutAsync($"/api/products/{product.Id}/image",
            Form(new byte[ProductImages.MaxUploadBytes + 1]));

        // 413 where the web server enforces the request limit; the in-memory test server doesn't, and
        // the service's own check answers 400 on field "file". Either way nothing is stored.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge });
        Assert.Empty(StoredFiles(product.Id));
    }

    [Fact]
    public async Task Unknown_product_is_404()
    {
        var client = await factory.LoggedInAsManagerAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync("/api/products/999999/image", Form(Picture(10, 10)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/products/999999/image")).StatusCode);
    }

    [Fact]
    public async Task Employees_can_view_images_but_not_change_them_and_anonymous_users_get_401()
    {
        var manager = await factory.LoggedInAsManagerAsync();
        var product = await CreateProductAsync(manager);
        var withImage = await (await manager.PutAsync($"/api/products/{product.Id}/image", Form(Picture(40, 40)))).ReadAsync<ProductResponse>();
        var employee = await factory.CreateEmployeeAsync();
        var asEmployee = await factory.LoggedInAsync(employee.Email!, TestUsers.DefaultPassword);
        var anonymous = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.OK, (await asEmployee.GetAsync(withImage.ImageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.PutAsync($"/api/products/{product.Id}/image", Form(Picture(10, 10)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await asEmployee.DeleteAsync($"/api/products/{product.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(withImage.ImageUrl)).StatusCode);
        Assert.Single(StoredFiles(product.Id));
    }
}

/// <summary>The pixel work on its own, without HTTP.</summary>
public class ProductImageProcessingTests
{
    private static SKBitmap TwoPixels()
    {
        // [red][blue], 2 wide and 1 high
        var bitmap = new SKBitmap(new SKImageInfo(2, 1, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
        bitmap.SetPixel(0, 0, SKColors.Red);
        bitmap.SetPixel(1, 0, SKColors.Blue);
        return bitmap;
    }

    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft, 2, 1, new[] { "red", "blue" })]
    [InlineData(SKEncodedOrigin.TopRight, 2, 1, new[] { "blue", "red" })]     // mirrored
    [InlineData(SKEncodedOrigin.BottomRight, 2, 1, new[] { "blue", "red" })]  // upside down
    [InlineData(SKEncodedOrigin.RightTop, 1, 2, new[] { "red", "blue" })]     // 90° clockwise: left pixel ends on top
    [InlineData(SKEncodedOrigin.LeftBottom, 1, 2, new[] { "blue", "red" })]   // 90° anticlockwise: right pixel ends on top
    public void Phone_photos_are_turned_upright(SKEncodedOrigin origin, int width, int height, string[] pixels)
    {
        using var source = TwoPixels();

        using var upright = ProductImages.Orient(source, origin);

        Assert.Equal((width, height), (upright.Width, upright.Height));
        var actual = Enumerable.Range(0, width * height)
            .Select(i => upright.GetPixel(i % width, i / width))
            .Select(c => c == SKColors.Red ? "red" : c == SKColors.Blue ? "blue" : c.ToString());
        Assert.Equal(pixels, actual);
    }

    [Theory]
    [InlineData(1200, 800, 600, 400)]
    [InlineData(800, 1600, 300, 600)]
    [InlineData(100, 50, 100, 50)] // never enlarged
    public void Images_are_shrunk_to_fit_600_keeping_their_shape(int width, int height, int expectedWidth, int expectedHeight)
    {
        using var source = new SKBitmap(width, height);

        using var resized = ProductImages.FitWithin(source, ProductImages.MaxSide);

        Assert.Equal((expectedWidth, expectedHeight), (resized.Width, resized.Height));
    }
}
