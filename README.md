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

`ComparisonOptions.Tolerant()` = threshold 0.2, AA detection, 1 px shift, 0.5% budget, SSIM >= 0.95.

## Roadmap

- v0.2: per-region tolerances, Gaussian-window SSIM and an SSIM heat map, parallel comparison for large images,
  `dotnet` CLI for bulk approval, report index page across a whole test run, PDF page rasterisation helpers.
- Later: perceptual colour metric (CIEDE2000), platform-specific baselines (`name.linux.verified.png`).

Out of scope: browser screenshots, GPU readback, video diffing, cloud baseline storage.

## License

MIT - see [LICENSE](LICENSE).
