using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class SsimTests
{
    private const double C1 = 6.5025;
    private const double LumaWeightSum = 0.29889531 + 0.58662247 + 0.11448223;

    [Theory]
    [InlineData(100, 110)]
    [InlineData(0, 255)]
    [InlineData(200, 50)]
    public void FlatImages_MatchClosedForm(int va, int vb)
    {
        using var a = Fixtures.Solid(16, 16, new SKColor((byte)va, (byte)va, (byte)va));
        using var b = Fixtures.Solid(16, 16, new SKColor((byte)vb, (byte)vb, (byte)vb));
        double la = va * LumaWeightSum, lb = vb * LumaWeightSum;
        var expected = ((2 * la * lb) + C1) / ((la * la) + (lb * lb) + C1);
        Assert.Equal(expected, SsimCalculator.Compute(a, b), 6);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 7)]
    [InlineData(8, 8)]
    [InlineData(9, 8)]
    [InlineData(13, 9)]
    [InlineData(17, 33)]
    public void Identical_AnySize_IsOne(int w, int h)
    {
        using var a = Fixtures.Noise(w, h, 5);
        Assert.Equal(1.0, SsimCalculator.Compute(a, a), 10);
    }

    [Fact]
    public void Window_LessThanTwo_Throws()
    {
        using var a = Fixtures.Noise(16, 16, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => SsimCalculator.Compute(a, a, window: 1));
    }

    [Fact]
    public void Window_LargerThanImage_Works()
    {
        using var a = Fixtures.Noise(5, 5, 5);
        Assert.Equal(1.0, SsimCalculator.Compute(a, a, window: 64), 10);
    }

    [Fact]
    public void Score_IsBoundedAndSymmetric()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            using var a = Fixtures.Noise(40, 30, seed);
            using var b = Fixtures.Noise(40, 30, seed + 100);
            var ab = SsimCalculator.Compute(a, b);
            var ba = SsimCalculator.Compute(b, a);
            Assert.InRange(ab, -1.0, 1.0 - double.Epsilon);
            Assert.Equal(ab, ba, 12);
        }
    }

    [Fact]
    public void IgnoredBlock_HidesDifference()
    {
        using var white = Fixtures.Solid(32, 32, SKColors.White);
        using var withBlock = Fixtures.Solid(32, 32, SKColors.White);
        FillBlack(withBlock, 8, 8, 8, 8);
        var a = PixelBuffer.FromBitmap(white);
        var b = PixelBuffer.FromBitmap(withBlock);

        var ignored = new bool[32 * 32];
        for (var y = 8; y < 16; y++)
        {
            for (var x = 8; x < 16; x++)
            {
                ignored[(y * 32) + x] = true;
            }
        }

        Assert.Equal(1.0, SsimCalculator.Compute(a, b, ignored), 10);
        Assert.True(SsimCalculator.Compute(a, b, null) < 1.0);
    }

    [Fact]
    public void AllIgnored_ReturnsOne()
    {
        using var white = Fixtures.Solid(16, 16, SKColors.White);
        using var black = Fixtures.Solid(16, 16, SKColors.Black);
        var ignored = Enumerable.Repeat(true, 16 * 16).ToArray();
        Assert.Equal(1.0, SsimCalculator.Compute(PixelBuffer.FromBitmap(white), PixelBuffer.FromBitmap(black), ignored), 10);
    }

    [Fact]
    public void Comparer_PassesIgnoreRegionsToSsim()
    {
        using var white = Fixtures.Solid(32, 32, SKColors.White);
        using var withBlock = Fixtures.Solid(32, 32, SKColors.White);
        FillBlack(withBlock, 8, 8, 8, 8);
        var options = new ComparisonOptions().Ignore(new SKRectI(8, 8, 16, 16));
        var result = new ImageComparer(options).Compare(white, withBlock);
        Assert.Equal(1.0, result.Ssim!.Value, 10);
    }

    [Fact]
    public void LocalChange_ScoresHigherThanGlobalChange()
    {
        using var original = Fixtures.Noise(64, 64, 1);
        using var local = Fixtures.Noise(64, 64, 1);
        for (var y = 20; y < 28; y++)
        {
            for (var x = 20; x < 28; x++)
            {
                var c = local.GetPixel(x, y);
                local.SetPixel(x, y, new SKColor((byte)(255 - c.Red), (byte)(255 - c.Green), (byte)(255 - c.Blue)));
            }
        }

        using var global = Fixtures.Noise(64, 64, 2);
        Assert.True(SsimCalculator.Compute(original, local) > SsimCalculator.Compute(original, global));
    }

    [Fact]
    public void TransparentAndWhite_AreIdenticalForSsim()
    {
        using var transparent = Fixtures.Solid(8, 8, new SKColor(0, 0, 0, 0));
        using var white = Fixtures.Solid(8, 8, SKColors.White);
        Assert.Equal(1.0, SsimCalculator.Compute(transparent, white), 10);
    }

    private static void FillBlack(SKBitmap bitmap, int left, int top, int width, int height)
    {
        for (var y = top; y < top + height; y++)
        {
            for (var x = left; x < left + width; x++)
            {
                bitmap.SetPixel(x, y, SKColors.Black);
            }
        }
    }
}
