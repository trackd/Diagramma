namespace Diagramma.Layout.Pixels;

internal static partial class GraphEngines {
    /// <summary>
    /// Mermaid 13's peers of layered (mermaid-base/src/registry.ts <c>PEER_LAYOUTS</c>): <c>swimlane</c> and <c>compass</c>, which
    /// any graph type may pick. False, leaving <paramref name="placed"/> unset, for any other engine, or for a graph with ports,
    /// which neither engine has and which the layered engine lays out instead. A <paramref name="twoSided"/> graph is a mindmap's,
    /// whose edges run from parent to child whichever way they are ranked.
    /// </summary>
    private static bool TryArrangePeer(LayeredGraph graph, FlowDirection direction, in LayeredSpacing spacing, in LayoutSettings options, bool twoSided, ReadOnlyMemory<char>[]? ids, out bool placed) {
        switch (options.Engine) {
            case GraphEngine.Swimlane when TidyTree.Supports(graph):
                placed = LaneLayout.Arrange(graph, direction, spacing, options.AvailableWidth, twoSided, options.LaneTuning, ids);
                return true;
            case GraphEngine.Compass when CompassEngine.Supports(graph):
                placed = CompassEngine.Arrange(graph, direction, spacing, twoSided);
                return true;
            default:
                placed = false;
                return false;
        }
    }
}
