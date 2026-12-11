using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class OptionsValidationTests
{
    [Fact]
    public void InvertedRegion_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ImageComparer(new ComparisonOptions().Ignore(new SKRectI(300, 0, 100, 20))));
        Assert.Contains("IgnoreRegions[0]", ex.Message);
        Assert.Contains("IgnoreArea", ex.Message);
    }

    [Fact]
    public void SecondRegionEmpty_ReportsIndexOne()
    {
        var opts = new ComparisonOptions()
            .Ignore(new SKRectI(0, 0, 10, 10))
            .Ignore(new SKRectI(5, 5, 5, 9));
        var ex = Assert.Throws<ArgumentException>(() => new ImageComparer(opts));
        Assert.Contains("IgnoreRegions[1]", ex.Message);
    }

    [Fact]
    public void RegionAddedAfterConstruction_IsValidatedOnCompare()
    {
        var comparer = new ImageComparer();
        comparer.Options.IgnoreRegions.Add(new SKRectI(8, 8, 2, 2));
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.Black);
        Assert.Throws<ArgumentException>(() => comparer.Compare(a, b));
    }

    [Fact]
    public void IgnoreArea_MasksExpectedPixels()
    {
        using var a = Fixtures.Solid(40, 20, SKColors.White);
        using var b = Fixtures.Solid(40, 20, SKColors.White);
        for (var x = 30; x <= 37; x++)
        {
            b.SetPixel(x, 2, SKColors.Black);
        }

        var comparer = new ImageComparer(new ComparisonOptions().IgnoreArea(28, 0, 12, 6));
        var r = comparer.Compare(a, b);
        Assert.True(r.Passed);
        Assert.Equal(72, r.IgnoredPixels);
        Assert.Equal(PixelKind.Ignored, r.KindAt(30, 2));
    }

    [Theory]
    [InlineData(0, 0, 0, 5)]
    [InlineData(0, 0, 5, -1)]
    public void IgnoreArea_NonPositiveSize_Throws(int x, int y, int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ComparisonOptions().IgnoreArea(x, y, width, height));
    }

    [Theory]
    [InlineData("MinSsim", 1.5)]
    [InlineData("MinSsim", -1.5)]
    [InlineData("ShiftTolerance", 9)]
    [InlineData("ShiftTolerance", -1)]
    [InlineData("ClusterDistance", -1)]
    [InlineData("Threshold", double.NaN)]
    public void OutOfRangeOption_Throws(string name, double value)
    {
        var opts = new ComparisonOptions();
        switch (name)
        {
            case "MinSsim": opts.MinSsim = value; break;
            case "ShiftTolerance": opts.ShiftTolerance = (int)value; break;
            case "ClusterDistance": opts.ClusterDistance = (int)value; break;
            case "Threshold": opts.Threshold = value; break;
            default: throw new InvalidOperationException(name);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void Threshold_Boundaries_AreInclusive(double threshold)
    {
        var comparer = new ImageComparer(new ComparisonOptions { Threshold = threshold });
        Assert.Equal(threshold, comparer.Options.Threshold);
    }

    [Theory]
    [InlineData(-0.0001)]
    [InlineData(1.0001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Threshold_OutsideRange_Throws(double threshold)
    {
        var opts = new ComparisonOptions { Threshold = threshold };
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
        Assert.Equal("Threshold", ex.ParamName);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void MaxMismatchRatio_Boundaries_AreInclusive(double ratio)
    {
        var comparer = new ImageComparer(new ComparisonOptions { MaxMismatchRatio = ratio });
        Assert.Equal(ratio, comparer.Options.MaxMismatchRatio);
    }

    [Theory]
    [InlineData(-0.0001)]
    [InlineData(1.0001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void MaxMismatchRatio_OutsideRange_Throws(double ratio)
    {
        var opts = new ComparisonOptions { MaxMismatchRatio = ratio };
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
        Assert.Equal("MaxMismatchRatio", ex.ParamName);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(1.0)]
    [InlineData(null)]
    public void MinSsim_Boundaries(double? minSsim)
    {
        var comparer = new ImageComparer(new ComparisonOptions { MinSsim = minSsim });
        Assert.Equal(minSsim, comparer.Options.MinSsim);
    }

    [Theory]
    [InlineData(-1.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void MinSsim_OutsideRange_Throws(double minSsim)
    {
        var opts = new ComparisonOptions { MinSsim = minSsim };
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
        Assert.Equal("MinSsim", ex.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void ShiftTolerance_Boundaries_AreInclusive(int shift)
    {
        var comparer = new ImageComparer(new ComparisonOptions { ShiftTolerance = shift });
        Assert.Equal(shift, comparer.Options.ShiftTolerance);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(9)]
    public void ShiftTolerance_OutsideRange_Throws(int shift)
    {
        var opts = new ComparisonOptions { ShiftTolerance = shift };
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
        Assert.Equal("ShiftTolerance", ex.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(int.MaxValue)]
    public void ClusterDistance_Boundaries_AreAccepted(int distance)
    {
        var comparer = new ImageComparer(new ComparisonOptions { ClusterDistance = distance });
        using var a = Fixtures.Solid(4, 4, SKColors.White);
        using var b = Fixtures.Solid(4, 4, SKColors.White);
        var r = comparer.Compare(a, b);
        Assert.True(r.Passed);
    }

    [Fact]
    public void ClusterDistance_Negative_Throws()
    {
        var opts = new ComparisonOptions { ClusterDistance = -1 };
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
        Assert.Equal("ClusterDistance", ex.ParamName);
    }

    [Fact]
    public void ImageComparerCtor_ValidatesImmediately()
    {
        var opts = new ComparisonOptions { ShiftTolerance = 9 };
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageComparer(opts));
    }

    [Fact]
    public void MutationAfterConstruction_IsCaughtAtCompare()
    {
        var comparer = new ImageComparer(new ComparisonOptions());
        comparer.Options.Threshold = 2;
        using var a = Fixtures.Solid(4, 4, SKColors.White);
        using var b = Fixtures.Solid(4, 4, SKColors.White);
        Assert.Throws<ArgumentOutOfRangeException>(() => comparer.Compare(a, b));
    }

    [Fact]
    public void Presets_AreValid()
    {
        Assert.Null(Record.Exception(() => new ImageComparer(ComparisonOptions.Strict())));
        Assert.Null(Record.Exception(() => new ImageComparer(ComparisonOptions.Tolerant())));
        Assert.Null(Record.Exception(() => new ImageComparer(new ComparisonOptions())));
    }

    [Fact]
    public void Strict_Values()
    {
        var opts = ComparisonOptions.Strict();
        Assert.Equal(0.0, opts.Threshold);
        Assert.False(opts.DetectAntiAliasing);
        Assert.Equal(0.0, opts.MaxMismatchRatio);
        Assert.Null(opts.MinSsim);
    }

    [Fact]
    public void Tolerant_Values()
    {
        var opts = ComparisonOptions.Tolerant();
        Assert.Equal(0.2, opts.Threshold);
        Assert.True(opts.DetectAntiAliasing);
        Assert.Equal(1, opts.ShiftTolerance);
        Assert.Equal(0.005, opts.MaxMismatchRatio);
        Assert.Equal(0.90, opts.MinSsim);
    }

    [Fact]
    public void IgnoreChaining_ReturnsSameInstance_AndAppends()
    {
        var opts = new ComparisonOptions();
        var first = new SKRectI(0, 0, 2, 2);

        var returned = opts.Ignore(first).IgnoreArea(4, 4, 3, 3);

        Assert.Same(opts, returned);
        Assert.Equal(2, opts.IgnoreRegions.Count);
        Assert.Equal(first, opts.IgnoreRegions[0]);
        Assert.Equal(SKRectI.Create(4, 4, 3, 3), opts.IgnoreRegions[1]);
    }
}
