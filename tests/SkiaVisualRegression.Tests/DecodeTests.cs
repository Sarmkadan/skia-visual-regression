using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class DecodeTests
{
    [Theory]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    public void TruncatedPng_IsRejected(double fraction)
    {
        using var original = Fixtures.Noise(120, 80, 1);
        var png = DiffImageWriter.EncodePng(original);
        AssertTruncatedRejected(png, (int)(png.Length * fraction));
    }

    [Fact]
    public void TruncatedPng_MissingLastByte_IsRejected()
    {
        using var original = Fixtures.Noise(120, 80, 1);
        var png = DiffImageWriter.EncodePng(original);
        AssertTruncatedRejected(png, png.Length - 1);
    }

    private static void AssertTruncatedRejected(byte[] png, int cut)
    {
        Assert.Null(PixelBuffer.TryDecode(png[..cut]));
        var ex = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(png, png[..cut]));
        Assert.Equal("actualEncoded", ex.ParamName);
    }

    [Fact]
    public void ValidPng_RoundTripsPixels()
    {
        using var original = Fixtures.Noise(120, 80, 1);
        var png = DiffImageWriter.EncodePng(original);

        using var decoded = PixelBuffer.TryDecode(png);

        Assert.NotNull(decoded);
        Assert.Equal(120, decoded.Width);
        Assert.Equal(80, decoded.Height);
        Assert.Equal(PixelBuffer.FromBitmap(original).Data, PixelBuffer.FromBitmap(decoded).Data);
    }

    [Fact]
    public void OversizedImage_ThrowsBeforeDecoding()
    {
        using var original = Fixtures.Noise(120, 80, 1);
        var png = DiffImageWriter.EncodePng(original);

        var ex = Assert.Throws<ArgumentException>(() => PixelBuffer.TryDecode(png, maxPixels: 100));
        Assert.Contains("120x80", ex.Message);
        Assert.Contains("100", ex.Message);
    }

    [Fact]
    public void Garbage_NeverThrows()
    {
        var rnd = new Random(7);
        for (var i = 0; i < 500; i++)
        {
            var bytes = new byte[rnd.Next(0, 65)];
            rnd.NextBytes(bytes);
            AssertDecodesOrRejects(bytes);
        }

        using var original = Fixtures.Noise(120, 80, 1);
        var png = DiffImageWriter.EncodePng(original);
        for (var i = 0; i < 200; i++)
        {
            var corrupted = (byte[])png.Clone();
            corrupted[rnd.Next(corrupted.Length)] ^= (byte)rnd.Next(1, 256);
            AssertDecodesOrRejects(corrupted);
        }
    }

    private static void AssertDecodesOrRejects(byte[] bytes)
    {
        SKBitmap? decoded;
        try
        {
            decoded = PixelBuffer.TryDecode(bytes);
        }
        catch (ArgumentException ex) when (ex.Message.Contains("supported limit", StringComparison.Ordinal))
        {
            // A corrupted header that claims an oversized image is rejected by design.
            return;
        }

        using (decoded)
        {
            if (decoded is not null)
            {
                Assert.True(decoded.Width > 0 && decoded.Height > 0);
            }
        }
    }
}
