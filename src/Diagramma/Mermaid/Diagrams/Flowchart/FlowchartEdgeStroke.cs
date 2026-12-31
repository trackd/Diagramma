namespace Diagramma.Mermaid;

/// <summary>How a link's line is drawn, here and in block diagrams: <c>--</c>, <c>-.</c>, <c>==</c> or <c>~~~</c>.</summary>
public enum FlowchartEdgeStroke : byte {

    /// <summary>Normal.</summary>
    Normal,

    /// <summary>Dotted.</summary>
    Dotted,

    /// <summary>Thick.</summary>
    Thick,

    /// <summary>Not drawn; it only places its ends.</summary>
    Invisible,

}
