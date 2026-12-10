namespace SkiaVisualRegression;

/// <summary>
/// Classification of a single pixel produced by <see cref="ImageComparer"/>.
/// </summary>
public enum PixelKind : byte
{
    /// <summary>Pixels are equal within the threshold.</summary>
    Equal = 0,

    /// <summary>Pixels differ and count towards the mismatch ratio.</summary>
    Different = 1,

    /// <summary>Pixels differ but the difference was classified as anti-aliasing.</summary>
    AntiAliased = 2,

    /// <summary>Pixels differ but a matching pixel was found within the shift tolerance.</summary>
    Shifted = 3,

    /// <summary>Pixel lies in an ignored region.</summary>
    Ignored = 4,
}
