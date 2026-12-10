namespace SkiaVisualRegression;

/// <summary>
/// Thrown by <see cref="SkiaSnapshot"/> when a render does not match its verified snapshot or no snapshot exists yet.
/// Works with any test framework because it is a plain exception.
/// </summary>
public sealed class SnapshotMismatchException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="SnapshotMismatchException"/> class.</summary>
    public SnapshotMismatchException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SnapshotMismatchException"/> class.</summary>
    public SnapshotMismatchException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SnapshotMismatchException"/> class.</summary>
    public SnapshotMismatchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal SnapshotMismatchException(string message, string name, DiffResult? result, string receivedPath, string? reportPath)
        : base(message)
    {
        SnapshotName = name;
        Result = result;
        ReceivedPath = receivedPath;
        ReportPath = reportPath;
    }

    /// <summary>Gets the snapshot name.</summary>
    public string? SnapshotName { get; }

    /// <summary>Gets the comparison result, or <c>null</c> when no verified snapshot existed.</summary>
    public DiffResult? Result { get; }

    /// <summary>Gets the path of the written received image.</summary>
    public string? ReceivedPath { get; }

    /// <summary>Gets the path of the HTML report, when one was written.</summary>
    public string? ReportPath { get; }
}
