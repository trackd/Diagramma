using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>
/// Agentflow edges as Mermaid 13's layered engine routes its <c>rounded</c> curve: at right angles, with ends spread along a
/// side and slid until the line runs straight, turns in the gap between ranks, and fine square dots for a connector link.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class AgentflowEdgeRouteTests {
    private const string Connector = """
        agentflow TB
          connector github["GitHub"]
          flow triage["Issue triage"]
            read["Read issues"]
            label["Label issues"]
            read --> label
            read -.- github
            github -.- label
          end
        """;

    private const string Loop = """
        agentflow TB
          flow editor["Editor"]
            draft["Draft"]
            check{"Good enough?"}
            publish["Publish"]
            draft --> check
            check -- no --> draft
            check -- yes --> publish
          end
        """;

    private const string Branches = """
        agentflow TB
          flow support["Support"]
            read["Read ticket"]
            kind{"Bug or question?"}
            bug["File a bug"]
            answer["Answer"]
            read --> kind
            kind -- bug --> bug
            kind -- question --> answer
          end
        """;

    private const string Research = """
        agentflow TB
          flow editor["Editor"]
            draft["Draft"]
            check{"Good enough?"}
            publish["Publish"]
            research["Research"]
            draft --> check
            check -- no --> draft
            check -- yes --> publish
            draft --> research
            research --> draft
          end
        """;

    private static FlowchartPixelLayout Arrange(string source, out PixelSceneBuilder scene, DiagramTheme? host = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = host ?? DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out scene, out _, out FlowchartPixelLayout? layout));
        return layout;
    }

    private static void AssertSquare(ReadOnlySpan<Vector2> route) {
        Assert.True(route.Length >= 2);
        for (int i = 1; i < route.Length; i++) {
            Vector2 step = route[i] - route[i - 1];
            Assert.True(MathF.Abs(step.X) < 0.01f || MathF.Abs(step.Y) < 0.01f, $"segment {route[i - 1]} -> {route[i]} is diagonal");
        }
    }

    [Theory]
    [InlineData(Connector)]
    [InlineData(Loop)]
    [InlineData(Branches)]
    [InlineData(Research)]
    public void EveryEdge_RunsAtRightAngles(string source) {
        FlowchartPixelLayout layout = Arrange(source, out _);
        Assert.NotEmpty(layout.Drawn);
        foreach ((Vector2[] route, _) in layout.Drawn)
            AssertSquare(route);
    }

    [Fact]
    public void OffsetBoxes_MoveTheirEndsSoTheLineRunsStraight() {
        FlowchartPixelLayout layout = Arrange(Connector, out _);
        // read --> label skips the rank GitHub is in, and runs down beside it in one straight line.
        Vector2[] route = layout.Drawn[0].Route;
        Assert.Equal(2, route.Length);
        Assert.Equal(route[0].X, route[1].X, 0.01f);
        // Each connector link meets GitHub straight above or below it.
        Assert.Equal(2, layout.Drawn[1].Route.Length);
        Assert.Equal(2, layout.Drawn[2].Route.Length);
    }

    [Fact]
    public void LoopBack_IsAParallelStraightLine() {
        FlowchartPixelLayout layout = Arrange(Loop, out _);
        Vector2[] down = layout.Drawn[0].Route, up = layout.Drawn[1].Route;
        Assert.Equal(2, down.Length);
        Assert.Equal(2, up.Length);
        Assert.True(up[0].Y > up[1].Y, "the loop runs back up");
        // Two ends on one side stay at least Mermaid's portPitch apart once settled.
        Assert.True(MathF.Abs(down[0].X - up[0].X) >= 16 - 0.01f);
    }

    [Fact]
    public void BranchLabels_SitOnTheirLines() {
        FlowchartPixelLayout layout = Arrange(Branches, out _);
        for (int edge = 1; edge <= 2; edge++) {
            Vector2[] route = layout.Drawn[edge].Route;
            Vector2 label = layout.DrawnLabel(edge);
            bool onLine = false;
            for (int i = 1; i < route.Length; i++) {
                Vector2 a = route[i - 1], b = route[i];
                if (MathF.Abs(a.X - b.X) < 0.01f && MathF.Abs(a.X - label.X) < 0.01f && label.Y > MathF.Min(a.Y, b.Y) && label.Y < MathF.Max(a.Y, b.Y))
                    onLine = true;
            }
            Assert.True(onLine, $"edge {edge}'s label leaves its line");
        }
    }

    [Fact]
    public void TurnsThatShareAGap_DoNotCross() {
        FlowchartPixelLayout layout = Arrange(Research, out _);
        for (int e = 0; e < layout.Drawn.Count; e++) {
            for (int o = e + 1; o < layout.Drawn.Count; o++)
                Assert.False(Cross(layout.Drawn[e].Route, layout.Drawn[o].Route), $"edges {e} and {o} cross");
        }

        static bool Cross(Vector2[] a, Vector2[] b) {
            for (int i = 1; i < a.Length; i++) {
                for (int j = 1; j < b.Length; j++) {
                    if (Proper(a[i - 1], a[i], b[j - 1], b[j]))
                        return true;
                }
            }
            return false;
        }

        static bool Proper(Vector2 p, Vector2 q, Vector2 r, Vector2 s) {
            static float Side(Vector2 o, Vector2 a, Vector2 b) {
                return ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));
            }

            float d1 = Side(r, s, p), d2 = Side(r, s, q), d3 = Side(p, q, r), d4 = Side(p, q, s);
            return d1 * d2 < 0 && d3 * d4 < 0;
        }
    }

    /// <summary>Where a route is at its start, on its one track and at its end: 13.0.0's own, read from its SVG.</summary>
    [Theory]
    [InlineData("a -->|label| b\n a --x|no| c", 0, 160, 72.1, 83)]
    [InlineData("a -->|label| b\n a --x|no| c", 1, 206, 72.1, 283)]
    public void LabelledFan_TakesMermaid13sTracks(string body, int edge, float leaves, float track, float arrives) {
        Vector2[] route = Arrange("agentflow-beta\n " + body, out _, DiagramTheme.Default).Drawn[edge].Route;
        Assert.Equal(4, route.Length);
        Assert.Equal(leaves, route[0].X, 0.05f);
        Assert.Equal(track, route[1].Y, 0.05f);
        Assert.Equal(track, route[2].Y, 0.05f);
        Assert.Equal(arrives, route[3].X, 0.05f);
    }

    /// <summary>
    /// Six links of one box over two ranks: 13.0.0 nests them on three tracks (72.1, 82.1 and 92.1) with no crossing. The one to
    /// d, which 13.0.0 turns aside by 37 px, runs straight (LayeredStraightTests).
    /// </summary>
    [Fact]
    public void FanOverTwoRanks_NestsItsTracksAsMermaid13() {
        FlowchartPixelLayout layout = Arrange("agentflow-beta\n a -- yes --> b\n a -- no --x c\n a -.- d\n a ---> e\n a -..- f\n a -->|ok| g", out _, DiagramTheme.Default);
        float?[] tracks = [72.1f, 82.1f, null, 92.1f, 82.1f, 72.1f];
        for (int e = 0; e < tracks.Length; e++) {
            Vector2[] route = layout.Drawn[e].Route;
            Assert.Equal(tracks[e] is null ? 2 : 4, route.Length);
            if (tracks[e] is { } track)
                Assert.Equal(track, route[1].Y, 0.05f);
        }
    }

    [Fact]
    public void SelfLoop_TurnsAtRightAngles() {
        // 13.0.0: M157.95,19.52 L184,19.52 L184,42.58 L157.95,42.58, its corners rounded.
        Vector2[] route = Arrange("agentflow-beta\n a --> a\n a --> b", out _, DiagramTheme.Default).Drawn[0].Route;
        AssertSquare(route);
        Assert.Equal(184, route.Max(static point => point.X), 0.05f);
        Assert.Equal(19.52f, route.Min(static point => point.Y), 0.05f);
        Assert.Equal(42.58f, route.Max(static point => point.Y), 0.05f);
    }

    [Fact]
    public void ConnectorLinks_AreFineSquareDots() {
        Arrange(Connector, out PixelSceneBuilder? scene);
        var dotted = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier && command.Dotted).ToList();
        Assert.Equal(2, dotted.Count);
        Assert.All(dotted, command => Assert.Equal((2f, 2f), command.Pattern));
    }

    [Fact]
    public void Frame_HasMermaidsRoundedSoftBorder() {
        FlowchartPixelLayout layout = Arrange(Connector, out _);
        FlowchartPixelLayout.Box frame = Assert.Single(layout.Boxes, box => box.IsCluster);
        Assert.Equal(10, frame.CornerRadius);
        Assert.Equal(0.75f * PixelScene.LinePixel, frame.StrokeWidth);
        Assert.True(frame.Outline.Length > 4, "rounded corners");
        LayeredGraph.Item item = layout.Graph.Items[Enumerable.Range(0, layout.Boxes.Count).First(i => layout.Boxes[i].IsCluster)];
        LayeredGraph.Item read = layout.Graph.Items[Enumerable.Range(0, layout.Boxes.Count).First(i => layout.Boxes[i].Label == "Read issues")];
        // groupPad on the side, titlePad below the title.
        Assert.True(read.Left - item.Left >= 20 - 0.01f);
        Assert.Equal(frame.Text.Size.Y + 16, read.Top - item.Top, 0.5f);
    }

    [Fact]
    public void FrameTitle_MovesOffTheLineThatCrossesIt() {
        FlowchartPixelLayout layout = Arrange("""
            agentflow TB
              trigger t["Weekdays at 09:00"]
              flow triage["Issue triage"]
                read["Read issues"]
              end
              t --> read
            """, out _, DiagramTheme.Default);
        // In the redux family's 14 px the title leaves this frame room to step aside; the classic family's 16 px title
        // (83 of the frame's 190 px) has none and stays centred, as Mermaid 13 draws it.
        FlowchartPixelLayout.Box frame = Assert.Single(layout.Boxes, box => box.IsCluster);
        Vector2[] route = layout.Drawn[0].Route;
        float half = frame.Text.Size.X / 2;
        Assert.True(MathF.Abs(frame.LabelCenter.X - route[0].X) >= half, "the title stays clear of the line");
    }
}
