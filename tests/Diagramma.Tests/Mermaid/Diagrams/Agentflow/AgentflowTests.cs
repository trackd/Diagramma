using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "reference.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceCorpus_PreservesInitialModelAndPixelContent(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        JsonElement expected = entry.GetProperty("expected");
        string source = entry.GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        AgentflowDiagram diagram = Assert.Single(All<AgentflowDiagram>(document));
        Assert.Equal("agentflow-beta", document.Text(diagram.KeywordSpan).ToString());
        if (expected.GetProperty("errors").GetInt32() > 0) {
            Assert.True(document.HasErrors);
            Assert.Null(OrNull.Arrange(document));
            return;
        }
        Assert.False(document.HasErrors);
        Assert.Equal(expected.GetProperty("warnings").EnumerateArray().Select(value => value.GetString()),
            document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Code switch {
                DiagnosticCode.AgentflowConnectorReplaced => "AGENTFLOW_CONNECTOR_REPLACED",
                DiagnosticCode.AgentflowMetadataDropped => "AGENTFLOW_METADATA_DROPPED",
                DiagnosticCode.AgentflowContainmentViolation => "CONTAINMENT_VIOLATION",
                DiagnosticCode.AgentflowViewIgnored => "AGENTFLOW_VIEW_IGNORED",
                _ => diagnostic.Code.ToString(),
            }));
        Assert.Equal(expected.GetProperty("direction").GetString() switch {
            "BT" => DiagramDirection.BottomToTop,
            "LR" => DiagramDirection.LeftToRight,
            "RL" => DiagramDirection.RightToLeft,
            _ => DiagramDirection.TopToBottom,
        }, diagram.Direction);
        FlowchartNode[] nodes = All<FlowchartNode>(document).Where(node => node.Node.Kind == SyntaxKind.FlowchartNode).OrderBy(node => node.Id.ToString()).ToArray();
        JsonElement[] referenceNodes = expected.GetProperty("nodes").EnumerateArray().OrderBy(node => node.GetProperty("id").GetString()).ToArray();
        Assert.Equal(referenceNodes.Length, nodes.Length);
        for (int index = 0; index < nodes.Length; index++) {
            FlowchartNode node = nodes[index];
            JsonElement reference = referenceNodes[index];
            Assert.Equal(reference.GetProperty("id").GetString(), node.Id.ToString());
            Assert.Equal(reference.GetProperty("label").GetString(), new AgentflowNode(node.Node).GetLabelText());
            Assert.Equal(reference.GetProperty("shape").GetString(), node.Shape switch {
                FlowchartNodeShape.Subroutine => "fr-rect",
                FlowchartNodeShape.LeanRight => "lean-r",
                FlowchartNodeShape.Rhombus => "diam",
                FlowchartNodeShape.Hexagon => "hex",
                FlowchartNodeShape.Document => "lin-doc",
                _ => "rounded",
            });
            var agent = new AgentflowNode(node.Node);
            Assert.Equal(reference.GetProperty("connector").GetBoolean(), agent.IsConnector);
            Assert.Equal(reference.GetProperty("global").GetBoolean(), agent.IsGlobal);
            Assert.Equal(reference.GetProperty("collapsedInto").GetString(), agent.TryGetCollapsedInto(out AgentflowNode hiding) ? hiding.Id.ToString() : null);
            Assert.Equal(reference.GetProperty("parent").GetString(), agent.TryGetParent(out AgentflowNode agentParent) ? agentParent.Id.ToString() : null);
            Assert.Equal(node.Id.ToString(), document.Text(node.IdSpan).ToString());
        }
        AgentflowNode[] flows = All<AgentflowNode>(document).Where(node => node.IsFlow).OrderBy(node => node.Id.ToString()).ToArray();
        JsonElement[] referenceFlows = expected.GetProperty("flows").EnumerateArray().OrderBy(flow => flow.GetProperty("id").GetString()).ToArray();
        Assert.Equal(referenceFlows.Length, flows.Length);
        for (int index = 0; index < flows.Length; index++) {
            Assert.Equal(referenceFlows[index].GetProperty("id").GetString(), flows[index].Id.ToString());
            Assert.Equal(referenceFlows[index].GetProperty("collapsed").GetBoolean(), flows[index].IsCollapsed);
            Assert.Equal(referenceFlows[index].GetProperty("parent").GetString(), flows[index].TryGetParent(out AgentflowNode flowParent) ? flowParent.Id.ToString() : null);
            Assert.Equal(referenceFlows[index].GetProperty("collapsedInto").GetString(), flows[index].TryGetCollapsedInto(out AgentflowNode outer) ? outer.Id.ToString() : null);
        }
        FlowchartEdge[] edges = All<FlowchartEdge>(document).ToArray();
        JsonElement[] referenceEdges = expected.GetProperty("edges").EnumerateArray().ToArray();
        Assert.Equal(referenceEdges.Length, edges.Length);
        for (int index = 0; index < edges.Length; index++) {
            Assert.Equal(referenceEdges[index].GetProperty("from").GetString(), edges[index].From.Id.ToString());
            Assert.Equal(referenceEdges[index].GetProperty("to").GetString(), edges[index].To.Id.ToString());
            Assert.Equal(referenceEdges[index].GetProperty("label").GetString(), edges[index].Label.ToString());
            Assert.Equal(referenceEdges[index].GetProperty("semantic").GetString(), edges[index].Line == FlowchartEdgeStroke.Dotted
                ? "reference" : edges[index].ToEnd == FlowchartArrowHead.Cross ? "failure" : "sequence");
        }
        (int Index, int Parent, string Id, bool IsCollapsed, bool IsGlobal, bool IsConnector)[] sourceNodes = All<AgentflowNode>(document).Select(node => (node.Node.Index, Parent: node.Node.Parent.Index,
            Id: node.Id.ToString(), node.IsCollapsed, node.IsGlobal, node.IsConnector)).ToArray();
        (int, int)[] sourceEdges = edges.Select(edge => (edge.From.Node.Index, edge.To.Node.Index)).ToArray();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(sourceNodes, All<AgentflowNode>(document).Select(node => (node.Node.Index, Parent: node.Node.Parent.Index,
            Id: node.Id.ToString(), node.IsCollapsed, node.IsGlobal, node.IsConnector)).ToArray());
        Assert.Equal(sourceEdges, All<FlowchartEdge>(document).Select(edge => (edge.From.Node.Index, edge.To.Node.Index)).ToArray());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        JsonElement[] visibleNodes = expected.GetProperty("visibleNodes").EnumerateArray().ToArray();
        JsonElement[] visibleEdges = expected.GetProperty("visibleEdges").EnumerateArray().ToArray();
        Assert.Equal(visibleNodes.Length, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(visibleEdges.Length, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        ScenePart[] sceneEdges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        for (int index = 0; index < sceneEdges.Length; index++) {
            Assert.Equal(visibleEdges[index].GetProperty("from").GetString(), scene.Parts[sceneEdges[index].From].Id);
            Assert.Equal(visibleEdges[index].GetProperty("to").GetString(), scene.Parts[sceneEdges[index].To].Id);
            Assert.Equal(visibleEdges[index].GetProperty("semantic").GetString() != "reference", sceneEdges[index].Directed);
            Assert.True(sceneEdges[index].SourceSpan.HasValue);
        }
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] labels = root.Descendants(svg + "text").Select(element => element.Value).ToArray();
        foreach (JsonElement node in visibleNodes) {
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == node.GetProperty("id").GetString());
            Assert.Equal(node.GetProperty("label").GetString(), part.Text);
            Assert.Contains(node.GetProperty("label").GetString()!, string.Join(" ", labels));
        }
        foreach (JsonElement flow in expected.GetProperty("visibleGroups").EnumerateArray()) {
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Id == flow.GetProperty("id").GetString());
            Assert.Equal(flow.GetProperty("label").GetString(), part.Text);
            if (!string.IsNullOrEmpty(part.Text))
                Assert.Contains(part.Text, labels);
        }
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
        Assert.Equal(raster.Width * raster.Height * 4, raster.Pixels.Length);
    }

    [Theory]
    [InlineData("subgraph work\nA\nend")]
    public void UnsupportedScopes_ReportErrorsInsteadOfInventingNodes(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\n" + body);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidEdge);
        Assert.Null(OrNull.Arrange(document));
    }

    [Fact]
    public void Styles_ReachSvgAndCpuAndRetainSourceNavigation() {
        const string source = "agentflow-beta LR\nA[Start]:::task --> B[End]\nclassDef task fill:#123456,color:#ffffff\nstyle B fill:#654321";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg);
        Assert.Contains("#654321", svg);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        var colors = new HashSet<int>();
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int offset = 0; offset < pixels.Length; offset += 4)
            colors.Add((pixels[offset] << 16) | (pixels[offset + 1] << 8) | pixels[offset + 2]);
        Assert.Contains(0x123456, colors);
        Assert.Contains(0x654321, colors);
        int node = scene.Parts.ToList().FindIndex(part => part.Id == "A");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
        Assert.Equal(node, scene.HitTest((bounds.Min + bounds.Max) / 2));
        Assert.Equal("A", source.AsSpan(scene.Parts[node].SourceSpan!.Value.Start, scene.Parts[node].SourceSpan!.Value.Length).ToString());
    }

    [Fact]
    public void CollapsedFlows_RetainSourceModelAndHideMembers() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nflow work[Work]@{ view: collapsed }\n A --> B\nend");
        Assert.False(document.HasErrors);
        int count = document.NodeCount;
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart card = Assert.Single(scene.Parts);
        Assert.Equal("work", card.Id);
        Assert.Equal(ScenePartKind.Node, card.Kind);
        Assert.Equal(count, document.NodeCount);
        Assert.Equal(3, All<AgentflowNode>(document).Count);
        Assert.Single(All<FlowchartEdge>(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CollapsedFlows_KeepWrittenLinkStyleIndicesAfterInternalEdgesDisappear() {
        const string source = "agentflow-beta\nflow work[Work]@{ view: collapsed }\n A --> B\nend\nB --> C[Outside]\nlinkStyle 1 stroke:#123456";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("work", scene.Parts[edge.From].Id);
        Assert.Equal("C", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool ink = false;
        for (int offset = 0; offset < raster.Pixels.Length; offset += 4) {
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(offset, 4);
            if (color[0] == 0x12 && color[1] == 0x34 && color[2] == 0x56)
                ink = true;
        }
        Assert.True(ink);
    }

    [Fact]
    public void CollapsedFlows_NavigationRetainsOriginalEdgeSourceAfterParserReuse() {
        const string source = "agentflow-beta LR\nflow work[Work]@{ view: collapsed }\n A[Hidden]\nend\nC[Outside] --> A";
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source)));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("C", scene.Parts[edge.From].Id);
        Assert.Equal("work", scene.Parts[edge.To].Id);
        SourceSpan span = edge.SourceSpan!.Value;
        string written = source[span.Start..span.End];
        Assert.Equal("--> A", written);
        int card = scene.Parts.ToList().FindIndex(part => part.Id == "work");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(card);
        context.ParseReused("agentflow-beta\nX --> Y");
        Assert.Equal(card, scene.HitTest((bounds.Min + bounds.Max) / 2));
        Assert.Equal("Work", scene.DescribeAt((bounds.Min + bounds.Max) / 2));
        Assert.Equal(written, source[edge.SourceSpan.Value.Start..edge.SourceSpan.Value.End]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefdocAndCollapsedCard_DrawVisibleDecorationsInSvgAndCpu(bool modern) {
        string source = "agentflow-beta LR\nflow work[Work]@{ view: collapsed }\n A[Hidden]\nend\n"
            + "D@{ shape: refdoc, label: Policy }\nwork --> D\nstyle work stroke:#123456,fill:#ffffff\nstyle D stroke:#123456,fill:#ffffff";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] dots = root.Descendants(svg + "circle").Where(element => (string?)element.Attribute("r") == "2.5").ToArray();
        Assert.Equal(3, dots.Length);
        int doc = scene.Parts.ToList().FindIndex(part => part.Id == "D");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(doc);
        XElement rule = Assert.Single(root.Descendants(svg + "line"), element =>
            (string?)element.Attribute("stroke") == "#123456" &&
            Math.Abs((float)element.Attribute("x1")! - (bounds.Min.X + 8)) < 0.1f &&
            Math.Abs((float)element.Attribute("x2")! - (bounds.Min.X + 8)) < 0.1f);
        Assert.InRange((float)rule.Attribute("y2")!, bounds.Max.Y - 20, bounds.Max.Y);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        foreach (XElement dot in dots) {
            int x = (int)MathF.Floor((float)dot.Attribute("cx")!), y = (int)MathF.Floor((float)dot.Attribute("cy")!);
            // The dots are the theme's node border at half strength on the card's white.
            Assert.NotEqual(new byte[] { 255, 255, 255, 255 }, raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4).ToArray());
        }
        int ruleX = (int)MathF.Floor((float)rule.Attribute("x1")!);
        int ruleY = (int)MathF.Floor((float)rule.Attribute("y1")! + (((float)rule.Attribute("y2")! - (float)rule.Attribute("y1")!) / 4));
        bool ruleInk = false;
        for (int x = ruleX - 1; x <= ruleX + 1; x++) {
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((ruleY * raster.Width) + x) * 4, 4);
            ruleInk |= color[0] != 255 || color[1] != 255 || color[2] != 255;
        }
        Assert.True(ruleInk, "The refdoc's internal rule must remain visible in the CPU raster.");
    }

    [Fact]
    public void GlobalBlocks_RetainTheirSourceRangeAndOverridePriorMembership() {
        const string source = "agentflow-beta\nflow work[Work]\n A --> B\nend\nglobal\n B\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        AgentflowGlobal block = Assert.Single(All<AgentflowGlobal>(document));
        Assert.Equal("global\n B\nend", block.Node.Text.ToString());
        AgentflowNode global = Assert.Single(All<AgentflowNode>(document), node => node.IsGlobal);
        Assert.Equal("B", global.Id.ToString());
        Assert.Equal("B", document.Text(global.IdSpan).ToString());
        Assert.False(global.TryGetParent(out _));
        Assert.Equal(SyntaxKind.AgentflowDiagram, global.Node.Parent.Kind);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void ConnectorReplacement_DropsOldStylesAndPreservesStylesAfterItsDeclaration() {
        const string source = "agentflow-beta LR\nservice[Old]\nA[Task]\nclassDef old fill:#ff0000\nclass service,A old\n"
            + "style service stroke:#00ff00\nconnector service[New]\nstyle service fill:#123456\nconnector service[Latest]\nA --> service";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(DiagnosticCode.AgentflowConnectorReplaced, Assert.Single(document.Diagnostics.ToArray()).Code);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg);
        Assert.Contains("#ff0000", svg);
        Assert.DoesNotContain("#00ff00", svg);
        Assert.Contains("Latest", svg);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        foreach ((string? id, int rgb) in new[] { ("service", 0x123456), ("A", 0xff0000) }) {
            int node = scene.Parts.ToList().FindIndex(part => part.Id == id);
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
            int x = (int)(bounds.Min.X + 10), y = (int)(bounds.Min.Y + 8);
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            Assert.Equal(rgb, (color[0] << 16) | (color[1] << 8) | color[2]);
        }
    }

    [Fact]
    public void Pipeline_CanOptIntoAgentflowWithoutFlowchart() {
        var pipeline = new MermaidPipeline([AgentflowParser.Instance]);
        using var context = new MermaidParserContext(pipeline);
        MermaidDocument document = context.ParseReused("agentflow-beta\nA --> B");
        Assert.Single(All<AgentflowDiagram>(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        // Agentflow draws its own model as text (Mermaid 13's diagram-agentflow ascii.ts), through the flowchart cell layout.
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.True(context.ParseReused("flowchart LR\nA --> B").HasErrors);
    }
}
