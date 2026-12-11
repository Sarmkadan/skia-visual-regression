using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class DecodeFormatTests
{
    [Fact]
    public void Png_Gray8_MatchesEquivalentRgbPng()
    {
        const int size = 32;
        using var gray = new SKBitmap(new SKImageInfo(size, size, SKColorType.Gray8, SKAlphaType.Opaque));
        using var rgb = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var pixels = gray.GetPixelSpan();
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var v = (byte)((x + y) * 255 / ((size - 1) * 2));
                pixels[(y * size) + x] = v;
                rgb.SetPixel(x, y, new SKColor(v, v, v));
            }
        }

        using var grayPng = gray.Encode(SKEncodedImageFormat.Png, 100);
        using var rgbPng = rgb.Encode(SKEncodedImageFormat.Png, 100);

        var r = new ImageComparer(ComparisonOptions.Strict()).Compare(rgbPng.ToArray(), grayPng.ToArray());

        Assert.Equal(0, r.DifferentPixels);
        Assert.True(r.Passed);
    }

    [Fact]
    public void Jpeg_Quality100_OfSolidColour_IsEqualUnderDefaultThreshold()
    {
        using var original = Fixtures.Solid(64, 64, new SKColor(200, 80, 40));
        using var png = original.Encode(SKEncodedImageFormat.Png, 100);
        using var jpeg = original.Encode(SKEncodedImageFormat.Jpeg, 100);

        var r = new ImageComparer().Compare(png.ToArray(), jpeg.ToArray());

        Assert.True(r.Passed);
    }

    [Fact]
    public void Jpeg_Quality10_OfNoise_IsNotEqual()
    {
        using var original = Fixtures.Noise(64, 64, 3);
        using var png = original.Encode(SKEncodedImageFormat.Png, 100);
        using var jpeg = original.Encode(SKEncodedImageFormat.Jpeg, 10);

        var r = new ImageComparer(ComparisonOptions.Strict()).Compare(png.ToArray(), jpeg.ToArray());

        Assert.False(r.Passed);
        Assert.True(r.DifferentPixels > 0);
    }

    [Fact]
    public void WebpLossless_RoundTrip_IsExactlyEqual()
    {
        using var original = Fixtures.Noise(64, 64, 5);
        using var pixmap = original.PeekPixels();
        Assert.NotNull(pixmap);
        using var webp = pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100));
        Assert.NotNull(webp);
        using var png = original.Encode(SKEncodedImageFormat.Png, 100);

        var r = new ImageComparer(ComparisonOptions.Strict()).Compare(png.ToArray(), webp.ToArray());

        Assert.Equal(0, r.DifferentPixels);
        Assert.True(r.Passed);
    }

    [Fact]
    public void GarbageBytes_Compare_ThrowsArgumentExceptionNamingParameter()
    {
        using var png = Fixtures.Solid(8, 8, SKColors.White).Encode(SKEncodedImageFormat.Png, 100);
        var garbage = new byte[] { 1, 2, 3 };

        var expected = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(garbage, png.ToArray()));
        Assert.Equal("expectedEncoded", expected.ParamName);

        var actual = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(png.ToArray(), garbage));
        Assert.Equal("actualEncoded", actual.ParamName);
    }

    [Fact]
    public void EmptyArray_Compare_Throws()
    {
        using var png = Fixtures.Solid(8, 8, SKColors.White).Encode(SKEncodedImageFormat.Png, 100);
        var empty = Array.Empty<byte>();

        var expected = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(empty, png.ToArray()));
        Assert.Equal("expectedEncoded", expected.ParamName);

        var actual = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(png.ToArray(), empty));
        Assert.Equal("actualEncoded", actual.ParamName);
    }

    [Fact]
    public void Png_WithAlpha_DecodedAsUnpremul()
    {
        using var original = new SKBitmap(new SKImageInfo(4, 4, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        original.Erase(SKColors.Transparent);
        original.SetPixel(1, 2, new SKColor(255, 0, 0, 128));
        using var png = original.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = png.ToArray();

        using var decoded = PixelBuffer.TryDecode(bytes);
        Assert.NotNull(decoded);
        var buffer = PixelBuffer.FromBitmap(decoded);
        var offset = ((2 * 4) + 1) * 4;
        Assert.Equal(new byte[] { 255, 0, 0, 128 }, buffer.Data.AsSpan(offset, 4).ToArray());

        var r = new ImageComparer(ComparisonOptions.Strict()).Compare(bytes, bytes);
        Assert.True(r.Passed);
        Assert.Equal(0, r.DifferentPixels);
    }
}
