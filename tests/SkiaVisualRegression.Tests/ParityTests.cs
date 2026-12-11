namespace SkiaVisualRegression.Tests;

// Expected counts are derived by hand from the published pixelmatch algorithm (Kotsarenko and Ramos YIQ delta,
// Vysniauskas anti-alias detection); no reference implementation was executed to produce them.
//
// Shared arithmetic. For a pixel pair, pixelmatch computes delta = 0.5053*dY^2 + 0.299*dI^2 + 0.1957*dQ^2 and
// marks it different when |delta| > maxDelta = 35215 * t^2. Thresholds used here give:
//   t = 0     -> maxDelta = 0
//   t = 0.05  -> maxDelta = 88.04
//   t = 0.1   -> maxDelta = 352.15
// For opaque grey pixels dI = dQ = 0 (the I and Q coefficients each sum to zero) and dY = 1.00000001 * dGrey, so
// delta = 0.5053 * dGrey^2. Grey steps therefore classify as: 10 -> 50.5 (differs at t=0 only);
// 15 -> 113.7 (t=0, 0.05); 20 -> 202.1 (t=0, 0.05); 64 -> 2070 and 255 -> 32860 (all thresholds).
// A pure change in one channel G by k gives dY = 0.58662*k, dI = -0.27418*k, dQ = -0.52262*k, so
// delta = 0.24981 * k^2: k = 10 -> 25.0 (t=0 only); k = 30 -> 224.8 (t=0, 0.05); k = 60 -> 899 (all).
// Alpha a of a black overlay over white blends to 255 - a: delta = 0.5053 * a^2, so a = 10 -> 50.5 (t=0 only),
// a = 20 -> 202.1 (t=0, 0.05), a = 128 -> 8278 (all).
//
// Anti-alias rule (pixelmatch antialiased()): a differing pixel p is anti-aliased if, in its 3x3 neighbourhood,
// it has at least one neighbour darker and one brighter (yOnly delta != 0 on both sides), its zeroes count
// (neighbours equal to p, plus 1 when p lies on x=0, x=width-1, y=0 or y=height-1) stays <= 2, and the brightest
// or darkest neighbour has > 2 identical neighbours (edge bonus included) in both images. Uniform regions
// fail the "both darker and brighter neighbour" test, so they are never anti-aliased.
public class ParityTests
{
    [Theory]
    [InlineData(0.0, 1, 16)]
    [InlineData(0.05, 1, 16)]
    [InlineData(0.1, 1, 16)]
    public void AntiAliasedDiagonalLine_CountsMatchPixelmatch(double threshold, int different, int antiAliased)
    {
        // A: d = y - x. d >= 1 -> black (0), d == 0 -> AA grey (128), d <= -1 -> white (255).
        // B: identical except the AA diagonal is re-rendered at 64 (dY = 64, delta 2070 >= every maxDelta),
        // plus one isolated pixel at (2,12) turned white (it sits in a black area, d = 10).
        //
        // Diagonal pixels p = (k,k), k = 0..15, all report anti-aliased:
        //  - Zeroes: the two diagonal neighbours (k-1,k-1), (k+1,k+1) equal p, so zeroes = 2 for 1 <= k <= 14
        //    (not > 2, so the scan continues). For k = 0 and k = 15 the edge bonus starts zeroes at 1 and the
        //    single diagonal neighbour gives 2. Both stay <= 2.
        //  - Extremes: the brightest neighbour is (k,k-1) (white, dY = -127) and the darkest is (k-1,k) (black,
        //    dY = +128). Both are non-zero, so the min == 0 / max == 0 guard does not fire.
        //  - Siblings at (k,k-1) in A: its white neighbours (d <= -1) number 5 for interior k, so
        //    hasManySiblings is true. In B the same pixel has the same white neighbours (the changed diagonal
        //    pixels were never equal to white), so it is true in B too. Corners: (1,0) has (2,0), (2,1) plus the
        //    top-edge bonus = 3; (15,14) has (14,13), (15,13) plus the right-edge bonus = 3. Both > 2.
        //  => IsAntiAliased is true for all 16 diagonal pixels.
        //
        // Isolated pixel (2,12): A-side test sees 8 identical black neighbours (zeroes > 2, returns false).
        // B-side test sees 8 black neighbours that differ from white, so it has no equal neighbour and
        // no darker-than-p extreme (max only), returns false. Different at every threshold (delta 32860).
        var a = Grey(16, 16, (x, y) => Diagonal(x, y, aaGrey: 128));
        var b = Grey(16, 16, (x, y) => x == 2 && y == 12 ? 255 : Diagonal(x, y, aaGrey: 64));

        var r = Compare(a, b, threshold);

        Assert.Equal(different, r.DifferentPixels);
        Assert.Equal(antiAliased, r.AntiAliasedPixels);
    }

    [Theory]
    [InlineData(0.0, 60, 0)]
    [InlineData(0.05, 60, 0)]
    [InlineData(0.1, 0, 0)]
    public void OnePixelBorderChange_CountsMatchPixelmatch(double threshold, int different, int antiAliased)
    {
        // A: all white. B: the 1 px frame (x = 0, x = 15, y = 0, y = 15) is 240, interior unchanged.
        // Frame pixels: 16 * 4 - 4 = 60 differing pixels. Each has delta = 0.5053 * 15^2 = 113.7, so they
        // count at t=0 and t=0.05 (88.04) but not t=0.1 (352.15).
        //
        // Anti-alias check on every frame pixel in B: its neighbours are the frame value 240 and white.
        // Non-corner frame pixels have 2 identical frame neighbours (left and right, or above and below).
        // Edge bonus makes zeroes = 1 + 2 = 3 > 2, so the scan returns false before the extremes are examined.
        // Corners (0,0), (15,15), (15,0), (0,15) have 2 identical frame neighbours too, so the same
        // early return applies. The A-side check sees only white neighbours and also returns false.
        var a = Grey(16, 16, (_, _) => 255);
        var b = Grey(16, 16, (x, y) => x == 0 || y == 0 || x == 15 || y == 15 ? 240 : 255);

        var r = Compare(a, b, threshold);

        Assert.Equal(different, r.DifferentPixels);
        Assert.Equal(antiAliased, r.AntiAliasedPixels);
    }

    [Theory]
    [InlineData(0.0, 48, 0)]
    [InlineData(0.05, 32, 0)]
    [InlineData(0.1, 16, 0)]
    public void SemiTransparentOverlay_CountsMatchPixelmatch(double threshold, int different, int antiAliased)
    {
        // A: opaque white. B: three 4x4 patches of black overlay over white, separated by unchanged pixels so no
        // patch touches another:
        //   R1 = (2..5, 2..5)  alpha 10  -> blended 245, delta 50.5   (differs at t=0 only)
        //   R2 = (8..11, 2..5) alpha 20  -> blended 235, delta 202.1  (differs at t=0 and 0.05)
        //   R3 = (2..5, 8..11) alpha 128 -> blended 127, delta 8278   (differs at all thresholds)
        // Each patch contributes 16 differing pixels: 48 at t=0, 32 at t=0.05, 16 at t=0.1.
        //
        // Anti-alias: every patch pixel sees only same-valued neighbours inside its patch and white neighbours
        // outside it. White is brighter, so there is no darker neighbour and max stays 0 (or the zeroes guard
        // fires first). Both images are checked, with the same outcome. No pixel is anti-aliased.
        var a = Grey(16, 16, (_, _) => 255);
        var b = Image(16, 16, (x, y) =>
        {
            if (InRect(x, y, 2, 2))
            {
                return (0, 0, 0, 10);
            }

            if (InRect(x, y, 8, 2))
            {
                return (0, 0, 0, 20);
            }

            if (InRect(x, y, 2, 8))
            {
                return (0, 0, 0, 128);
            }

            return (255, 255, 255, 255);
        });

        var r = Compare(a, b, threshold);

        Assert.Equal(different, r.DifferentPixels);
        Assert.Equal(antiAliased, r.AntiAliasedPixels);
    }

    [Theory]
    [InlineData(0.0, 48, 0)]
    [InlineData(0.05, 32, 0)]
    [InlineData(0.1, 16, 0)]
    public void SingleChannelChange_CountsMatchPixelmatch(double threshold, int different, int antiAliased)
    {
        // A: opaque (100,100,100). B: same, with only the G channel changed in three separated 4x4 patches:
        //   R1 = (2..5, 2..5)  G = 110, k = 10, delta 25.0   (differs at t=0 only)
        //   R2 = (8..11, 2..5) G = 130, k = 30, delta 224.8  (differs at t=0 and 0.05)
        //   R3 = (2..5, 8..11) G = 160, k = 60, delta 899    (differs at all thresholds)
        // Each patch contributes 16 pixels: 48 at t=0, 32 at t=0.05, 16 at t=0.1.
        //
        // Anti-alias: patch pixels are brighter in Y than the surrounding grey 100, so the outside neighbours are
        // darker and there is no brighter neighbour, so min stays 0. Uniform patch neighbours give yOnly 0 and
        // count toward zeroes. The patches never touch each other, so no patch pixel has a brighter neighbour.
        // No pixel is anti-aliased.
        var a = Grey(16, 16, (_, _) => 100);
        var b = Image(16, 16, (x, y) =>
        {
            if (InRect(x, y, 2, 2))
            {
                return (100, 110, 100, 255);
            }

            if (InRect(x, y, 8, 2))
            {
                return (100, 130, 100, 255);
            }

            if (InRect(x, y, 2, 8))
            {
                return (100, 160, 100, 255);
            }

            return (100, 100, 100, 255);
        });

        var r = Compare(a, b, threshold);

        Assert.Equal(different, r.DifferentPixels);
        Assert.Equal(antiAliased, r.AntiAliasedPixels);
    }

    private static DiffResult Compare(PixelBuffer a, PixelBuffer b, double threshold) =>
        new ImageComparer(new ComparisonOptions { Threshold = threshold, ComputeSsim = false }).Compare(a, b);

    private static int Diagonal(int x, int y, int aaGrey)
    {
        var d = y - x;
        return d > 0 ? 0 : d == 0 ? aaGrey : 255;
    }

    private static bool InRect(int x, int y, int left, int top) =>
        x >= left && x < left + 4 && y >= top && y < top + 4;

    private static PixelBuffer Grey(int width, int height, Func<int, int, int> value) =>
        Image(width, height, (x, y) =>
        {
            var v = (byte)value(x, y);
            return (v, v, v, 255);
        });

    private static PixelBuffer Image(int width, int height, Func<int, int, (int R, int G, int B, int A)> pixel)
    {
        var data = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var p = pixel(x, y);
                var k = ((y * width) + x) * 4;
                data[k] = (byte)p.R;
                data[k + 1] = (byte)p.G;
                data[k + 2] = (byte)p.B;
                data[k + 3] = (byte)p.A;
            }
        }

        return new PixelBuffer(width, height, data);
    }
}
