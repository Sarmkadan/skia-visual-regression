using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Outcome of comparing an expected and an actual image.
/// </summary>
public sealed class DiffResult
{
    internal DiffResult(
        int width,
        int height,
        bool sizeMismatch,
        int differentPixels,
        int antiAliasedPixels,
        int shiftedPixels,
        int ignoredPixels,
        double? ssim,
        IReadOnlyList<SKRectI> boundingBoxes,
        PixelKind[] mask,
        bool passed)
    {
        Width = width;
        Height = height;
        SizeMismatch = sizeMismatch;
        DifferentPixels = differentPixels;
        AntiAliasedPixels = antiAliasedPixels;
        ShiftedPixels = shiftedPixels;
        IgnoredPixels = ignoredPixels;
        Ssim = ssim;
        BoundingBoxes = boundingBoxes;
        Mask = mask;
        Passed = passed;
    }

    /// <summary>Gets the width of the compared area.</summary>
    public int Width { get; }

    /// <summary>Gets the height of the compared area.</summary>
    public int Height { get; }

    /// <summary>Gets a value indicating whether the two images have different dimensions.</summary>
    public bool SizeMismatch { get; }

    /// <summary>Gets the number of pixels counted as different.</summary>
    public int DifferentPixels { get; }

    /// <summary>Gets the number of differing pixels classified as anti-aliasing.</summary>
    public int AntiAliasedPixels { get; }

    /// <summary>Gets the number of differing pixels tolerated by the shift tolerance.</summary>
    public int ShiftedPixels { get; }

    /// <summary>Gets the number of pixels inside ignored regions.</summary>
    public int IgnoredPixels { get; }

    /// <summary>Gets the number of pixels that took part in the comparison.</summary>
    public int ComparedPixels => (Width * Height) - IgnoredPixels;

    /// <summary>Gets the fraction of compared pixels that differ. Size mismatches report 1.</summary>
    public double MismatchRatio => SizeMismatch ? 1.0 : ComparedPixels == 0 ? 0.0 : (double)DifferentPixels / ComparedPixels;

    /// <summary>Gets the mean SSIM score on luminance, or <c>null</c> when not computed.</summary>
    public double? Ssim { get; }

    /// <summary>Gets bounding boxes enclosing clusters of differing pixels.</summary>
    public IReadOnlyList<SKRectI> BoundingBoxes { get; }

    /// <summary>Gets a value indicating whether the comparison satisfied the configured options.</summary>
    public bool Passed { get; }

    internal PixelKind[] Mask { get; }

    /// <summary>
    /// Gets the classification of the pixel at the given coordinates.
    /// </summary>
    public PixelKind KindAt(int x, int y)
    {
        if (SizeMismatch)
        {
            return PixelKind.Different;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return Mask[(y * Width) + x];
    }

    /// <summary>
    /// Builds a short, human readable summary of the result.
    /// </summary>
    public string Describe()
    {
        if (SizeMismatch)
        {
            return $"Size mismatch (compared area {Width}x{Height}).";
        }

        var ssim = Ssim is { } s ? s.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) : "n/a";
        var ratio = (MismatchRatio * 100).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        return $"{DifferentPixels} different pixels ({ratio}%), {AntiAliasedPixels} anti-aliased, {ShiftedPixels} shifted, " +
               $"{IgnoredPixels} ignored, SSIM {ssim}, {BoundingBoxes.Count} region(s).";
    }
}
