namespace SkiaVisualRegression;

/// <summary>
/// Detects anti-aliased pixels using the approach of Vysniauskas (2009), as popularised by pixelmatch.
/// </summary>
internal static class AntiAliasDetector
{
    /// <summary>
    /// Returns true when the pixel at (x1, y1) in <paramref name="img"/> looks like an anti-aliased edge pixel
    /// that is backed by a solid area in both images.
    /// </summary>
    public static bool IsAntiAliased(PixelBuffer img, int x1, int y1, PixelBuffer other)
    {
        int w = img.Width, h = img.Height;
        int x0 = Math.Max(x1 - 1, 0), y0 = Math.Max(y1 - 1, 0);
        int x2 = Math.Min(x1 + 1, w - 1), y2 = Math.Min(y1 + 1, h - 1);
        var pos = (y1 * w) + x1;
        var zeroes = x1 == x0 || x1 == x2 || y1 == y0 || y1 == y2 ? 1 : 0;
        double min = 0, max = 0;
        int minX = 0, minY = 0, maxX = 0, maxY = 0;

        for (var x = x0; x <= x2; x++)
        {
            for (var y = y0; y <= y2; y++)
            {
                if (x == x1 && y == y1)
                {
                    continue;
                }

                var delta = ColorMath.Delta(img, pos, img, (y * w) + x, yOnly: true);
                if (delta == 0)
                {
                    zeroes++;
                    if (zeroes > 2)
                    {
                        return false;
                    }
                }
                else if (delta < min)
                {
                    min = delta;
                    minX = x;
                    minY = y;
                }
                else if (delta > max)
                {
                    max = delta;
                    maxX = x;
                    maxY = y;
                }
            }
        }

        if (min == 0 || max == 0)
        {
            return false;
        }

        return (HasManySiblings(img, minX, minY) && HasManySiblings(other, minX, minY)) ||
               (HasManySiblings(img, maxX, maxY) && HasManySiblings(other, maxX, maxY));
    }

    private static bool HasManySiblings(PixelBuffer img, int x1, int y1)
    {
        int w = img.Width, h = img.Height;
        int x0 = Math.Max(x1 - 1, 0), y0 = Math.Max(y1 - 1, 0);
        int x2 = Math.Min(x1 + 1, w - 1), y2 = Math.Min(y1 + 1, h - 1);
        var pos = (y1 * w) + x1;
        var zeroes = x1 == x0 || x1 == x2 || y1 == y0 || y1 == y2 ? 1 : 0;

        for (var x = x0; x <= x2; x++)
        {
            for (var y = y0; y <= y2; y++)
            {
                if (x == x1 && y == y1)
                {
                    continue;
                }

                if (img.SamePixel(pos, img, (y * w) + x))
                {
                    zeroes++;
                    if (zeroes > 2)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
