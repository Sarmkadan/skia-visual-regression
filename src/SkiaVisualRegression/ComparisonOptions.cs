using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Controls how two images are compared and when a comparison is considered a pass.
/// </summary>
public sealed class ComparisonOptions
{
    /// <summary>
    /// Gets or sets the per-pixel colour sensitivity in the range 0..1 (pixelmatch semantics).
    /// Smaller values make the comparison more sensitive. Default is 0.1.
    /// </summary>
    public double Threshold { get; set; } = 0.1;

    /// <summary>
    /// Gets or sets a value indicating whether anti-aliased pixels are detected and excluded from the mismatch count.
    /// </summary>
    public bool DetectAntiAliasing { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum fraction (0..1) of compared pixels that may differ while still passing.
    /// </summary>
    public double MaxMismatchRatio { get; set; }

    /// <summary>
    /// Gets or sets the minimum SSIM score (0..1) required to pass. <c>null</c> disables the SSIM gate.
    /// </summary>
    public double? MinSsim { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the SSIM score is computed. Enabled automatically when <see cref="MinSsim"/> is set.
    /// </summary>
    public bool ComputeSsim { get; set; } = true;

    /// <summary>
    /// Gets or sets the radius, in pixels, within which a differing pixel may find an equal pixel in the other
    /// image and be tolerated. Absorbs sub-pixel glyph shifts between font rasterisers. 0 disables it.
    /// </summary>
    public int ShiftTolerance { get; set; }

    /// <summary>
    /// Gets or sets the maximum gap, in pixels, between differing areas that are merged into one bounding box.
    /// </summary>
    public int ClusterDistance { get; set; } = 4;

    /// <summary>
    /// Gets the regions excluded from comparison (timestamps, random ids, animated content).
    /// </summary>
    public IList<SKRectI> IgnoreRegions { get; } = new List<SKRectI>();

    /// <summary>
    /// Adds an ignored region and returns this instance for chaining.
    /// </summary>
    public ComparisonOptions Ignore(SKRectI region)
    {
        IgnoreRegions.Add(region);
        return this;
    }

    /// <summary>
    /// Creates strict options: any differing pixel fails the comparison.
    /// </summary>
    public static ComparisonOptions Strict() => new() { Threshold = 0.0, DetectAntiAliasing = false };

    /// <summary>
    /// Creates tolerant options tuned for cross-platform font rasterisation differences:
    /// higher colour threshold, anti-alias detection, 1 px shift tolerance, a small mismatch budget and an SSIM gate.
    /// </summary>
    public static ComparisonOptions Tolerant() => new()
    {
        Threshold = 0.2,
        DetectAntiAliasing = true,
        ShiftTolerance = 1,
        MaxMismatchRatio = 0.005,
        MinSsim = 0.95,
    };

    internal void Validate()
    {
        if (Threshold is < 0 or > 1 || double.IsNaN(Threshold))
        {
            throw new ArgumentOutOfRangeException(nameof(Threshold), Threshold, "Threshold must be between 0 and 1.");
        }

        if (MaxMismatchRatio is < 0 or > 1 || double.IsNaN(MaxMismatchRatio))
        {
            throw new ArgumentOutOfRangeException(nameof(MaxMismatchRatio), MaxMismatchRatio, "MaxMismatchRatio must be between 0 and 1.");
        }

        if (MinSsim is { } s && (s < -1 || s > 1 || double.IsNaN(s)))
        {
            throw new ArgumentOutOfRangeException(nameof(MinSsim), MinSsim, "MinSsim must be between -1 and 1.");
        }

        if (ShiftTolerance is < 0 or > 8)
        {
            throw new ArgumentOutOfRangeException(nameof(ShiftTolerance), ShiftTolerance, "ShiftTolerance must be between 0 and 8.");
        }

        if (ClusterDistance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ClusterDistance), ClusterDistance, "ClusterDistance must not be negative.");
        }
    }
}
