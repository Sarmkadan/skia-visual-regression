namespace SkiaVisualRegression.Tests;

public class AntiAliasDetectorTests
{
    // Opaque greyscale buffer from one grey value per pixel, row-major.
    private static PixelBuffer Buf(int w, int h, params byte[] grey)
    {
        var data = new byte[grey.Length * 4];
        for (var i = 0; i < grey.Length; i++)
        {
            data[i * 4] = grey[i];
            data[(i * 4) + 1] = grey[i];
            data[(i * 4) + 2] = grey[i];
            data[(i * 4) + 3] = 255;
        }

        return new PixelBuffer(w, h, data);
    }

    // 5x5: columns 0-1 black, column 2 mid-grey, columns 3-4 white.
    // With extraEqualNeighbour, pixel (1, 2) is also 128, so (2, 2) has three neighbours equal to it.
    private static PixelBuffer EdgeImage(bool extraEqualNeighbour = false)
    {
        var grey = new byte[25];
        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                grey[(y * 5) + x] = x < 2 ? (byte)0 : x == 2 ? (byte)128 : (byte)255;
            }
        }

        if (extraEqualNeighbour)
        {
            grey[(2 * 5) + 1] = 128;
        }

        return Buf(5, 5, grey);
    }

    [Fact]
    public void OneByOneImage_NeverAntiAliased()
    {
        var img = Buf(1, 1, 128);

        Assert.False(AntiAliasDetector.IsAntiAliased(img, 0, 0, img));
    }

    [Fact]
    public void SingleColumnImage_Gradient_DoesNotThrow()
    {
        var img = Buf(1, 5, 0, 64, 128, 192, 255);

        for (var y = 0; y < img.Height; y++)
        {
            _ = AntiAliasDetector.IsAntiAliased(img, 0, y, img);
        }
    }

    [Fact]
    public void SingleRowImage_Gradient_DoesNotThrow()
    {
        var img = Buf(5, 1, 0, 64, 128, 192, 255);

        for (var x = 0; x < img.Width; x++)
        {
            _ = AntiAliasDetector.IsAntiAliased(img, x, 0, img);
        }
    }

    [Fact]
    public void CornerPixel_UsesBorderZeroesOffset()
    {
        // row 0: 128 255 255
        // row 1: 255   0 255
        // row 2: 255   0 255
        var img = Buf(3, 3, 128, 255, 255, 255, 0, 255, 255, 0, 255);

        // Corner (0, 0): zeroes starts at 1 because it sits on the border; no neighbour equals 128.
        // Scan order is x-major, so the first darker-than-centre value is (0, 1) = 255 with delta -127 (min),
        // (1, 0) ties at -127 and is not taken, and (1, 1) = 0 gives delta +128 (max).
        // HasManySiblings(0, 1): border gives zeroes = 1; (1, 0) and (0, 2) equal 255 -> 3 -> true.
        // Without the border offset it would be 2 -> false, so the offset decides the result.
        // HasManySiblings(1, 1) is false (only (1, 2) equals 0), but the first clause already holds.
        Assert.True(AntiAliasDetector.IsAntiAliased(img, 0, 0, img));
    }

    [Fact]
    public void InteriorEdgePixel_BetweenSolidAreas_IsAntiAliased()
    {
        var img = EdgeImage();

        Assert.True(AntiAliasDetector.IsAntiAliased(img, 2, 2, img));
    }

    [Fact]
    public void InteriorPixel_WithThreeEqualNeighbours_IsNotAntiAliased()
    {
        // Same edge as above, but (1, 2) joins the grey column: (2, 1), (2, 3) and (1, 2) all equal (2, 2).
        // zeroes reaches 3 during the scan and the detector exits before any min/max check.
        var edge = EdgeImage();
        var flat = EdgeImage(extraEqualNeighbour: true);

        Assert.True(AntiAliasDetector.IsAntiAliased(edge, 2, 2, edge));
        Assert.False(AntiAliasDetector.IsAntiAliased(flat, 2, 2, flat));
    }

    [Fact]
    public void FlatNeighbourhood_IsNotAntiAliased()
    {
        var img = Buf(3, 3, 128, 128, 128, 128, 128, 128, 128, 128, 128);

        Assert.False(AntiAliasDetector.IsAntiAliased(img, 1, 1, img));
    }

    [Fact]
    public void OtherImageNotSolid_ReturnsFalse()
    {
        var img = EdgeImage();

        // Every pixel distinct (0, 10, ..., 240), so no neighbour of the extreme pixels matches them
        // and HasManySiblings fails on `other` for both the darkest and the brightest neighbour.
        var noisy = new byte[25];
        for (var i = 0; i < noisy.Length; i++)
        {
            noisy[i] = (byte)(i * 10);
        }

        var other = Buf(5, 5, noisy);

        // Extremes come from img: min is (3, 1) white, max is (1, 1) black.
        Assert.True(AntiAliasDetector.IsAntiAliased(img, 2, 2, EdgeImage()));
        Assert.False(AntiAliasDetector.IsAntiAliased(img, 2, 2, other));
    }

    [Fact]
    public void IsSymmetricInArguments_ForIdenticalBuffers()
    {
        var a = EdgeImage();
        var b = EdgeImage();

        Assert.True(AntiAliasDetector.IsAntiAliased(a, 2, 2, b));
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                Assert.Equal(
                    AntiAliasDetector.IsAntiAliased(a, x, y, b),
                    AntiAliasDetector.IsAntiAliased(b, x, y, a));
            }
        }
    }
}
