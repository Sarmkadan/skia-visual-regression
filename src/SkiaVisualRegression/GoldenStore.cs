using System.Security.Cryptography;
using System.Text;

namespace SkiaVisualRegression;

/// <summary>
/// File-system store for golden images using the <c>name.verified.png</c> / <c>name.received.png</c> convention.
/// </summary>
public sealed class GoldenStore
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GoldenStore"/> class rooted at <paramref name="directory"/>.
    /// </summary>
    public GoldenStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = Path.GetFullPath(directory);
    }

    /// <summary>Gets the absolute directory holding the snapshots.</summary>
    public string Directory { get; }

    /// <summary>Gets the path of the approved image.</summary>
    public string VerifiedPath(string name) => PathFor(name, "verified.png");

    /// <summary>Gets the path of the last received image.</summary>
    public string ReceivedPath(string name) => PathFor(name, "received.png");

    /// <summary>Gets the path of the diff image.</summary>
    public string DiffPath(string name) => PathFor(name, "diff.png");

    /// <summary>Gets the path of the HTML report.</summary>
    public string ReportPath(string name) => PathFor(name, "report.html");

    /// <summary>Returns true when an approved image exists for <paramref name="name"/>.</summary>
    public bool HasVerified(string name) => File.Exists(VerifiedPath(name));

    /// <summary>Reads the approved PNG, or returns <c>null</c> when none exists.</summary>
    public byte[]? ReadVerified(string name)
    {
        var path = VerifiedPath(name);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <summary>Writes a received PNG and returns its path.</summary>
    public string WriteReceived(string name, byte[] png) => Write(ReceivedPath(name), png);

    /// <summary>Writes an approved PNG directly and returns its path.</summary>
    public string WriteVerified(string name, byte[] png) => Write(VerifiedPath(name), png);

    /// <summary>
    /// Promotes the received image to verified and removes diff artefacts. Returns false when nothing was received.
    /// </summary>
    public bool Approve(string name)
    {
        var received = ReceivedPath(name);
        if (!File.Exists(received))
        {
            return false;
        }

        File.Move(received, VerifiedPath(name), overwrite: true);
        DeleteIfExists(DiffPath(name));
        DeleteIfExists(ReportPath(name));
        return true;
    }

    /// <summary>
    /// Approves every pending received image in the directory and returns the approved names.
    /// </summary>
    public IReadOnlyList<string> ApproveAll()
    {
        var names = PendingNames();
        foreach (var name in names)
        {
            Approve(name);
        }

        return names;
    }

    /// <summary>Lists names that have a received image waiting for approval.</summary>
    public IReadOnlyList<string> PendingNames()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        const string suffix = ".received.png";
        return System.IO.Directory.EnumerateFiles(Directory, "*" + suffix)
            .Select(f => Path.GetFileName(f)[..^suffix.Length])
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Removes received, diff and report files for <paramref name="name"/>.</summary>
    public void ClearArtifacts(string name)
    {
        DeleteIfExists(ReceivedPath(name));
        DeleteIfExists(DiffPath(name));
        DeleteIfExists(ReportPath(name));
    }

    /// <summary>Removes the diff image and HTML report for <paramref name="name"/>, keeping the received image.</summary>
    internal void ClearReportArtifacts(string name)
    {
        DeleteIfExists(DiffPath(name));
        DeleteIfExists(ReportPath(name));
    }

    /// <summary>
    /// Maximum length, in characters, of a stem returned by <see cref="Sanitize"/>. Longer stems are shortened and suffixed with a hash.
    /// </summary>
    internal const int MaxStemLength = 120;

    private const int HashSuffixLength = 9; // '~' followed by 8 lowercase hex digits

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Converts an arbitrary snapshot name into a safe file name stem. Path separators become dots.
    /// The result is never empty, has no leading or trailing dots or whitespace, is at most <see cref="MaxStemLength"/>
    /// characters, and is never a Windows reserved device name (such names get a leading underscore).
    /// The result is Unicode NFC-normalised so canonically equivalent spellings share one stem; lone UTF-16
    /// surrogates are replaced with an underscore, while valid surrogate pairs are kept.
    /// </summary>
    public static string Sanitize(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var text = name.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                sb.Append(c).Append(text[++i]);
            }
            else if (char.IsSurrogate(c))
            {
                sb.Append('_');
            }
            else if (c is '/' or '\\')
            {
                sb.Append('.');
            }
            else if (Array.IndexOf(invalid, c) >= 0 || char.IsControl(c) || c is ':' or '*' or '?' or '"' or '<' or '>' or '|')
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(c);
            }
        }

        // Normalising after the surrogate mapping means Normalize never sees a lone surrogate, so it cannot throw and
        // a name with a bad surrogate still gets its combining marks normalised (keeps Sanitize idempotent).
        var result = sb.ToString().Normalize(NormalizationForm.FormC);
        while (result.Contains("..", StringComparison.Ordinal))
        {
            result = result.Replace("..", ".", StringComparison.Ordinal);
        }

        result = TrimDotsAndWhitespace(result);
        if (result.Length == 0)
        {
            return "_";
        }

        if (IsReservedDeviceName(result))
        {
            result = "_" + result;
        }

        return result.Length <= MaxStemLength ? result : Shorten(result, name);
    }

    private static string TrimDotsAndWhitespace(string value)
    {
        string previous;
        do
        {
            previous = value;
            value = value.Trim().Trim('.');
        }
        while (value != previous);

        return value;
    }

    private static bool IsReservedDeviceName(string stem)
    {
        var dot = stem.IndexOf('.');
        return ReservedDeviceNames.Contains(dot < 0 ? stem : stem[..dot]);
    }

    private static string Shorten(string stem, string name)
    {
        var keep = MaxStemLength - HashSuffixLength;
        if (char.IsHighSurrogate(stem[keep - 1]))
        {
            keep--;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        return $"{stem[..keep]}~{Convert.ToHexStringLower(hash.AsSpan(0, 4))}";
    }

    private string PathFor(string name, string suffix) => Path.Combine(Directory, $"{Sanitize(name)}.{suffix}");

    private string Write(string path, byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        System.IO.Directory.CreateDirectory(Directory);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, png);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            DeleteIfExists(temp);
            throw;
        }

        return path;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
