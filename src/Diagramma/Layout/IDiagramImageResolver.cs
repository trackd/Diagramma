namespace Diagramma.Layout;

/// <summary>Resolves Flowchart and Swimlane image metadata, and label images under <see cref="PixelLayoutOptions.ImageLabels"/>, using host-owned RGBA pixels.</summary>
public interface IDiagramImageResolver {
    /// <summary>Tries to resolve an image without copying its source reference or pixel buffer.</summary>
    /// <param name="reference">The decoded, trimmed image reference. The library does not fetch it.</param>
    /// <param name="span">The value's UTF-16 range in the original source, retaining authored escapes; empty for a label image, whose reference is its checked URL.</param>
    /// <param name="image">Immutable pixels that remain usable for the lifetime of every scene using them.</param>
    /// <returns>True when available; false or a default image keeps the readable missing-image fallback.</returns>
    bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image);
}
