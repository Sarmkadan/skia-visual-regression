namespace SkiaVisualRegression.Tests;

public sealed class GoldenStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-store-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    [Fact]
    public void Constructor_RelativePath_BecomesAbsolute()
    {
        var store = new GoldenStore("rel/snaps");
        Assert.True(Path.IsPathRooted(store.Directory));
        Assert.EndsWith(Path.Combine("rel", "snaps"), store.Directory);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Blank_Throws(string directory)
    {
        Assert.Throws<ArgumentException>(() => new GoldenStore(directory));
    }

    [Fact]
    public void Write_CreatesDirectoryLazily()
    {
        var store = new GoldenStore(_dir);
        Assert.False(Directory.Exists(store.Directory));

        var path = store.WriteReceived("lazy", [1, 2, 3]);

        Assert.True(Directory.Exists(store.Directory));
        Assert.Equal(store.ReceivedPath("lazy"), path);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void ReadVerified_Missing_ReturnsNull_AndHasVerifiedFalse()
    {
        var store = new GoldenStore(_dir);

        Assert.Null(store.ReadVerified("absent"));
        Assert.False(store.HasVerified("absent"));
    }

    [Fact]
    public void Approve_OverwritesExistingVerified()
    {
        var store = new GoldenStore(_dir);
        store.WriteVerified("a", [1]);
        store.WriteReceived("a", [2]);

        Assert.True(store.Approve("a"));

        Assert.Equal(new byte[] { 2 }, store.ReadVerified("a"));
        Assert.False(File.Exists(store.ReceivedPath("a")));
    }

    [Fact]
    public void Approve_RemovesDiffAndReport()
    {
        var store = new GoldenStore(_dir);
        store.WriteReceived("d", [1]);
        File.WriteAllBytes(store.DiffPath("d"), [9]);
        File.WriteAllText(store.ReportPath("d"), "<html></html>");

        Assert.True(store.Approve("d"));

        Assert.False(File.Exists(store.DiffPath("d")));
        Assert.False(File.Exists(store.ReportPath("d")));
    }

    [Fact]
    public void ClearArtifacts_KeepsVerified()
    {
        var store = new GoldenStore(_dir);
        store.WriteVerified("c", [1]);
        store.WriteReceived("c", [2]);
        File.WriteAllBytes(store.DiffPath("c"), [3]);
        File.WriteAllText(store.ReportPath("c"), "<html></html>");

        store.ClearArtifacts("c");

        Assert.True(File.Exists(store.VerifiedPath("c")));
        Assert.False(File.Exists(store.ReceivedPath("c")));
        Assert.False(File.Exists(store.DiffPath("c")));
        Assert.False(File.Exists(store.ReportPath("c")));

        store.ClearArtifacts("c");
        Assert.True(File.Exists(store.VerifiedPath("c")));
    }

    [Fact]
    public void PendingNames_IsOrdinalSorted_AndIgnoresOtherFiles()
    {
        var store = new GoldenStore(_dir);
        Directory.CreateDirectory(store.Directory);

        // On a case-insensitive file system "B" and "b" are the same file, so only one of them can be written there.
        var caseInsensitive = IsCaseInsensitive(store.Directory);
        var received = caseInsensitive ? new[] { "b", "a", "a10", "a2" } : new[] { "b", "B", "a", "a10", "a2" };
        var expected = caseInsensitive ? new[] { "a", "a10", "a2", "b" } : new[] { "B", "a", "a10", "a2", "b" };

        foreach (var name in received)
        {
            store.WriteReceived(name, [1]);
        }

        store.WriteVerified("z", [1]);
        File.WriteAllText(Path.Combine(store.Directory, "notes.txt"), "not a snapshot");

        Assert.Equal(expected, store.PendingNames());
    }

    [Fact]
    public void PendingNames_ReturnsSanitizedStem()
    {
        var store = new GoldenStore(_dir);
        store.WriteReceived("Charts/Revenue", [1]);

        Assert.Equal(["Charts.Revenue"], store.PendingNames());
        Assert.True(store.Approve("Charts.Revenue"));
        Assert.True(store.HasVerified("Charts/Revenue"));
        Assert.True(File.Exists(Path.Combine(store.Directory, "Charts.Revenue.verified.png")));
    }

    [Fact]
    public void ApproveAll_EmptyDirectory_ReturnsEmpty()
    {
        var store = new GoldenStore(_dir);

        Assert.Empty(store.ApproveAll());
    }

    [Fact]
    public void ApproveAll_LeavesNothingPending()
    {
        var store = new GoldenStore(_dir);
        store.WriteReceived("x", [1]);
        store.WriteReceived("y", [2]);

        var approved = store.ApproveAll();

        Assert.Equal(["x", "y"], approved);
        Assert.Empty(store.PendingNames());
        Assert.True(store.HasVerified("x"));
        Assert.True(store.HasVerified("y"));
    }

    [Fact]
    public void UnicodeName_RoundTrips()
    {
        const string name = "Диаграмма-é";
        var store = new GoldenStore(_dir);
        byte[] bytes = [7, 8, 9];

        store.WriteVerified(name, bytes);

        Assert.Equal(bytes, store.ReadVerified(name));
    }

    [Fact]
    public void NameWithDotsOnly_MapsToUnderscore()
    {
        var store = new GoldenStore(_dir);

        Assert.EndsWith("_.verified.png", store.VerifiedPath("..."));
    }

    [Fact]
    public void WriteReceived_NullBytes_ThrowsArgumentNull()
    {
        var store = new GoldenStore(_dir);

        Assert.Throws<ArgumentNullException>(() => store.WriteReceived("n", null!));
    }

    private static bool IsCaseInsensitive(string directory)
    {
        var probe = Path.Combine(directory, "CaseProbe.tmp");
        File.WriteAllBytes(probe, [0]);
        try
        {
            return File.Exists(Path.Combine(directory, "caseprobe.tmp"));
        }
        finally
        {
            File.Delete(probe);
        }
    }
}
