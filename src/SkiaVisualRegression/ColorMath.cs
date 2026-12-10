namespace SkiaVisualRegression;

/// <summary>
/// YIQ colour-space helpers used for perceptual pixel distance (Kotsarenko and Ramos, 2010).
/// </summary>
internal static class ColorMath
{
    /// <summary>Maximum possible YIQ delta between two colours.</summary>
    public const double MaxDelta = 35215.0;

    public static double Delta(PixelBuffer a, int i, PixelBuffer b, int j, bool yOnly)
    {
        var da = a.Data;
        var db = b.Data;
        int k = i * 4, m = j * 4;
        double r1 = da[k], g1 = da[k + 1], b1 = da[k + 2], a1 = da[k + 3];
        double r2 = db[m], g2 = db[m + 1], b2 = db[m + 2], a2 = db[m + 3];

        if (r1 == r2 && g1 == g2 && b1 == b2 && a1 == a2)
        {
            return 0;
        }

        if (a1 < 255)
        {
            a1 /= 255;
            r1 = Blend(r1, a1);
            g1 = Blend(g1, a1);
            b1 = Blend(b1, a1);
        }

        if (a2 < 255)
        {
            a2 /= 255;
            r2 = Blend(r2, a2);
            g2 = Blend(g2, a2);
            b2 = Blend(b2, a2);
        }

        var y1 = Y(r1, g1, b1);
        var y2 = Y(r2, g2, b2);
        var y = y1 - y2;
        if (yOnly)
        {
            return y;
        }

        var iq = I(r1, g1, b1) - I(r2, g2, b2);
        var q = Q(r1, g1, b1) - Q(r2, g2, b2);
        var delta = (0.5053 * y * y) + (0.299 * iq * iq) + (0.1957 * q * q);
        return y1 > y2 ? -delta : delta;
    }

    public static double Luminance(byte[] data, int pixel)
    {
        var k = pixel * 4;
        var a = data[k + 3] / 255.0;
        return Y(Blend(data[k], a), Blend(data[k + 1], a), Blend(data[k + 2], a));
    }

    public static double Blend(double c, double a) => 255 + ((c - 255) * a);

    private static double Y(double r, double g, double b) => (r * 0.29889531) + (g * 0.58662247) + (b * 0.11448223);

    private static double I(double r, double g, double b) => (r * 0.59597799) - (g * 0.27417610) - (b * 0.32180189);

    private static double Q(double r, double g, double b) => (r * 0.21147017) - (g * 0.52261711) + (b * 0.31114694);
}
