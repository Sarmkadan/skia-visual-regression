using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class ImageComparerTests
{
    [Fact]
    public void IdenticalImages_Pass_WithPerfectSsim()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(1);
        var r = new ImageComparer().Compare(a, b);
        Assert.True(r.Passed);
        Assert.Equal(0, r.DifferentPixels);
        Assert.Equal(1.0, r.Ssim!.Value, 6);
        Assert.Empty(r.BoundingBoxes);
    }

    [Fact]
    public void SinglePixelChange_IsDetected_AndBoxed()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(7, 9, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        Assert.False(r.Passed);
        Assert.Equal(1, r.DifferentPixels);
        Assert.Equal(PixelKind.Different, r.KindAt(7, 9));
        Assert.Equal(new SKRectI(7, 9, 8, 10), Assert.Single(r.BoundingBoxes));
        Assert.Equal(1.0 / 400, r.MismatchRatio, 9);
    }

    [Fact]
    public void SmallColourShift_BelowThreshold_IsEqual()
    {
        using var a = Fixtures.Solid(10, 10, new SKColor(100, 100, 100));
        using var b = Fixtures.Solid(10, 10, new SKColor(103, 101, 100));
        Assert.True(new ImageComparer().Compare(a, b).Passed);
        Assert.False(new ImageComparer(ComparisonOptions.Strict()).Compare(a, b).Passed);
    }

    [Fact]
    public void SizeMismatch_FailsWithFullRatio()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        Assert.True(r.SizeMismatch);
        Assert.False(r.Passed);
        Assert.Equal(1.0, r.MismatchRatio);
        Assert.Equal(new SKRectI(0, 0, 12, 10), Assert.Single(r.BoundingBoxes));
    }

    [Fact]
    public void AntiAliasedEdgeShift_IsClassifiedAsAntiAliasing()
    {
        using var a = Fixtures.Circle(32, 32, 20);
        using var b = Fixtures.Circle(32.3f, 32.2f, 20);
        var detect = new ImageComparer(new ComparisonOptions { ComputeSsim = false }).Compare(a, b);
        var strict = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false, ComputeSsim = false }).Compare(a, b);
        Assert.True(detect.AntiAliasedPixels > 0);
        Assert.True(detect.DifferentPixels < strict.DifferentPixels);
        Assert.Equal(0, strict.AntiAliasedPixels);
    }

    [Fact]
    public void ShapeMovedFar_IsNotHiddenByAntiAliasDetection()
    {
        using var a = Fixtures.Circle(20, 32, 10);
        using var b = Fixtures.Circle(44, 32, 10);
        var r = new ImageComparer().Compare(a, b);
        Assert.False(r.Passed);
        Assert.True(r.DifferentPixels > 300);
        Assert.Equal(2, r.BoundingBoxes.Count);
    }

    [Fact]
    public void IgnoreRegion_MasksTimestampArea()
    {
        using var a = Fixtures.Solid(40, 20, SKColors.White);
        using var b = Fixtures.Solid(40, 20, SKColors.White);
        for (var x = 30; x < 38; x++)
        {
            b.SetPixel(x, 2, SKColors.Black);
        }

        var opts = new ComparisonOptions().Ignore(new SKRectI(28, 0, 40, 6));
        var r = new ImageComparer(opts).Compare(a, b);
        Assert.True(r.Passed);
        Assert.Equal(12 * 6, r.IgnoredPixels);
        Assert.Equal((40 * 20) - 72, r.ComparedPixels);
        Assert.Equal(PixelKind.Ignored, r.KindAt(30, 2));
    }

    [Fact]
    public void IgnoreRegion_OutOfBounds_IsClamped()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.Black);
        var opts = new ComparisonOptions().Ignore(new SKRectI(-5, -5, 50, 50));
        var r = new ImageComparer(opts).Compare(a, b);
        Assert.Equal(100, r.IgnoredPixels);
        Assert.Equal(0, r.MismatchRatio);
        Assert.True(r.Passed);
    }

    [Fact]
    public void MaxMismatchRatio_AllowsSmallBudget()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        b.SetPixel(0, 0, SKColors.Black);
        Assert.True(new ImageComparer(new ComparisonOptions { MaxMismatchRatio = 0.01 }).Compare(a, b).Passed);
        Assert.False(new ImageComparer(new ComparisonOptions { MaxMismatchRatio = 0.009 }).Compare(a, b).Passed);
    }

    [Fact]
    public void MinSsim_GateFailsOnStructuralNoise()
    {
        using var a = Fixtures.Noise(32, 32, 1);
        using var b = Fixtures.Noise(32, 32, 2);
        var opts = new ComparisonOptions { MaxMismatchRatio = 1.0, MinSsim = 0.9 };
        var r = new ImageComparer(opts).Compare(a, b);
        Assert.False(r.Passed);
        Assert.True(r.Ssim < 0.5);
    }

    [Fact]
    public void ShiftTolerance_AbsorbsOnePixelHardEdgeShift()
    {
        using var a = Fixtures.Draw(40, 40, c => c.DrawRect(10, 10, 1, 20, new SKPaint { Color = SKColors.Black }));
        using var b = Fixtures.Draw(40, 40, c => c.DrawRect(11, 10, 1, 20, new SKPaint { Color = SKColors.Black }));
        var plain = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false }).Compare(a, b);
        var tolerant = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false, ShiftTolerance = 1 }).Compare(a, b);
        Assert.Equal(40, plain.DifferentPixels);
        Assert.Equal(0, tolerant.DifferentPixels);
        Assert.Equal(40, tolerant.ShiftedPixels);
    }

    [Fact]
    public void TolerantPreset_AcceptsSubpixelRenderDrift_ButRejectsRealChange()
    {
        using var a = Fixtures.Chart(5);
        using var drift = Fixtures.Draw(120, 80, c =>
        {
            c.Translate(0.4f, 0.3f);
            using var bmp = Fixtures.Chart(5);
            c.DrawBitmap(bmp, 0, 0);
        });
        using var changed = Fixtures.Chart(5, barOffset: 15);
        var comparer = new ImageComparer(ComparisonOptions.Tolerant());
        Assert.True(comparer.Compare(a, drift).Passed);
        Assert.False(comparer.Compare(a, changed).Passed);
    }

    [Fact]
    public void TransparentPixels_AreBlendedOnWhite()
    {
        using var a = Fixtures.Solid(4, 4, new SKColor(0, 0, 0, 0));
        using var b = Fixtures.Solid(4, 4, SKColors.White);
        Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(a, b).Passed);
    }

    [Fact]
    public void EncodedOverload_DecodesPng()
    {
        using var a = Fixtures.Chart(3);
        var png = DiffImageWriter.EncodePng(a);
        var r = new ImageComparer().Compare(png, png);
        Assert.True(r.Passed);
        Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(png, new byte[] { 1, 2, 3 }));
    }

    [Theory]
    [InlineData(-0.1, 0.0)]
    [InlineData(1.5, 0.0)]
    [InlineData(0.1, 2.0)]
    public void InvalidOptions_Throw(double threshold, double ratio)
    {
        var opts = new ComparisonOptions { Threshold = threshold, MaxMismatchRatio = ratio };
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
    }

    [Fact]
    public void KindAt_OutOfRange_Throws()
    {
        using var a = Fixtures.Solid(3, 3, SKColors.White);
        var r = new ImageComparer().Compare(a, a);
        Assert.Throws<ArgumentOutOfRangeException>(() => r.KindAt(3, 0));
    }

    [Fact]
    public void Describe_ContainsCounts()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        b.SetPixel(1, 1, SKColors.Red);
        var text = new ImageComparer().Compare(a, b).Describe();
        Assert.Contains("1 different pixels", text);
        Assert.Contains("1 region", text);
    }
}
