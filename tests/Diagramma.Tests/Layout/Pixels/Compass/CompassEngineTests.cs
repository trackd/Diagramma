using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Tests.Layout.Pixels.Swimlanes;

namespace Diagramma.Tests.Layout.Pixels.Compass;

/// <summary>
/// Mermaid 13's <c>compass</c> engine for graph types other than architecture (core/src/layout/compass, D326, D327): sides
/// from the direction, architecture's grid placement with clusters as solid blocks, and its compass routes.
/// </summary>
public sealed class CompassEngineTests {
    private static readonly LayeredSpacing Spacing = new(20, 40, 10, 8, 100_000);

    [Theory]
    [InlineData(FlowDirection.Down, 0, 1)]
    [InlineData(FlowDirection.Up, 0, -1)]
    [InlineData(FlowDirection.Right, 1, 0)]
    [InlineData(FlowDirection.Left, -1, 0)]
    internal void SidesFromTheDirection_PutTheTargetOneCellOn_AndRouteStraight(FlowDirection direction, int dx, int dy) {
        var graph = new LayeredGraph();
        int a = graph.AddNode(60, 30), b = graph.AddNode(40, 20);
        graph.AddEdge(a, b);
        Assert.True(CompassEngine.Arrange(graph, direction, Spacing));
        Vector2 step = graph.Items[b].Center - graph.Items[a].Center;
        Assert.Equal((MathF.Sign(step.X), MathF.Sign(step.Y)), (dx, dy));
        // In line: the cells share a column or a row, and the route is one straight run from side to side.
        ReadOnlySpan<Vector2> route = graph.Route(0);
        Assert.Equal(2, route.Length);
        Assert.Equal(dx == 0 ? graph.Items[a].X : graph.Items[a].Y, dx == 0 ? graph.Items[b].X : graph.Items[b].Y);
    }

    [Fact]
    public void Siblings_TakeTheNextCellsAside_AndTheGapIsMermaids60() {
        var graph = new LayeredGraph();
        int a = graph.AddNode(40, 20), b = graph.AddNode(40, 20), c = graph.AddNode(40, 20);
        graph.AddEdge(a, b);
        graph.AddEdge(a, c);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        Assert.Equal(graph.Items[b].Y, graph.Items[c].Y);
        Assert.Equal(60, graph.Items[b].Top - graph.Items[a].Bottom, 3);
        Assert.Equal(graph.Items[a].X, graph.Items[b].X, 3);
        Assert.True(graph.Items[c].X > graph.Items[b].X);
    }

    [Fact]
    public void Cluster_IsASolidBlock_HoldingOnlyItsMembers() {
        var graph = new LayeredGraph();
        int group = graph.AddCluster(new Insets(10, 30, 10, 10));
        int a = graph.AddNode(40, 20, group), b = graph.AddNode(40, 20, group), c = graph.AddNode(40, 20);
        graph.AddEdge(a, b);
        graph.AddEdge(c, a);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        LayeredGraph.Item g = graph.Items[group];
        foreach (int member in (ReadOnlySpan<int>)[a, b])
            Assert.True(graph.Items[member].Left >= g.Left && graph.Items[member].Right <= g.Right && graph.Items[member].Top >= g.Top + 30 && graph.Items[member].Bottom <= g.Bottom);
        Assert.True(graph.Items[c].Bottom <= g.Top);
    }

    [Fact]
    public void Disconnected_PartsGoToTheRight() {
        var graph = new LayeredGraph();
        int a = graph.AddNode(40, 20), b = graph.AddNode(40, 20);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        Assert.Equal(graph.Items[a].Y, graph.Items[b].Y);
        Assert.True(graph.Items[b].Left - graph.Items[a].Right >= 60 - 0.01f);
    }

    private static LayeredGraph Crossed(float width, float height) {
        // Two boxes over two, each linked to the one below and one of them also aslant: both slants turn halfway, on one track.
        var graph = new LayeredGraph();
        int a = graph.AddNode(width, height), b = graph.AddNode(width, height), c = graph.AddNode(width, height), d = graph.AddNode(width, height), e = graph.AddNode(width, height);
        graph.AddEdge(a, b);
        graph.AddEdge(c, d);
        graph.AddEdge(a, e);
        graph.AddEdge(c, b);
        graph.AddEdge(d, e);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        return graph;
    }

    private static int SharedRuns(LayeredGraph graph) {
        int shared = 0;
        for (int e = 0; e < graph.Edges.Length; e++) {
            for (int f = 0; f < e; f++) {
                if (graph.Edges[e].From == graph.Edges[f].From || graph.Edges[e].To == graph.Edges[f].To)
                    continue;
                ReadOnlySpan<Vector2> one = graph.Route(e), other = graph.Route(f);
                for (int i = 1; i < one.Length; i++) {
                    for (int j = 1; j < other.Length; j++) {
                        if (one[i].Y == one[i - 1].Y && other[j].Y == other[j - 1].Y && MathF.Abs(one[i].Y - other[j].Y) < 7
                            && MathF.Min(MathF.Max(one[i].X, one[i - 1].X), MathF.Max(other[j].X, other[j - 1].X)) - MathF.Max(MathF.Min(one[i].X, one[i - 1].X), MathF.Min(other[j].X, other[j - 1].X)) > 10) {
                            shared++;
                        }
                    }
                }
            }
        }
        return shared;
    }

    [Theory]
    [InlineData(40, 20)]
    [InlineData(120, 60)]
    [InlineData(60, 90)]
    public void LinksOfDifferentBoxes_ShareNoTrack(float width, float height) => Assert.Equal(0, SharedRuns(Crossed(width, height)));

    // Mermaid 13 (compass.ts placeLabel) puts a label on the longest level run that holds it, else on the longest run; two labels of a box on each other.
    [Theory]
    [InlineData(150, 40)]
    [InlineData(60, 80)]
    public void LoopsOfOneBox_Nest_EachUnderALabelOfItsOwn(float width, float height) {
        var graph = new LayeredGraph();
        int a = graph.AddNode(width, height), b = graph.AddNode(width, height);
        graph.AddEdge(a, b);
        graph.AddEdge(b, b, 40, 20);
        graph.AddEdge(b, b, 40, 20);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        Vector2[] inner = graph.Route(1).ToArray(), outer = graph.Route(2).ToArray();
        LayeredGraph.Item box = graph.Items[b];
        (float right, float bottom) = (inner.Max(p => p.X), inner.Max(p => p.Y));
        Assert.Equal((right + 12, bottom + 12), (outer.Max(p => p.X), outer.Max(p => p.Y)));
        Vector2 one = graph.Edges[1].Label, two = graph.Edges[2].Label;
        if (right - box.X >= 48)
            Assert.Equal((right + box.X) / 2, one.X, 3);
        else
            Assert.Equal(box.Y, one.Y, 3);
        Assert.False(MathF.Abs(one.X - two.X) < 40 && MathF.Abs(one.Y - two.Y) < 20);
        foreach (Vector2 label in (Vector2[])[one, two])
            Assert.False(MathF.Abs(label.X - box.X) < (width + 40) / 2 && MathF.Abs(label.Y - box.Y) < (height + 20) / 2);
    }

    [Fact]
    public void EndMovedAlongItsSide_RunsOnToTheMiddle_WhereTheOutlineCutsIt() {
        // Two links into the first box, one moved aside: off the middle a diamond's slope starts farther in than its box.
        var graph = new LayeredGraph();
        for (int i = 0; i < 4; i++)
            graph.AddNode(100, 100);
        graph.AddEdge(0, 1);
        graph.AddEdge(2, 0);
        graph.AddEdge(3, 0);
        graph.AddEdge(2, 1);
        graph.AddEdge(0, 2);
        Assert.True(CompassEngine.Arrange(graph, FlowDirection.Down, Spacing));
        int moved = 0;
        for (int e = 0; e < graph.Edges.Length; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            Check(graph.Items[graph.Edges[e].From], route[0]);
            Check(graph.Items[graph.Edges[e].To], route[^1]);
        }
        Assert.Equal(1, moved);

        void Check(LayeredGraph.Item item, Vector2 end) {
            if (MathF.Abs(end.X - item.X) < 1)
                return;
            moved++;
            Assert.Equal(item.Y, end.Y, 3);
        }
    }

    private static string Svg(string source, GraphEngine engine) {
        using MermaidDocument document = SceneParser.Parse(source);
        PixelScene? scene = SceneParser.Arrange(document, new LayoutSettings { Engine = engine });
        Assert.NotNull(scene);
        return new ImageRenderer().RenderSvg(scene);
    }

    [Theory]
    [MemberData(nameof(LaneLayoutTests.GraphTypes), MemberType = typeof(LaneLayoutTests))]
    public void EveryGraphType_DrawsOnTheGrid_WithoutNaN_AndUnlikeLayered(string source) {
        string compass = Svg(source, GraphEngine.Compass);
        Assert.DoesNotContain("NaN", compass, StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", compass, StringComparison.Ordinal);
        Assert.NotEqual(Svg(source, GraphEngine.Default), compass);
    }
}
