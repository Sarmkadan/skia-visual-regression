using System.Runtime.InteropServices;
using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class PixelBufferTests
{
    private static byte[] Pixel(PixelBuffer buf, int x, int y)
    {
        int i = (y * buf.Width + x) * 4;
        return buf.Data[i..(i + 4)];
    }

    [Fact]
    public void FromBitmap_Bgra8888Opaque_SwizzlesToRgba()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(2, 1, SKColorType.Bgra8888, SKAlphaType.Opaque));
        // Stored as B, G, R, A: pure red.
        Marshal.Copy(new byte[] { 0, 0, 255, 255, 0, 255, 0, 255 }, 0, bitmap.GetPixels(), 8);
        bitmap.NotifyPixelsChanged();

        var buf = PixelBuffer.FromBitmap(bitmap);

        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(buf, 0, 0));
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(buf, 1, 0));
    }

    [Fact]
    public void FromBitmap_Gray8_ExpandsToRgbOpaque()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Gray8, SKAlphaType.Opaque));
        var values = new byte[] { 100, 100, 100, 100 };
        Marshal.Copy(values, 0, bitmap.GetPixels(), values.Length);
        bitmap.NotifyPixelsChanged();

        var buf = PixelBuffer.FromBitmap(bitmap);

        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 2; x++)
            {
                Assert.Equal(new byte[] { 100, 100, 100, 255 }, Pixel(buf, x, y));
            }
        }
    }

    [Fact]
    public void FromBitmap_Rgb565_IsApproximateWithin8Levels()
    {
        var colours = new[]
        {
            new SKColor(0, 0, 0),
            new SKColor(255, 255, 255),
            new SKColor(200, 100, 50),
            new SKColor(123, 45, 210),
            new SKColor(8, 250, 130),
        };
        using var bitmap = new SKBitmap(new SKImageInfo(colours.Length, 1, SKColorType.Rgb565, SKAlphaType.Opaque));
        for (var x = 0; x < colours.Length; x++)
        {
            bitmap.SetPixel(x, 0, colours[x]);
        }

        var buf = PixelBuffer.FromBitmap(bitmap);

        for (var x = 0; x < colours.Length; x++)
        {
            var px = Pixel(buf, x, 0);
            Assert.InRange(px[0], colours[x].Red - 8, colours[x].Red + 8);
            Assert.InRange(px[1], colours[x].Green - 8, colours[x].Green + 8);
            Assert.InRange(px[2], colours[x].Blue - 8, colours[x].Blue + 8);
            Assert.Equal(255, px[3]);
        }
    }

    [Fact]
    public void FromBitmap_PaddedRows_ReadsCorrectPixels()
    {
        const int width = 4, height = 3;
        int rowBytes = (width * 4) + 16;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        IntPtr memory = Marshal.AllocHGlobal(rowBytes * height);
        try
        {
            // Fill everything, padding included, with a value that must never reach the output.
            var garbage = new byte[rowBytes * height];
            Array.Fill(garbage, (byte)0xEE);
            Marshal.Copy(garbage, 0, memory, garbage.Length);

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var pixel = new byte[] { (byte)((40 * y) + x), (byte)(20 * y), 30, 255 };
                    Marshal.Copy(pixel, 0, memory + (y * rowBytes) + (x * 4), 4);
                }
            }

            using var bitmap = new SKBitmap();
            Assert.True(bitmap.InstallPixels(info, memory, rowBytes));

            var buf = PixelBuffer.FromBitmap(bitmap);

            Assert.Equal(new byte[] { 40, 20, 30, 255 }, Pixel(buf, 0, 1));
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    Assert.Equal(new byte[] { (byte)((40 * y) + x), (byte)(20 * y), 30, 255 }, Pixel(buf, x, y));
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    [Fact]
    public void FromBitmap_ExtractedSubset_MatchesSourceWindow()
    {
        using var source = new SKBitmap(new SKImageInfo(20, 20, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (var y = 0; y < 20; y++)
        {
            for (var x = 0; x < 20; x++)
            {
                source.SetPixel(x, y, new SKColor((byte)(x * 12), (byte)(y * 12), (byte)(x * y), 255));
            }
        }

        using var subset = new SKBitmap();
        Assert.True(source.ExtractSubset(subset, new SKRectI(5, 5, 15, 15)));

        var buf = PixelBuffer.FromBitmap(subset);

        Assert.Equal(10, buf.Width);
        Assert.Equal(10, buf.Height);
        var expected = source.GetPixel(5, 5);
        Assert.Equal(new byte[] { expected.Red, expected.Green, expected.Blue, expected.Alpha }, Pixel(buf, 0, 0));
        for (var y = 0; y < 10; y++)
        {
            for (var x = 0; x < 10; x++)
            {
                var c = source.GetPixel(x + 5, y + 5);
                Assert.Equal(new byte[] { c.Red, c.Green, c.Blue, c.Alpha }, Pixel(buf, x, y));
            }
        }
    }

    [Fact]
    public void FromBitmap_OneByOne_Works()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Opaque));
        bitmap.SetPixel(0, 0, new SKColor(10, 20, 30));

        var buf = PixelBuffer.FromBitmap(bitmap);

        Assert.Equal(1, buf.Width);
        Assert.Equal(1, buf.Height);
        Assert.Equal(new byte[] { 10, 20, 30, 255 }, buf.Data);
    }

    [Fact]
    public void FromBitmap_SingleRow_ReadsEveryPixel()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(5, 1, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (var x = 0; x < 5; x++)
        {
            bitmap.SetPixel(x, 0, new SKColor((byte)(x * 50), (byte)(255 - x), 7, 255));
        }

        var buf = PixelBuffer.FromBitmap(bitmap);

        Assert.Equal(5, buf.Width);
        Assert.Equal(1, buf.Height);
        for (var x = 0; x < 5; x++)
        {
            var c = bitmap.GetPixel(x, 0);
            Assert.Equal(new byte[] { c.Red, c.Green, c.Blue, c.Alpha }, Pixel(buf, x, 0));
        }
    }

    [Fact]
    public void FromBitmap_ZeroSize_ReturnsEmptyBuffer()
    {
        using var bitmap = new SKBitmap();
        Assert.Equal(0, bitmap.Width);

        var buf = PixelBuffer.FromBitmap(bitmap);

        Assert.Equal(0, buf.Width);
        Assert.Equal(0, buf.Height);
        Assert.Empty(buf.Data);
    }

    [Fact]
    public void Ctor_WrongLength_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => new PixelBuffer(2, 2, new byte[15]));
        Assert.Equal("data", ex.ParamName);
    }

    [Fact]
    public void ToBitmap_RoundTrip_PreservesOpaquePixelsExactly()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(3, 2, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (var y = 0; y < 2; y++)
        {
            for (var x = 0; x < 3; x++)
            {
                bitmap.SetPixel(x, y, new SKColor((byte)(x * 90), (byte)(y * 120), (byte)(x + (y * 3)), 255));
            }
        }

        var first = PixelBuffer.FromBitmap(bitmap);
        using var back = first.ToBitmap();
        var second = PixelBuffer.FromBitmap(back);

        Assert.Equal(first.Data, second.Data);
        Assert.Equal(new byte[] { 90, 120, 4, 255 }, Pixel(second, 1, 1));
    }
}
