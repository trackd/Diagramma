namespace Diagramma.Layout.Pixels;

/// <summary>
/// The engine that places a graph diagram's boxes (Mermaid 13's <c>layout</c>). <see cref="Default"/> is the type's own:
/// layered for most, the two-sided tree for mindmap, compass for architecture.
/// </summary>
internal enum GraphEngine : byte {
    Default,
    /// <summary><c>layered</c> (alias <c>dagre</c>) on a type whose own engine is another.</summary>
    Layered,
    /// <summary><c>tidy-tree</c>: Mermaid's <c>@mermaid-js/layout-tidy-tree</c> plugin, built in here.</summary>
    TidyTree,
    /// <summary><c>grid</c>: Mermaid's <c>@mermaid-js/layout-grid</c> plugin, built in here.</summary>
    Grid,
    /// <summary><c>swimlane</c>: Mermaid 13's lanes engine, a peer of layered any graph type may pick (<see cref="LaneLayout"/>).</summary>
    Swimlane,
    /// <summary><c>compass</c>: Mermaid 13's grid engine, a peer of layered any graph type may pick (<see cref="CompassEngine"/>).</summary>
    Compass,
}

/// <summary>The seam where a lowering lays its <see cref="LayeredGraph"/> out with the engine its options name.</summary>
internal static partial class GraphEngines {
    /// <summary>
    /// Places <paramref name="graph"/> with <paramref name="options"/>' engine: tidy-tree or grid when asked for and the graph
    /// has no ports, else layered. False when the layout exceeds <see cref="LayeredSpacing.MaxVertices"/>, or the grid rejects
    /// it (its error is reported). Call once.
    /// </summary>
    /// <param name="graph">The sized graph.</param>
    /// <param name="direction">The diagram's direction.</param>
    /// <param name="spacing">The gaps and the vertex limit.</param>
    /// <param name="options">The options, whose <see cref="LayoutSettings.Engine"/> picks the engine.</param>
    /// <param name="twoSided">Whether tidy-tree's <c>auto</c> orientation is two-sided (mindmap).</param>
    /// <param name="ids">The items' ids as the author wrote them, by item: the grid keys <c>grid.placements</c> by them, and the automatic lane order starts from them.</param>
    /// <param name="own">The items' own placements (a flowchart's <c>@{ row, column }</c>), by item, which the grid reads over the map.</param>
    internal static bool Arrange(LayeredGraph graph, FlowDirection direction, in LayeredSpacing spacing, in LayoutSettings options, bool twoSided = false, ReadOnlyMemory<char>[]? ids = null, GridRawPlacement[]? own = null) {
        LayoutBudget.Begin();
        return TryArrangePeer(graph, direction, spacing, options, twoSided, ids, out bool placed) ? placed
            : options.Engine switch {
                GraphEngine.TidyTree when TidyTree.Supports(graph) => TidyTree.Arrange(graph, direction, spacing, options.TidyTreeOrientation, twoSided),
                GraphEngine.Grid when GridLayout.Supports(graph) => GridLayout.Arrange(graph, spacing, options.Grid, ids, own),
                _ => graph.Arrange(direction, spacing),
            };
    }

    /// <summary>
    /// Architecture's arm: whether <paramref name="engine"/> reads the sides an edge names itself (Mermaid 13's
    /// <c>readsSides</c> in diagram-architecture/src/layout/engine.ts): architecture's own compass and swimlane. Every other
    /// engine is a flow engine, which places by its own rules; architecture draws its lines again from their sides
    /// (<see cref="HonourSides"/>) and warns what it leaves out.
    /// </summary>
    internal static bool ReadsSides(GraphEngine engine) => engine is GraphEngine.Default or GraphEngine.Compass or GraphEngine.Swimlane;
}
