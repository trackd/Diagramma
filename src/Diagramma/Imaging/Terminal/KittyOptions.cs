namespace Diagramma;

/// <summary>
/// Options for one kitty graphics transmit-and-display command (<c>a=T</c>). Zero ids and sizes are omitted.
/// The default sends RGBA, uncompressed, in quiet mode.
/// </summary>
public readonly record struct KittyOptions {
    /// <summary>Image id (<c>i=</c>); 0 omits it. Keep ids stable to replace or delete an image later.</summary>
    public uint ImageId { get; init; }
    /// <summary>Placement id (<c>p=</c>); 0 omits it.</summary>
    public uint PlacementId { get; init; }
    /// <summary>Columns to scale the image into (<c>c=</c>); 0 omits it.</summary>
    public int Columns { get; init; }
    /// <summary>Rows to scale the image into (<c>r=</c>); 0 omits it.</summary>
    public int Rows { get; init; }
    /// <summary>Z-index (<c>z=</c>); 0 omits it. Negative values put the image under the terminal's text, which suits host-drawn labels.</summary>
    public int ZIndex { get; init; }
    /// <summary>Pixel format (<c>f=</c>).</summary>
    public KittyFormat Format { get; init; }
    /// <summary>Whether to compress the pixels (<c>o=z</c>).</summary>
    public bool Compress { get; init; }
    /// <summary>Let the terminal answer with OK or error replies; by default <c>q=2</c> silences them.</summary>
    public bool Responses { get; init; }
    /// <summary>Leave the cursor where it was (<c>C=1</c>) instead of moving it past the image.</summary>
    public bool KeepCursor { get; init; }
}
