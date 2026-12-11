namespace SkiaVisualRegression;

internal static class OutputPaths
{
    /// <summary>
    /// Resolves <paramref name="path"/> to a full path and creates its parent directory chain if missing.
    /// Throws <see cref="ArgumentException"/> for null, empty or whitespace-only paths.
    /// </summary>
    internal static string PrepareOutputPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return full;
    }
}
