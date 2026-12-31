using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaPixelTests {
    [Theory]
    [InlineData("context")]
    [InlineData("container")]
    [InlineData("component")]
    [InlineData("dynamic")]
    [InlineData("deployment")]
    public void Views_RenderNestedBoundariesAndAllKindsWithOriginalSourceMetadata(string view) {
        string source = "c4-beta " + view + "\nlegend off\naccTitle: System view\naccDescr: Describes the system\nperson user \"User\"\nsoftwareSystem system \"System\"\ngroup group1 \"Group\" {\ncontainer app \"Application\" \"Serves requests\" \"C#\"\ncomponent component1 \"Component\"\n}\ndeploymentNode host \"Host\" \"Region\" \"Linux\" instances \"3\" {\ninfrastructureNode proxy \"Proxy\"\n}\nuser --> app : \"Uses\" \"HTTPS\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.False(document.HasErrors);
        Assert.Equal("System view", scene.AccessibleTitle);
        Assert.Equal("Describes the system", scene.AccessibleDescription);
        Assert.Equal(7, scene.Parts.Count(part => part.Kind is ScenePartKind.Node or ScenePartKind.Group));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("user", scene.Parts[edge.From].Id);
        Assert.Equal("app", scene.Parts[edge.To].Id);
        Assert.Equal("Uses\n[HTTPS]", edge.Text);
        Assert.True(edge.Directed);
        foreach (ScenePart part in scene.Parts) {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.InRange(span.Start, 0, source.Length - 1);
            Assert.InRange(span.End, span.Start, source.Length);
        }
        Assert.Contains(scene.Parts, part => part.Id == "host" && part.Text == "Host\n[Linux] x3\nRegion");
        Assert.Equal(source, document.SourceText.ToString());
    }

    // Mermaid 13.0.0 draws a page of 525 by 184; its engine keeps the room of a frame's loops on both sides, its c4-beta page does not.
    [Fact]
    public void Page_IsFramedOnWhatIsDrawn() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\ngroup a \"Shop\" {\n  component b \"Cart\"\n}\na --> a : \"again\"\na --> a : \"once more\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((525, 184), scene.GetSize(new RasterOptions()));
    }

    [Theory]
    [InlineData("-->", false, true)]
    [InlineData("<--", false, true)]
    [InlineData("<-->", true, true)]
    [InlineData("---", false, false)]
    public void Arrows_ProjectSemanticEndpointsAndMarkers(string arrow, bool start, bool end) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\nperson a \"A\"\nsoftwareSystem b \"B\"\na " + arrow + " b");
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        PixelGraph.Line line = Assert.Single(graph.Lines);
        Assert.Equal(start ? EdgeMarker.Arrow : EdgeMarker.None, line.Start);
        Assert.Equal(end ? EdgeMarker.Arrow : EdgeMarker.None, line.End);
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(arrow == "<--" ? "b" : "a", scene.Parts[edge.From].Id);
        Assert.Equal(arrow == "<--" ? "a" : "b", scene.Parts[edge.To].Id);
    }

    [Fact]
    public void DynamicSteps_KeepDeclarationOrderAndDecodeEscapes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta dynamic\nlegend off\nperson a \"A\\nUser\"\nsoftwareSystem b \"B\"\n2: a --> b : \"Second\"\n1: b --> a : \"First\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(new[] { "2. Second", "1. First" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
        Assert.Contains(scene.Parts, part => part.Id == "a" && part.Text.StartsWith("A\nUser\n", StringComparison.Ordinal));
    }

    [Fact]
    public void Styles_ApplyKindsThenAuthoredTagsRegardlessOfStatementLocation() {
        const string source = "c4-beta\nlegend off\nstyle second fill:#00ff00\nperson a \"A\" :::first :::second\nsoftwareSystem b \"B\"\na --> b :::wire\nstyle person fill:#0000ff\nstyle first fill:#ff0000\nstyle second shape:cylinder\nstyle wire stroke:#123456, color:#654321, line:dotted";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        Assert.Equal(PixelShapes.Mermaid13Cylinder, graph.Boxes[0].Shape);
        Assert.Equal(0x00ff00, graph.Boxes[0].Fill);
        Assert.Equal(0x00ff00, graph.Boxes[0].Stroke);
        PixelGraph.Line edge = Assert.Single(graph.Lines);
        Assert.Equal(0x123456, edge.Stroke);
        Assert.Equal(0x654321, edge.Color);
        Assert.Equal((2f, 2f), edge.Style.StrokeDash);
    }

    [Fact]
    public void Styles_DrawAlphaColoursOverWhatLiesUnderThem() {
        // beta/paint.ts writes `#ff000080` as the fill and, with no stroke, the outline; the page shows through both.
        const string source = "c4-beta\nlegend off\nsoftwareSystem s \"Sys\" :::x\nsoftwareSystem t \"T\" :::y\ns --> t :::wire\nstyle x fill:#ff000080\nstyle y fill:#cf0a, stroke:rgba(127, 29, 29, 0.8)\nstyle wire stroke:rgb(37 99 235 / 60%)";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(Paint(0xff0000, 128), graph.Boxes[0].Fill);
        Assert.Equal(Paint(0xff0000, 128), graph.Boxes[0].Stroke);
        Assert.Equal(Paint(0xccff00, 170), graph.Boxes[1].Fill);
        Assert.Equal(Paint(0x7f1d1d, 204), graph.Boxes[1].Stroke);
        Assert.Equal(Paint(0x2563eb, 153), Assert.Single(graph.Lines).Stroke);

        static int Paint(int rgb, byte alpha) {
            return TextColor.FromInk(new RgbaColor(rgb, alpha)).Paint;
        }
    }

    [Theory]
    [InlineData(1, 100, 8, DiagnosticCode.TooManyNodes)]
    [InlineData(100, 0, 8, DiagnosticCode.TooManyEdges)]
    [InlineData(100, 100, 1, DiagnosticCode.NestingTooDeep)]
    public void HostBudgets_RejectWithoutLosingSource(int nodes, int edges, int depth, DiagnosticCode code) {
        const string source = "c4-beta\ngroup g \"G\" {\ngroup h \"H\" {\nperson a \"A\"\n}\n}\nsoftwareSystem b \"B\"\na --> b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = nodes, MaxEdges = edges, MaxDepth = depth }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code);
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("legend off\n", false)]
    [InlineData("legend off\nlegend on\n", true)]
    public void Legend_ShowsDistinctLeafKindsThenUsedColorTagsAndHonorsTheLastSetting(string setting, bool visible) {
        string source = "c4-beta\n" + setting + "group g \"Boundary\" {\nperson a \"A\" :::red\nperson b \"B\"\nperson ext \"External\" :::external\n}\nsoftwareSystem app \"App\"\na --> app :::wire\nstyle red fill:#ff0000\nstyle wire stroke:#123456\nstyle unused fill:#abcdef\nstyle external color:gray";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        string[] labels = drawing.Labels.Select(label => label.Value).ToArray();
        Assert.Equal(visible, labels.Contains("Legend", StringComparer.Ordinal));
        if (visible) {
            int heading = Array.IndexOf(labels, "Legend");
            Assert.Equal(new[] { "Person", "External Person", "Software System", "red", "wire" }, labels[(heading + 1)..]);
            Assert.DoesNotContain("unused", labels);
            Assert.DoesNotContain("Group", labels);
            Assert.All(drawing.Labels, label => Assert.InRange(label.Y, 0, size.Y));
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    /// <summary>A kind or tag is one entry however many lines and declarations it has, and each element reads the table, not the lines.</summary>
    [Fact]
    public void StyleBudget_CountsKindsAndTagsOnce() {
        string source = "c4-beta\n" + string.Concat(Enumerable.Range(0, 200).Select(static i => $"person p{i} \"P\"\n"))
            + string.Concat(Enumerable.Repeat("style person fill:red, stroke:blue\n", 5_000)) + "style person fill:#123456";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = 1 });
        Assert.True(scene is not null, string.Join(", ", document.Diagnostics.ToArray()));
        Assert.Contains("#123456", Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("person a \"Too long\"", 4, 100, DiagnosticCode.TextTooLong)]
    [InlineData("person a \"A\"\nstyle person fill:red\nstyle system fill:blue", 100, 1, DiagnosticCode.StyleLimitExceeded)]
    public void TextAndStyleBudgets_AreCheckedBeforeRendering(string body, int text, int styles, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\n" + body);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = text, MaxStyleEntries = styles }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code);
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void BoundaryHeaders_MoveAwayFromAnIncomingStraightRelationship(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\ndirection " + direction + "\nlegend off\ncontainer app \"Application\" {\ncomponent api \"API\"\n}\nperson user \"User\"\nuser --> api : \"Uses\"");
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        PixelGraph.Box header = graph.Boxes[0];
        PixelGraph.Box child = graph.Boxes[1];
        if (direction == "TB")
            Assert.True(MathF.Abs(header.LabelCenter.X - child.LabelCenter.X) > (header.LabelSize.X / 2) + 1);
        else
            Assert.Equal(child.LabelCenter.X, header.LabelCenter.X, 3);
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void SimpleConnections_AreStraightAndFollowTheAuthoredDirection(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\ndirection " + direction + "\nlegend off\nsoftwareSystem a \"A\"\nsoftwareSystem b \"B\"\na --> b");
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.Equal(2, route.Length);
        switch (direction) {
            case "TB":
                Assert.Equal(route[0].X, route[1].X, 3);
                Assert.True(route[0].Y < route[1].Y);
                break;
            case "BT":
                Assert.Equal(route[0].X, route[1].X, 3);
                Assert.True(route[0].Y > route[1].Y);
                break;
            case "LR":
                Assert.Equal(route[0].Y, route[1].Y, 3);
                Assert.True(route[0].X < route[1].X);
                break;
            case "RL":
                Assert.Equal(route[0].Y, route[1].Y, 3);
                Assert.True(route[0].X > route[1].X);
                break;
        }
    }

    [Theory]
    [InlineData("person a \"A\u0001B\"")]
    [InlineData("person a \"A\"\nsoftwareSystem b \"B\"\na --> b : \"Bad\u0001label\"")]
    [InlineData("title Bad\u0001title\nperson a \"A\"")]
    public void UndrawableControlCharacters_ProduceSourceDiagnosticsInsteadOfBrokenOutput(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\n" + body);
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.InvalidLabelText);
        Assert.Contains('\u0001', document.Text(diagnostic.Span).ToString());
    }
}
