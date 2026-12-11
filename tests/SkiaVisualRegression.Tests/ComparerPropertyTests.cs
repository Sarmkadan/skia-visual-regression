using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class ComparerPropertyTests
{
    [Fact]
    public void OneByOne_Identical_Passes()
    {
        using var a = Fixtures.Solid(1, 1, SKColors.Black);
        using var b = Fixtures.Solid(1, 1, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        Assert.True(r.Passed);
        Assert.Equal(0, r.DifferentPixels);
        Assert.Equal(1.0, r.Ssim!.Value, 6);
    }

    [Fact]
    public void OneByOne_BlackVsWhite_IsDifferent()
    {
        using var a = Fixtures.Solid(1, 1, SKColors.Black);
        using var b = Fixtures.Solid(1, 1, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        Assert.Equal(1, r.DifferentPixels);
        Assert.Equal(1.0, r.MismatchRatio);
        Assert.Equal(new SKRectI(0, 0, 1, 1), Assert.Single(r.BoundingBoxes));
        Assert.Equal(0, r.AntiAliasedPixels);
    }

    [Fact]
    public void EmptyImages_Pass()
    {
        var r = new ImageComparer().Compare(new PixelBuffer(0, 0, []), new PixelBuffer(0, 0, []));
        Assert.True(r.Passed);
        Assert.Equal(0, r.ComparedPixels);
        Assert.Equal(0.0, r.MismatchRatio);
        Assert.Empty(r.BoundingBoxes);
    }

    [Fact]
    public void ComputeSsimFalse_LeavesSsimNull_AndDescribeSaysNa()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(2);
        var r = new ImageComparer(new ComparisonOptions { ComputeSsim = false }).Compare(a, b);
        Assert.Null(r.Ssim);
        Assert.Contains("SSIM n/a", r.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void MinSsim_ForcesSsimEvenWhenComputeSsimFalse()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(1);
        var r = new ImageComparer(new ComparisonOptions { ComputeSsim = false, MinSsim = 0.5 }).Compare(a, b);
        Assert.NotNull(r.Ssim);
    }

    [Fact]
    public void ThresholdOne_TreatsBlackAndWhiteAsEqual()
    {
        using var a = Fixtures.Solid(4, 4, SKColors.Black);
        using var b = Fixtures.Solid(4, 4, SKColors.White);
        var r = new ImageComparer(new ComparisonOptions { Threshold = 1.0, DetectAntiAliasing = false }).Compare(a, b);
        Assert.Equal(0, r.DifferentPixels);
    }

    [Fact]
    public void ThresholdZero_FlagsOneLevelChange()
    {
        using var a = Fixtures.Solid(5, 5, new SKColor(100, 100, 100));
        using var b = Fixtures.Solid(5, 5, new SKColor(101, 100, 100));
        var r = new ImageComparer(ComparisonOptions.Strict()).Compare(a, b);
        Assert.Equal(5 * 5, r.DifferentPixels);
        Assert.Equal(1.0, r.MismatchRatio);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void Compare_IsSymmetric(int seed)
    {
        using var a = Fixtures.Chart(seed);
        using var b = Fixtures.Chart(seed, barOffset: 5);
        var comparer = new ImageComparer();
        var ab = comparer.Compare(a, b);
        var ba = comparer.Compare(b, a);
        Assert.Equal(ab.DifferentPixels, ba.DifferentPixels);
        Assert.Equal(ab.AntiAliasedPixels, ba.AntiAliasedPixels);
        Assert.Equal(ab.ShiftedPixels, ba.ShiftedPixels);
        Assert.Equal(ab.BoundingBoxes, ba.BoundingBoxes);
        Assert.Equal(ab.Ssim!.Value, ba.Ssim!.Value, 10);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void DifferentPixels_DecreaseMonotonicallyWithThreshold(int seed)
    {
        using var a = Fixtures.Noise(32, 32, seed);
        using var b = Fixtures.Noise(32, 32, seed + 50);
        double[] thresholds = [0, 0.05, 0.1, 0.3, 1.0];
        var counts = new int[thresholds.Length];
        for (var i = 0; i < thresholds.Length; i++)
        {
            var options = new ComparisonOptions { Threshold = thresholds[i], DetectAntiAliasing = false, ComputeSsim = false };
            counts[i] = new ImageComparer(options).Compare(a, b).DifferentPixels;
        }

        for (var i = 1; i < counts.Length; i++)
        {
            Assert.True(counts[i] <= counts[i - 1], $"Threshold {thresholds[i]} gave {counts[i]} differing pixels, more than {counts[i - 1]} at {thresholds[i - 1]}.");
        }

        Assert.Equal(0, counts[^1]);
    }

    [Fact]
    public void Counts_PartitionTheImage()
    {
        using var a = Fixtures.Circle(32, 32, 20);
        using var b = Fixtures.Circle(33, 32, 20);
        var options = new ComparisonOptions { ShiftTolerance = 1, ComputeSsim = false }.Ignore(new SKRectI(0, 0, 10, 10));
        var r = new ImageComparer(options).Compare(a, b);

        var equal = 0;
        var different = 0;
        var antiAliased = 0;
        var shifted = 0;
        var ignored = 0;
        for (var y = 0; y < r.Height; y++)
        {
            for (var x = 0; x < r.Width; x++)
            {
                switch (r.KindAt(x, y))
                {
                    case PixelKind.Equal: equal++; break;
                    case PixelKind.Different: different++; break;
                    case PixelKind.AntiAliased: antiAliased++; break;
                    case PixelKind.Shifted: shifted++; break;
                    case PixelKind.Ignored: ignored++; break;
                }
            }
        }

        Assert.Equal(r.DifferentPixels, different);
        Assert.Equal(r.AntiAliasedPixels, antiAliased);
        Assert.Equal(r.ShiftedPixels, shifted);
        Assert.Equal(r.IgnoredPixels, ignored);
        Assert.Equal(64 * 64, equal + different + antiAliased + shifted + ignored);
    }

    [Fact]
    public void OptionsMutatedAfterConstruction_AreRevalidated()
    {
        using var a = Fixtures.Solid(4, 4, SKColors.White);
        using var b = Fixtures.Solid(4, 4, SKColors.White);
        var comparer = new ImageComparer();
        comparer.Options.Threshold = 2;
        Assert.Throws<ArgumentOutOfRangeException>(() => comparer.Compare(a, b));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var comparer = new ImageComparer();
        using var bmp = Fixtures.Solid(2, 2, SKColors.White);
        Assert.Throws<ArgumentNullException>(() => comparer.Compare((SKBitmap)null!, bmp));
        Assert.Throws<ArgumentNullException>(() => comparer.Compare(bmp, (SKBitmap)null!));
        Assert.Throws<ArgumentNullException>(() => comparer.Compare((byte[])null!, Array.Empty<byte>()));
        Assert.Throws<ArgumentNullException>(() => comparer.Compare(Array.Empty<byte>(), (byte[])null!));
    }

    [Fact]
    public void EncodedOverload_BadExpected_UsesParamName()
    {
        using var bmp = Fixtures.Solid(2, 2, SKColors.White);
        using var image = SKImage.FromBitmap(bmp);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var ex = Assert.Throws<ArgumentException>(() => new ImageComparer().Compare(new byte[] { 1, 2, 3 }, png.ToArray()));
        Assert.Equal("expectedEncoded", ex.ParamName);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(11, 9)]
    [InlineData(1000, 1000)]
    public void SizeMismatch_KindAtAnyCoordinate_IsDifferent(int x, int y)
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        Assert.True(r.SizeMismatch);
        Assert.Equal(PixelKind.Different, r.KindAt(x, y));
    }

    [Fact]
    public void SizeMismatch_IgnoresMaxMismatchRatioOne()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var r = new ImageComparer(new ComparisonOptions { MaxMismatchRatio = 1.0, ComputeSsim = false }).Compare(a, b);
        Assert.False(r.Passed);
    }
}
