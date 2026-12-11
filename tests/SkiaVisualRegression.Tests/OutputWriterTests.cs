using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class OutputWriterTests
{
    [Fact]
    public void DiffImage_HighlightsDifferentPixelsInRed()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r, drawBoundingBoxes: false);
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(10, 10));
        var bg = diff.GetPixel(0, 0);
        Assert.Equal(bg.Red, bg.Green);
        Assert.True(bg.Red > 240);
    }

    [Fact]
    public void DiffImage_OutlinesBoundingBoxes()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(9, 9));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(11, 11));
    }

    [Fact]
    public void DiffImage_SizeMismatch_CoversUnionAndMarksExtraArea()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(14, 12, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        Assert.Equal(14, diff.Width);
        Assert.Equal(12, diff.Height);
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(12, 11));
    }

    [Fact]
    public void DiffPng_IsDecodable()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(1, 10);
        var r = new ImageComparer().Compare(a, b);
        var png = DiffImageWriter.RenderPng(a, b, r);
        using var decoded = SKBitmap.Decode(png);
        Assert.Equal(a.Width, decoded.Width);
    }

    [Fact]
    public void HtmlReport_EmbedsImages_AndEncodesName()
    {
        using var a = Fixtures.Chart(1);
        using var b = Fixtures.Chart(1, 10);
        var r = new ImageComparer().Compare(a, b);
        var png = DiffImageWriter.EncodePng(a);
        var html = HtmlReportWriter.Build("chart<script>", png, png, png, r);
        Assert.Contains("chart&lt;script&gt;", html);
        Assert.DoesNotContain("chart<script>", html);
        Assert.Equal(3, html.Split("data:image/png;base64,").Length - 1);
        Assert.Contains("FAILED", html);
        Assert.Contains("SSIM", html);
    }

    [Fact]
    public void DiffImage_OutlineDoesNotCoverTopLeftBorderPixel()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(0, 0, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(0, 0));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(1, 1));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(1, 0));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(0, 1));
    }

    [Fact]
    public void DiffImage_OutlineDoesNotCoverBottomRightBorderPixel()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(19, 19, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(19, 19));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(18, 18));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(18, 19));
        Assert.Equal(new SKColor(255, 0, 255), diff.GetPixel(19, 18));
    }

    [Fact]
    public void DiffImage_FullImageBox_DrawsNoOutline()
    {
        using var a = Fixtures.Solid(6, 6, SKColors.White);
        using var b = Fixtures.Solid(6, 6, SKColors.Black);
        var r = new ImageComparer(new ComparisonOptions { DetectAntiAliasing = false }).Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        for (var y = 0; y < diff.Height; y++)
        {
            for (var x = 0; x < diff.Width; x++)
            {
                Assert.Equal(new SKColor(255, 0, 0), diff.GetPixel(x, y));
            }
        }
    }

    [Fact]
    public void Render_ExpectedOfOtherSize_ThrowsArgumentException()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        using var bigger = Fixtures.Solid(20, 20, SKColors.White);
        var ex = Assert.Throws<ArgumentException>(() => DiffImageWriter.Render(bigger, b, r));
        Assert.Equal("expected", ex.ParamName);
        Assert.Contains("20x20", ex.Message);
        Assert.Contains("10x10", ex.Message);
    }

    [Fact]
    public void Render_ExpectedSmallerThanResult_ThrowsArgumentException()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        using var smaller = Fixtures.Solid(5, 5, SKColors.White);
        var ex = Assert.Throws<ArgumentException>(() => DiffImageWriter.Render(smaller, b, r));
        Assert.Equal("expected", ex.ParamName);
        Assert.Contains("5x5", ex.Message);
        Assert.Contains("10x10", ex.Message);
    }

    [Fact]
    public void Render_ActualOfOtherSize_ThrowsArgumentException()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(10, 10, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        using var bigger = Fixtures.Solid(20, 20, SKColors.White);
        var ex = Assert.Throws<ArgumentException>(() => DiffImageWriter.Render(a, bigger, r));
        Assert.Equal("actual", ex.ParamName);
        Assert.Contains("20x20", ex.Message);
        Assert.Contains("10x10", ex.Message);
    }

    [Fact]
    public void Render_SizeMismatchResult_StillAcceptsDifferentSizes()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(14, 12, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        using var diff = DiffImageWriter.Render(a, b, r);
        Assert.Equal(14, diff.Width);
        Assert.Equal(12, diff.Height);
    }

    [Fact]
    public void EncodePng_EmptyBitmap_ThrowsArgumentException()
    {
        using var empty = new SKBitmap();
        var ex = Assert.Throws<ArgumentException>(() => DiffImageWriter.EncodePng(empty));
        Assert.Contains("empty", ex.Message);
    }
}
