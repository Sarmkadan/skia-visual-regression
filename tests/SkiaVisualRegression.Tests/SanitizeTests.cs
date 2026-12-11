using System.Text;

namespace SkiaVisualRegression.Tests;

public sealed class SanitizeTests
{
    [Theory]
    [InlineData("/ a", "a")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("com1", "_com1")]
    [InlineData("console", "console")]
    [InlineData("...", "_")]
    public void Sanitize_TrimsEdgesAndEscapesReservedNames(string input, string expected)
    {
        Assert.Equal(expected, GoldenStore.Sanitize(input));
    }

    [Fact]
    public void Sanitize_LongNames_AreCappedToDistinctStems()
    {
        var first = new string('a', 299) + "b";
        var second = new string('a', 299) + "c";

        var firstStem = GoldenStore.Sanitize(first);
        var secondStem = GoldenStore.Sanitize(second);

        Assert.Equal(120, firstStem.Length);
        Assert.Equal(120, secondStem.Length);
        Assert.NotEqual(firstStem, secondStem);
        Assert.Equal(firstStem, GoldenStore.Sanitize(first));
    }

    [Fact]
    public void Sanitize_FuzzedNames_ProduceSafeIdempotentPaths()
    {
        string[] alphabet =
        [
            "a", "b", "x", "Q", "/", "\\", ".", " ", ":", "*", "\t", "\0", "é", "Ж", "\U0001F600",
        ];
        var invalid = Path.GetInvalidFileNameChars();
        var store = new GoldenStore(Path.Combine(Path.GetTempPath(), "svr-sanitize-fuzz"));
        var prefix = store.Directory + Path.DirectorySeparatorChar;
        var random = new Random(42);

        for (var i = 0; i < 2000; i++)
        {
            var builder = new StringBuilder();
            var length = random.Next(1, 201);
            for (var j = 0; j < length; j++)
            {
                builder.Append(alphabet[random.Next(alphabet.Length)]);
            }

            var input = builder.ToString();
            if (string.IsNullOrWhiteSpace(input))
            {
                continue;
            }

            var stem = GoldenStore.Sanitize(input);

            Assert.NotEmpty(stem);
            Assert.Equal(-1, stem.IndexOfAny(invalid));
            Assert.DoesNotContain("..", stem);
            Assert.False(stem[0] == '.' || char.IsWhiteSpace(stem[0]));
            Assert.False(stem[^1] == '.' || char.IsWhiteSpace(stem[^1]));
            Assert.True(stem.Length <= 120);
            Assert.Equal(stem, GoldenStore.Sanitize(stem));
            Assert.StartsWith(prefix, store.VerifiedPath(input), StringComparison.Ordinal);
        }
    }
}
