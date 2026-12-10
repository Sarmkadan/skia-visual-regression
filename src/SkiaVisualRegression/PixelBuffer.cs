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

    /// <summary>
    /// Decodes an encoded image, returning null instead of throwing for unrecognised data.
    /// </summary>
    public static SKBitmap? TryDecode(byte[] encoded)
    {
        using var data = SKData.CreateCopy(encoded);
        using var codec = SKCodec.Create(data);
        return codec is null ? null : SKBitmap.Decode(codec);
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
