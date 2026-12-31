namespace Diagramma.Mermaid;

/// <summary>The directions of a block arrow, <c>id&lt;["label"]&gt;(right)</c>.</summary>
public enum BlockArrowDirection : byte {
    /// <summary>Up.</summary>
    Up,
    /// <summary>Down.</summary>
    Down,
    /// <summary>Left.</summary>
    Left,
    /// <summary>Right.</summary>
    Right,
    /// <summary>Up down.</summary>
    UpDown,
    /// <summary>Left right.</summary>
    LeftRight,
    /// <summary>Up and left.</summary>
    UpLeft,
    /// <summary>Up and right.</summary>
    UpRight,
    /// <summary>Down and left.</summary>
    DownLeft,
    /// <summary>Down and right.</summary>
    DownRight,
    /// <summary>Up, down and left.</summary>
    UpDownLeft,
    /// <summary>Up, down and right.</summary>
    UpDownRight,
    /// <summary>Up, left and right.</summary>
    UpLeftRight,
    /// <summary>Down, left and right.</summary>
    DownLeftRight,
    /// <summary>All four directions.</summary>
    All,
}
