namespace SkiaVisualRegression;

/// <summary>
/// Settings for <see cref="SkiaSnapshot"/>.
/// </summary>
public sealed class SnapshotSettings
{
    /// <summary>Environment variable that, when set to <c>1</c> or <c>true</c>, auto-approves received snapshots.</summary>
    public const string ApproveEnvironmentVariable = "SKIA_SNAPSHOT_APPROVE";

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

        var env = Environment.GetEnvironmentVariable(ApproveEnvironmentVariable);
        return env is not null && (env == "1" || env.Equals("true", StringComparison.OrdinalIgnoreCase));
    }
}
