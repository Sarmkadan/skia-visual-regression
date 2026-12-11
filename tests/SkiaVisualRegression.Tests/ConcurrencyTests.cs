using System.Collections.Concurrent;
using System.Net;
using SkiaSharp;

namespace SkiaVisualRegression.Tests;

// Shares the "serial" collection with SnapshotTests, which mutates SKIA_SNAPSHOT_APPROVE; without this, an
// auto-approve window opened there would make the mismatch assertions here pass or fail at random.
[Collection("serial")]
public sealed class ConcurrencyTests : IDisposable
{
    private const int Count = 32;
    private const int Parallelism = 8;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "svr-concurrency-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }

    private static string NameFor(int i) => $"parallel-{i:D2}";

    private SnapshotSettings Settings(bool approve = false) => new() { Directory = _dir, AutoApprove = approve };

    private sealed record Outcome(int Index, DiffResult? Result, SnapshotMismatchException? Mismatch, Exception? Unexpected);

    private static List<Outcome> VerifyAll(Func<int, SKBitmap> bitmapFor, Func<int, SnapshotSettings> settingsFor)
    {
        var outcomes = new ConcurrentBag<Outcome>();
        Parallel.For(0, Count, new ParallelOptions { MaxDegreeOfParallelism = Parallelism }, i =>
        {
            using var bitmap = bitmapFor(i);
            try
            {
                outcomes.Add(new Outcome(i, SkiaSnapshot.Verify(bitmap, NameFor(i), settingsFor(i)), null, null));
            }
            catch (SnapshotMismatchException ex)
            {
                outcomes.Add(new Outcome(i, null, ex, null));
            }
            catch (Exception ex)
            {
                outcomes.Add(new Outcome(i, null, null, ex));
            }
        });
        return outcomes.OrderBy(o => o.Index).ToList();
    }

    [Fact]
    public void Verify_32DistinctNames_InParallel_EachWritesOwnReceived()
    {
        var outcomes = VerifyAll(i => Fixtures.Chart(i), _ => Settings());

        Assert.DoesNotContain(outcomes, o => o.Unexpected is not null);
        Assert.Equal(Count, outcomes.Count(o => o.Mismatch is not null));

        var store = new GoldenStore(_dir);
        Assert.Equal(Count, Directory.GetFiles(_dir, "*.received.png").Length);
        for (var i = 0; i < Count; i++)
        {
            var encoded = File.ReadAllBytes(store.ReceivedPath(NameFor(i)));
            using var actual = PixelBuffer.TryDecode(encoded);
            Assert.NotNull(actual);
            using var expected = Fixtures.Chart(i);
            Assert.True(new ImageComparer(ComparisonOptions.Strict()).Compare(expected, actual).Passed, $"index {i}");
        }
    }

    [Fact]
    public void ApproveAll_ThenVerify_InParallel_AllPass()
    {
        var first = VerifyAll(i => Fixtures.Chart(i), _ => Settings());
        Assert.Equal(Count, first.Count(o => o.Mismatch is not null));

        var store = new GoldenStore(_dir);
        Assert.Equal(Count, store.ApproveAll().Count);

        var outcomes = VerifyAll(i => Fixtures.Chart(i), _ => Settings());

        Assert.DoesNotContain(outcomes, o => o.Unexpected is not null);
        Assert.All(outcomes, o => Assert.True(o.Result?.Passed));
        Assert.Equal(Count, Directory.GetFiles(_dir, "*.verified.png").Length);
        Assert.Empty(Directory.GetFiles(_dir, "*.received.png"));
        Assert.Empty(Directory.GetFiles(_dir, "*.diff.png"));
        Assert.Empty(Directory.GetFiles(_dir, "*.report.html"));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void Mismatch_InParallel_EachGetsOwnDiffAndReport()
    {
        var store = new GoldenStore(_dir);
        for (var i = 0; i < Count; i++)
        {
            using var verified = Fixtures.Chart(i);
            SkiaSnapshot.Verify(verified, NameFor(i), Settings(approve: true));
        }

        var outcomes = VerifyAll(i => Fixtures.Chart(i + 100), _ => Settings());

        Assert.DoesNotContain(outcomes, o => o.Unexpected is not null);
        Assert.Equal(Count, outcomes.Count(o => o.Mismatch is not null));
        foreach (var outcome in outcomes)
        {
            var name = NameFor(outcome.Index);
            var ex = outcome.Mismatch!;
            Assert.NotNull(ex.Result);
            Assert.False(ex.Result.Passed);
            Assert.Equal(store.ReceivedPath(name), ex.ReceivedPath);
            Assert.Equal(store.ReportPath(name), ex.ReportPath);
            Assert.True(File.Exists(ex.ReportPath));
            Assert.Contains(WebUtility.HtmlEncode(name), File.ReadAllText(ex.ReportPath));
        }
    }

    [Fact]
    public void SharedComparisonOptionsInstance_IsSafeAcrossThreads()
    {
        var options = ComparisonOptions.Tolerant();
        var shared = new SnapshotSettings { Directory = _dir, Options = options };
        for (var i = 0; i < Count; i++)
        {
            using var verified = Fixtures.Chart(i);
            SkiaSnapshot.Verify(verified, NameFor(i), Settings(approve: true));
        }

        var outcomes = VerifyAll(i => Fixtures.Chart(i), _ => shared);

        Assert.DoesNotContain(outcomes, o => o.Unexpected is not null);
        Assert.DoesNotContain(outcomes, o => o.Mismatch is not null);
        Assert.All(outcomes, o => Assert.True(o.Result?.Passed));
        Assert.Same(options, shared.Options);
        Assert.Equal(ComparisonOptions.Tolerant().Threshold, options.Threshold);
    }

    [Fact]
    public void AutoApproveEnvVar_NotLeaked()
    {
        var before = Environment.GetEnvironmentVariable(SnapshotSettings.ApproveEnvironmentVariable);

        var outcomes = VerifyAll(i => Fixtures.Chart(i), _ => Settings());

        Assert.DoesNotContain(outcomes, o => o.Unexpected is not null);
        Assert.Equal(before, Environment.GetEnvironmentVariable(SnapshotSettings.ApproveEnvironmentVariable));
    }
}
