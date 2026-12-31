using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowContainerRoutingTests {
    [Theory]
    [InlineData("linear")]
    [InlineData("step")]
    [InlineData("basis")]
    public void MultipleConnections_RetainLabelsAndStylesAndRunStraight(string curve) {
        string source = "agentflow-beta RL\nflow work[Work]\nA[Task] --> B[Next]\nend\nwork -->|Start| A\nA --x|Retry| work\n"
            + $"linkStyle 1,2 interpolate {curve} stroke:#123456,stroke-width:3px";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true,
            out PixelSceneBuilder? builder, out Vector2 size, out FlowchartPixelLayout? layout));
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Equal(new[] { "Start", "Retry" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge && part.Text.Length > 0).Select(part => part.Text));
        Assert.All(layout.Drawn, drawing => Assert.True(drawing.Curve.Length >= 4));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg);
        Assert.Contains("stroke-width=\"3\"", svg);
        // Both run along the ranks, beside each other, so that no curve has anything to bend.
        float first = layout.Drawn[^2].Curve[0].Y, second = layout.Drawn[^1].Curve[0].Y;
        Assert.All(layout.Drawn[^2].Curve, point => Assert.Equal(first, point.Y, 0.1f));
        Assert.All(layout.Drawn[^1].Curve, point => Assert.Equal(second, point.Y, 0.1f));
        Assert.True(MathF.Abs(first - second) >= 8);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BendsInRanksOfBendsAlone_AreLeftOutWhileRoutesStayClear() {
        // Mermaid 13's layered engine cuts an edge only where it passes a rank that holds something (layered.ts, straighten and
        // the pieces after it): a bend in a rank of bends alone is no place to turn. Where leaving one out would take a line through
        // a box, as Severity to Audit past the Resolution Agent frame would, the edge keeps its bends and still runs at right angles.
        const string Source = """
            agentflow-beta TB
              connector llm["LLM API"]
              global
                policy["Support Policy"]@{ shape: refdoc }
              end
              flow triage["Triage Agent"]
                ticket["ticket"]@{ shape: input }
                classify["classify_intent"]@{ shape: tool }
                severity["Severity?"]@{ shape: decision }
                ticket --> classify --> severity
              end
              flow resolve["Resolution Agent"]
                draft["draft_reply"]@{ shape: task }
                send["send_reply"]@{ shape: action }
                draft --> send
              end
              flow audit["Audit"]
                record["record_outcome"]@{ shape: task }
              end
              audit@{ view: "collapsed" }
              severity -->|"low"| resolve
              severity --x audit
              classify -.- policy
              resolve --> audit
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, true,
            out _, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(7, layout.Drawn.Count);
        foreach ((Vector2[] route, _) in layout.Drawn) {
            for (int i = 1; i < route.Length; i++) {
                Vector2 run = route[i] - route[i - 1];
                Assert.True(MathF.Min(MathF.Abs(run.X), MathF.Abs(run.Y)) < 0.5f, $"{route[i - 1]} to {route[i]}");
            }
        }
    }

    [Fact]
    public void ContainerRoutes_RespectTheLayoutVertexBudget() {
        const string baseline = "agentflow-beta\nflow work[Work]\nA\nend";
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(baseline, new PixelLayoutOptions { MaxVertices = 2 }));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(baseline + "\nwork --> A");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxVertices = 2 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyVertices, diagnostic.Code);
        MermaidDocument fits = context.ParseReused(baseline + "\nwork --> A");
        Assert.IsType<PixelScene>(OrNull.Arrange(fits, new PixelLayoutOptions { MaxVertices = 100 }));
    }

    [Theory]
    [InlineData("TB", false)]
    [InlineData("BT", false)]
    [InlineData("LR", false)]
    [InlineData("RL", false)]
    [InlineData("TB", true)]
    [InlineData("BT", true)]
    [InlineData("LR", true)]
    [InlineData("RL", true)]
    public void ContainerMemberEdges_DrawBoundaryToMemberWithSourceAndHitTesting(string direction, bool reverse) {
        string statement = reverse ? "A -->|Return| work" : "work -->|Start| A";
        string source = $"agentflow-beta {direction}\nflow work[Order processing]\nA[Receive order] --> B[Store order]\nend\n{statement}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out FlowchartPixelLayout? layout));
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == (reverse ? "Return" : "Start"));
        Assert.Equal(reverse ? "A" : "work", scene.Parts[edge.From].Id);
        Assert.Equal(reverse ? "work" : "A", scene.Parts[edge.To].Id);
        Assert.True(edge.Directed);
        Assert.Equal(statement[statement.IndexOf("-->", StringComparison.Ordinal)..], document.Text(edge.SourceSpan!.Value).ToString());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Vector2[] route = layout.Drawn[^1].Route;
        // The link runs along the ranks, between the member and the frame's first side.
        Assert.Equal(2, route.Length);
        LayeredGraph.Item container = layout.Graph.Items[layout.Boxes.ToList().FindIndex(box => document.Text(document.Row(box.Row).Span).StartsWith("flow work"))];
        Vector2 port = reverse ? route[^1] : route[0];
        bool upright = direction is "TB" or "BT";
        float side = direction switch { "TB" => container.Top, "BT" => container.Bottom, "LR" => container.Left, _ => container.Right };
        // At the top the link starts under the title.
        Assert.InRange(MathF.Abs((upright ? port.Y : port.X) - side), 0, direction == "TB" ? 33 : 0.1f);
        Assert.InRange(upright ? port.X : port.Y, upright ? container.Left : container.Top, upright ? container.Right : container.Bottom);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(scene.Parts.ToList().IndexOf(edge));
        Assert.True(bounds.Max.X > bounds.Min.X);
        Vector2[] curve = layout.Drawn[^1].Curve;
        var hits = new List<int>();
        for (int index = 1; index + 2 < curve.Length; index += 3)
            hits.Add(scene.HitTest((curve[index - 1] + (3 * curve[index]) + (3 * curve[index + 1]) + curve[index + 2]) / 8));
        Assert.Contains(scene.Parts.ToList().IndexOf(edge), hits);
        Assert.Contains(reverse ? "Return" : "Start", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData("outer -->|Dispatch| A", false)]
    [InlineData("A --x|Failure| outer", false)]
    [InlineData("outer -.-|Reference| inner", false)]
    [InlineData("inner -->|Return| outer", false)]
    [InlineData("outer -->|Dispatch| A", true)]
    public void NestedAndCollapsedMembers_KeepVisibleEndpointsAndAvoidOtherNodes(string statement, bool collapsed) {
        string source = "agentflow-beta LR\nflow outer[Outer]\nflow inner[Inner]" + (collapsed ? "@{ view: collapsed }" : "")
            + "\nA[Task] --> B[Another task]\nend\nC[Unrelated task]\nend\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 240 };
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out FlowchartPixelLayout? layout));
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text.Length > 0);
        Assert.Equal(statement.StartsWith("outer", StringComparison.Ordinal) ? "outer" : statement.StartsWith("inner", StringComparison.Ordinal) ? "inner" : "A", scene.Parts[edge.From].Id);
        Assert.Equal(statement.EndsWith("outer", StringComparison.Ordinal) ? "outer" : collapsed || statement.EndsWith("inner", StringComparison.Ordinal) ? "inner" : "A", scene.Parts[edge.To].Id);
        Assert.Equal(!statement.Contains("-.-", StringComparison.Ordinal), edge.Directed);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Vector2[] route = layout.Drawn[^1].Route;
        Assert.True(route.Length >= 2);
        LayeredGraph.Item frame = layout.Graph.Items[layout.Boxes.ToList().FindIndex(box => box.Label == "Outer")];
        Assert.All(route, point => {
            Assert.InRange(point.X, frame.Left - 0.1f, frame.Right + 0.1f);
            Assert.InRange(point.Y, frame.Top - 0.1f, frame.Bottom + 0.1f);
        });
        for (int item = 0; item < layout.Boxes.Count; item++) {
            if (layout.Boxes[item].IsCluster || item == edge.From || item == edge.To)
                continue;
            LayeredGraph.Item box = layout.Graph.Items[item];
            for (int index = 1; index < route.Length; index++) {
                var min = Vector2.Min(route[index - 1], route[index]);
                var max = Vector2.Max(route[index - 1], route[index]);
                Assert.False(min.X < box.Right - 0.1f && max.X > box.Left + 0.1f && min.Y < box.Bottom - 0.1f && max.Y > box.Top + 0.1f);
            }
        }
    }
}
