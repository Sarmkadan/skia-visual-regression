using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class DiffImageColourTests
{
    [Fact]
    public void UnchangedWhite_StaysWhite_AndBlack_FadesTo230()
    {
        using var white = Fixtures.Solid(4, 4, SKColors.White);
        var rw = new ImageComparer().Compare(white, white);
        using var whiteDiff = DiffImageWriter.Render(white, white, rw, drawBoundingBoxes: false);
        AssertAll(whiteDiff, new SKColor(255, 255, 255));

        using var black = Fixtures.Solid(4, 4, SKColors.Black);
        var rb = new ImageComparer().Compare(black, black);
        using var blackDiff = DiffImageWriter.Render(black, black, rb, drawBoundingBoxes: false);
        AssertAll(blackDiff, new SKColor(230, 230, 230));
    }

    [Fact]
    public void UnchangedColour_IsGrey()
    {
        using var a = Fixtures.Solid(4, 4, new SKColor(30, 100, 200));
        var r = new ImageComparer().Compare(a, a);
        using var diff = DiffImageWriter.Render(a, a, r, drawBoundingBoxes: false);
        for (var y = 0; y < diff.Height; y++)
        {
            for (var x = 0; x < diff.Width; x++)
            {
                var p = diff.GetPixel(x, y);
                Assert.Equal(p.Red, p.Green);
                Assert.Equal(p.Green, p.Blue);
            }
        }
    }

    [Fact]
    public void AntiAliasedPixels_AreYellow()
    {
        using var a = Fixtures.Circle(32, 32, 20);
        using var b = Fixtures.Circle(32.3f, 32.2f, 20);
        var r = new ImageComparer(new ComparisonOptions { ComputeSsim = false }).Compare(a, b);
        var found = FindFirst(r, PixelKind.AntiAliased);
        Assert.NotNull(found);
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: false);
        Assert.Equal(new SKColor(255, 220, 0), diff.GetPixel(found.Value.X, found.Value.Y));
    }

    [Fact]
    public void ShiftedPixels_AreOrange()
    {
        using var a = Line(10);
        using var b = Line(11);
        var r = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false, ShiftTolerance = 1 }).Compare(a, b);
        Assert.Equal(PixelKind.Shifted, r.KindAt(10, 15));
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: false);
        Assert.Equal(new SKColor(255, 140, 0), diff.GetPixel(10, 15));
    }

    [Fact]
    public void IgnoredPixels_AreBlueTinted()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        var options = new ComparisonOptions { DetectAntiAliasing = false }.Ignore(new SKRectI(0, 0, 5, 5));
        var r = new ImageComparer(options).Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: false);
        Assert.Equal(new SKColor(167, 197, 255), diff.GetPixel(2, 2));
        Assert.Equal(new SKColor(255, 255, 255), diff.GetPixel(7, 7));
    }

    [Fact]
    public void IgnoredRegion_WinsOverDifference()
    {
        using var expected = Fixtures.Solid(10, 10, SKColors.White);
        using var actual = Fixtures.Solid(10, 10, SKColors.Black);
        var options = new ComparisonOptions { DetectAntiAliasing = false }.Ignore(new SKRectI(0, 0, 5, 5));
        var r = new ImageComparer(options).Compare(expected, actual);
        using var diff = DiffImageWriter.Render(expected, actual, r, drawBoundingBoxes: false);
        Assert.Equal(new SKColor(167, 197, 255), diff.GetPixel(2, 2));
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(7, 7));
    }

    [Fact]
    public void Output_IsAlwaysOpaque()
    {
        using var a = Fixtures.Solid(6, 6, new SKColor(0, 0, 0, 0));
        var r = new ImageComparer().Compare(a, a);
        using var diff = DiffImageWriter.Render(a, a, r, drawBoundingBoxes: false);
        for (var y = 0; y < diff.Height; y++)
        {
            for (var x = 0; x < diff.Width; x++)
            {
                var p = diff.GetPixel(x, y);
                Assert.Equal(255, p.Alpha);
                Assert.Equal(new SKColor(255, 255, 255), new SKColor(p.Red, p.Green, p.Blue));
            }
        }
    }

    [Fact]
    public void BoundingBoxesOff_NoMagentaAnywhere()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: false);
        Assert.Empty(MagentaPixels(diff));
    }

    [Fact]
    public void BoundingBoxesOn_MagentaPresent()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: true);
        Assert.NotEmpty(MagentaPixels(diff));
    }

    [Fact]
    public void RenderPng_SizeMismatch_DecodesToUnionSize()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(14, 12, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        var png = DiffImageWriter.RenderPng(a, b, r);
        using var decoded = SKBitmap.Decode(png);
        Assert.Equal(14, decoded.Width);
        Assert.Equal(12, decoded.Height);
        Assert.Equal(new SKColor(255, 0, 0), decoded.GetPixel(12, 11));
        var grey = decoded.GetPixel(2, 2);
        Assert.Equal(grey.Red, grey.Green);
        Assert.Equal(grey.Green, grey.Blue);
        Assert.NotEqual(new SKColor(255, 0, 0), grey);
    }

    [Fact]
    public void Write_ProducesDecodableFile()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(1, 10);
        var r = new ImageComparer().Compare(a, b);
        var path = Path.Combine(Path.GetTempPath(), $"diff-{Guid.NewGuid():N}.png");
        try
        {
            DiffImageWriter.Write(path, a, b, r);
            using var decoded = SKBitmap.Decode(path);
            Assert.NotNull(decoded);
            Assert.Equal(a.Width, decoded.Width);
            Assert.Equal(a.Height, decoded.Height);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static SKBitmap Line(int x) =>
        Fixtures.Draw(40, 40, c =>
        {
            using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = false };
            c.DrawRect(x, 10, 1, 20, paint);
        });

    private static (int X, int Y)? FindFirst(DiffResult r, PixelKind kind)
    {
        for (var y = 0; y < r.Height; y++)
        {
            for (var x = 0; x < r.Width; x++)
            {
                if (r.KindAt(x, y) == kind)
                {
                    return (x, y);
                }
            }
        }

        return null;
    }

    private static List<(int X, int Y)> MagentaPixels(SKBitmap bitmap)
    {
        var found = new List<(int X, int Y)>();
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (p.Red == 255 && p.Green == 0 && p.Blue == 255)
                {
                    found.Add((x, y));
                }
            }
        }

        return found;
    }

    private static void AssertAll(SKBitmap bitmap, SKColor expected)
    {
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(expected, bitmap.GetPixel(x, y));
                Assert.Equal(255, bitmap.GetPixel(x, y).Alpha);
            }
        }
    }
}
