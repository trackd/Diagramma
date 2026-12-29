using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid;

/// <summary>How an edge of a flowchart looks. The default is a thin line with an arrowhead at its end.</summary>
/// <remarks>Start from one of the named arrows: <c>FlowchartArrow.Dotted with { Length = 2 }</c>.</remarks>
public readonly record struct FlowchartArrow {
    private readonly byte _end, _extraLength; // stored so that the default value is the usual arrow

    /// <summary>A dotted line.</summary>
    public static FlowchartArrow Dotted => new() { Line = FlowchartEdgeStroke.Dotted };

    /// <summary>A thick line.</summary>
    public static FlowchartArrow Thick => new() { Line = FlowchartEdgeStroke.Thick };

    /// <summary>A line without arrowheads.</summary>
    public static FlowchartArrow Open => new() { End = FlowchartArrowHead.None };

    /// <summary>A line with an arrowhead at both ends.</summary>
    public static FlowchartArrow TwoWay => new() { Start = FlowchartArrowHead.Arrow };

    /// <summary>Nothing is drawn, but the layout still holds both ends apart.</summary>
    public static FlowchartArrow Invisible => new() { Line = FlowchartEdgeStroke.Invisible, End = FlowchartArrowHead.None };

    /// <summary>The line.</summary>
    public FlowchartEdgeStroke Line { get; init; }

    /// <summary>What is drawn where the edge starts.</summary>
    public FlowchartArrowHead Start { get; init; }

    /// <summary>What is drawn where the edge ends.</summary>
    public FlowchartArrowHead End {
        get => (FlowchartArrowHead)(_end ^ (byte)FlowchartArrowHead.Arrow);
        init => _end = (byte)((byte)value ^ (byte)FlowchartArrowHead.Arrow);
    }

    /// <summary>The least number of ranks the edge spans in the layout, 1 to 100.</summary>
    public int Length {
        get => _extraLength + 1;
        init {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
            _extraLength = (byte)(value - 1);
        }
    }

    /// <summary>The colours of the line and its label.</summary>
    public MermaidStyle Style { get; init; }
}
