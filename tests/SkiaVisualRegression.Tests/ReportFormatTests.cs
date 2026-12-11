using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class ReportFormatTests
{
    private const string InvariantName = "";
    private const string DataUriPrefix = "data:image/png;base64,";

    public static TheoryData<string> Cultures => new() { "de-DE", "tr-TR", "ar-SA", "fr-FR" };

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Describe_IsCultureInvariant(string culture)
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var expected = WithCulture(InvariantName, result.Describe);
        var actual = WithCulture(culture, result.Describe);

        Assert.Equal(expected, actual);
        Assert.Contains("(0.25%)", actual);
        Assert.Contains("SSIM 0.", actual);
    }

    [Fact]
    public void Describe_SizeMismatch_MentionsSize()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var text = new ImageComparer().Compare(a, b).Describe();

        Assert.Contains("Size mismatch", text);
        Assert.Contains("10x10", text);
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Build_IsCultureInvariant(string culture)
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var expected = WithCulture(InvariantName, () => HtmlReportWriter.Build("chart", expectedPng, actualPng, actualPng, result));
        var actual = WithCulture(culture, () => HtmlReportWriter.Build("chart", expectedPng, actualPng, actualPng, result));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Build_ListsRegionsInBracketFormat()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        Assert.Contains("[7,9 1x1]", html);
    }

    [Fact]
    public void Build_IdenticalImages_ListsNoRegions()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        var png = DiffImageWriter.EncodePng(a);
        var html = HtmlReportWriter.Build("chart", png, png, null, new ImageComparer().Compare(a, b));

        Assert.Contains("<td>none</td>", html);
    }

    [Fact]
    public void Build_Passed_ShowsPassedAndNotFailed()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        var png = DiffImageWriter.EncodePng(a);
        var result = new ImageComparer().Compare(a, b);
        Assert.True(result.Passed);

        var html = HtmlReportWriter.Build("chart", png, png, null, result);

        Assert.Contains("PASSED", html);
        Assert.DoesNotContain("FAILED", html);
    }

    [Fact]
    public void Build_Failed_ShowsFailed()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        Assert.False(result.Passed);

        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        Assert.Contains("FAILED", html);
        Assert.DoesNotContain("PASSED", html);
    }

    [Fact]
    public void Build_NullDiff_EmitsTwoFigures()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        Assert.Equal(2, CountDataUris(html));
        Assert.DoesNotContain("<figcaption>Diff", html);
    }

    [Fact]
    public void Build_WithDiff_EmitsThreeFigures()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, actualPng, result);

        Assert.Equal(3, CountDataUris(html));
        Assert.Contains("<figcaption>Diff</figcaption>", html);
    }

    [Fact]
    public void Build_SizeMismatch_ShowsMismatchRow()
    {
        using var a = Fixtures.Solid(10, 10, SKColors.White);
        using var b = Fixtures.Solid(12, 10, SKColors.White);
        var png = DiffImageWriter.EncodePng(a);
        var html = HtmlReportWriter.Build("chart", png, png, null, new ImageComparer().Compare(a, b));

        Assert.Contains("<td>mismatch</td>", html);
    }

    [Fact]
    public void Build_EscapesNameInTitleAndHeading()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("a\"&<b>", expectedPng, actualPng, null, result);

        Assert.Contains("<title>Visual diff: a&quot;&amp;&lt;b&gt;</title>", html);
        Assert.Contains("<h1>a&quot;&amp;&lt;b&gt; - ", html);
        Assert.DoesNotContain("<b>", html);
    }

    [Fact]
    public void Build_IsSelfContained()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, actualPng, result);

        Assert.DoesNotContain("http://", html);
        Assert.DoesNotContain("https://", html);
    }

    [Fact]
    public void Build_EmptyName_Throws()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);

        Assert.Throws<ArgumentException>(() => HtmlReportWriter.Build(string.Empty, expectedPng, actualPng, null, result));
    }

    [Theory]
    [InlineData("expected")]
    [InlineData("actual")]
    [InlineData("result")]
    public void Build_NullArguments_Throw(string which)
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var e = which == "expected" ? null! : expectedPng;
        var a = which == "actual" ? null! : actualPng;
        var r = which == "result" ? null! : result;

        Assert.Throws<ArgumentNullException>(() => HtmlReportWriter.Build("chart", e, a, null, r));
    }

    [Fact]
    public void Write_SavesUtf8_WithNonAsciiName()
    {
        const string name = "Диаграмма-é";
        var dir = Path.Combine(Path.GetTempPath(), "svr-report-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = SinglePixelDifference(out var expectedPng, out var actualPng);
            var path = Path.Combine(dir, "report.html");

            HtmlReportWriter.Write(path, name, expectedPng, actualPng, null, result);

            var text = File.ReadAllText(path, Encoding.UTF8);
            Assert.Contains("charset=\"utf-8\"", text);
            // HtmlEncode writes non-ASCII as numeric entities, so compare the decoded text.
            Assert.Contains(name, WebUtility.HtmlDecode(text));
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
    public void Build_EmbeddedImage_RoundTrips()
    {
        var result = SinglePixelDifference(out var expectedPng, out var actualPng);
        var html = HtmlReportWriter.Build("chart", expectedPng, actualPng, null, result);

        var match = Regex.Match(html, "data:image/png;base64,([A-Za-z0-9+/=]+)");
        Assert.True(match.Success);
        Assert.Equal(expectedPng, Convert.FromBase64String(match.Groups[1].Value));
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

    private static int CountDataUris(string html) =>
        html.Split(DataUriPrefix).Length - 1;

    private static string WithCulture(string name, Func<string> f)
    {
        var culture = CultureInfo.GetCultureInfo(name);
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            return f();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}
