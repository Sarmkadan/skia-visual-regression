using SkiaSharp;

namespace SkiaVisualRegression.Tests;

public class RegionClustererPropertyTests
{
    private const int Iterations = 200;
    private const int MaxSide = 40;

    private static readonly PixelKind[] NonDifferentKinds =
    [
        PixelKind.Equal, PixelKind.AntiAliased, PixelKind.Shifted, PixelKind.Ignored,
    ];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Coverage_EveryDifferentPixelIsInsideSomeBox(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            var boxes = RegionClusterer.Cluster(mask, w, h, d);
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    if (mask[(y * w) + x] != PixelKind.Different)
                    {
                        continue;
                    }

                    Assert.True(
                        boxes.Any(b => x >= b.Left && x < b.Right && y >= b.Top && y < b.Bottom),
                        $"seed={seed} iter={i} d={d} size={w}x{h}: Different pixel ({x},{y}) not covered");
                }
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Containment_BoxesAreNonEmptyAndInsideImage(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            foreach (var b in RegionClusterer.Cluster(mask, w, h, d))
            {
                Assert.True(
                    b.Left >= 0 && b.Top >= 0 && b.Right <= w && b.Bottom <= h,
                    $"seed={seed} iter={i} d={d} size={w}x{h}: box {b} outside image");
                Assert.True(
                    b.Left < b.Right && b.Top < b.Bottom,
                    $"seed={seed} iter={i} d={d} size={w}x{h}: box {b} is empty");
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Tightness_EachBoxContainsADifferentPixel(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            foreach (var b in RegionClusterer.Cluster(mask, w, h, d))
            {
                var found = false;
                for (var y = b.Top; y < b.Bottom && !found; y++)
                {
                    for (var x = b.Left; x < b.Right && !found; x++)
                    {
                        found = mask[(y * w) + x] == PixelKind.Different;
                    }
                }

                Assert.True(found, $"seed={seed} iter={i} d={d} size={w}x{h}: box {b} has no Different pixel");
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Separation_NoTwoReturnedBoxesAreNear(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            var boxes = RegionClusterer.Cluster(mask, w, h, d);
            for (var a = 0; a < boxes.Count; a++)
            {
                for (var b = a + 1; b < boxes.Count; b++)
                {
                    Assert.False(
                        Near(boxes[a], boxes[b], d),
                        $"seed={seed} iter={i} d={d} size={w}x{h}: boxes {boxes[a]} and {boxes[b]} are within distance");
                }
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Order_ResultIsSortedByTopThenLeft(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            var boxes = RegionClusterer.Cluster(mask, w, h, d);
            for (var k = 1; k < boxes.Count; k++)
            {
                var prev = boxes[k - 1];
                var cur = boxes[k];
                var ordered = prev.Top < cur.Top || (prev.Top == cur.Top && prev.Left <= cur.Left);
                Assert.True(ordered, $"seed={seed} iter={i} d={d} size={w}x{h}: {prev} before {cur} breaks Top/Left order");
            }
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Idempotence_MergingClusterOutputAgainChangesNothing(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var d = rnd.Next(0, 13);
            var boxes = RegionClusterer.Cluster(mask, w, h, d);
            var again = RegionClusterer.Merge(new List<SKRectI>(boxes), d);
            Assert.Equal(boxes, again);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Monotonic_LargerDistanceNeverProducesMoreBoxes(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var (mask, w, h) = RandomMask(rnd);
            var tight = RegionClusterer.Cluster(mask, w, h, 0).Count;
            var loose = RegionClusterer.Cluster(mask, w, h, 8).Count;
            Assert.True(loose <= tight, $"seed={seed} iter={i} size={w}x{h}: d=8 gave {loose} boxes, d=0 gave {tight}");
        }
    }

    [Fact]
    public void EmptyMask_AllEqual_ReturnsEmpty()
    {
        var mask = new PixelKind[MaxSide * MaxSide];
        Assert.Empty(RegionClusterer.Cluster(mask, MaxSide, MaxSide, 0));
        Assert.Empty(RegionClusterer.Cluster(mask, MaxSide, MaxSide, 8));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NoDifferentPixels_OnlyOtherKinds_ReturnsEmpty(int seed)
    {
        var rnd = new Random(seed);
        for (var i = 0; i < Iterations; i++)
        {
            var w = rnd.Next(1, MaxSide + 1);
            var h = rnd.Next(1, MaxSide + 1);
            var mask = new PixelKind[w * h];
            for (var p = 0; p < mask.Length; p++)
            {
                mask[p] = NonDifferentKinds[rnd.Next(NonDifferentKinds.Length)];
            }

            Assert.Empty(RegionClusterer.Cluster(mask, w, h, rnd.Next(0, 13)));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void SingleDifferentPixel_1x1_ReturnsUnitBox(int d)
    {
        var boxes = RegionClusterer.Cluster([PixelKind.Different], 1, 1, d);
        Assert.Equal(new SKRectI(0, 0, 1, 1), Assert.Single(boxes));
    }

    private static (PixelKind[] Mask, int Width, int Height) RandomMask(Random rnd)
    {
        var w = rnd.Next(1, MaxSide + 1);
        var h = rnd.Next(1, MaxSide + 1);
        var density = rnd.Next(0, 31) / 100.0;
        var mask = new PixelKind[w * h];
        for (var p = 0; p < mask.Length; p++)
        {
            mask[p] = rnd.NextDouble() < density
                ? PixelKind.Different
                : NonDifferentKinds[rnd.Next(NonDifferentKinds.Length)];
        }

        return (mask, w, h);
    }

    private static bool Near(SKRectI a, SKRectI b, int d) =>
        a.Left <= b.Right + d && b.Left <= a.Right + d && a.Top <= b.Bottom + d && b.Top <= a.Bottom + d;
}
