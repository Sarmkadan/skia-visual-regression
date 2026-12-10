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
    public void PixelBuffer_RoundTripsThroughBitmap()
    {
        using var a = Fixtures.Chart(9);
        var buf = PixelBuffer.FromBitmap(a);
        using var back = buf.ToBitmap();
        Assert.Equal(buf.Data, PixelBuffer.FromBitmap(back).Data);
    }
}
