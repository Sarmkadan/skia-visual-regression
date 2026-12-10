using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Compares two images using a per-pixel YIQ delta with anti-alias detection, optional shift tolerance,
/// ignore regions and a luminance SSIM score.
/// </summary>
public sealed class ImageComparer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImageComparer"/> class.
    /// </summary>
    public ImageComparer(ComparisonOptions? options = null)
    {
        Options = options ?? new ComparisonOptions();
        Options.Validate();
    }

    /// <summary>Gets the options used by this comparer.</summary>
    public ComparisonOptions Options { get; }

    /// <summary>
    /// Compares <paramref name="expected"/> against <paramref name="actual"/>.
    /// </summary>
    public DiffResult Compare(SKBitmap expected, SKBitmap actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return Compare(PixelBuffer.FromBitmap(expected), PixelBuffer.FromBitmap(actual));
    }

    /// <summary>
    /// Compares two encoded images (PNG, JPEG, WebP ...).
    /// </summary>
    public DiffResult Compare(byte[] expectedEncoded, byte[] actualEncoded)
    {
        ArgumentNullException.ThrowIfNull(expectedEncoded);
        ArgumentNullException.ThrowIfNull(actualEncoded);
        using var e = PixelBuffer.TryDecode(expectedEncoded) ?? throw new ArgumentException("Expected image could not be decoded.", nameof(expectedEncoded));
        using var a = PixelBuffer.TryDecode(actualEncoded) ?? throw new ArgumentException("Actual image could not be decoded.", nameof(actualEncoded));
        return Compare(e, a);
    }

    internal DiffResult Compare(PixelBuffer a, PixelBuffer b)
    {
        Options.Validate();
        if (a.Width != b.Width || a.Height != b.Height)
        {
            int w = Math.Min(a.Width, b.Width), h = Math.Min(a.Height, b.Height);
            var box = new SKRectI(0, 0, Math.Max(a.Width, b.Width), Math.Max(a.Height, b.Height));
            return new DiffResult(w, h, true, w * h, 0, 0, 0, null, [box], new PixelKind[w * h], false);
        }

        int width = a.Width, height = a.Height;
        var mask = new PixelKind[width * height];
        var ignored = BuildIgnoreMask(width, height);
        var maxDelta = ColorMath.MaxDelta * Options.Threshold * Options.Threshold;
        int diff = 0, aa = 0, shifted = 0, ign = 0;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                if (ignored is not null && ignored[i])
                {
                    mask[i] = PixelKind.Ignored;
                    ign++;
                    continue;
                }

                var delta = Math.Abs(ColorMath.Delta(a, i, b, i, yOnly: false));
                if (delta <= maxDelta)
                {
                    continue;
                }

                if (Options.DetectAntiAliasing &&
                    (AntiAliasDetector.IsAntiAliased(a, x, y, b) || AntiAliasDetector.IsAntiAliased(b, x, y, a)))
                {
                    mask[i] = PixelKind.AntiAliased;
                    aa++;
                }
                else if (Options.ShiftTolerance > 0 &&
                         HasNearbyMatch(a, b, x, y, maxDelta) && HasNearbyMatch(b, a, x, y, maxDelta))
                {
                    mask[i] = PixelKind.Shifted;
                    shifted++;
                }
                else
                {
                    mask[i] = PixelKind.Different;
                    diff++;
                }
            }
        }

        double? ssim = Options.ComputeSsim || Options.MinSsim.HasValue ? SsimCalculator.Compute(a, b, ignored) : null;
        var boxes = diff == 0 ? Array.Empty<SKRectI>() : RegionClusterer.Cluster(mask, width, height, Options.ClusterDistance);
        var compared = (width * height) - ign;
        var ratio = compared == 0 ? 0.0 : (double)diff / compared;
        var passed = ratio <= Options.MaxMismatchRatio && (Options.MinSsim is not { } min || ssim >= min);
        return new DiffResult(width, height, false, diff, aa, shifted, ign, ssim, boxes, mask, passed);
    }

    private bool[]? BuildIgnoreMask(int width, int height)
    {
        if (Options.IgnoreRegions.Count == 0)
        {
            return null;
        }

        var ignored = new bool[width * height];
        foreach (var region in Options.IgnoreRegions)
        {
            int l = Math.Clamp(region.Left, 0, width), r = Math.Clamp(region.Right, 0, width);
            int t = Math.Clamp(region.Top, 0, height), btm = Math.Clamp(region.Bottom, 0, height);
            for (var y = t; y < btm; y++)
            {
                Array.Fill(ignored, true, (y * width) + l, Math.Max(0, r - l));
            }
        }

        return ignored;
    }

    private bool HasNearbyMatch(PixelBuffer source, PixelBuffer target, int x, int y, double maxDelta)
    {
        var radius = Options.ShiftTolerance;
        var i = (y * source.Width) + x;
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= target.Width || ny >= target.Height)
                {
                    continue;
                }

                if (Math.Abs(ColorMath.Delta(source, i, target, (ny * target.Width) + nx, yOnly: false)) <= maxDelta)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
