using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class AlgorithmTests
{
    [Fact]
    public void Ssim_IsSymmetric_AndDecreasesWithNoise()
    {
        using var a = Fixtures.Chart(7);
        using var b = Fixtures.Chart(7, barOffset: 4);
        using var n = Fixtures.Noise(120, 80, 3);
        var ab = SsimCalculator.Compute(a, b);
        var ba = SsimCalculator.Compute(b, a);
        Assert.Equal(ab, ba, 10);
        Assert.True(ab < 1.0);
        Assert.True(SsimCalculator.Compute(a, n) < ab);
    }

    [Fact]
    public void Ssim_TinyImageSmallerThanWindow_Works()
    {
        using var a = Fixtures.Solid(3, 2, SKColors.Gray);
        Assert.Equal(1.0, SsimCalculator.Compute(a, a), 10);
    }

    [Fact]
    public void Ssim_DifferentSizes_Throws()
    {
        using var a = Fixtures.Solid(3, 3, SKColors.Gray);
        using var b = Fixtures.Solid(4, 3, SKColors.Gray);
        Assert.Throws<ArgumentException>(() => SsimCalculator.Compute(a, b));
    }

    [Fact]
    public void ColorDelta_IsZeroForEqual_AndMaxForBlackWhite()
    {
        var buf = new PixelBuffer(2, 1, [0, 0, 0, 255, 255, 255, 255, 255]);
        Assert.Equal(0, ColorMath.Delta(buf, 0, buf, 0, false));
        var d = Math.Abs(ColorMath.Delta(buf, 0, buf, 1, false));
        Assert.InRange(d, ColorMath.MaxDelta * 0.9, ColorMath.MaxDelta * 1.01);
    }

    [Fact]
    public void Clusterer_MergesNearbyBoxes_KeepsDistantApart()
    {
        var boxes = new List<SKRectI> { new(0, 0, 2, 2), new(4, 0, 6, 2), new(50, 50, 52, 52) };
        var merged = RegionClusterer.Merge(boxes, 2);
        Assert.Equal(2, merged.Count);
        Assert.Equal(new SKRectI(0, 0, 6, 2), merged[0]);
    }

    [Fact]
    public void Clusterer_DiagonalPixels_FormOneComponent()
    {
        var mask = new PixelKind[25];
        mask[0] = mask[6] = mask[12] = PixelKind.Different;
        var boxes = RegionClusterer.Cluster(mask, 5, 5, 0);
        Assert.Equal(new SKRectI(0, 0, 3, 3), Assert.Single(boxes));
    }

    [Fact]
    public void Clusterer_MaxDistance_MergesEverything()
    {
        var boxes = new List<SKRectI> { new(0, 0, 2, 2), new(1000, 1000, 1002, 1002) };
        var merged = RegionClusterer.Merge(boxes, int.MaxValue);
        Assert.Equal(new SKRectI(0, 0, 1002, 1002), Assert.Single(merged));
    }

    [Fact]
    public void Comparer_MaxClusterDistance_YieldsSingleBox()
    {
        using var a = Fixtures.Solid(200, 200, SKColors.White);
        using var b = Fixtures.Solid(200, 200, SKColors.White);
        b.SetPixel(3, 3, SKColors.Black);
        b.SetPixel(190, 180, SKColors.Black);
        var r = new ImageComparer(new ComparisonOptions { ClusterDistance = int.MaxValue }).Compare(a, b);
        Assert.Equal(new SKRectI(3, 3, 191, 181), Assert.Single(r.BoundingBoxes));
    }

    [Fact]
    public void Clusterer_ChainMergesTransitively()
    {
        var boxes = new List<SKRectI> { new(0, 0, 2, 2), new(4, 0, 6, 2), new(8, 0, 10, 2) };
        Assert.Equal(new SKRectI(0, 0, 10, 2), Assert.Single(RegionClusterer.Merge(boxes, 2)));
    }

    [Fact]
    public void Clusterer_GapOfDistancePlusOne_StaysSeparate()
    {
        var boxes = new List<SKRectI> { new(0, 0, 2, 2), new(5, 0, 7, 2) };
        Assert.Equal(2, RegionClusterer.Merge(boxes, 2).Count);
    }

    [Fact]
    public void Clusterer_ResultIsSortedTopThenLeft()
    {
        var boxes = new List<SKRectI> { new(50, 50, 52, 52), new(30, 0, 32, 2), new(0, 0, 2, 2) };
        var merged = RegionClusterer.Merge(boxes, 0);
        Assert.Equal(
            new[] { new SKRectI(0, 0, 2, 2), new SKRectI(30, 0, 32, 2), new SKRectI(50, 50, 52, 52) },
            merged);
    }

    [Fact]
    public void Clusterer_IgnoresNonDifferentKinds()
    {
        var mask = new PixelKind[25];
        mask[0] = PixelKind.AntiAliased;
        mask[7] = PixelKind.Shifted;
        mask[24] = PixelKind.Ignored;
        Assert.Empty(RegionClusterer.Cluster(mask, 5, 5, 4));
    }

    [Fact]
    public void Clusterer_DistanceZero_TouchingBoxesMerge()
    {
        var boxes = new List<SKRectI> { new(0, 0, 2, 2), new(2, 0, 4, 2) };
        Assert.Equal(new SKRectI(0, 0, 4, 2), Assert.Single(RegionClusterer.Merge(boxes, 0)));
    }

    [Fact]
    public void PixelBuffer_RoundTripsThroughBitmap()
    {
        using var a = Fixtures.Chart(9);
        var buf = PixelBuffer.FromBitmap(a);
        using var back = buf.ToBitmap();
        Assert.Equal(buf.Data, PixelBuffer.FromBitmap(back).Data);
    }

    [Fact]
    public void FromBitmap_Gray8_MatchesRgba8888_Strict()
    {
        using var reference = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), GrayScene);
        using var gray = Paint(new SKImageInfo(16, 12, SKColorType.Gray8, SKAlphaType.Opaque), GrayScene);
        Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(reference, gray).Passed);
    }

    [Fact]
    public void FromBitmap_Alpha8_MatchesBlackOnTransparentRgba_Strict()
    {
        using var reference = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), AlphaScene);
        using var alpha = Paint(new SKImageInfo(16, 12, SKColorType.Alpha8, SKAlphaType.Premul), AlphaScene);
        Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(reference, alpha).Passed);
    }

    [Fact]
    public void FromBitmap_Rgb565_MatchesRgba8888_WithinLossyTolerance()
    {
        using var reference = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), OpaqueScene);
        using var rgb565 = Paint(new SKImageInfo(16, 12, SKColorType.Rgb565, SKAlphaType.Opaque), OpaqueScene);
        var comparer = new ImageComparer(new ComparisonOptions { Threshold = 0.05, DetectAntiAliasing = false });
        Assert.True(comparer.Compare(reference, rgb565).Passed);
    }

    [Fact]
    public void FromBitmap_RgbaF16_MatchesRgba8888_Strict()
    {
        using var reference = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), OpaqueScene);
        using var f16 = Paint(new SKImageInfo(16, 12, SKColorType.RgbaF16, SKAlphaType.Unpremul), OpaqueScene);
        Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(reference, f16).Passed);
    }

    [Fact]
    public void FromBitmap_PremulAndUnpremul_MatchWithinRoundingTolerance()
    {
        using var unpremul = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), TranslucentScene);
        using var premul = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Premul), TranslucentScene);
        var comparer = new ImageComparer(new ComparisonOptions { Threshold = 0.02, DetectAntiAliasing = false });
        Assert.True(comparer.Compare(unpremul, premul).Passed);
    }

    [Fact]
    public void FromBitmap_LinearSrgbColourSpace_MatchesSrgbOfSameColours()
    {
        using var srgb = Paint(new SKImageInfo(16, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul), OpaqueScene);
        using var linear = new SKBitmap(new SKImageInfo(16, 12, SKColorType.RgbaF16, SKAlphaType.Premul, SKColorSpace.CreateSrgbLinear()));
        using (var canvas = new SKCanvas(linear))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(srgb, 0, 0);
        }

        var comparer = new ImageComparer(new ComparisonOptions { Threshold = 0.02, DetectAntiAliasing = false });
        Assert.True(comparer.Compare(srgb, linear).Passed);
    }

    [Fact]
    public void FromBitmap_ZeroSizeBitmap_ReturnsEmptyBuffer()
    {
        using var empty = new SKBitmap(new SKImageInfo(0, 0, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        var buf = PixelBuffer.FromBitmap(empty);
        Assert.Equal(0, buf.Width);
        Assert.Equal(0, buf.Height);
        Assert.Empty(buf.Data);
        using var other = new SKBitmap(new SKImageInfo(0, 0, SKColorType.Gray8, SKAlphaType.Opaque));
        Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(empty, other).Passed);
    }

    private static SKBitmap Paint(SKImageInfo info, Func<int, int, SKColor> pixel)
    {
        var bitmap = new SKBitmap(info);
        for (var y = 0; y < info.Height; y++)
        {
            for (var x = 0; x < info.Width; x++)
            {
                bitmap.SetPixel(x, y, pixel(x, y));
            }
        }

        return bitmap;
    }

    private static SKColor GrayScene(int x, int y)
    {
        var v = (byte)(x * 37 + y * 11);
        return new SKColor(v, v, v);
    }

    private static SKColor OpaqueScene(int x, int y) =>
        new((byte)(x * 37), (byte)(y * 53), (byte)((x + y) * 19));

    private static SKColor AlphaScene(int x, int y) => new(0, 0, 0, (byte)(x * 37 + y * 11));

    private static SKColor TranslucentScene(int x, int y) =>
        new((byte)(x * 37), (byte)(y * 53), (byte)((x + y) * 19), (byte)(64 + (x * y % 4) * 63));
}
