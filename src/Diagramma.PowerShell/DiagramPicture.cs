namespace Diagramma.PowerShell;

/// <summary>What Update-DiagramPicture did to a picture, or would do.</summary>
public enum DiagramPictureStatus {
    /// <summary>It was drawn.</summary>
    Written,
    /// <summary>It is not there.</summary>
    Missing,
    /// <summary>It is older than its diagram.</summary>
    Outdated,
    /// <summary>Something stands between it and the diagram below it, so it is no longer drawn.</summary>
    Detached,
}

/// <summary>A picture of a diagram in a Markdown file.</summary>
public sealed class DiagramPicture {
    internal DiagramPicture(DiagramPictureStatus status, string path, string document, int line) {
        (Status, Path, Document, Line) = (status, path, document, line);
    }

    /// <summary>What was done, or would be.</summary>
    public DiagramPictureStatus Status { get; }

    /// <summary>The picture.</summary>
    public string Path { get; }

    /// <summary>The Markdown file.</summary>
    public string Document { get; }

    /// <summary>The line of the Markdown file that shows the picture, from 1.</summary>
    public int Line { get; }

    /// <summary>The picture's path.</summary>
    public override string ToString() => Path;
}
