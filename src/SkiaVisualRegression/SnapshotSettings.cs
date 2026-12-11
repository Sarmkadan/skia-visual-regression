namespace SkiaVisualRegression;

/// <summary>
/// Settings for <see cref="SkiaSnapshot"/>.
/// </summary>
public sealed class SnapshotSettings
{
    /// <summary>
    /// Environment variable that auto-approves received snapshots when set. Accepted values, compared case-insensitively
    /// after trimming whitespace: <c>1</c>, <c>true</c>, <c>yes</c>, <c>on</c>. Any other value, including empty, is ignored.
    /// </summary>
    public const string ApproveEnvironmentVariable = "SKIA_SNAPSHOT_APPROVE";

    /// <summary>
    /// Environment variable holding the snapshot directory itself, used when <see cref="Directory"/> is not set. Relative
    /// paths are resolved against the current working directory. Empty or whitespace values are ignored.
    /// </summary>
    public const string DirectoryEnvironmentVariable = "SKIA_SNAPSHOT_DIRECTORY";

    /// <summary>
    /// Gets or sets the snapshot directory. When <c>null</c>, a <c>__snapshots__</c> folder next to the calling test source file is used.
    /// </summary>
    public string? Directory { get; set; }

    /// <summary>Gets or sets the comparison options. Defaults to <see cref="ComparisonOptions.Tolerant"/>.</summary>
    public ComparisonOptions? Options { get; set; }

    /// <summary>Gets or sets a value indicating whether mismatches are approved automatically instead of failing.</summary>
    public bool AutoApprove { get; set; }

    /// <summary>Gets or sets a value indicating whether a diff PNG and HTML report are written on mismatch.</summary>
    public bool WriteReport { get; set; } = true;

    internal bool ShouldAutoApprove()
    {
        if (AutoApprove)
        {
            return true;
        }

        return AutoApprove || ParseApproveFlag(Environment.GetEnvironmentVariable(ApproveEnvironmentVariable));
    }

    internal static bool ParseApproveFlag(string? value)
    {
        if (value is null)
        {
            return false;
        }

        var trimmed = value.Trim();
        return trimmed.Equals("1", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("on", StringComparison.OrdinalIgnoreCase);
    }
}
