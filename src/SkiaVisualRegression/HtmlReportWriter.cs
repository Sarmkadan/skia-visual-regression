using System.Globalization;
using System.Net;
using System.Text;

namespace SkiaVisualRegression;

/// <summary>
/// Produces a self-contained side-by-side HTML report (expected / actual / diff) with embedded PNG images.
/// </summary>
public static class HtmlReportWriter
{
    /// <summary>
    /// Builds the report markup.
    /// </summary>
    public static string Build(string name, byte[] expectedPng, byte[] actualPng, byte[]? diffPng, DiffResult result)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(expectedPng);
        ArgumentNullException.ThrowIfNull(actualPng);
        ArgumentNullException.ThrowIfNull(result);

        var inv = CultureInfo.InvariantCulture;
        var title = WebUtility.HtmlEncode(name);
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n");
        sb.Append(inv, $"<title>Visual diff: {title}</title>\n");
        sb.Append("<style>body{font-family:system-ui,sans-serif;margin:24px;color:#222}")
          .Append(".row{display:flex;gap:16px;flex-wrap:wrap}figure{margin:0}")
          .Append("img{border:1px solid #ccc;image-rendering:pixelated;max-width:100%}")
          .Append("table{border-collapse:collapse;margin:16px 0}td,th{border:1px solid #ddd;padding:4px 10px;text-align:left}")
          .Append(".pass{color:#11793a}.fail{color:#b00020}</style>\n</head>\n<body>\n");
        var status = result.Passed ? "<span class=\"pass\">PASSED</span>" : "<span class=\"fail\">FAILED</span>";
        sb.Append(inv, $"<h1>{title} - {status}</h1>\n<table>\n");
        Row(sb, "Size", result.SizeMismatch ? "mismatch" : $"{result.Width}x{result.Height}");
        Row(sb, "Different pixels", result.DifferentPixels.ToString(inv));
        Row(sb, "Mismatch ratio", result.MismatchRatio.ToString("P3", inv));
        Row(sb, "SSIM", result.Ssim?.ToString("0.0000", inv) ?? "n/a");
        Row(sb, "Anti-aliased pixels", result.AntiAliasedPixels.ToString(inv));
        Row(sb, "Shifted pixels", result.ShiftedPixels.ToString(inv));
        Row(sb, "Ignored pixels", result.IgnoredPixels.ToString(inv));
        var boxes = string.Join(", ", result.BoundingBoxes.Select(b => $"[{b.Left},{b.Top} {b.Width}x{b.Height}]"));
        Row(sb, "Regions", boxes.Length == 0 ? "none" : boxes);
        sb.Append("</table>\n<div class=\"row\">\n");
        Figure(sb, "Expected (verified)", expectedPng);
        Figure(sb, "Actual (received)", actualPng);
        if (diffPng is not null)
        {
            Figure(sb, "Diff", diffPng);
        }

        sb.Append("</div>\n</body>\n</html>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Writes the report to <paramref name="path"/>.
    /// </summary>
    public static void Write(string path, string name, byte[] expectedPng, byte[] actualPng, byte[]? diffPng, DiffResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var html = Build(name, expectedPng, actualPng, diffPng, result);
        File.WriteAllText(OutputPaths.PrepareOutputPath(path), html, Encoding.UTF8);
    }

    private static void Row(StringBuilder sb, string key, string value) =>
        sb.Append("<tr><th>").Append(WebUtility.HtmlEncode(key)).Append("</th><td>")
          .Append(WebUtility.HtmlEncode(value)).Append("</td></tr>\n");

    private static void Figure(StringBuilder sb, string caption, byte[] png) =>
        sb.Append("<figure><figcaption>").Append(WebUtility.HtmlEncode(caption))
          .Append("</figcaption><img alt=\"").Append(WebUtility.HtmlEncode(caption))
          .Append("\" src=\"data:image/png;base64,").Append(Convert.ToBase64String(png)).Append("\"></figure>\n");
}
