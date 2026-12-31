using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4FontSizeTests {
    private static readonly (string Macro, string Key)[] Roles = [
        ("Person", "personFontSize"), ("Person_Ext", "external_personFontSize"),
        ("System", "systemFontSize"), ("System_Ext", "external_systemFontSize"),
        ("SystemDb", "system_dbFontSize"), ("SystemDb_Ext", "external_system_dbFontSize"),
        ("SystemQueue", "system_queueFontSize"), ("SystemQueue_Ext", "external_system_queueFontSize"),
        ("Container", "containerFontSize"), ("Container_Ext", "external_containerFontSize"),
        ("ContainerDb", "container_dbFontSize"), ("ContainerDb_Ext", "external_container_dbFontSize"),
        ("ContainerQueue", "container_queueFontSize"), ("ContainerQueue_Ext", "external_container_queueFontSize"),
        ("Component", "componentFontSize"), ("Component_Ext", "external_componentFontSize"),
        ("ComponentDb", "component_dbFontSize"), ("ComponentDb_Ext", "external_component_dbFontSize"),
        ("ComponentQueue", "component_queueFontSize"), ("ComponentQueue_Ext", "external_component_queueFontSize")
    ];
    private const string Body = "C4Context\nSystem_Boundary(g, \"Boundary\") {\nSystem(a, \"Target\")\nPerson(b, \"Other\")\nRel(a, b, \"Calls\")\n}";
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

    public static TheoryData<bool, string, string> ElementRoles() {
        var data = new TheoryData<bool, string, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach ((string Macro, string Key) role in Roles)
                data.Add(modern, role.Macro, role.Key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ElementRoles))]
    public void EveryElementRole_UsesItsOwnSizeWithoutChangingOtherElements(bool modern, string macro, string key) {
        using var context = new MermaidParserContext();
        string other = macro.StartsWith("Person", StringComparison.Ordinal) ? "System" : "Person";
        string body = $"C4Context\n{macro}(a, \"Target\")\n{other}(b, \"Other\")\nRel(a, b, \"Calls\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, body, modern);
        float otherSize = Text(baseline.Builder, "Other").FontSize;
        float messageSize = Text(baseline.Builder, "Calls").FontSize;
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"" + key + "\":32", body), modern);
        Assert.Equal(32, Text(actual.Builder, "Target").FontSize, 3);
        Assert.Equal(otherSize, Text(actual.Builder, "Other").FontSize, 3);
        Assert.Equal(messageSize, Text(actual.Builder, "Calls").FontSize, 3);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryAndMessageFonts_KeepIndependentRoles(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"boundaryFontSize\":30,\"messageFontSize\":24"), modern);
        // Mermaid 13 in every theme: a boundary's label is `boundaryFontSize + 2` (diagram-c4 layout/metrics.ts).
        Assert.Equal(32, Text(actual.Builder, "Boundary").FontSize, 3);
        Assert.Equal(24, Text(actual.Builder, "Calls").FontSize, 3);
        Assert.Equal(14, Text(actual.Builder, "Target").FontSize, 3);
        Assert.Equal(30, Text(actual.Builder, "[SYSTEM]").FontSize, 3);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("systemFontSize", "2em", 2, 28)]
    [InlineData("boundaryFontSize", "2em", 20, 28)]
    [InlineData("messageFontSize", "2em", 21, 24)]
    [InlineData("systemFontSize", "150%", 2, 21)]
    [InlineData("messageFontSize", "150%", 21, 18)]
    [InlineData("systemFontSize", "12pt", 2, 16)]
    public void RelativeFontSizes_UseEachRolesNativeBasis(string key, string value, int role, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"" + key + "\":\"" + value + "\""));
        Span<float?> sizes = stackalloc float?[C4Configuration.C4FontCount];
        C4Configuration.C4Geometry(document, sizes);
        Assert.Equal(expected, sizes[role]);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("257")]
    [InlineData("{}")]
    public void InvalidSizes_WarnAtEffectiveSourcesAndKeepAppearanceDefaults(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"systemFontSize\":" + value + ",\"boundaryFontSize\":" + value + ",\"messageFontSize\":" + value), true);
        Assert.Equal(14, Text(actual.Builder, "Target").FontSize, 3);
        Assert.Equal(16, Text(actual.Builder, "Boundary").FontSize, 3);
        Assert.Equal(12, Text(actual.Builder, "Calls").FontSize, 3);
        Assert.Equal(3, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), diagnostic => Assert.Equal(value, actual.Document.Text(diagnostic.Span).ToString()));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public void FontLimits_KeepDerivedSectionsWithinTheSupportedFontRange(int size) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init($"\"systemFontSize\":{size},\"boundaryFontSize\":{size},\"messageFontSize\":{size}"), true);
        Assert.Equal(size, Text(actual.Builder, "Target").FontSize, 3);
        Assert.All(actual.Builder.Labels, label => Assert.InRange(label.FontSize, 1, 256));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void FontRoleOrder_CoversEveryElementKindAndKeepsBoundaryAndMessageSeparate() {
        Assert.Equal(Enum.GetValues<C4ElementKind>().Length, Roles.Length);
        Assert.Equal(Roles.Length, C4Configuration.C4BoundaryFontIndex);
        Assert.Equal(Roles.Length + 1, C4Configuration.C4MessageFontIndex);
    }

    public static TheoryData<bool, string, string> LargeShapes() {
        var data = new TheoryData<bool, string, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (int index in new[] { 0, 2, 4, 6 })
                data.Add(modern, Roles[index].Macro, Roles[index].Key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LargeShapes))]
    public void LargeRoleFonts_GrowNodesAndKeepMeasuredLabelsInside(bool modern, string macro, string key) {
        using var context = new MermaidParserContext();
        string body = $"C4Context\n{macro}(a, \"Target\", \"Description\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, body, modern);
        LayeredGraph.Item original = baseline.Graph.Graph.Items[0];
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"" + key + "\":72", body), modern);
        LayeredGraph.Item item = actual.Graph.Graph.Items[0];
        Assert.True(item.Width > original.Width || item.Height > original.Height);
        Assert.Equal(72, Text(actual.Builder, "Target").FontSize, 3);
        foreach (GeometryLabel label in actual.Builder.Labels) {
            Assert.True(label.Left >= item.Left - 0.01f);
            Assert.True(label.Left + label.Width <= item.Right + 0.01f);
            Assert.True(label.Y >= item.Top && label.Y <= item.Bottom);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeMessageFonts_KeepReservedLabelBoxesClearOfNodes(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"messageFontSize\":72", "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Calls\")"), modern);
        LayeredGraph.Edge edge = Assert.Single(actual.Graph.Graph.Edges.ToArray());
        Vector2 min = edge.Label - (new Vector2(edge.LabelWidth, edge.LabelHeight) / 2);
        Vector2 max = edge.Label + (new Vector2(edge.LabelWidth, edge.LabelHeight) / 2);
        foreach (LayeredGraph.Item node in actual.Graph.Graph.Items)
            Assert.True(max.X <= node.Left || min.X >= node.Right || max.Y <= node.Top || min.Y >= node.Bottom);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FontSizes_MergeIndependentlyAndPreserveNullAndOriginalSource(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    systemFontSize: 24\n    boundaryFontSize: 20\n---\n" + Init("\"systemFontSize\":null,\"boundaryFontSize\":32,\"messageFontSize\":\"2em\"")).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal(24, Text(actual.Builder, "Target").FontSize, 3);
        Assert.Equal(34, Text(actual.Builder, "Boundary").FontSize, 3);
        Assert.Equal(24, Text(actual.Builder, "Calls").FontSize, 3);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void EscapedFontKeysAndValues_ResolveWithoutLosingTheirSource() {
        using var context = new MermaidParserContext();
        string source = Init("\"system\\u0046ontSize\":\"\\u0033\\u0032\"");
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Equal(32, Text(actual.Builder, "Target").FontSize, 3);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedFontSlots_AndUnconfiguredReadsDoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        float?[] sizes = new float?[C4Configuration.C4FontCount];
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document, sizes);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4PersonFontSize, "2em", true, new(12, 5));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            C4Configuration.C4Geometry(document, sizes);
            for (int i = 0; i < 100; i++)
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.C4PersonFontSize, "2em", true, new(12, 5));
        }));
        Assert.Equal(28, settings[(int)ConfigurationNumbers.Key.C4PersonFontSize].Font.Resolve(14));
        foreach (float? size in sizes)
            Assert.Null(size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoleFonts_RetainSvgSizesAndSceneRelationships(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"systemFontSize\":32,\"boundaryFontSize\":24,\"messageFontSize\":24"));
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement target = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        XElement message = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Calls");
        Assert.Equal("32", (string?)target.Attribute("font-size"));
        Assert.Equal("24", (string?)message.Attribute("font-size"));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private sealed class HostFace : ILabelFontFace {
        internal readonly List<(string Value, float Size)> RasterRequests = [];
        public string Family => "C4Host";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.88f : 0.8f);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterRequests.Add((label.Value, label.FontSize));
            coverage.Fill(255);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoleFontSizes_RetainTheHostsFaceForMeasurementAndRasterDispatch(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"systemFontSize\":32,\"messageFontSize\":24"));
        var face = new HostFace();
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Font = new LabelFont { Face = face } });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement target = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        Assert.Equal("C4Host", (string?)target.Attribute("font-family"));
        Assert.Equal("32", (string?)target.Attribute("font-size"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Contains(face.RasterRequests, request => request.Value == "Target" && request.Size == 32);
        Assert.Contains(face.RasterRequests, request => request.Value == "Calls" && request.Size == 24);
        face.RasterRequests.Clear();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        Assert.Contains(face.RasterRequests, request => request.Value == "Target" && request.Size == 64);
        Assert.Contains(face.RasterRequests, request => request.Value == "Calls" && request.Size == 48);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
