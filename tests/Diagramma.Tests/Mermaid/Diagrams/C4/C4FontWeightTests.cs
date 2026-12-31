using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4FontWeightTests {
    private const string Body = "C4Context\nSystem_Boundary(g,\"Boundary\") {\nSystem(a,\"Target\")\nPerson(b,\"Other\")\nRel(a,b,\"Calls\")\n}";
    private static string Init(string settings, string body = Body) => "%%{init:{\"c4\":{" + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title);
        return (graph, builder, document);
    }
    private static GeometryLabel Text(PixelSceneBuilder builder, string value) => Assert.Single(builder.Labels, label => label.Value == value);
    private static bool Bold(GeometryLabel label) => (label.Decoration & LabelDecoration.Bold) != 0;
    private static GeometryLabel Type(PixelSceneBuilder builder, LayeredGraph.Item item) => Assert.Single(builder.Labels,
        label => label.Value.StartsWith('[') && label.X >= item.Left && label.X <= item.Right && label.Y >= item.Top && label.Y <= item.Bottom);

    public static TheoryData<bool, string, string> ElementRoles() {
        var data = new TheoryData<bool, string, string>();
        foreach (object[]? role in C4FontSizeTests.ElementRoles())
            data.Add((bool)role[0], (string)role[1], ((string)role[2]).Replace("FontSize", "FontWeight", StringComparison.Ordinal));
        return data;
    }

    [Theory]
    [MemberData(nameof(ElementRoles))]
    public void EveryElementWeight_ChangesItsBodyWithoutChangingOtherRoles(bool modern, string macro, string key) {
        using var context = new MermaidParserContext();
        string other = macro.StartsWith("Person", StringComparison.Ordinal) ? "System" : "Person";
        string body = $"C4Context\n{macro}(a,\"Target\")\n{other}(b,\"Other\")\nRel(a,b,\"Calls\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"" + key + "\":\"bold\"", body), modern);
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.True(Bold(Type(actual.Builder, actual.Graph.Graph.Items[0])));
        Assert.False(Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        Assert.False(Bold(Text(actual.Builder, "Calls")));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryAndMessageWeights_KeepElementBodyRolesIndependent(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"boundaryFontWeight\":700,\"messageFontWeight\":\"bolder\""), modern);
        Assert.True(Bold(Text(actual.Builder, "Boundary")));
        Assert.True(Bold(Text(actual.Builder, "Calls")));
        Assert.False(Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        GeometryLabel header = Assert.Single(actual.Builder.Labels, label => label.Value == "[SYSTEM]");
        Assert.True(Bold(header));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"normal\"", false)]
    [InlineData("\"lighter\"", false)]
    [InlineData("400", false)]
    [InlineData("\"400\"", false)]
    [InlineData("\"bold\"", true)]
    [InlineData("\"bolder\"", true)]
    [InlineData("700", true)]
    [InlineData("\"700\"", true)]
    public void WeightAliasesAndExactNumbers_AgreeWithMeasurementAndPaint(string value, bool bold) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontWeight\":" + value + ",\"messageFontWeight\":" + value), true);
        GeometryLabel label = Text(actual.Builder, "Calls");
        Assert.Equal(bold, Bold(label));
        Assert.Equal(new LabelFont { Size = label.FontSize }.Measure("Calls", bold), label.Width, 3);
        Assert.Equal(bold, Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("1", false)]
    [InlineData("500", false)]
    [InlineData("599", false)]
    [InlineData("600", true)]
    [InlineData("900", true)]
    [InlineData("1000", true)]
    public void IntermediateWeights_ProjectToPortableFacesAndWarnAtSource(string value, bool bold) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"messageFontWeight\":" + value), true);
        Assert.Equal(bold, Bold(Text(actual.Builder, "Calls")));
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("1001")]
    [InlineData("{}")]
    public void InvalidWeights_KeepDefaultsAndWarnAtEffectiveSources(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"messageFontWeight\":" + value + ",\"systemFontWeight\":" + value), true);
        Assert.False(Bold(Text(actual.Builder, "Calls")));
        Assert.False(Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.Equal(2, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), warning => Assert.Equal(value, actual.Document.Text(warning.Span).ToString()));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void WeightMerges_PreserveNullAndAllowAnExplicitNormalOverride(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    systemFontWeight: bold\n    messageFontWeight: bold\n---\n" + Init("\"systemFontWeight\":null,\"messageFontWeight\":\"normal\"")).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.True(Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        Assert.False(Bold(Text(actual.Builder, "Calls")));
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void EscapedWeightKeysAndValues_KeepOriginalSource() {
        using var context = new MermaidParserContext();
        string source = Init("\"messageFont\\u0057eight\":\"bo\\u006cd\"");
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.True(Bold(Text(actual.Builder, "Calls")));
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void NormalRoleWeights_KeepModernNamesBoldAndBodyTextNormal() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontWeight\":400,\"boundaryFontWeight\":400,\"messageFontWeight\":400"), true);
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.True(Bold(Text(actual.Builder, "Boundary")));
        Assert.False(Bold(Text(actual.Builder, "[SYSTEM]")));
        Assert.False(Bold(Type(actual.Builder, actual.Graph.Graph.Items[1])));
        Assert.False(Bold(Text(actual.Builder, "Calls")));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeightSettings_StillApplyToSelfRelationshipFallback(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontWeight\":700,\"messageFontWeight\":700", "C4Context\nSystem(a,\"Target\")\nRel(a,a,\"Calls\")"), modern);
        Assert.True(Bold(Text(actual.Builder, "Target")));
        Assert.True(Bold(Text(actual.Builder, "Calls")));
        Assert.Single(actual.Graph.Graph.Edges.ToArray());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void WeightBuffer_ClearsAuthoredValuesBeforeUnconfiguredReads() {
        using var context = new MermaidParserContext();
        Span<int?> weights = stackalloc int?[C4Configuration.C4FontCount];
        C4Configuration.C4Geometry(context.ParseReused(Init("\"messageFontWeight\":700,\"boundaryFontWeight\":400")), fontWeights: weights);
        Assert.Equal(700, weights[C4Configuration.C4MessageFontIndex]);
        Assert.Equal(400, weights[C4Configuration.C4BoundaryFontIndex]);
        C4Configuration.C4Geometry(context.ParseReused(Body), fontWeights: weights);
        foreach (int? weight in weights)
            Assert.Null(weight);
    }

    [Fact]
    public void SharedGraphEdges_KeepDeclaredBoldStyleInMeasurementAndPaint() {
        var options = new PixelLayoutOptions();
        var graph = PixelGraph.Arrange([new GraphLayout.Node("a") { Label = "A" }, new GraphLayout.Node("b") { Label = "B" }],
            [new GraphLayout.Edge(0, 1, "Calls", true, false) { Style = new SceneStyle { Decoration = LabelDecoration.Bold } }], [], "LR", options);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        GeometryLabel label = Text(builder, "Calls");
        Assert.True(Bold(label));
        Assert.Equal(options.Font.Measure("Calls", true), label.Width, 3);
    }

    private sealed class HostFace : ILabelFontFace {
        internal readonly List<GeometryLabel> Painted = [];
        public string Family => "C4 Weight Host";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 1.2f : 0.6f);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Painted.Add(label);
            coverage.Fill(255);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WeightedHostFonts_UseTheSameStyleForMeasurementSvgAndCpu(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"messageFontWeight\":\"bold\",\"systemFontWeight\":\"bold\",\"messageFontSize\":24"));
        var face = new HostFace();
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Font = new LabelFont { Face = face } });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Calls");
        Assert.Equal("bold", (string?)label.Attribute("font-weight"));
        Assert.Equal("24", (string?)label.Attribute("font-size"));
        Assert.Equal(face.Family, (string?)label.Attribute("font-family"));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        GeometryLabel painted = Assert.Single(face.Painted, label => label.Value == "Calls");
        Assert.True(Bold(painted));
        Assert.Equal(face.Measure("Calls", 24, LabelDecoration.Bold), painted.Width, 3);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedWeightWritesAndUnconfiguredReads_DoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        int?[] weights = new int?[C4Configuration.C4FontCount];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document, fontWeights: weights);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4MessageFontWeight, "bold", true, new(12, 4));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                C4Configuration.C4Geometry(document, fontWeights: weights);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4MessageFontWeight, "bold", true, new(12, 4));
            }
        }));
        Assert.Equal(700, settings[(int)ConfigurationNumbers.Key.C4MessageFontWeight].Value);
        foreach (int? weight in weights)
            Assert.Null(weight);
    }
}
