using System.Runtime.CompilerServices;
using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Golden-file snapshot assertions for SkiaSharp output. Framework-agnostic: failures throw
/// <see cref="SnapshotMismatchException"/>, which xUnit, NUnit and MSTest all report as a test failure.
/// </summary>
public static class SkiaSnapshot
{
    /// <summary>
    /// Verifies the current contents of <paramref name="surface"/> against the verified snapshot <paramref name="name"/>.
    /// </summary>
    public static DiffResult? Verify(SKSurface surface, string name, SnapshotSettings? settings = null, [CallerFilePath] string callerFilePath = "")
    {
        ArgumentNullException.ThrowIfNull(surface);
        using var image = surface.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        return Verify(bitmap, name, settings, callerFilePath);
    }

    /// <summary>
    /// Verifies <paramref name="bitmap"/> against the verified snapshot <paramref name="name"/>.
    /// Returns the comparison result, or <c>null</c> when a new snapshot was auto-approved.
    /// </summary>
    public static DiffResult? Verify(SKBitmap bitmap, string name, SnapshotSettings? settings = null, [CallerFilePath] string callerFilePath = "")
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        settings ??= new SnapshotSettings();
        var store = new GoldenStore(ResolveDirectory(settings, callerFilePath));
        SnapshotNameRegistry.Claim(store, name);
        var receivedPng = DiffImageWriter.EncodePng(bitmap);
        var verifiedPng = store.ReadVerified(name);

        if (verifiedPng is null)
        {
            if (settings.ShouldAutoApprove())
            {
                store.WriteVerified(name, receivedPng);
                store.ClearArtifacts(name);
                return null;
            }

            var path = store.WriteReceived(name, receivedPng);
            store.ClearReportArtifacts(name);
            throw new SnapshotMismatchException(
                $"No verified snapshot for '{name}'. Review {path} and rename it to {store.VerifiedPath(name)} " +
                $"(or rerun with {SnapshotSettings.ApproveEnvironmentVariable}=1).",
                name,
                null,
                path,
                null);
        }

        using var expected = PixelBuffer.TryDecode(verifiedPng);
        if (expected is null)
        {
            var corruptPath = store.WriteReceived(name, receivedPng);
            throw new SnapshotMismatchException(
                $"Verified snapshot '{store.VerifiedPath(name)}' is corrupt or truncated and cannot be decoded. " +
                $"Review {corruptPath} and rename it to {store.VerifiedPath(name)} to replace it.",
                name,
                null,
                corruptPath,
                null);
        }

        using var actual = PixelBuffer.TryDecode(receivedPng)
            ?? throw new InvalidOperationException("Received image could not be round-tripped through PNG.");
        var comparer = new ImageComparer(settings.Options ?? ComparisonOptions.Tolerant());
        var result = comparer.Compare(expected, actual);

        if (result.Passed)
        {
            store.ClearArtifacts(name);
            return result;
        }

        if (settings.ShouldAutoApprove())
        {
            store.WriteVerified(name, receivedPng);
            store.ClearArtifacts(name);
            return result;
        }

        var receivedPath = store.WriteReceived(name, receivedPng);
        string? reportPath = null;
        if (settings.WriteReport)
        {
            var diffPng = DiffImageWriter.RenderPng(expected, actual, result);
            File.WriteAllBytes(store.DiffPath(name), diffPng);
            reportPath = store.ReportPath(name);
            HtmlReportWriter.Write(reportPath, name, verifiedPng, receivedPng, diffPng, result);
        }
        else
        {
            store.ClearReportArtifacts(name);
        }

        var summary = result.SizeMismatch
            ? $"size mismatch, expected {expected.Width}x{expected.Height}, actual {actual.Width}x{actual.Height}."
            : result.Describe();

        throw new SnapshotMismatchException(
            $"Snapshot '{name}' does not match: {summary} Received: {receivedPath}" +
            (reportPath is null ? string.Empty : $" Report: {reportPath}"),
            name,
            result,
            receivedPath,
            reportPath);
    }

    private static string ResolveDirectory(SnapshotSettings settings, string callerFilePath)
    {
        if (!string.IsNullOrWhiteSpace(settings.Directory))
        {
            return settings.Directory;
        }

        var fromEnvironment = Environment.GetEnvironmentVariable(SnapshotSettings.DirectoryEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return Path.GetFullPath(fromEnvironment);
        }

        if (string.IsNullOrEmpty(callerFilePath))
        {
            return Path.Combine(AppContext.BaseDirectory, "__snapshots__");
        }

        var dir = Path.GetDirectoryName(callerFilePath);
        if (dir is not null && Directory.Exists(dir))
        {
            return Path.Combine(dir, "__snapshots__");
        }

        throw new InvalidOperationException(
            $"Cannot locate the snapshot directory: the source directory of the caller '{callerFilePath}' does not exist on this machine. " +
            "This is typical for deterministic builds (ContinuousIntegrationBuild, SourceLink PathMap) that rewrite caller paths. " +
            $"Set {nameof(SnapshotSettings)}.{nameof(SnapshotSettings.Directory)} or the {SnapshotSettings.DirectoryEnvironmentVariable} " +
            "environment variable to the committed snapshot folder.");
    }
}
