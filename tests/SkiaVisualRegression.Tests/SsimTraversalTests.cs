using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class SsimTraversalTests
{
    [Fact]
    public void Window_LargerThanImage_UsesWholeImage()
    {
        // window 64 clamps to 5x5, which is the same single window that window 5 produces.
        using var a = Fixtures.Noise(5, 5, 1);
        using var b = Fixtures.Noise(5, 5, 2);
        Assert.Equal(SsimCalculator.Compute(a, b, 5), SsimCalculator.Compute(a, b, 64), 12);
    }

    [Fact]
    public void NonDivisibleSize_LastWindowReachesEdge()
    {
        // 13x11 with window 8, step 4: x starts are 0, 4, then min(8, 13-8) = 5, so column 12 is only
        // covered by the clamped window at x=5. Likewise y starts 0, 4, then min(8, 11-8) = 3 covers row 10.
        using var a = Fixtures.Solid(13, 11, new SKColor(128, 128, 128));
        using var b = Fixtures.Solid(13, 11, new SKColor(128, 128, 128));
        b.SetPixel(12, 10, SKColors.Black);
        Assert.True(SsimCalculator.Compute(a, b, 8) < 1.0);
    }

    [Fact]
    public void OneByOneImages()
    {
        using var a = Fixtures.Solid(1, 1, SKColors.Black);
        using var white = Fixtures.Solid(1, 1, SKColors.White);
        using var same = Fixtures.Solid(1, 1, SKColors.Black);

        Assert.Equal(1.0, SsimCalculator.Compute(a, same), 10);

        // Single 1x1 window: luminance term C1 / (255^2 + C1) ~ 1e-4, contrast-structure term is 1.
        Assert.True(SsimCalculator.Compute(a, white) < 0.1);
    }

    [Fact]
    public void SingleRow_And_SingleColumn_Work()
    {
        using var row = Fixtures.Solid(40, 1, new SKColor(100, 100, 100));
        using var rowSame = Fixtures.Solid(40, 1, new SKColor(100, 100, 100));
        using var rowChanged = Fixtures.Solid(40, 1, new SKColor(100, 100, 100));
        rowChanged.SetPixel(39, 0, SKColors.Black);

        using var column = Fixtures.Solid(1, 40, new SKColor(100, 100, 100));
        using var columnSame = Fixtures.Solid(1, 40, new SKColor(100, 100, 100));
        using var columnChanged = Fixtures.Solid(1, 40, new SKColor(100, 100, 100));
        columnChanged.SetPixel(0, 39, SKColors.Black);

        Assert.Equal(1.0, SsimCalculator.Compute(row, rowSame), 10);
        Assert.Equal(1.0, SsimCalculator.Compute(column, columnSame), 10);

        // Last pixel is only reachable through the clamped window at x = 39 (or y = 39).
        Assert.True(SsimCalculator.Compute(row, rowChanged) < 1.0);
        Assert.True(SsimCalculator.Compute(column, columnChanged) < 1.0);
    }

    [Fact]
    public void ZeroSizeImages_ReturnOne()
    {
        using var a = new SKBitmap();
        using var b = new SKBitmap();
        Assert.Equal(1.0, SsimCalculator.Compute(a, b));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-3)]
    public void WindowBelowTwo_Throws(int window)
    {
        using var a = Fixtures.Noise(16, 16, 5);
        using var b = Fixtures.Noise(16, 16, 6);
        Assert.Throws<ArgumentOutOfRangeException>(() => SsimCalculator.Compute(a, b, window));
    }

    [Fact]
    public void DifferentSizes_ThrowsArgumentException()
    {
        using var a = Fixtures.Solid(4, 4, SKColors.White);
        using var b = Fixtures.Solid(4, 5, SKColors.White);
        Assert.Throws<ArgumentException>(() => SsimCalculator.Compute(a, b));
    }

    [Fact]
    public void AllPixelsIgnored_ReturnsOne()
    {
        // Every window has n == 0 and is skipped, so count == 0 and the score falls back to 1.0.
        using var white = Fixtures.Solid(16, 16, SKColors.White);
        using var black = Fixtures.Solid(16, 16, SKColors.Black);
        var ignored = Enumerable.Repeat(true, 16 * 16).ToArray();
        Assert.Equal(1.0, SsimCalculator.Compute(PixelBuffer.FromBitmap(white), PixelBuffer.FromBitmap(black), ignored));
    }

    [Fact]
    public void IgnoredAreaChange_DoesNotAffectScore()
    {
        // Unmasked pixels are identical, so every window that has usable pixels scores exactly 1.0.
        using var a = Fixtures.Noise(24, 20, 3);
        using var b = Fixtures.Noise(24, 20, 3);
        for (var y = 6; y < 14; y++)
        {
            for (var x = 5; x < 13; x++)
            {
                var c = b.GetPixel(x, y);
                b.SetPixel(x, y, new SKColor((byte)(255 - c.Red), (byte)(255 - c.Green), (byte)(255 - c.Blue)));
            }
        }

        var ignored = RectMask(24, 20, left: 5, top: 6, width: 8, height: 8);
        Assert.Equal(1.0, SsimCalculator.Compute(PixelBuffer.FromBitmap(a), PixelBuffer.FromBitmap(b), ignored), 12);
    }

    [Fact]
    public void PartialIgnoredWindow_UsesRemainingPixels()
    {
        // Left half masked: the x = 0 window is fully masked and skipped. Windows at x = 4 and x = 8
        // still have unmasked pixels in the changed right half, so they must lower the score.
        using var a = Fixtures.Solid(16, 16, new SKColor(100, 100, 100));
        using var b = Fixtures.Solid(16, 16, new SKColor(100, 100, 100));
        for (var y = 0; y < 16; y++)
        {
            for (var x = 8; x < 16; x++)
            {
                b.SetPixel(x, y, SKColors.Black);
            }
        }

        var ignored = RectMask(16, 16, left: 0, top: 0, width: 8, height: 16);
        Assert.True(SsimCalculator.Compute(PixelBuffer.FromBitmap(a), PixelBuffer.FromBitmap(b), ignored) < 1.0);
    }

    [Fact]
    public void FlatEqualImages_Exactly1()
    {
        // Equal means and zero variance: luminance and structure terms are both (x + C) / (x + C), so no NaN.
        using var a = Fixtures.Solid(16, 16, new SKColor(128, 128, 128));
        using var b = Fixtures.Solid(16, 16, new SKColor(128, 128, 128));
        var score = SsimCalculator.Compute(a, b);
        Assert.False(double.IsNaN(score));
        Assert.Equal(1.0, score);
    }

    [Fact]
    public void FlatDifferentImages_FiniteAndInRange()
    {
        // Zero variance on both sides; the denominator keeps C2 > 0 so the ratio stays finite.
        using var white = Fixtures.Solid(16, 16, SKColors.White);
        using var black = Fixtures.Solid(16, 16, SKColors.Black);
        var score = SsimCalculator.Compute(white, black);
        Assert.True(double.IsFinite(score));
        Assert.InRange(score, -1.0, 1.0);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Window2_AndWindow3_ScoresAreFinite(int window)
    {
        // Step is max(1, window / 2) == 1 for both, so every pixel offset is visited.
        using var a = Fixtures.Noise(9, 7, 1);
        using var b = Fixtures.Noise(9, 7, 2);
        var score = SsimCalculator.Compute(a, b, window);
        Assert.True(double.IsFinite(score));
        Assert.InRange(score, -1.0, 1.0);
    }

    private static bool[] RectMask(int w, int h, int left, int top, int width, int height)
    {
        var mask = new bool[w * h];
        for (var y = top; y < top + height; y++)
        {
            for (var x = left; x < left + width; x++)
            {
                mask[(y * w) + x] = true;
            }
        }

        return mask;
    }
}
