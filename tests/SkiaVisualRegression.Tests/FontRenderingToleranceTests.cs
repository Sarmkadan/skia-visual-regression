using SkiaSharp;

namespace SkiaVisualRegression.Tests;

/// <summary>
/// Renders the same text under font settings that mimic OS rasteriser differences and checks what the
/// <see cref="ComparisonOptions.Tolerant"/> preset accepts. Uses <see cref="SKTypeface.Default"/> so the tests stay offline.
/// </summary>
public sealed class FontRenderingToleranceTests
{
    private const string Sample = "Revenue 2026";
    private const string Changed = "Revenus 2026";
    private const int FontSize = 22;
    private const float Baseline = 40f;

    private static readonly FontSetting Base = new("base", SKFontEdging.Antialias, SKFontHinting.Full, false, 8f, 0f, false);

    private static readonly FontSetting[] Variants =
    [
        new("subpixel positioning +0.25 px", SKFontEdging.Antialias, SKFontHinting.Full, true, 8.25f, 0f, true),
        new("hinting none", SKFontEdging.Antialias, SKFontHinting.None, false, 8f, 0f, true),
        new("hinting slight", SKFontEdging.Antialias, SKFontHinting.Slight, false, 8f, 0f, true),
        new("subpixel edging", SKFontEdging.SubpixelAntialias, SKFontHinting.Full, false, 8f, 0f, false),
        new("baseline +0.25 px", SKFontEdging.Antialias, SKFontHinting.Full, false, 8f, 0.25f, false),
        new("combined", SKFontEdging.SubpixelAntialias, SKFontHinting.None, true, 8.25f, 0.25f, true),
    ];

    public static TheoryData<string> AllVariantNames => Names(Variants);

    public static TheoryData<string> VariantNamesThatChangePixels => Names(Variants.Where(v => v.ChangesPixelsOnThisHost));

    [SkippableTheory]
    [MemberData(nameof(AllVariantNames))]
    public void FontVariant_PassesTolerant(string name)
    {
        SkipWithoutGlyphs();
        var setting = Variants.Single(v => v.Name == name);
        using var expected = Render(Sample, Base);
        using var actual = Render(Sample, setting);
        var result = new ImageComparer(ComparisonOptions.Tolerant()).Compare(expected, actual);
        Assert.True(result.Passed, $"{name}: {result.Describe()}");
    }

    [SkippableTheory]
    [MemberData(nameof(VariantNamesThatChangePixels))]
    public void FontVariant_FailsStrict(string name)
    {
        SkipWithoutGlyphs();
        var setting = Variants.Single(v => v.Name == name);
        using var expected = Render(Sample, Base);
        using var actual = Render(Sample, setting);
        var result = new ImageComparer(ComparisonOptions.Strict()).Compare(expected, actual);
        Assert.False(result.Passed, $"{name}: {result.Describe()}");
    }

    [SkippableFact]
    public void ChangedWord_FailsTolerant()
    {
        SkipWithoutGlyphs();
        using var expected = Render(Sample, Base);
        using var actual = Render(Changed, Base);
        var result = new ImageComparer(ComparisonOptions.Tolerant()).Compare(expected, actual);
        Assert.False(result.Passed, result.Describe());
    }

    private static TheoryData<string> Names(IEnumerable<FontSetting> settings)
    {
        var data = new TheoryData<string>();
        foreach (var setting in settings)
        {
            data.Add(setting.Name);
        }

        return data;
    }

    private static void SkipWithoutGlyphs()
    {
        var typeface = SKTypeface.Default;
        Skip.If(typeface is null || !typeface.ContainsGlyphs(Sample + Changed), "The default typeface has no glyphs for the sample text on this host.");
    }

    private static SKBitmap Render(string text, FontSetting setting)
    {
        var bmp = new SKBitmap(new SKImageInfo(320, 60, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);
        using var font = new SKFont(SKTypeface.Default, FontSize)
        {
            Edging = setting.Edging,
            Hinting = setting.Hinting,
            Subpixel = setting.Subpixel,
        };
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        canvas.DrawText(text, setting.OriginX, Baseline + setting.BaselineOffset, font, paint);
        return bmp;
    }

    /// <summary>
    /// A font configuration. <paramref name="ChangesPixelsOnThisHost"/> records whether the setting produced pixels
    /// different from the base render on the host where the margins were measured; settings that render identically
    /// there are not asserted to fail Strict.
    /// </summary>
    private sealed record FontSetting(
        string Name,
        SKFontEdging Edging,
        SKFontHinting Hinting,
        bool Subpixel,
        float OriginX,
        float BaselineOffset,
        bool ChangesPixelsOnThisHost);
}
