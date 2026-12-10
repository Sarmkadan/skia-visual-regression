using SkiaSharp;

namespace SkiaVisualRegression.Tests;

internal static class Fixtures
{
    public static SKBitmap Solid(int w, int h, SKColor color)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bmp.Erase(color);
        return bmp;
    }

    public static SKBitmap Draw(int w, int h, Action<SKCanvas> draw)
    {
        var bmp = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);
        draw(canvas);
        canvas.Flush();
        return bmp;
    }

    public static SKBitmap Circle(float cx, float cy, float r, bool antiAlias = true) =>
        Draw(64, 64, c =>
        {
            using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = antiAlias };
            c.DrawCircle(cx, cy, r, paint);
        });

    public static SKBitmap Chart(int seed, int barOffset = 0)
    {
        var rnd = new Random(seed);
        return Draw(120, 80, c =>
        {
            using var paint = new SKPaint { Color = new SKColor(30, 100, 200), IsAntialias = true };
            for (var i = 0; i < 6; i++)
            {
                var h = rnd.Next(10, 60);
                c.DrawRect(10 + (i * 18), 70 - h + (i == 3 ? barOffset : 0), 12, h, paint);
            }

            using var axis = new SKPaint { Color = SKColors.Black, StrokeWidth = 1 };
            c.DrawLine(5, 70, 115, 70, axis);
        });
    }

    public static SKBitmap Noise(int w, int h, int seed)
    {
        var rnd = new Random(seed);
        var bmp = Solid(w, h, SKColors.White);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var v = (byte)rnd.Next(256);
                bmp.SetPixel(x, y, new SKColor(v, v, v));
            }
        }

        return bmp;
    }
}
