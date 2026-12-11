using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Renders a highlighted diff image: a faded grayscale copy of the expected image with differing pixels in red,
/// anti-aliased pixels in yellow, shifted pixels in orange, ignored regions in blue and cluster boxes outlined.
/// </summary>
public static class DiffImageWriter
{
    private static readonly SKColor DiffColor = new(255, 0, 0);
    private static readonly SKColor AntiAliasColor = new(255, 220, 0);
    private static readonly SKColor ShiftColor = new(255, 140, 0);
    private static readonly SKColor IgnoreColor = new(80, 140, 255);
    private static readonly SKColor BoxColor = new(255, 0, 255);

    /// <summary>
    /// Creates the diff bitmap. The caller owns the returned bitmap.
    /// </summary>
    public static SKBitmap Render(SKBitmap expected, SKBitmap actual, DiffResult result, bool drawBoundingBoxes = true)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(result);

        if (result.SizeMismatch)
        {
            return RenderSizeMismatch(expected, actual);
        }

        if (expected.Width != result.Width || expected.Height != result.Height)
        {
            throw new ArgumentException(
                $"Expected bitmap is {expected.Width}x{expected.Height} but the result describes a {result.Width}x{result.Height} comparison.",
                nameof(expected));
        }

        if (actual.Width != result.Width || actual.Height != result.Height)
        {
            throw new ArgumentException(
                $"Actual bitmap is {actual.Width}x{actual.Height} but the result describes a {result.Width}x{result.Height} comparison.",
                nameof(actual));
        }

        var src = PixelBuffer.FromBitmap(expected);
        var outData = new byte[src.Data.Length];
        for (var i = 0; i < result.Width * result.Height; i++)
        {
            var color = result.Mask[i] switch
            {
                PixelKind.Different => DiffColor,
                PixelKind.AntiAliased => AntiAliasColor,
                PixelKind.Shifted => ShiftColor,
                _ => Faded(src, i),
            };

            if (result.Mask[i] == PixelKind.Ignored)
            {
                var f = Faded(src, i);
                color = new SKColor(Mix(f.Red, IgnoreColor.Red), Mix(f.Green, IgnoreColor.Green), Mix(f.Blue, IgnoreColor.Blue));
            }

            Put(outData, i, color);
        }

        if (drawBoundingBoxes)
        {
            foreach (var box in result.BoundingBoxes)
            {
                Outline(outData, result.Width, result.Height, box);
            }
        }

        return new PixelBuffer(result.Width, result.Height, outData).ToBitmap();
    }

    /// <summary>
    /// Renders the diff and encodes it as PNG.
    /// </summary>
    public static byte[] RenderPng(SKBitmap expected, SKBitmap actual, DiffResult result, bool drawBoundingBoxes = true)
    {
        using var bitmap = Render(expected, actual, result, drawBoundingBoxes);
        return EncodePng(bitmap);
    }

    /// <summary>
    /// Writes the diff PNG to <paramref name="path"/>.
    /// </summary>
    public static void Write(string path, SKBitmap expected, SKBitmap actual, DiffResult result, bool drawBoundingBoxes = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var png = RenderPng(expected, actual, result, drawBoundingBoxes);
        File.WriteAllBytes(OutputPaths.PrepareOutputPath(path), png);
    }

    internal static byte[] EncodePng(SKBitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width == 0 || bitmap.Height == 0)
        {
            throw new ArgumentException(
                $"Cannot encode an empty bitmap ({bitmap.Width}x{bitmap.Height}).", nameof(bitmap));
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("PNG encoding failed.");
        return data.ToArray();
    }

    private static SKBitmap RenderSizeMismatch(SKBitmap expected, SKBitmap actual)
    {
        int w = Math.Max(expected.Width, actual.Width), h = Math.Max(expected.Height, actual.Height);
        var data = new byte[w * h * 4];
        var e = PixelBuffer.FromBitmap(expected);
        var a = PixelBuffer.FromBitmap(actual);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var inE = x < e.Width && y < e.Height;
                var inA = x < a.Width && y < a.Height;
                var color = inE && inA ? Faded(e, (y * e.Width) + x) : DiffColor;
                Put(data, (y * w) + x, color);
            }
        }

        return new PixelBuffer(w, h, data).ToBitmap();
    }

    private static SKColor Faded(PixelBuffer src, int i)
    {
        var l = ColorMath.Luminance(src.Data, i);
        var v = (byte)Math.Clamp(Math.Round(ColorMath.Blend(l, 0.1)), 0, 255);
        return new SKColor(v, v, v);
    }

    private static byte Mix(byte a, byte b) => (byte)((a + b) / 2);

    private static void Put(byte[] data, int i, SKColor c)
    {
        var k = i * 4;
        data[k] = c.Red;
        data[k + 1] = c.Green;
        data[k + 2] = c.Blue;
        data[k + 3] = 255;
    }

    private static void Outline(byte[] data, int w, int h, SKRectI box)
    {
        // The frame sits one pixel outside the exclusive box. A side that falls outside the image is skipped
        // instead of being clamped onto the box, so a box touching an edge never paints over its own pixels.
        int l = box.Left - 1, t = box.Top - 1, r = box.Right, b = box.Bottom;
        int x0 = Math.Max(0, l), x1 = Math.Min(w - 1, r);
        int y0 = Math.Max(0, t), y1 = Math.Min(h - 1, b);
        if (t >= 0)
        {
            for (var x = x0; x <= x1; x++)
            {
                Put(data, (t * w) + x, BoxColor);
            }
        }

        if (b <= h - 1)
        {
            for (var x = x0; x <= x1; x++)
            {
                Put(data, (b * w) + x, BoxColor);
            }
        }

        if (l >= 0)
        {
            for (var y = y0; y <= y1; y++)
            {
                Put(data, (y * w) + l, BoxColor);
            }
        }

        if (r <= w - 1)
        {
            for (var y = y0; y <= y1; y++)
            {
                Put(data, (y * w) + r, BoxColor);
            }
        }
    }
}
