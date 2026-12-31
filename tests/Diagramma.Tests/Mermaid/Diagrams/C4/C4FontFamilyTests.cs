using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4FontFamilyTests {
    private const string Body = "C4Context\nSystem_Boundary(g, \"Boundary\") {\nSystem(a, \"Target\")\nPerson(b, \"Other\")\nRel(a, b, \"Calls\")\n}";
    private static string Init(string settings, string body = Body) => "%%{init:{\"c4\":{" + settings + "}}}%%\n" + body;
    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern,
        ILabelFontResolver? resolver = null, LabelFont? font = null) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            FontResolver = resolver,
            Font = font ?? new LabelFont()
        }, ref title);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title);
        return (graph, builder, document);
    }
    private static GeometryLabel Text(PixelSceneBuilder builder, string value) => Assert.Single(builder.Labels, label => label.Value == value);

    public static TheoryData<bool, string, string> ElementRoles() {
        var data = new TheoryData<bool, string, string>();
        foreach (object[]? role in C4FontSizeTests.ElementRoles())
            data.Add((bool)role[0], (string)role[1], ((string)role[2]).Replace("FontSize", "FontFamily", StringComparison.Ordinal));
        return data;
    }

    [Theory]
    [MemberData(nameof(ElementRoles))]
    public void EveryElementFamily_ChangesOnlyItsRole(bool modern, string macro, string key) {
        using var context = new MermaidParserContext();
        string other = macro.StartsWith("Person", StringComparison.Ordinal) ? "System" : "Person";
        string body = $"C4Context\n{macro}(a, \"Target\")\n{other}(b, \"Other\")\nRel(a,b,\"Calls\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"" + key + "\":\"monospace\"", body), modern);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Target").FontFamily);
        Assert.Equal(LabelFont.SansFamily, Text(actual.Builder, "Other").FontFamily);
        Assert.Equal(LabelFont.SansFamily, Text(actual.Builder, "Calls").FontFamily);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryAndMessageFamilies_StayIndependentFromElements(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"boundaryFontFamily\":\"monospace\",\"messageFontFamily\":\"monospace\""), modern);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Boundary").FontFamily);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Calls").FontFamily);
        Assert.Equal(LabelFont.SansFamily, Text(actual.Builder, "Target").FontFamily);
        Assert.Equal(LabelFont.SansFamily, Text(actual.Builder, "Other").FontFamily);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    private sealed class HostFace : ILabelFontFace {
        internal readonly List<(string Value, float Size)> Requests = [];
        public string Family => "C4 Wide";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * 2;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Requests.Add((label.Value, label.FontSize));
            coverage.Fill(255);
        }
    }
    private sealed class HostResolver : ILabelFontResolver {
        internal readonly HostFace Face = new();
        internal readonly List<string> Requests = [];
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requests.Add(family);
            return family == "Wide" ? Face : null;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostFamilies_DriveMeasurementSvgAndCpuWithIndependentSizes(bool modern) {
        using var context = new MermaidParserContext();
        var resolver = new HostResolver();
        string source = Init("\"systemFontFamily\":\"Wide\",\"messageFontFamily\":\"Wide\",\"systemFontSize\":24,\"messageFontSize\":20");
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, modern, resolver);
        GeometryLabel target = Text(actual.Builder, "Target");
        Assert.Same(resolver.Face, target.FontFace);
        Assert.Equal(24, target.FontSize);
        Assert.Equal(6 * 24 * 2, target.Width, 3);
        Assert.Null(Text(actual.Builder, "Other").FontFace);
        LayeredGraph.Edge edge = Assert.Single(actual.Graph.Graph.Edges.ToArray());
        Vector2 min = edge.Label - (new Vector2(edge.LabelWidth, edge.LabelHeight) / 2);
        Vector2 max = edge.Label + (new Vector2(edge.LabelWidth, edge.LabelHeight) / 2);
        foreach (LayeredGraph.Item node in actual.Graph.Graph.Items) {
            if (node.Kind == LayeredGraph.ItemKind.Node)
                Assert.True(max.X <= node.Left || min.X >= node.Right || max.Y <= node.Top || min.Y >= node.Bottom);
        }

        PixelScene? scene = OrNull.Arrange(actual.Document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, FontResolver = resolver });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement text = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        Assert.Equal(resolver.Face.Family, (string?)text.Attribute("font-family"));
        Assert.Equal("24", (string?)text.Attribute("font-size"));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Contains(resolver.Face.Requests, request => request == ("Target", 24));
        Assert.Contains(resolver.Face.Requests, request => request == ("Calls", 20));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void RepeatedElementsAndRelationships_ResolveEachEffectiveRoleOnce() {
        using var context = new MermaidParserContext();
        var resolver = new HostResolver();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontFamily\":\"Wide\",\"messageFontFamily\":\"Wide\"",
            "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nSystem(c,\"C\")\nRel(a,b,\"Calls\")\nRel(b,c,\"Uses\")"), true, resolver);
        Assert.Single(resolver.Requests);
        foreach (GeometryLabel label in actual.Builder.Labels.Where(label => label.Value is "A" or "B" or "C" or "Calls" or "Uses"))
            Assert.Same(resolver.Face, label.FontFace);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FamilyMerges_NullPreservesAndEmptyResetsOnlyItsRole(string newline) {
        string source = ("---\nconfig:\n  c4:\n    systemFontFamily: monospace\n    boundaryFontFamily: monospace\n---\n" + Init("\"systemFontFamily\":null,\"boundaryFontFamily\":null")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Target").FontFamily);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Boundary").FontFamily);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) reset = Draw(context, source.Replace("\"systemFontFamily\":null", "\"systemFontFamily\":\"\"", StringComparison.Ordinal), true);
        Assert.Equal(LabelFont.SansFamily, Text(reset.Builder, "Target").FontFamily);
        Assert.Equal(LabelFont.MonospaceFamily, Text(reset.Builder, "Boundary").FontFamily);
        Assert.Empty(reset.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("\"Arial; color:red\"")]
    [InlineData("\"Arial,,sans-serif\"")]
    public void InvalidFamilies_WarnAtEffectiveSourcesAndKeepTheHostFace(string value) {
        using var context = new MermaidParserContext();
        string source = Init("\"systemFontFamily\":" + value + ",\"boundaryFontFamily\":" + value + ",\"messageFontFamily\":" + value);
        var face = new HostFace();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true, font: new LabelFont { Face = face });
        foreach (string text in new[] { "Target", "Other", "Boundary", "Calls" })
            Assert.Same(face, Text(actual.Builder, text).FontFace);
        Assert.Equal(3, actual.Document.Diagnostics.Length);
        foreach (Diagnostic warning in actual.Document.Diagnostics) {
            Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
            Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
        }
    }

    [Fact]
    public void EscapedFamilyKeysAndValues_ReachTheResolverDecoded() {
        using var context = new MermaidParserContext();
        var resolver = new HostResolver();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"system\\u0046ontFamily\":\"Wi\\u0064e\""), true, resolver);
        Assert.Equal("Wide", Assert.Single(resolver.Requests));
        Assert.Same(resolver.Face, Text(actual.Builder, "Target").FontFace);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingAndEmptyFamilies_PreserveExistingFacesWhileBuiltinOverridesReplaceThem(bool modern) {
        using var context = new MermaidParserContext();
        var face = new HostFace();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontFamily\":\"  \",\"boundaryFontFamily\":\"\",\"messageFontFamily\":\"monospace\""), modern,
            font: new LabelFont { Face = face });
        foreach (string value in new[] { "Target", "Other", "Boundary" })
            Assert.Same(face, Text(actual.Builder, value).FontFace);
        Assert.Null(Text(actual.Builder, "Calls").FontFace);
        Assert.Equal(LabelFont.MonospaceFamily, Text(actual.Builder, "Calls").FontFamily);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void FamilyBuffer_ClearsPreviousResolvedReferencesOnUnconfiguredReads() {
        using var context = new MermaidParserContext();
        MermaidDocument configured = context.ParseReused(Init("\"systemFontFamily\":\"monospace\",\"messageFontFamily\":\"Arial\""));
        C4Configuration.C4FontFamilies families = default;
        C4Configuration.C4Geometry(configured, fontFamilies: families);
        Assert.Equal(LabelFontKind.Monospace, families[(int)C4ElementKind.System]!.Value.Kind);
        Assert.NotNull(families[C4Configuration.C4MessageFontIndex]);
        C4Configuration.C4Geometry(context.ParseReused(Body), fontFamilies: families);
        foreach (LabelFont? family in (ReadOnlySpan<LabelFont?>)families)
            Assert.Null(family);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void YamlFamilyLists_DecodeQuotesAndUseAvailableBuiltinFallback(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    systemFontFamily: '''Missing name'', monospace'\n---\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal("'Missing name', monospace, " + LabelFont.MonospaceFamily, Text(actual.Builder, "Target").FontFamily);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void BuiltinFamilySlotsAndUnconfiguredBufferReads_DoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        C4Configuration.C4FontFamilies families = default;
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document, fontFamilies: families);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4SystemFontFamily, "monospace", true, new(12, 9));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                C4Configuration.C4Geometry(document, fontFamilies: families);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4SystemFontFamily, "monospace", true, new(12, 9));
            }
        }));
        Assert.Equal(ConfigurationNumbers.Kind.Family, settings[(int)ConfigurationNumbers.Key.C4SystemFontFamily].Kind);
        foreach (LabelFont? family in (ReadOnlySpan<LabelFont?>)families)
            Assert.Null(family);
    }
}
