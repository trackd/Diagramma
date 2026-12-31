namespace Diagramma;

/// <summary>What a kitty delete command (<c>a=d</c>) asks for besides removing the placements.</summary>
[Flags]
public enum KittyDeleteOptions : byte {
    /// <summary>Keep the image data (<c>d=i</c>) and let the terminal reply.</summary>
    None = 0,
    /// <summary>Also free the image data (<c>d=I</c> rather than <c>d=i</c>).</summary>
    FreeData = 1,
    /// <summary>Suppress the terminal's reply (<c>q=2</c>).</summary>
    Quiet = 2,
}
