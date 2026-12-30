namespace Diagramma.AspNetCore;

/// <summary>The kind of picture that a response has.</summary>
public enum DiagramFormat : byte {
    /// <summary><c>image/svg+xml</c>: sharp at every size, and small.</summary>
    Svg,

    /// <summary><c>image/png</c>: for what can't show an SVG, such as most mail programs.</summary>
    Png,
}
