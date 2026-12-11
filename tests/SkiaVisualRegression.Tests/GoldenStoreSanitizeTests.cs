using System.Text;

namespace SkiaVisualRegression.Tests;

public sealed class GoldenStoreSanitizeTests
{
    [Fact]
    public void Sanitize_LoneSurrogate_BecomesUnderscore()
    {
        Assert.Equal("a_b", GoldenStore.Sanitize("a\uD800b"));
    }

    [Fact]
    public void Sanitize_ValidSurrogatePair_IsKept()
    {
        Assert.Equal("chart\U0001F600", GoldenStore.Sanitize("chart\U0001F600"));
    }

    [Fact]
    public void Sanitize_NfdAndNfc_ProduceSameStem()
    {
        const string nfc = "caf\u00E9";
        const string nfd = "cafe\u0301";

        Assert.Equal("caf\u00E9", GoldenStore.Sanitize(nfc));
        Assert.Equal("caf\u00E9", GoldenStore.Sanitize(nfd));
    }

    [Fact]
    public void Sanitize_IsIdempotent_AndProducesNoInvalidFileNameChars()
    {
        string[] alphabet =
        [
            "a", "Z", "0", "-", ":", "/", "\\", ".", "\u0000", "\u0001", "\u001F", "\u00E9", "\u0301",
            "\uD800", "\uDC00", "\uDBFF", "\uDFFF", "\U0001F600",
        ];
        var invalid = Path.GetInvalidFileNameChars();
        var random = new Random(1234);
        var tested = 0;

        for (var i = 0; i < 500; i++)
        {
            var builder = new StringBuilder();
            var length = random.Next(0, 41);
            for (var j = 0; j < length; j++)
            {
                builder.Append(alphabet[random.Next(alphabet.Length)]);
            }

            var input = builder.ToString();
            if (string.IsNullOrWhiteSpace(input))
            {
                continue;
            }

            tested++;
            var once = GoldenStore.Sanitize(input);
            Assert.Equal(once, GoldenStore.Sanitize(once));
            Assert.Equal(-1, once.IndexOfAny(invalid));
        }

        Assert.True(tested > 0);
    }
}
