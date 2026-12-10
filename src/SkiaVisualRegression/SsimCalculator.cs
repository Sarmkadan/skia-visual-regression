using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Computes the mean structural similarity index (SSIM) on luminance using sliding square windows.
/// </summary>
public static class SsimCalculator
{
    private const double C1 = (0.01 * 255) * (0.01 * 255);
    private const double C2 = (0.03 * 255) * (0.03 * 255);

    /// <summary>Default window edge length in pixels.</summary>
    public const int DefaultWindow = 8;

    /// <summary>
    /// Computes mean SSIM between two equally sized bitmaps.
    /// </summary>
    public static double Compute(SKBitmap expected, SKBitmap actual, int window = DefaultWindow)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return Compute(PixelBuffer.FromBitmap(expected), PixelBuffer.FromBitmap(actual), null, window);
    }

    internal static double Compute(PixelBuffer a, PixelBuffer b, bool[]? ignored, int window = DefaultWindow)
    {
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentException("Images must have the same dimensions for SSIM.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(window, 2);
        int w = a.Width, h = a.Height;
        if (w == 0 || h == 0)
        {
            return 1.0;
        }

        var la = new double[w * h];
        var lb = new double[w * h];
        for (var i = 0; i < la.Length; i++)
        {
            la[i] = ColorMath.Luminance(a.Data, i);
            lb[i] = ColorMath.Luminance(b.Data, i);
        }

        int ww = Math.Min(window, w), wh = Math.Min(window, h);
        var step = Math.Max(1, window / 2);
        double total = 0;
        var count = 0;

        for (var y0 = 0; ; y0 += step)
        {
            var yStart = Math.Min(y0, h - wh);
            for (var x0 = 0; ; x0 += step)
            {
                var xStart = Math.Min(x0, w - ww);
                if (Window(la, lb, ignored, w, xStart, yStart, ww, wh) is { } s)
                {
                    total += s;
                    count++;
                }

                if (xStart >= w - ww)
                {
                    break;
                }
            }

            if (yStart >= h - wh)
            {
                break;
            }
        }

        return count == 0 ? 1.0 : total / count;
    }

    private static double? Window(double[] la, double[] lb, bool[]? ignored, int stride, int x0, int y0, int ww, int wh)
    {
        double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0;
        var n = 0;
        for (var y = y0; y < y0 + wh; y++)
        {
            for (var x = x0; x < x0 + ww; x++)
            {
                var i = (y * stride) + x;
                if (ignored is not null && ignored[i])
                {
                    continue;
                }

                double va = la[i], vb = lb[i];
                sa += va;
                sb += vb;
                saa += va * va;
                sbb += vb * vb;
                sab += va * vb;
                n++;
            }
        }

        if (n == 0)
        {
            return null;
        }

        double ma = sa / n, mb = sb / n;
        var varA = Math.Max(0, (saa / n) - (ma * ma));
        var varB = Math.Max(0, (sbb / n) - (mb * mb));
        var cov = (sab / n) - (ma * mb);
        return ((2 * ma * mb) + C1) * ((2 * cov) + C2) / (((ma * ma) + (mb * mb) + C1) * (varA + varB + C2));
    }
}
