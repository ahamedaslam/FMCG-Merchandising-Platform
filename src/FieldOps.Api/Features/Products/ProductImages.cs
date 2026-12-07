using SkiaSharp;

namespace FieldOps.Api.Features.Products;

/// <summary>
/// Turns an uploaded photo into the stored product image: checks it really is a JPEG, PNG or WebP
/// (by its content, not its name), turns phone photos the right way up, shrinks it to fit
/// <see cref="MaxSide"/> and re-encodes it as WebP. Re-encoding also drops anything hidden in the
/// original file (EXIF location data, scripts disguised as images).
/// </summary>
public static class ProductImages
{
    /// <summary>
    /// 4 MB: Vercel refuses any request over 4.5 MB before it reaches the app, so the file plus the
    /// form's overhead must stay below that (docs/deployment-vercel.md). The frontend mirrors it.
    /// </summary>
    public const long MaxUploadBytes = 4 * 1024 * 1024;
    public const int MaxSide = 600;
    public const string ContentType = "image/webp";

    /// <summary>Refuse "decompression bombs": tiny files that would expand to a huge bitmap.</summary>
    private const long MaxPixels = 40_000_000;
    private const int WebpQuality = 80;

    private static readonly SKEncodedImageFormat[] Accepted =
        [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

    /// <summary>The WebP bytes, or null with a reason the user can act on.</summary>
    public static (byte[]? Webp, string? Error) Process(Stream upload)
    {
        using var data = SKData.Create(upload);
        using var codec = data is null ? null : SKCodec.Create(data);
        if (codec is null || !Accepted.Contains(codec.EncodedFormat))
            return (null, "The file is not a JPG, PNG or WebP image.");
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return (null, "The image is too large (more than 40 megapixels).");

        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
            return (null, "The image could not be read. It may be damaged.");

        using var upright = Orient(decoded, codec.EncodedOrigin);
        using var resized = FitWithin(upright, MaxSide);
        using var image = SKImage.FromBitmap(resized);
        using var webp = image.Encode(SKEncodedImageFormat.Webp, WebpQuality);
        return (webp.ToArray(), null);
    }

    /// <summary>Same aspect ratio, longest side at most <paramref name="maxSide"/>; never enlarged.</summary>
    public static SKBitmap FitWithin(SKBitmap source, int maxSide)
    {
        var scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
        var size = new SKSizeI(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
        return source.Resize(size, new SKSamplingOptions(SKCubicResampler.Mitchell))
            ?? throw new InvalidOperationException("Resizing the image failed.");
    }

    /// <summary>
    /// Phones store photos sideways and record the rotation in EXIF ("origin"). Draw the pixels
    /// the way the photo is meant to be seen, so the stored image needs no EXIF.
    /// Each matrix maps a source pixel (x, y) to its place in the result (w × h).
    /// </summary>
    public static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var sideways = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        float w = sideways ? source.Height : source.Width;
        float h = sideways ? source.Width : source.Height;

        // SKMatrix(scaleX, skewX, transX, skewY, scaleY, transY, …): x' = scaleX·x + skewX·y + transX, y' = skewY·x + scaleY·y + transY
        SKMatrix? matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),     // mirrored left-right
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1), // upside down
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),   // mirrored top-bottom
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),       // transposed
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),     // turn 90° clockwise
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1), // transverse
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1),   // turn 90° anticlockwise
            _ => null,                                                                // already upright
        };
        if (matrix is null)
            return source.Copy();

        // Standard pixel layout: a canvas can't draw into every format a decoder may produce.
        var result = new SKBitmap(new SKImageInfo((int)w, (int)h, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
        using var canvas = new SKCanvas(result);
        canvas.SetMatrix(matrix.Value);
        canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default, null); // whole pixels moved, nothing resampled
        return result;
    }
}
