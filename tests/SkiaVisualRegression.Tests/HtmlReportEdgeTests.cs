using System.Net;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class HtmlReportEdgeTests
{
    private const string DataUriPrefix = "data:image/png;base64,";

    [Fact]
    public void HostileName_IsFullyEscaped()
    {
        const string name = "\"><script>alert(1)</script>&'";
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);

        var html = HtmlReportWriter.Build(name, expectedPng, actualPng, null, result);

        Assert.DoesNotContain("<script>", html);
        Assert.Equal(0, CountOccurrences(html, "<script"));
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void UnicodeName_Preserved_WithUtf8Meta()
    {
        const string name = "Diagramm Übersicht 日本";
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);

        var html = HtmlReportWriter.Build(name, expectedPng, actualPng, null, result);

        // Non-ASCII is written as numeric entities, so compare the decoded markup.
        Assert.Contains(name, WebUtility.HtmlDecode(html));
        Assert.Contains("<meta charset=\"utf-8\">", html);
    }

    [Fact]
    public void NullDiffPng_OmitsDiffFigure()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);

        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        Assert.Equal(2, CountOccurrences(html, "<figure>"));
        Assert.DoesNotContain("<figcaption>Diff</figcaption>", html);
    }

    [Fact]
    public void SizeMismatchResult_ShowsMismatchRow()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var png = DiffImageWriter.EncodePng(a);
        var result = new ImageComparer().Compare(a, b);

        var html = HtmlReportWriter.Build("chart", png, png, null, result);

        Assert.Contains("<th>Size</th><td>mismatch</td>", html);
    }

    [Fact]
    public void PassedResult_ShowsPassedClass()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        var png = DiffImageWriter.EncodePng(a);
        var result = new ImageComparer().Compare(a, b);
        Assert.True(result.Passed);

        var html = HtmlReportWriter.Build("chart", png, png, null, result);

        Assert.Contains("<span class=\"pass\">PASSED</span>", html);
        Assert.DoesNotContain("class=\"fail\"", html);
    }

    [Fact]
    public void FailedResult_ShowsFailedClass()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        Assert.False(result.Passed);

        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        Assert.Contains("<span class=\"fail\">FAILED</span>", html);
        Assert.DoesNotContain("class=\"pass\"", html);
    }

    [Fact]
    public void ManyBoundingBoxes_RenderAll()
    {
        // Dots on every other pixel in both axes: each dot is its own 1x1 region, and with
        // ClusterDistance 0 no two dots are close enough to merge.
        using var a = Fixtures.Solid(16, 16, SKColors.White);
        using var b = Fixtures.Solid(16, 16, SKColors.White);
        for (var y = 0; y < 16; y += 2)
        {
            for (var x = 0; x < 16; x += 2)
            {
                b.SetPixel(x, y, SKColors.Black);
            }
        }

        var options = new ComparisonOptions { ClusterDistance = 0, DetectAntiAliasing = false };
        var result = new ImageComparer(options).Compare(a, b);
        Assert.True(result.BoundingBoxes.Count >= 20);

        var png = DiffImageWriter.EncodePng(a);
        var html = HtmlReportWriter.Build("chart", png, png, null, result);

        foreach (var box in result.BoundingBoxes)
        {
            Assert.Contains($"[{box.Left},{box.Top} {box.Width}x{box.Height}]", html);
        }
    }

    [Fact]
    public void EmptyName_Throws()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);

        Assert.Throws<ArgumentException>(() => HtmlReportWriter.Build(string.Empty, expectedPng, actualPng, null, result));
        Assert.Throws<ArgumentNullException>(() => HtmlReportWriter.Build(null!, expectedPng, actualPng, null, result));
    }

    [Fact]
    public void Write_UsesUtf8_AndDecodesBackToBuildOutput()
    {
        const string name = "Diagramm Übersicht 日本";
        var dir = Path.Combine(Path.GetTempPath(), "svr-report-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = SinglePixelDifference(out var expectedPng, out var actualPng);
            var path = Path.Combine(dir, "report.html");
            var expected = HtmlReportWriter.Build(name, expectedPng, actualPng, null, result);

            HtmlReportWriter.Write(path, name, expectedPng, actualPng, null, result);

            Assert.Equal(expected, File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void LargeImages_Base64RoundTrip()
    {
        using var a = Fixtures.Noise(256, 256, seed: 1);
        using var b = Fixtures.Noise(256, 256, seed: 2);
        using var d = Fixtures.Noise(128, 128, seed: 3);
        var expectedPng = DiffImageWriter.EncodePng(a);
        var actualPng = DiffImageWriter.EncodePng(b);
        var diffPng = DiffImageWriter.EncodePng(d);
        Assert.True(expectedPng.Length > 10_000);
        var result = new ImageComparer().Compare(a, b);

        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, diffPng, result);

        var decoded = Regex.Matches(html, "data:image/png;base64,([A-Za-z0-9+/=]+)")
            .Select(m => Convert.FromBase64String(m.Groups[1].Value))
            .ToList();
        Assert.Equal(3, decoded.Count);
        Assert.Equal(expectedPng, decoded[0]);
        Assert.Equal(actualPng, decoded[1]);
        Assert.Equal(diffPng, decoded[2]);
    }

    private static DiffResult SinglePixelDifference(out byte[] expectedPng, out byte[] actualPng)
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(7, 9, SKColors.Black);
        expectedPng = DiffImageWriter.EncodePng(a);
        actualPng = DiffImageWriter.EncodePng(b);
        return new ImageComparer().Compare(a, b);
    }

    private static int CountOccurrences(string text, string token) =>
        text.Split(token).Length - 1;
}
