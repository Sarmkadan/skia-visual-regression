using System.Collections.Concurrent;

namespace SkiaVisualRegression;

/// <summary>
/// Process-wide record of which snapshot name owns each golden file. <see cref="GoldenStore.Sanitize"/> is lossy
/// (for example <c>a:b</c> and <c>a_b</c> both map to <c>a_b</c>), so two distinct names could otherwise silently
/// share one verified image.
/// </summary>
internal static class SnapshotNameRegistry
{
    private static readonly StringComparer KeyComparer = OperatingSystem.IsLinux()
        ? StringComparer.Ordinal
        : StringComparer.OrdinalIgnoreCase;

    private static readonly ConcurrentDictionary<string, string> Claims = new(KeyComparer);

    /// <summary>
    /// Records that <paramref name="name"/> owns the golden file it maps to in <paramref name="store"/>.
    /// Repeating the same name is allowed; a different name for the same file throws.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Another snapshot name has already claimed the same file in the same directory.
    /// </exception>
    internal static void Claim(GoldenStore store, string name)
    {
        var stem = GoldenStore.Sanitize(name);
        var key = Path.Combine(store.Directory, stem);
        var owner = Claims.GetOrAdd(key, name);
        if (!string.Equals(owner, name, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Snapshot names '{owner}' and '{name}' map to the same file '{stem}' in {store.Directory}; use distinct names.");
        }
    }

    /// <summary>
    /// Forgets all recorded claims. Intended for tests only.
    /// </summary>
    internal static void Reset() => Claims.Clear();
}
