namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// The layout direction of a diagram, a subgraph or a composite. <c>TB</c> and <c>TD</c> are both <see cref="TopToBottom"/>;
/// the handle's <c>DirectionSpan</c> keeps the written spelling.
/// </summary>
public enum DiagramDirection : byte {
    /// <summary><c>TB</c> or <c>TD</c>.</summary>
    TopToBottom,
    /// <summary><c>BT</c>.</summary>
    BottomToTop,
    /// <summary><c>LR</c>.</summary>
    LeftToRight,
    /// <summary><c>RL</c>.</summary>
    RightToLeft,
}

/// <summary>The keyword and the layout flow of a <see cref="DiagramDirection"/>.</summary>
internal static class DiagramDirections {
    /// <summary>The direction's keyword: <c>TB</c>, <c>BT</c>, <c>LR</c> or <c>RL</c>.</summary>
    internal static string Keyword(DiagramDirection direction) => direction switch {
        DiagramDirection.BottomToTop => "BT",
        DiagramDirection.LeftToRight => "LR",
        DiagramDirection.RightToLeft => "RL",
        _ => "TB",
    };

    /// <summary>The way a layered layout flows for the direction.</summary>
    internal static Layout.Pixels.Layered.FlowDirection Flow(DiagramDirection direction) => direction switch {
        DiagramDirection.BottomToTop => Layout.Pixels.Layered.FlowDirection.Up,
        DiagramDirection.LeftToRight => Layout.Pixels.Layered.FlowDirection.Right,
        DiagramDirection.RightToLeft => Layout.Pixels.Layered.FlowDirection.Left,
        _ => Layout.Pixels.Layered.FlowDirection.Down,
    };
}
