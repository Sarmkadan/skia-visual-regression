using SkiaSharp;

namespace SkiaVisualRegression.Tests;

[Collection("serial")]
public sealed class SnapshotTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    public SnapshotTests() => SnapshotNameRegistry.Reset();

    private SnapshotSettings Settings(bool approve = false) => new() { Directory = _dir, AutoApprove = approve };

    [Fact]
    public void FirstRun_WritesReceived_AndThrows()
    {
        using var bmp = Fixtures.Chart(1);
        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "first", Settings()));
        Assert.Null(ex.Result);
        Assert.True(File.Exists(ex.ReceivedPath));
        Assert.EndsWith("first.received.png", ex.ReceivedPath);
    }

    [Fact]
    public void ApproveWorkflow_ReceivedBecomesVerified_ThenPasses()
    {
        using var bmp = Fixtures.Chart(2);
        Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "chart", Settings()));
        var store = new GoldenStore(_dir);
        Assert.Equal(["chart"], store.PendingNames());
        Assert.True(store.Approve("chart"));
        var result = SkiaSnapshot.Verify(bmp, "chart", Settings());
        Assert.NotNull(result);
        Assert.True(result.Passed);
        Assert.False(File.Exists(store.ReceivedPath("chart")));
    }

    [Fact]
    public void Mismatch_WritesReceivedDiffAndReport()
    {
        using var good = Fixtures.Chart(3);
        using var bad = Fixtures.Chart(3, 12);
        SkiaSnapshot.Verify(good, "bars", Settings(approve: true));
        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "bars", Settings()));
        var store = new GoldenStore(_dir);
        Assert.NotNull(ex.Result);
        Assert.False(ex.Result.Passed);
        Assert.True(File.Exists(store.ReceivedPath("bars")));
        Assert.True(File.Exists(store.DiffPath("bars")));
        Assert.Equal(store.ReportPath("bars"), ex.ReportPath);
        Assert.Contains("<html", File.ReadAllText(ex.ReportPath!));
    }

    [Fact]
    public void Pass_AfterMismatch_CleansStaleArtifacts()
    {
        using var good = Fixtures.Chart(4);
        using var bad = Fixtures.Chart(4, 12);
        SkiaSnapshot.Verify(good, "clean", Settings(approve: true));
        Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "clean", Settings()));
        SkiaSnapshot.Verify(good, "clean", Settings());
        var store = new GoldenStore(_dir);
        Assert.False(File.Exists(store.ReceivedPath("clean")));
        Assert.False(File.Exists(store.DiffPath("clean")));
        Assert.False(File.Exists(store.ReportPath("clean")));
    }

    [Fact]
    public void SizeMismatch_MessageNamesBothSizes()
    {
        using var expected = Fixtures.Solid(10, 10, SKColors.White);
        using var actual = Fixtures.Solid(12, 10, SKColors.White);
        SkiaSnapshot.Verify(expected, "size", Settings(approve: true));
        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(actual, "size", Settings()));
        Assert.Contains("expected 10x10", ex.Message);
        Assert.Contains("actual 12x10", ex.Message);
        Assert.True(ex.Result!.SizeMismatch);
    }

    [Fact]
    public void Mismatch_WithoutReport_RemovesStaleDiffAndReport()
    {
        using var good = Fixtures.Chart(3);
        using var bad = Fixtures.Chart(3, 12);
        SkiaSnapshot.Verify(good, "stale", Settings(approve: true));
        Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "stale", Settings()));
        var store = new GoldenStore(_dir);
        Assert.True(File.Exists(store.DiffPath("stale")));
        Assert.True(File.Exists(store.ReportPath("stale")));

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(bad, "stale", new SnapshotSettings { Directory = _dir, WriteReport = false }));
        Assert.Null(ex.ReportPath);
        Assert.True(File.Exists(ex.ReceivedPath));
        Assert.False(File.Exists(store.DiffPath("stale")));
        Assert.False(File.Exists(store.ReportPath("stale")));
    }

    [Fact]
    public void AutoApprove_OverwritesVerifiedOnMismatch()
    {
        using var v1 = Fixtures.Chart(5);
        using var v2 = Fixtures.Chart(5, 12);
        SkiaSnapshot.Verify(v1, "auto", Settings(approve: true));
        var r = SkiaSnapshot.Verify(v2, "auto", Settings(approve: true));
        Assert.False(r!.Passed);
        Assert.True(SkiaSnapshot.Verify(v2, "auto", Settings())!.Passed);
    }

    [Fact]
    public void Verify_Surface_UsesSnapshotPixels()
    {
        var info = new SKImageInfo(32, 32, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(SKColors.Teal);
        SkiaSnapshot.Verify(surface, "surface", Settings(approve: true));
        using var bmp = Fixtures.Solid(32, 32, SKColors.Teal);
        Assert.True(SkiaSnapshot.Verify(bmp, "surface", Settings())!.Passed);
    }

    [Fact]
    public void DefaultDirectory_IsNextToCallerFile()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        Directory.CreateDirectory(_dir);
        var fakeCaller = Path.Combine(_dir, "MyTests.cs");
        Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "x", null, fakeCaller));
        Assert.True(File.Exists(Path.Combine(_dir, "__snapshots__", "x.received.png")));
    }

    [Fact]
    public void MappedCallerPath_ThrowsHelpfulError()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var mappedCaller = "/_/src/Nope-" + Guid.NewGuid().ToString("N") + "/MyTests.cs";
        var previous = Environment.GetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, null);
            var ex = Assert.Throws<InvalidOperationException>(() => SkiaSnapshot.Verify(bmp, "x", null, mappedCaller));
            Assert.Contains(SnapshotSettings.DirectoryEnvironmentVariable, ex.Message);
            Assert.Contains(mappedCaller, ex.Message);
            Assert.False(Directory.Exists(Path.GetDirectoryName(mappedCaller)));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, previous);
        }
    }

    [Fact]
    public void EnvironmentDirectory_OverridesCallerPath()
    {
        var previous = Environment.GetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, Path.Combine(_dir, "envsnaps"));
            using var bmp = Fixtures.Solid(4, 4, SKColors.White);
            var mappedCaller = "/_/src/Nope-" + Guid.NewGuid().ToString("N") + "/MyTests.cs";
            Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "x", null, mappedCaller));
            Assert.True(File.Exists(Path.Combine(_dir, "envsnaps", "x.received.png")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, previous);
        }
    }

    [Fact]
    public void ExplicitDirectory_WinsOverEnvironment()
    {
        var previous = Environment.GetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, Path.Combine(_dir, "a"));
            using var bmp = Fixtures.Solid(4, 4, SKColors.White);
            var settings = new SnapshotSettings { Directory = Path.Combine(_dir, "b") };
            Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "x", settings));
            Assert.True(File.Exists(Path.Combine(_dir, "b", "x.received.png")));
            Assert.False(Directory.Exists(Path.Combine(_dir, "a")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable, previous);
        }
    }

    [Fact]
    public void Verify_SameNameTwice_DoesNotThrowCollision()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        SkiaSnapshot.Verify(bmp, "a:b", Settings(approve: true));
        var result = SkiaSnapshot.Verify(bmp, "a:b", Settings());
        Assert.True(result!.Passed);
    }

    [Fact]
    public void Verify_DifferentNamesSameStem_Throws()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        SkiaSnapshot.Verify(bmp, "a:b", Settings(approve: true));
        var ex = Assert.Throws<InvalidOperationException>(() => SkiaSnapshot.Verify(bmp, "a_b", Settings()));
        Assert.Contains("'a:b'", ex.Message);
        Assert.Contains("'a_b'", ex.Message);
    }

    [Fact]
    public void Verify_SameStemInDifferentDirectories_IsAllowed()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var first = new SnapshotSettings { Directory = Path.Combine(_dir, "one"), AutoApprove = true };
        var second = new SnapshotSettings { Directory = Path.Combine(_dir, "two"), AutoApprove = true };
        SkiaSnapshot.Verify(bmp, "a:b", first);
        SkiaSnapshot.Verify(bmp, "a_b", second);
        Assert.True(File.Exists(Path.Combine(_dir, "one", "a_b.verified.png")));
        Assert.True(File.Exists(Path.Combine(_dir, "two", "a_b.verified.png")));
    }

    [Fact]
    public void Store_ApproveWithoutReceived_ReturnsFalse()
    {
        Assert.False(new GoldenStore(_dir).Approve("missing"));
        Assert.Empty(new GoldenStore(_dir).PendingNames());
    }

    [Fact]
    public void Store_ApproveAll_PromotesEverything()
    {
        var store = new GoldenStore(_dir);
        store.WriteReceived("a", [1]);
        store.WriteReceived("b", [2]);
        Assert.Equal(["a", "b"], store.ApproveAll());
        Assert.True(store.HasVerified("a"));
        Assert.Equal([2], store.ReadVerified("b"));
    }

    [Theory]
    [InlineData("Charts/Revenue", "Charts.Revenue")]
    [InlineData("../../etc/passwd", "etc.passwd")]
    [InlineData("a:b*c?", "a_b_c_")]
    [InlineData("  spaced  ", "spaced")]
    public void Sanitize_ProducesSafeStems(string input, string expected)
    {
        Assert.Equal(expected, GoldenStore.Sanitize(input));
    }

    [Fact]
    public void Store_PathsStayInsideDirectory()
    {
        var store = new GoldenStore(_dir);
        var path = Path.GetFullPath(store.VerifiedPath("../../escape"));
        Assert.StartsWith(store.Directory, path);
    }

    [Fact]
    public void Verify_TruncatedVerifiedPng_ThrowsSnapshotMismatch()
    {
        using var bmp = Fixtures.Chart(6);
        var png = DiffImageWriter.EncodePng(bmp);
        var store = new GoldenStore(_dir);
        // Cut inside the IHDR chunk: the header is unreadable, so the decoder yields no bitmap.
        store.WriteVerified("truncated", png[..20]);

        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "truncated", Settings()));
        Assert.Equal("truncated", ex.SnapshotName);
        Assert.Contains("corrupt or truncated", ex.Message);
        Assert.True(File.Exists(ex.ReceivedPath));
    }

    [Fact]
    public void WriteReceived_ConcurrentSameName_LeavesDecodableFile()
    {
        var store = new GoldenStore(_dir);

        Parallel.For(0, 32, i =>
        {
            using var bmp = Fixtures.Chart(i);
            store.WriteReceived("shared", DiffImageWriter.EncodePng(bmp));
        });

        using var decoded = PixelBuffer.TryDecode(File.ReadAllBytes(store.ReceivedPath("shared")));
        Assert.NotNull(decoded);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("1 ", true)]
    [InlineData(" TRUE\t", true)]
    [InlineData("Yes", true)]
    [InlineData("on", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("false", false)]
    [InlineData("2", false)]
    [InlineData(null, false)]
    public void ParseApproveFlag_AcceptsTruthyValues(string? value, bool expected)
    {
        Assert.Equal(expected, SnapshotSettings.ParseApproveFlag(value));
    }

    [Fact]
    public void EnvironmentVariable_ApprovesMissingSnapshot()
    {
        var previous = Environment.GetEnvironmentVariable(SnapshotSettings.ApproveEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.ApproveEnvironmentVariable, "1 ");
            using var bmp = Fixtures.Chart(7);
            Assert.Null(SkiaSnapshot.Verify(bmp, "env", new SnapshotSettings { Directory = _dir }));
            Assert.True(new GoldenStore(_dir).HasVerified("env"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SnapshotSettings.ApproveEnvironmentVariable, previous);
        }
    }
}
