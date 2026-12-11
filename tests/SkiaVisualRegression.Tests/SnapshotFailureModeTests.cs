using SkiaSharp;

namespace SkiaVisualRegression.Tests;

[Collection("serial")]
public sealed class SnapshotFailureModeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-failmode-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    public SnapshotFailureModeTests() => SnapshotNameRegistry.Reset();

    private SnapshotSettings Settings(bool approve = false) => new() { Directory = _dir, AutoApprove = approve };

    [Fact]
    public void Mismatch_WriteReportFalse_WritesOnlyReceived()
    {
        using var good = Fixtures.Chart(20);
        using var bad = Fixtures.Chart(20, 12);
        SkiaSnapshot.Verify(good, "no-report", Settings(approve: true));

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(bad, "no-report", new SnapshotSettings { Directory = _dir, WriteReport = false }));

        var store = new GoldenStore(_dir);
        Assert.True(File.Exists(ex.ReceivedPath));
        Assert.False(File.Exists(store.DiffPath("no-report")));
        Assert.False(File.Exists(store.ReportPath("no-report")));
        Assert.Null(ex.ReportPath);
        Assert.NotNull(ex.Result);
        Assert.False(ex.Result.Passed);
    }

    [Fact]
    public void Mismatch_Message_ContainsNameDescribeAndPaths()
    {
        using var good = Fixtures.Chart(21);
        using var bad = Fixtures.Chart(21, 12);
        SkiaSnapshot.Verify(good, "message", Settings(approve: true));

        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "message", Settings()));

        Assert.Contains("does not match", ex.Message);
        Assert.Contains(ex.Result!.Describe(), ex.Message);
        Assert.Contains(ex.ReceivedPath!, ex.Message);
    }

    [Fact]
    public void FirstRun_Message_MentionsApproveEnvironmentVariable()
    {
        using var bmp = Fixtures.Chart(22);

        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "first-msg", Settings()));

        var verifiedPath = new GoldenStore(_dir).VerifiedPath("first-msg");
        Assert.Contains("SKIA_SNAPSHOT_APPROVE=1", ex.Message);
        Assert.Contains(verifiedPath, ex.Message);
    }

    [Fact]
    public void CorruptVerifiedFile_ThrowsSnapshotMismatch_NamingPath()
    {
        using var bmp = Fixtures.Chart(23);
        var store = new GoldenStore(_dir);
        store.WriteVerified("corrupt", [0, 1, 2, 3]);

        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, "corrupt", Settings()));

        Assert.Equal("corrupt", ex.SnapshotName);
        Assert.Contains(store.VerifiedPath("corrupt"), ex.Message);
        Assert.Contains("corrupt or truncated", ex.Message);
        Assert.True(File.Exists(ex.ReceivedPath));
    }

    [Fact]
    public void NullOptions_UsesTolerantPreset()
    {
        using var original = Fixtures.Chart(24);
        using var nudged = Fixtures.Chart(24);
        // One pixel in the white background moves by a tiny colour delta: below the Tolerant threshold, above Strict.
        nudged.SetPixel(0, 0, new SKColor(250, 250, 250));
        SkiaSnapshot.Verify(original, "tolerant-default", Settings(approve: true));

        var tolerant = SkiaSnapshot.Verify(nudged, "tolerant-default", new SnapshotSettings { Directory = _dir });
        Assert.NotNull(tolerant);
        Assert.True(tolerant.Passed);

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(nudged, "tolerant-default", new SnapshotSettings { Directory = _dir, Options = ComparisonOptions.Strict() }));
        Assert.False(ex.Result!.Passed);
    }

    [Fact]
    public void WhitespaceName_ThrowsArgumentException()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        Assert.ThrowsAny<ArgumentException>(() => SkiaSnapshot.Verify(bmp, "   ", Settings()));
    }

    [Fact]
    public void NullBitmap_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => SkiaSnapshot.Verify((SKBitmap)null!, "null-bitmap", Settings()));
    }

    [Fact]
    public void ExceptionProperties_SnapshotNameMatches()
    {
        using var good = Fixtures.Chart(25);
        using var bad = Fixtures.Chart(25, 12);
        SkiaSnapshot.Verify(good, "props", Settings(approve: true));

        var mismatch = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "props", Settings()));
        Assert.Equal("props", mismatch.SnapshotName);
        Assert.EndsWith("props.received.png", mismatch.ReceivedPath);

        var firstRun = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bad, "props-new", Settings()));
        Assert.Equal("props-new", firstRun.SnapshotName);
        Assert.Null(firstRun.Result);
        Assert.Null(firstRun.ReportPath);
    }

    [Fact]
    public void AutoApprove_FirstRun_ReturnsNull_AndWritesVerified()
    {
        using var bmp = Fixtures.Chart(26);

        var result = SkiaSnapshot.Verify(bmp, "auto-first", Settings(approve: true));

        var store = new GoldenStore(_dir);
        Assert.Null(result);
        Assert.True(store.HasVerified("auto-first"));
        Assert.False(File.Exists(store.ReceivedPath("auto-first")));
    }

    [Fact]
    public void AutoApprove_Mismatch_ReturnsFailedResult_AndLeavesNoArtifacts()
    {
        using var v1 = Fixtures.Chart(27);
        using var v2 = Fixtures.Chart(27, 12);
        SkiaSnapshot.Verify(v1, "auto-mismatch", Settings(approve: true));

        var result = SkiaSnapshot.Verify(v2, "auto-mismatch", Settings(approve: true));

        var store = new GoldenStore(_dir);
        Assert.NotNull(result);
        Assert.False(result.Passed);
        Assert.False(File.Exists(store.ReceivedPath("auto-mismatch")));
        Assert.False(File.Exists(store.DiffPath("auto-mismatch")));
        Assert.False(File.Exists(store.ReportPath("auto-mismatch")));
    }
}
