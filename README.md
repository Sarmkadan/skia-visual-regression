# skia-visual-regression

Perceptual image diffing and golden-file snapshot testing for SkiaSharp output.

## What

A small .NET 10 library that compares rendered images the way a human would notice differences:

- **Per-pixel YIQ delta** with **anti-alias detection** (pixelmatch-style), so edge smoothing does not fail a test.
- **SSIM** on luminance as a structural similarity score and optional pass gate.
- **Ignore regions** for timestamps, random ids and other volatile content.
- **Shift tolerance** and a **tolerant preset** for cross-platform font rasterisation drift.
- **Bounding boxes** of changed areas, a **highlighted diff PNG** and a **side-by-side HTML report**.
- **Golden files**: `SkiaSnapshot.Verify(...)` with a `.received.png` / `.verified.png` approve workflow that works under xUnit, NUnit and MSTest.

## Why

Charts, PDFs and UI renders break silently when fonts, the OS image or the Skia version change. Byte-equal
comparisons are too brittle (every Skia update fails everything), and eyeballing is too lax. This library sits in
between: it fails when something visibly changed and tells you where.

## Install

```bash
dotnet add package SkiaVisualRegression
```

On Linux CI also reference a native asset package, for example `SkiaSharp.NativeAssets.Linux.NoDependencies`.

## Quick start

```csharp
using SkiaSharp;
using SkiaVisualRegression;

[Fact]
public void Revenue_chart_renders()
{
    using var surface = SKSurface.Create(new SKImageInfo(400, 300));
    RevenueChart.Draw(surface.Canvas);

    SkiaSnapshot.Verify(surface, "revenue-chart", new SnapshotSettings
    {
        Options = ComparisonOptions.Tolerant().Ignore(new SKRectI(300, 0, 400, 20)), // timestamp
    });
}
```

First run: the test fails and writes `__snapshots__/revenue-chart.received.png` next to the test file.
Review it, then approve by renaming it to `.verified.png`, calling `new GoldenStore(dir).Approve("revenue-chart")`,
or rerunning with `SKIA_SNAPSHOT_APPROVE=1` (`true`, `yes` and `on` work too, case-insensitive and whitespace-trimmed). On a later mismatch you get `.received.png`, `.diff.png` and
`.report.html` (expected / actual / diff side by side). A passing run removes stale artefacts.

The snapshot folder is resolved in this order: `SnapshotSettings.Directory`; then the `SKIA_SNAPSHOT_DIRECTORY` environment variable (used as the folder itself); then `__snapshots__` next to the calling test file. The last step needs the source directory to exist on the machine running the tests. Deterministic builds (`ContinuousIntegrationBuild`, SourceLink path mapping) rewrite caller paths to something like `/_/tests/...`, so on CI set `SKIA_SNAPSHOT_DIRECTORY` to the committed snapshot folder or pass `Directory` explicitly. If neither applies, the error names both remedies.

Direct comparison without snapshots:

```csharp
var result = new ImageComparer(new ComparisonOptions { Threshold = 0.1, MinSsim = 0.98 })
    .Compare(expectedBitmap, actualBitmap);

Console.WriteLine(result.Describe());          // counts, ratio, SSIM, regions
foreach (var box in result.BoundingBoxes) { }  // changed areas
DiffImageWriter.Write("diff.png", expectedBitmap, actualBitmap, result);
```

### Options

| Option | Default | Meaning |
|---|---|---|
| `Threshold` | 0.1 | YIQ colour sensitivity, 0..1 |
| `DetectAntiAliasing` | true | AA pixels are reported but not counted |
| `MaxMismatchRatio` | 0 | allowed fraction of differing pixels |
| `MinSsim` | null | SSIM gate |
| `ShiftTolerance` | 0 | radius in px for tolerated pixel shifts |
| `ClusterDistance` | 4 | gap in px merged into one bounding box |
| `IgnoreRegions` | empty | masked rectangles |

`IgnoreRegions` takes `SKRectI` in left, top, right, bottom order, not x, y, width, height. Use `IgnoreArea(300, 0, 100, 20)` for a 100 px wide strip starting at x=300; an empty or inverted rectangle fails validation.

`ComparisonOptions.Tolerant()` = threshold 0.2, AA detection, 1 px shift, 0.5% budget, SSIM >= 0.90.

#### Measured font-rendering margins

`FontRenderingToleranceTests` renders `Revenue 2026` at 22 px in `SKTypeface.Default` (DejaVu Sans on the measurement host, 320x60 opaque) and compares each variant against the base render (antialias edging, full hinting, subpixel off, origin x=8, baseline y=40). Measured with `Tolerant()`:

| Variant | Differing px | Mismatch ratio (budget 0.005) | SSIM (floor 0.90) | Tolerant | Strict |
|---|---|---|---|---|---|
| Subpixel positioning, origin +0.25 px | 6 | 0.00031 | 0.9939 | pass | fail |
| Hinting none | 25 | 0.00130 | 0.9762 | pass | fail |
| Hinting slight | 8 | 0.00042 | 0.9771 | pass | fail |
| Subpixel (LCD) edging | 0 | 0 | 1.0000 | pass | pass (identical on this host) |
| Baseline +0.25 px | 0 | 0 | 1.0000 | pass | pass (identical on this host) |
| Combined (LCD, no hinting, subpixel, +0.25 px x and y) | 30 | 0.00156 | 0.9562 | pass | fail |
| **Changed word** `Revenus 2026` | 112 | 0.00583 | 0.9250 | **fail** | fail |

The changed word is rejected by the mismatch budget, not by SSIM. The tolerant variants are 3x or more under the budget and at least 0.056 above the SSIM floor. The changed word is only 17% over the budget, so it is the tightest margin in the set.

Limits, measured on the same host:

- A one-glyph substitution with nothing after it passes `Tolerant()`. `Revenue` vs `Revenus` alone differs by 7 to 11 px at 16 to 24 px (SSIM 0.97 to 0.99). The detection in the table above depends on the trailing `2026` shifting by a sub-pixel advance. Use a comparison that includes a line of context, or a stricter preset, for short labels.
- Shift radius 2 would make the one-glyph change pass at most sizes, so the preset keeps radius 1.
- The 0.5% budget is absolute, so drift grows with text size. Hinting-none at 16 px and combined at 24 px exceed it on the same canvas. At 28 px, hinting none, hinting slight and combined all exceed it. Keep snapshot text near 20 to 24 px, or raise `MaxMismatchRatio` for large text.
- Measurements come from one host and one font. Re-measure on the CI image before relying on the margins.

## Roadmap

- v0.2: per-region tolerances, Gaussian-window SSIM and an SSIM heat map, parallel comparison for large images,
  `dotnet` CLI for bulk approval, report index page across a whole test run, PDF page rasterisation helpers.
- Later: perceptual colour metric (CIEDE2000), platform-specific baselines (`name.linux.verified.png`).

Out of scope: browser screenshots, GPU readback, video diffing, cloud baseline storage.

## License

MIT - see [LICENSE](LICENSE).
