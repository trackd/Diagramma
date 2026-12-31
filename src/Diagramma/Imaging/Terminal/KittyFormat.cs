namespace Diagramma;

/// <summary>Pixel format sent to a kitty-protocol terminal.</summary>
public enum KittyFormat : byte {
    /// <summary><c>f=32</c>: four bytes per pixel, R, G, B, A.</summary>
    Rgba,
    /// <summary><c>f=24</c>: three bytes per pixel; alpha is dropped. Smaller, for opaque images.</summary>
    Rgb,
}
