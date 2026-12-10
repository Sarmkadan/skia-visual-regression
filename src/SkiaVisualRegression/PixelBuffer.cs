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

    public static PixelBuffer FromBitmap(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var data = new byte[info.Width * info.Height * 4];
        if (data.Length == 0)
        {
            return new PixelBuffer(info.Width, info.Height, data);
        }

        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            using var pixmap = bitmap.PeekPixels();
            if (pixmap is null || !pixmap.ReadPixels(info, handle.AddrOfPinnedObject(), info.RowBytes, 0, 0))
            {
                throw new InvalidOperationException("Unable to read pixels from bitmap.");
            }
        }
        finally
        {
            handle.Free();
        }

        return new PixelBuffer(info.Width, info.Height, data);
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
