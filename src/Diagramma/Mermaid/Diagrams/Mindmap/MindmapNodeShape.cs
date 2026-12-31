namespace Diagramma.Mermaid;

/// <summary>The delimiters around a <see cref="MindmapNode"/>'s label.</summary>
public enum MindmapNodeShape : byte {
    /// <summary>Bare text.</summary>
    Default,
    /// <summary><c>id[label]</c>.</summary>
    Square,
    /// <summary><c>id(label)</c>.</summary>
    Rounded,
    /// <summary><c>id((label))</c>.</summary>
    Circle,
    /// <summary><c>id))label((</c>, drawn as an explosion.</summary>
    Bang,
    /// <summary><c>id)label(</c>, drawn as a cloud.</summary>
    Cloud,
    /// <summary><c>id{{label}}</c>.</summary>
    Hexagon,
}
