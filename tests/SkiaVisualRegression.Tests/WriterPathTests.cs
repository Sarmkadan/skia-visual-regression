using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class WriterPathTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "svr-writers-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void DiffWrite_CreatesNestedDirectories()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        var path = Path.Combine(_root, "a", "b", "diff.png");

        DiffImageWriter.Write(path, a, b, r);

        using var decoded = SKBitmap.Decode(path);
        Assert.Equal(20, decoded.Width);
        Assert.Equal(20, decoded.Height);
    }

    [Fact]
    public void ReportWrite_CreatesNestedDirectories()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        b.SetPixel(10, 10, SKColors.Black);
        var r = new ImageComparer().Compare(a, b);
        var png = DiffImageWriter.EncodePng(a);
        var path = Path.Combine(_root, "x", "y", "report.html");

        HtmlReportWriter.Write(path, "n", png, png, null, r);

        Assert.Contains("<html", File.ReadAllText(path));
    }

    [Fact]
    public void Write_WhitespacePath_Throws()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        var r = new ImageComparer().Compare(a, b);
        var png = DiffImageWriter.EncodePng(a);

        Assert.Throws<ArgumentException>(() => DiffImageWriter.Write("  ", a, b, r));
        Assert.Throws<ArgumentException>(() => HtmlReportWriter.Write("  ", "n", png, png, null, r));
    }

    [Fact]
    public void DiffWrite_NullResult_DoesNotCreateDirectory()
    {
        using var a = Fixtures.Solid(20, 20, SKColors.White);
        using var b = Fixtures.Solid(20, 20, SKColors.White);
        var path = Path.Combine(_root, "never", "diff.png");

        Assert.Throws<ArgumentNullException>(() => DiffImageWriter.Write(path, a, b, null!));

        Assert.False(Directory.Exists(Path.Combine(_root, "never")));
    }
}
