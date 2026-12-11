using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class ShiftToleranceTests
{
    [Fact]
    public void DeletedLine_IsNotAbsorbed()
    {
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Fixtures.Draw(40, 40, _ => { });
        var r = Run(a, b, tolerance: 1);
        Assert.Equal(20, r.DifferentPixels);
        Assert.Equal(0, r.ShiftedPixels);
        Assert.False(r.Passed);
    }

    [Fact]
    public void RecolouredLine_IsNotAbsorbed()
    {
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Rect(10, 10, 1, 20, SKColors.Red);
        var r = Run(a, b, tolerance: 1);
        Assert.Equal(20, r.DifferentPixels);
        Assert.Equal(0, r.ShiftedPixels);
    }

    [Fact]
    public void ShiftBeyondRadius_IsDifferent()
    {
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Rect(12, 10, 1, 20, SKColors.Black);

        var within = Run(a, b, tolerance: 1);
        Assert.Equal(40, within.DifferentPixels);
        Assert.Equal(0, within.ShiftedPixels);

        var reached = Run(a, b, tolerance: 2);
        Assert.Equal(0, reached.DifferentPixels);
        Assert.Equal(40, reached.ShiftedPixels);
    }

    [Fact]
    public void VerticalShift_IsAbsorbed()
    {
        using var a = Rect(10, 10, 20, 1, SKColors.Black);
        using var b = Rect(10, 11, 20, 1, SKColors.Black);
        var r = Run(a, b, tolerance: 1);
        Assert.Equal(0, r.DifferentPixels);
        Assert.Equal(40, r.ShiftedPixels);
    }

    [Fact]
    public void LineOnImageBorder_NoOutOfRange()
    {
        using var leftA = Rect(0, 0, 1, 40, SKColors.Black);
        using var leftB = Rect(1, 0, 1, 40, SKColors.Black);
        var left = Run(leftA, leftB, tolerance: 1);
        Assert.Equal(0, left.DifferentPixels);
        Assert.Equal(80, left.ShiftedPixels);

        using var rightA = Rect(39, 0, 1, 40, SKColors.Black);
        using var rightB = Rect(38, 0, 1, 40, SKColors.Black);
        var right = Run(rightA, rightB, tolerance: 1);
        Assert.Equal(0, right.DifferentPixels);
        Assert.Equal(80, right.ShiftedPixels);
    }

    [Fact]
    public void MaxRadius_AtCorner_NoOutOfRange()
    {
        using var a = Rect(0, 0, 1, 1, SKColors.Black);
        using var b = Rect(39, 39, 1, 1, SKColors.Black);
        var r = Run(a, b, tolerance: 8);
        Assert.Equal(2, r.DifferentPixels);
    }

    [Fact]
    public void Thickening_IsAbsorbed_KnownLimitation()
    {
        // Documents current behaviour: a stroke that grows by one pixel is treated as a shift
        // because every added pixel has a matching neighbour in the original. Not a guarantee to keep.
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Rect(10, 10, 2, 20, SKColors.Black);
        var r = Run(a, b, tolerance: 1);
        Assert.Equal(0, r.DifferentPixels);
        Assert.Equal(20, r.ShiftedPixels);
    }

    [Fact]
    public void ShiftedPixels_AreMarkedInMask_AndNotBoxed()
    {
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Rect(11, 10, 1, 20, SKColors.Black);
        var r = Run(a, b, tolerance: 1);
        Assert.Equal(PixelKind.Shifted, r.KindAt(10, 15));
        Assert.Equal(PixelKind.Shifted, r.KindAt(11, 15));
        Assert.Empty(r.BoundingBoxes);
        Assert.Equal(0, r.MismatchRatio);
        Assert.True(r.Passed);
    }

    [Fact]
    public void ToleranceZero_NeverReportsShifted()
    {
        using var a = Rect(10, 10, 1, 20, SKColors.Black);
        using var b = Rect(11, 10, 1, 20, SKColors.Black);
        var r = Run(a, b, tolerance: 0);
        Assert.Equal(0, r.ShiftedPixels);
        Assert.Equal(40, r.DifferentPixels);
    }

    [Fact]
    public void AntiAliasClassification_TakesPrecedenceOverShift()
    {
        using var a = Fixtures.Circle(32, 32, 20);
        using var b = Fixtures.Circle(32.3f, 32.2f, 20);
        var withoutShift = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = true, ShiftTolerance = 0 }).Compare(a, b);
        var withShift = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = true, ShiftTolerance = 1 }).Compare(a, b);
        Assert.Equal(withoutShift.AntiAliasedPixels, withShift.AntiAliasedPixels);
    }

    private static SKBitmap Rect(int x, int y, int w, int h, SKColor color) =>
        Fixtures.Draw(40, 40, c =>
        {
            using var paint = new SKPaint { Color = color };
            c.DrawRect(x, y, w, h, paint);
        });

    private static DiffResult Run(SKBitmap a, SKBitmap b, int tolerance) =>
        new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false, ShiftTolerance = tolerance }).Compare(a, b);
}
