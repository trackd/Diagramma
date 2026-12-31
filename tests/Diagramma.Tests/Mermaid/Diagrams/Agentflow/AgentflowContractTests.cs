using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowContractTests {
    [Fact]
    public void AnonymousFlows_RetainSourceSpansAndResetGeneratedIdsOnParserReuse() {
        using var context = new MermaidParserContext();
        const string source = "agentflow-beta\nflow named[Named]\nA\nend\nflow\nB\nend\nsubGraph1 --> C";
        MermaidDocument document = context.ParseReused(source);
        AgentflowNode anonymous = default;
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>()) {
            if (node.Id.SequenceEqual("subGraph1"))
                anonymous = node;
        }
        Assert.False(anonymous.Node.IsDefault);
        Assert.True(anonymous.IdSpan.IsEmpty);
        Assert.Equal("flow\nB\nend", document.Text(anonymous.Node.Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "subGraph1" && part.Kind == ScenePartKind.Group);
        Assert.Equal(anonymous.Node.Span, part.SourceSpan);
        Assert.Equal(string.Empty, part.Text);
        document = context.ParseReused("agentflow-beta\nflow\nD\nend");
        scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "subGraph0" && part.Kind == ScenePartKind.Group);
        Assert.DoesNotContain(scene.Parts, part => part.Id == "subGraph1");
    }

    [Theory]
    [InlineData("'It''s ready'", "It's ready")]
    [InlineData("\"Line\\nNext\"", "Line\nNext")]
    [InlineData("\"Say \\\"hello\\\"\"", "Say \"hello\"")]
    public void ScalarLabels_DecodeForHostsAndPixelsWhileKeepingRawSpans(string scalar, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"agentflow-beta\nA@{{ label: {scalar} }}");
        AgentflowNode node = default;
        foreach (AgentflowNode candidate in document.Descendants<AgentflowNode>())
            node = candidate;
        var raw = new FlowchartNode(node.Node);
        Assert.Equal(scalar[1..^1], document.Text(raw.LabelSpan).ToString());
        Assert.Equal(expected, node.GetLabelText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.Equal(scalar[1..^1], document.Text(raw.LabelSpan).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private sealed class WideFont : ILabelFontFace {
        public string Family => "Wide test font";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => 1e12f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) => new(default, default);
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) { }
    }
    private static PixelScene Arrange(string source) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
        new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));

    [Theory]
    [InlineData("nodeSpacing", "A --> B & C", false)]
    [InlineData("rankSpacing", "A --> B", true)]
    [InlineData("minNodeWidth", "A[Task]", true)]
    public void Configuration_LengthsChangeTheirIntendedGeometry(string key, string body, bool width) {
        PixelScene baseline = Arrange("agentflow-beta LR\n" + body);
        PixelScene actual = Arrange($"%%{{init: {{'agentflow': {{'{key}': '200'}}}}}}%%\nagentflow-beta LR\n" + body);
        (int Width, int Height) before = baseline.GetSize();
        (int Width, int Height) after = actual.GetSize();
        Assert.True(width ? after.Width > before.Width : after.Height > before.Height);
    }

    [Fact]
    public void Configuration_PaddingWrappingAndSvgSizingAreEffective() {
        const string body = "agentflow-beta\nA[Read an incoming order and reserve all stock before shipping]";
        PixelScene baseline = Arrange(body);
        PixelScene padded = Arrange("%%{init: {'agentflow': {'diagramPadding': 32}}}%%\n" + body);
        Assert.Equal(baseline.GetSize().Width + 48, padded.GetSize().Width);
        Assert.Equal(baseline.GetSize().Height + 48, padded.GetSize().Height);
        PixelScene wrapped = Arrange("%%{init: {'agentflow': {'wrappingWidth': 40}}}%%\n" + body);
        Assert.True(wrapped.GetSize().Height > baseline.GetSize().Height);
        PixelScene fixedWidth = Arrange("%%{init: {'agentflow': {'useMaxWidth': false}}}%%\n" + body);
        XElement fluid = XDocument.Parse(FlatSvg.EncodeToString(baseline, new RasterOptions())).Root!;
        XElement fixedRoot = XDocument.Parse(FlatSvg.EncodeToString(fixedWidth, new RasterOptions())).Root!;
        Assert.Contains("width:100%", (string?)fluid.Attribute("style"));
        Assert.Null(fixedRoot.Attribute("style"));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10001")]
    [InlineData("true")]
    [InlineData("'20px'")]
    [InlineData("'Infinity'")]
    public void Configuration_InvalidLengthsWarnAtTheWinningSourceAndUseDefaults(string value) {
        string source = $"---\nconfig:\n  agentflow:\n    rankSpacing: 150\n---\n%%{{init: {{'agentflow': {{'rankSpacing': {value}}}}}}}%%\nagentflow-beta LR\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.AgentflowConfigInvalid, warning.Code);
        Assert.Equal(value, document.Text(warning.Span).ToString());
        Assert.Equal(Arrange("agentflow-beta LR\nA --> B").GetSize(), scene.GetSize());
    }

    /// <summary>13.0.0 reads null as an unset key: the default, without a warning.</summary>
    [Theory]
    [InlineData("useMaxWidth")]
    [InlineData("nodeSpacing")]
    [InlineData("rankSpacing")]
    [InlineData("diagramPadding")]
    [InlineData("wrappingWidth")]
    [InlineData("minNodeWidth")]
    public void Configuration_NullIsUnset(string key) {
        const string body = "agentflow-beta LR\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  agentflow:\n    " + key + ": null\n---\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(Arrange(body).GetSize(), scene.GetSize());
    }

    /// <summary>13.0.0's <c>maxDepth</c>: 100 flows inside each other are drawn and one more is refused at its line.</summary>
    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Limits_DefaultDepthIsMermaids(int depth, bool drawn) {
        string source = "agentflow-beta TD\n" + string.Concat(Enumerable.Range(0, depth).Select(static i => $"flow f{i}[\"F\"]\n")) + " a[\"A\"]\n" + string.Concat(Enumerable.Repeat("end\n", depth));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(drawn, OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }) is not null);
        if (!drawn)
            Assert.Equal(source.IndexOf("flow f100", StringComparison.Ordinal), Assert.Single(document.Diagnostics.ToArray()).Span.Start);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("' 2.5 '")]
    [InlineData("10000")]
    [InlineData("'0x32'")]
    public void Configuration_LengthBoundariesAndNumericStringsAreAccepted(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'agentflow': {{'diagramPadding': {value}}}}}}}%%\nagentflow-beta\nA");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        // A padding this large is over the 16-megapixel raster: the only warning is RasterTooLarge.
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
    }

    [Fact]
    public void Configuration_TitleMarginIsReadOnlyWhenThereIsATitle() {
        using var context = new MermaidParserContext();
        MermaidDocument unused = context.ParseReused("%%{init: {'agentflow': {'titleTopMargin': -1}}}%%\nagentflow-beta\nA");
        Assert.NotNull(MermaidDiagram.Arrange(unused));
        Assert.Empty(unused.Diagnostics.ToArray());
        PixelScene small = Arrange("---\ntitle: Orders\nconfig:\n  agentflow:\n    titleTopMargin: 10\n---\nagentflow-beta\nA");
        PixelScene large = Arrange("---\ntitle: Orders\nconfig:\n  agentflow:\n    titleTopMargin: 60\n---\nagentflow-beta\nA");
        Assert.Equal(small.GetSize().Height + 50, large.GetSize().Height);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Theme_ContainerStrokePaintsTheCollapsedCardsRuleAlone(bool collapsed) {
        string source = "%%{init: {'agentflow': {'theme': 'redux'}, 'themeVariables': {'flowContainerStroke': '#123456'}}}%%\nagentflow-beta\nflow work[Work]"
            + (collapsed ? "@{ view: collapsed }" : "") + "\nA\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(collapsed, FlatSvg.EncodeToString(scene, new RasterOptions()).Contains("#123456", StringComparison.Ordinal));
        PixelScene disabled = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.DoesNotContain("#123456", FlatSvg.EncodeToString(disabled, new RasterOptions()));
    }

    [Fact]
    public void Diagnostics_RepeatedSemanticWarningsHaveRelatedSourceLocations() {
        const string source = "agentflow-beta\nA --> B\nconnector A[First]\nconnector B[Second]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.AgentflowConnectorReplaced, warning.Code);
        Assert.Contains("connector A", document.Text(warning.Span).ToString());
        DiagnosticRelatedInformation related = Assert.Single(warning.Related.ToArray());
        Assert.Contains("connector B", document.Text(related.Span).ToString());
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("'secondaryBorderColor': '#123456'", "", "#123456")]
    [InlineData("'secondaryBorderColor': '#654321', 'flowContainerStroke': '#123456'", "", "#123456")]
    [InlineData("'flowContainerStroke': '#123456'", "style work stroke:#abcdef", "#abcdef")]
    public void Theme_ExplicitContainerStrokeAndNodeStyleHavePrecedence(string variables, string style, string expected) {
        PixelScene scene = Arrange("%%{init: {'agentflow': {'theme': 'redux'}, 'themeVariables': {" + variables + "}}}%%\nagentflow-beta\nflow work[Work]@{ view: collapsed }\nA\nend\n" + style);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + (style.Length > 0 ? "rect" : "path")).Concat(root.Descendants(svg + "polyline")).Concat(root.Descendants(svg + "line")), element => (string?)element.Attribute("stroke") == expected);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Limits_NodeBudgetIsInclusiveAndCanBeRetried(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA --> B");
        Assert.Equal(fits, OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = maximum }) is not null);
        if (!fits) {
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = 2 }));
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Limits_EdgeBudgetIsInclusive(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA --> B");
        Assert.Equal(fits, OrNull.Arrange(document, new PixelLayoutOptions { MaxEdges = maximum }) is not null);
        if (!fits)
            Assert.Equal(DiagnosticCode.TooManyEdges, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Limits_VisibleDepthIsInclusive(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nflow outer[Outer]\nflow inner[Inner]\nA\nend\nend");
        Assert.Equal(fits, OrNull.Arrange(document, new PixelLayoutOptions { MaxDepth = maximum }) is not null);
        if (!fits)
            Assert.Equal(DiagnosticCode.SubgraphTooDeep, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Limits_LayoutVertexBudgetIsInclusive(int maximum, bool fits) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA --> B");
        Assert.Equal(fits, OrNull.Arrange(document, new PixelLayoutOptions { MaxVertices = maximum }) is not null);
        if (!fits)
            Assert.Equal(DiagnosticCode.TooManyVertices, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void Limits_CollapseBudgetsTheVisibleProjectionWithoutDiscardingSourceNodes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nflow work[Work]@{ view: collapsed }\n A --> B\nend");
        int count = document.NodeCount;
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = 1, MaxEdges = 0 }));
        Assert.Single(scene.Parts);
        Assert.Equal(count, document.NodeCount);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Limits_OversizedCpuOutputDoesNotModifyAnExistingTarget() {
        var target = new RgbaRaster();
        Arrange("agentflow-beta\nA").Rasterize(target);
        byte[] before = target.Pixels.ToArray();
        (int Width, int Height) size = (target.Width, target.Height);
        PixelScene huge = Arrange("%%{init: {'agentflow': {'diagramPadding': 3000}}}%%\nagentflow-beta\nA");
        Assert.Throws<MermaidException>(() => huge.Rasterize(target));
        Assert.Equal(size, (target.Width, target.Height));
        Assert.Equal(before, target.Pixels.ToArray());
    }

    [Fact]
    public void Limits_UnrepresentableHostFontReportsLayoutFailure() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA[Task]");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { Font = new LabelFont { Face = new WideFont() } }));
        Assert.Equal(DiagnosticCode.LayoutFailed, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void Configuration_InvalidSharedPaddingIsDiagnosedOnce() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'flowchart': {'padding': '20px'}}}%%\nagentflow-beta\nA");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(DiagnosticCode.AgentflowConfigInvalid, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void Metadata_QuotedValuesAndNestedArraysRetainTheirSourceSpans() {
        const string source = "agentflow-beta\nA@{ shape: 'task', label: 'Review, ship', tags: [one, [two, three]] }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var properties = new List<FlowchartNodeProperty>();
        foreach (FlowchartNodeProperty property in document.Descendants<FlowchartNodeProperty>())
            properties.Add(property);
        Assert.Equal(3, properties.Count);
        FlowchartNodeProperty label = Assert.Single(properties, property => property.Key.SequenceEqual("label"));
        Assert.True(label.HasQuotedValue);
        Assert.Equal("Review, ship", document.Text(label.ValueSpan).ToString());
        Assert.Contains("'Review, ship'", label.Node.Text.ToString());
        FlowchartNodeProperty tags = Assert.Single(properties, property => property.Key.SequenceEqual("tags"));
        Assert.False(tags.HasQuotedValue);
        Assert.Equal("[one, [two, three]]", document.Text(tags.ValueSpan).ToString());
        (SourceSpan Span, SourceSpan KeySpan, SourceSpan ValueSpan)[] before = properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray();
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal(before, properties.Select(property => (property.Node.Span, property.KeySpan, property.ValueSpan)).ToArray());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    // Mermaid 13.0.0's own numbers (verify-b probes: mermaid.render in Node, the default theme): the view and every node's
    // box, for each agentflow length, the five directions and useMaxWidth.
    [Theory]
    [InlineData("agentflow BT\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 255, "108 200.2 150 46.1;8 104.1 150 46.1;208 104.1 150 46.1;108 8 150 46.1")]
    [InlineData("agentflow LR\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 566, 159, "8 56.1 150 46.1;208 8 150 46.1;208 104.1 150 46.1;408 56.1 150 46.1")]
    [InlineData("agentflow RL\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 566, 159, "408 56.1 150 46.1;208 8 150 46.1;208 104.1 150 46.1;8 56.1 150 46.1")]
    [InlineData("agentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 255, "108 8 150 46.1;8 104.1 150 46.1;208 104.1 150 46.1;108 200.2 150 46.1")]
    [InlineData("agentflow TD\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 255, "108 8 150 46.1;8 104.1 150 46.1;208 104.1 150 46.1;108 200.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    minNodeWidth: 200\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 526, 255, "148 8 230 46.1;8 104.1 230 46.1;288 104.1 230 46.1;148 200.2 230 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    minNodeWidth: 40\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 216, 255, "70.5 8 70 46.1;8 104.1 70 46.1;128 104.1 79.8 46.1;70.5 200.2 70 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    nodeSpacing: 10\n---\nagentflow LR\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 566, 119, "8 36.1 150 46.1;208 8 150 46.1;208 64.1 150 46.1;408 36.1 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    nodeSpacing: 90\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 406, 255, "128 8 150 46.1;8 104.1 150 46.1;248 104.1 150 46.1;128 200.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    diagramPadding: 0\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 350, 239, "100 0 150 46.1;0 96.1 150 46.1;200 96.1 150 46.1;100 192.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    diagramPadding: 30\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 410, 299, "130 30 150 46.1;30 126.1 150 46.1;230 126.1 150 46.1;130 222.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    rankSpacing: 40\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 235, "108 8 150 46.1;8 94.1 150 46.1;208 94.1 150 46.1;108 180.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    rankSpacing: 90\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 335, "108 8 150 46.1;8 144.1 150 46.1;208 144.1 150 46.1;108 280.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    useMaxWidth: false\n---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n  a --> c[\"Gamma\"]\n  b --> d[\"Delta\"]\n  c --> d", 366, 255, "108 8 150 46.1;8 104.1 150 46.1;208 104.1 150 46.1;108 200.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    wrappingWidth: 200\n---\nagentflow TB\n  a[\"A fairly long label that has to wrap over several lines here\"] --> b[\"B\"]", 222, 175, "8 8 205.9 62.2;35.9 120.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    wrappingWidth: 60\n---\nagentflow TB\n  a[\"A fairly long label that has to wrap over several lines here\"] --> b[\"B\"]", 166, 271, "8 8 150 158.8;8 216.8 150 46.1")]
    [InlineData("agentflow TB\n  a[\"A fairly long label that has to wrap over several lines here\"] --> b[\"B\"]", 166, 207, "8 8 150 94.4;8 152.4 150 46.1")]
    // 0 is a spacing, not an unset key.
    [InlineData("---\nconfig:\n  agentflow:\n    nodeSpacing: 0\n---\nagentflow TB\n  a --> b & c\n  b --> d\n  c --> d", 316, 255, "83 8 150 46.1;8 104.1 150 46.1;158 104.1 150 46.1;83 200.2 150 46.1")]
    [InlineData("---\nconfig:\n  agentflow:\n    rankSpacing: 0\n---\nagentflow TB\n  a --> b & c\n  b --> d\n  c --> d", 366, 227, "108 8 150 46.1;8 90.1 150 46.1;208 90.1 150 46.1;108 172.2 150 46.1")]
    public void Geometry_ViewAndNodeBoxesAreMermaid13s(string source, int width, int height, string boxes) {
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(Arrange(source), new RasterOptions())).Root!;
        Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
        Assert.Equal(source.Contains("useMaxWidth: false", StringComparison.Ordinal) ? null : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"max-width:{width}px;width:100%;height:auto"),
            (string?)root.Attribute("style"));
        // Compared as a set: the two write their nodes in different orders.
        string drawn = string.Join(';', root.Descendants().Where(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("rx") == "12")
            .Select(static element => string.Join(' ', new[] { "x", "y", "width", "height" }.Select(name => Math.Round((double)element.Attribute(name)!, 1, MidpointRounding.AwayFromZero)
                .ToString(System.Globalization.CultureInfo.InvariantCulture)))).Order(StringComparer.Ordinal));
        Assert.Equal(string.Join(';', boxes.Split(';').Order(StringComparer.Ordinal)), drawn);
    }

    /// <summary>The sizes of 13.0.0: a link's label wraps at 200 px whatever a box's does, and a box's own width may be larger than that.</summary>
    [Theory]
    [InlineData("agentflow TD\nA -->|LABEL| B", 229, 215)]
    [InlineData("agentflow LR\nA -->|LABEL| B", 579, 73)]
    [InlineData("---\nconfig:\n  agentflow:\n    wrappingWidth: 300\n---\nagentflow TD\nA -->|LABEL| B\nC[LABEL]", 560, 247)]
    [InlineData("---\nconfig:\n  flowchart:\n    wrappingWidth: 300\n---\nflowchart TD\nA -->|LABEL| B\nC[LABEL]", 563, 235)]
    public void LongLabels_WrapWhereMermaid13Does(string source, int width, int height) {
        const string label = "A label long enough that it has to wrap somewhere, or run past the box it was written for";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(Arrange(source.Replace("LABEL", label, StringComparison.Ordinal)), new RasterOptions())).Root!;
        Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
    }

    // 13.0.0 draws the title at 18 px and weight 400 with its baseline titleTopMargin above the drawing, and grows the view in
    // whole pixels by the padding, the ascent and the margin: 50 at the default 25, 107 at 60 with a padding of 30.
    [Theory]
    [InlineData("", 166, 209)]
    [InlineData("config:\n  agentflow:\n    titleTopMargin: 60\n    diagramPadding: 30\n", 210, 310)]
    public void Title_SitsItsMarginAboveTheDrawingAsMermaid13(string config, int width, int height) {
        string source = "---\ntitle: A flow title\n" + config + "---\nagentflow TB\n  a[\"Alpha\"] --> b[\"Beta\"]\n";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(Arrange(source), new RasterOptions())).Root!;
        Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
        XElement title = root.Descendants().Single(static element => element.Name.LocalName == "text" && element.Value == "A flow title");
        Assert.Equal("18", (string?)title.Attribute("font-size"));
        Assert.Null(title.Attribute("font-weight"));
    }

    [Fact]
    public void Accessibility_TitleAndDescriptionReachTheSvg() {
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(Arrange("agentflow TB\n  accTitle: The title\n  accDescr: The description\n  a --> b\n"), new RasterOptions())).Root!;
        Assert.Equal("The title", root.Elements().Single(static element => element.Name.LocalName == "title").Value);
        Assert.Equal("The description", root.Elements().Single(static element => element.Name.LocalName == "desc").Value);
        Assert.Equal("0 0 166 159", (string?)root.Attribute("viewBox"));
    }
}
