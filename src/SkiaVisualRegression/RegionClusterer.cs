using SkiaSharp;

namespace SkiaVisualRegression;

/// <summary>
/// Groups differing pixels into bounding boxes using 8-connected components followed by proximity merging.
/// </summary>
internal static class RegionClusterer
{
    public static IReadOnlyList<SKRectI> Cluster(PixelKind[] mask, int width, int height, int mergeDistance)
    {
        var visited = new bool[mask.Length];
        var boxes = new List<SKRectI>();
        var stack = new Stack<int>();

        for (var start = 0; start < mask.Length; start++)
        {
            if (visited[start] || mask[start] != PixelKind.Different)
            {
                continue;
            }

            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            visited[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                int px = p % width, py = p / width;
                minX = Math.Min(minX, px);
                minY = Math.Min(minY, py);
                maxX = Math.Max(maxX, px);
                maxY = Math.Max(maxY, py);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = px + dx, ny = py + dy;
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                        {
                            continue;
                        }

                        var n = (ny * width) + nx;
                        if (!visited[n] && mask[n] == PixelKind.Different)
                        {
                            visited[n] = true;
                            stack.Push(n);
                        }
                    }
                }
            }

            boxes.Add(new SKRectI(minX, minY, maxX + 1, maxY + 1));
        }

        return Merge(boxes, mergeDistance);
    }

    internal static List<SKRectI> Merge(List<SKRectI> boxes, int distance)
    {
        var merged = true;
        while (merged)
        {
            merged = false;
            for (var i = 0; i < boxes.Count && !merged; i++)
            {
                for (var j = i + 1; j < boxes.Count; j++)
                {
                    if (Near(boxes[i], boxes[j], distance))
                    {
                        var a = boxes[i];
                        var b = boxes[j];
                        boxes[i] = new SKRectI(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));
                        boxes.RemoveAt(j);
                        merged = true;
                        break;
                    }
                }
            }
        }

        boxes.Sort((a, b) => a.Top != b.Top ? a.Top.CompareTo(b.Top) : a.Left.CompareTo(b.Left));
        return boxes;
    }

    private static bool Near(SKRectI a, SKRectI b, int d) =>
        a.Left <= (long)b.Right + d && b.Left <= (long)a.Right + d && a.Top <= (long)b.Bottom + d && b.Top <= (long)a.Bottom + d;
}
