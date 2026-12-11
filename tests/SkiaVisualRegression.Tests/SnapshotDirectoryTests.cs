using SkiaSharp;

namespace SkiaVisualRegression.Tests;

[Collection("serial")]
public sealed class SnapshotDirectoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-dir-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    public SnapshotDirectoryTests() => SnapshotNameRegistry.Reset();

    [Fact]
    public void EmptyCallerFilePath_FallsBackToBaseDirectory()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var name = "basedir-" + Guid.NewGuid().ToString("N");
        var fallbackFolder = Path.Combine(AppContext.BaseDirectory, "__snapshots__");
        var ex = Assert.Throws<SnapshotMismatchException>(() => SkiaSnapshot.Verify(bmp, name, null, callerFilePath: ""));
        try
        {
            Assert.NotNull(ex.ReceivedPath);
            Assert.StartsWith(fallbackFolder, ex.ReceivedPath);
        }
        finally
        {
            if (ex.ReceivedPath is not null && File.Exists(ex.ReceivedPath))
            {
                File.Delete(ex.ReceivedPath);
            }

            if (Directory.Exists(fallbackFolder) && !Directory.EnumerateFileSystemEntries(fallbackFolder).Any())
            {
                Directory.Delete(fallbackFolder);
            }
        }
    }

    [Fact]
    public void ExplicitDirectory_WinsOverCallerFilePath()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var explicitDir = Path.Combine(_dir, "A");
        var callerDir = Path.Combine(_dir, "B");
        Directory.CreateDirectory(callerDir);
        var fakeCaller = Path.Combine(callerDir, "MyTests.cs");

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(bmp, "explicit", new SnapshotSettings { Directory = explicitDir }, fakeCaller));

        Assert.Equal(Path.Combine(explicitDir, "explicit.received.png"), ex.ReceivedPath);
        Assert.False(Directory.Exists(Path.Combine(callerDir, "__snapshots__")));
    }

    [Fact]
    public void WhitespaceDirectory_IgnoredInFavourOfCaller()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var callerDir = Path.Combine(_dir, "src");
        Directory.CreateDirectory(callerDir);
        var fakeCaller = Path.Combine(callerDir, "MyTests.cs");

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(bmp, "whitespace", new SnapshotSettings { Directory = "   " }, fakeCaller));

        Assert.Equal(Path.Combine(callerDir, "__snapshots__", "whitespace.received.png"), ex.ReceivedPath);
    }

    [Fact]
    public void CallerFilePath_WithoutDirectoryPart_ThrowsCannotLocateDirectory()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            SkiaSnapshot.Verify(bmp, "bare-caller", null, callerFilePath: "Test.cs"));

        Assert.Contains("Cannot locate the snapshot directory", ex.Message);
    }

    [Fact]
    public void DirectoryIsCreatedLazily()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var dir = Path.Combine(_dir, "lazy", "__snapshots__");
        Assert.False(Directory.Exists(dir));

        var ex = Assert.Throws<SnapshotMismatchException>(() =>
            SkiaSnapshot.Verify(bmp, "lazy", new SnapshotSettings { Directory = dir }));

        Assert.True(Directory.Exists(dir));
        Assert.True(File.Exists(ex.ReceivedPath));
    }
}

[Collection("cwd")]
public sealed class SnapshotCurrentDirectoryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-cwd-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    public SnapshotCurrentDirectoryTests() => SnapshotNameRegistry.Reset();

    [Fact]
    public void RelativeDirectory_ResolvesAgainstCurrentDirectory()
    {
        using var bmp = Fixtures.Solid(4, 4, SKColors.White);
        var previous = Environment.CurrentDirectory;
        Directory.CreateDirectory(_dir);
        Environment.CurrentDirectory = _dir;
        try
        {
            var ex = Assert.Throws<SnapshotMismatchException>(() =>
                SkiaSnapshot.Verify(bmp, "relative", new SnapshotSettings { Directory = "rel/snaps" }, callerFilePath: ""));

            Assert.Equal(Path.Combine(_dir, "rel", "snaps", "relative.received.png"), ex.ReceivedPath);
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }
    }
}
