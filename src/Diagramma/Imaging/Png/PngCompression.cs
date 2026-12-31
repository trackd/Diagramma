using System.IO.Compression;

namespace Diagramma;

/// <summary>How PNG image data is deflated.</summary>
public enum PngCompression : byte {
    /// <summary>The level that is best for drawings.</summary>
    Optimal,
    /// <summary>Less time and a larger file, as <see cref="CompressionLevel.Fastest"/>.</summary>
    Fastest,
    /// <summary>More time and a smaller file, as <see cref="CompressionLevel.SmallestSize"/>.</summary>
    SmallestSize,
    /// <summary>No compression: a large file, written without new memory when the writer is used again.</summary>
    Stored,
}
