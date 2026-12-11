using System.Runtime.InteropServices;
using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Tightly packed, unpremultiplied RGBA8888 copy of an image.
/// </summary>
internal sealed class PixelBuffer
{
    public PixelBuffer(int width, int height, byte[] data)
    {
        if (data.Length != width * height * 4)
        {
            throw new ArgumentException("Pixel data length does not match dimensions.", nameof(data));
        }

        Width = width;
        Height = height;
        Data = data;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Data { get; }

    /// <summary>
    /// Copies <paramref name="bitmap"/> into an sRGB, unpremultiplied RGBA8888 buffer. Any colour type and
    /// colour space is converted; bitmaps without readable pixel memory are drawn into a new bitmap first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The bitmap has pixels that cannot be read or drawn.</exception>
    public static PixelBuffer FromBitmap(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using var srgb = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul, srgb);
        var data = new byte[info.Width * info.Height * 4];
        if (data.Length == 0)
        {
            return new PixelBuffer(info.Width, info.Height, data);
        }

        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            IntPtr destination = handle.AddrOfPinnedObject();
            if (!TryReadPixels(bitmap, info, destination))
            {
                if (bitmap.DrawsNothing)
                {
                    throw new InvalidOperationException("Unable to read pixels from bitmap.");
                }

                using var drawn = DrawInto(bitmap, info);
                if (!TryReadPixels(drawn, info, destination))
                {
                    throw new InvalidOperationException("Unable to read pixels from bitmap.");
                }
            }
        }
        finally
        {
            handle.Free();
        }

        return new PixelBuffer(info.Width, info.Height, data);
    }

    private static bool TryReadPixels(SKBitmap bitmap, SKImageInfo info, IntPtr destination)
    {
        using var pixmap = bitmap.PeekPixels();
        return pixmap is not null && pixmap.ReadPixels(info, destination, info.RowBytes, 0, 0);
    }

    private static SKBitmap DrawInto(SKBitmap source, SKImageInfo info)
    {
        var target = new SKBitmap(info);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return target;
    }

    /// <summary>Default pixel limit for <see cref="TryDecode"/>: 16384 x 16384.</summary>
    public const long DefaultMaxPixels = 268_435_456;

    // Length, "IEND" type and CRC of the mandatory final PNG chunk.
    private static readonly byte[] PngTrailer = { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 };

    /// <summary>
    /// Decodes an encoded image into a new unpremultiplied RGBA8888 bitmap. Returns null for empty, unrecognised
    /// or incomplete data (for example a truncated file), so a partial image is never compared as if it were whole.
    /// </summary>
    /// <param name="encoded">Encoded image bytes, possibly empty.</param>
    /// <param name="maxPixels">Largest accepted width times height. Checked against the header before any pixel memory is allocated.</param>
    /// <returns>A bitmap the caller must dispose, or null if the data cannot be fully decoded.</returns>
    /// <exception cref="ArgumentException">The header declares more than <paramref name="maxPixels"/> pixels.</exception>
    public static SKBitmap? TryDecode(byte[] encoded, long maxPixels = DefaultMaxPixels)
    {
        using var data = SKData.CreateCopy(encoded);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return null;
        }

        var size = codec.Info;
        long pixels = (long)size.Width * size.Height;
        if (pixels > maxPixels)
        {
            throw new ArgumentException(
                $"Image is {size.Width}x{size.Height} ({pixels} pixels), above the supported limit of {maxPixels} pixels.",
                nameof(encoded));
        }

        // libpng decodes every pixel even when the trailing IEND chunk is cut off, so check it explicitly.
        if (codec.EncodedFormat == SKEncodedImageFormat.Png && !encoded.AsSpan().EndsWith(PngTrailer))
        {
            return null;
        }

        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul, size.ColorSpace);
        var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) == SKCodecResult.Success)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    public SKBitmap ToBitmap()
    {
        var info = new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var bitmap = new SKBitmap(info);
        if (Data.Length > 0)
        {
            Marshal.Copy(Data, 0, bitmap.GetPixels(), Data.Length);
        }

        bitmap.NotifyPixelsChanged();
        return bitmap;
    }

    public bool SamePixel(int i, PixelBuffer other, int j)
    {
        int a = i * 4, b = j * 4;
        return Data[a] == other.Data[b] && Data[a + 1] == other.Data[b + 1] &&
               Data[a + 2] == other.Data[b + 2] && Data[a + 3] == other.Data[b + 3];
    }
}
