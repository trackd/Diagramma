using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4WrappingTests {
    private const string Long = "One two three four five six seven eight nine ten eleven twelve";
    private const string Body = "C4Context\nSystem_Boundary(g,\"" + Long + "\") {\nSystem(a,\"" + Long + "\")\nSystem(b,\"Other\")\nRel(a,b,\"" + Long + "\")\n}";
    private static string Init(string scoped, string? root = null, string body = Body) => "%%{init:{" + (root is null ? "" : "\"wrap\":" + root + ",") + "\"c4\":{" + scoped + "}}}%%\n" + body;
    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 100 }, ref title);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title);
        return (graph, builder, document);
    }
    public static TheoryData<bool, bool, bool> Precedence() {
        var data = new TheoryData<bool, bool, bool>();
        foreach (bool modern in new[] { false, true }) {
            foreach (bool root in new[] { false, true }) {
                foreach (bool scoped in new[] { false, true })
                    data.Add(modern, root, scoped);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Precedence))]
    public void RootBoolean_OverridesScopedWrappingForEveryLabelRole(bool modern, bool root, bool scoped) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, Init("\"wrap\":false", "false"), modern);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":" + scoped.ToString().ToLowerInvariant(), root.ToString().ToLowerInvariant()), modern);
        Assert.Equal(root, actual.Graph.Boxes[1].LabelSize.Y > baseline.Graph.Boxes[1].LabelSize.Y);
        Assert.Equal(root, actual.Graph.Boxes[0].LabelSize.Y > baseline.Graph.Boxes[0].LabelSize.Y);
        Assert.Equal(root, actual.Graph.Lines[0].Text!.Lines.Count > 1);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ScopedWrapping_ChangesElementsWhileHeadersAndMessagesRemainUnwrapped(bool modern, bool scoped) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, Init("\"wrap\":false"), modern);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":" + scoped.ToString().ToLowerInvariant()), modern);
        Assert.Equal(scoped, actual.Graph.Boxes[1].LabelSize.Y > baseline.Graph.Boxes[1].LabelSize.Y);
        Assert.Equal(baseline.Graph.Boxes[0].LabelSize, actual.Graph.Boxes[0].LabelSize);
        Assert.Single(actual.Graph.Lines.ToArray()[0].Text!.Lines.ToArray());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"false\"")]
    [InlineData("1")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void InvalidRootWrap_FallsBackToTheScopedValueWithSourceWarning(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, Init("\"wrap\":true"), true);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":true", value), true);
        Assert.Equal(baseline.Graph.Boxes[1].LabelSize, actual.Graph.Boxes[1].LabelSize);
        Assert.Single(actual.Graph.Lines.ToArray()[0].Text!.Lines.ToArray());
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("\"true\"")]
    [InlineData("0")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void InvalidScopedWrap_LeavesAppearanceDefaultsAndWarnsAtSource(string value) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, Body, true);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":" + value), true);
        Assert.Equal(baseline.Graph.Boxes[1].LabelSize, actual.Graph.Boxes[1].LabelSize);
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void WrapMerge_RootPrecedenceSurvivesNullAndLaterScopedSettings(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  wrap: false\n  c4:\n    wrap: true\n---\n" + Init("\"wrap\":true", "null")).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Single(actual.Graph.Lines.ToArray()[0].Text!.Lines.ToArray());
        Assert.Contains(actual.Builder.Labels, label => label.Value == Long);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) changed = Draw(context, source.Replace("\"wrap\":null", "\"wrap\":true", StringComparison.Ordinal), true);
        Assert.True(changed.Graph.Lines[0].Text!.Lines.Count > 1);
        Assert.Empty(changed.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void EscapedWrapKeysAndYamlBooleans_UseTypedValues() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig: {wrap: true, c4: {wrap: false}}\n---\n" + Init("\"wr\\u0061p\":false");
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.True(actual.Graph.Lines[0].Text!.Lines.Count > 1);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void NullScopedWrap_PreservesEarlierFalseWithoutAddingASetting(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  c4:\n    wrap: false\n---\n" + Init("\"wrap\":null")).Replace("\n", newline, StringComparison.Ordinal);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, true);
        Assert.Single(actual.Graph.Lines.ToArray()[0].Text!.Lines.ToArray());
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(actual.Document);
        Assert.False(metrics.WrapElements);
        Assert.False(metrics.WrapOthers);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void NullWrapSettings_PreserveUnconfiguredGeometry() {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, Body, true);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":null", "null"), true);
        Assert.Equal(baseline.Graph.Graph.Width, actual.Graph.Graph.Width);
        Assert.Equal(baseline.Graph.Graph.Height, actual.Graph.Graph.Height);
        for (int i = 0; i < actual.Graph.Boxes.Count; i++)
            Assert.Equal(baseline.Graph.Boxes[i].LabelSize, actual.Graph.Boxes[i].LabelSize);
        Assert.Null(C4Configuration.C4Geometry(actual.Document).WrapElements);
        Assert.Null(C4Configuration.C4Geometry(actual.Document).WrapOthers);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoWrap_PreservesExplicitLineBreaksAndGrowsNodesForFontMetrics(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "C4Context\nSystem(a,\"First line<br/>Second line\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":false,\"systemFontFamily\":\"monospace\",\"systemFontSize\":32,\"width\":80,\"c4ShapePadding\":4", body: body), modern);
        foreach (string value in new[] { "First line", "Second line" })
            Assert.Contains(actual.Builder.Labels, label => label.Value == value && label.FontFamily == LabelFont.MonospaceFamily);
        Assert.True(actual.Graph.Boxes[0].Size.X >= (11 * 32 * 0.6f) + 8);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedScenes_KeepAllWordsAndLabelsInsideTheirContainers(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Init("\"wrap\":false,\"c4ShapeMargin\":0", "true"), modern);
        ReadOnlySpan<LayeredGraph.Item> items = actual.Graph.Graph.Items;
        foreach (LayeredGraph.Item item in items) {
            if (item.Parent < 0)
                continue;
            Assert.True(item.Left >= items[item.Parent].Left && item.Right <= items[item.Parent].Right);
            Assert.True(item.Top >= items[item.Parent].Top && item.Bottom <= items[item.Parent].Bottom);
        }
        Assert.Equal(Long, string.Join(' ', actual.Graph.Lines.ToArray()[0].Text!.Lines.ToArray().Select(line => line.Text)));
        PixelScene? scene = OrNull.Arrange(actual.Document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 100 });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string content = string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        foreach (string word in Long.Split(' '))
            Assert.Contains(word, content, StringComparison.Ordinal);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedWrapWritesAndUnconfiguredReads_DoNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            C4Configuration.C4Geometry(document);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.RootWrap, "false", false, new(12, 5));
        }
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                C4Configuration.C4Geometry(document);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.RootWrap, "false", false, new(12, 5));
            }
        }));
        Assert.Equal(ConfigurationNumbers.Kind.False, settings[(int)ConfigurationNumbers.Key.RootWrap].Kind);
    }

    // The views 13.0.0 draws. An element's text wraps in its box by default, a relation's label and a boundary's name do not, and a
    // person's text has its own room below its head (shared shapes/kit.ts `personSize`).
    [Theory]
    [InlineData("Person(a, \"Alice\", \"A very long description of a person that surely needs to be wrapped over several lines of text\")\nSystem(s, \"Sys\", \"Short\")\nRel(a, s, \"Uses the system for many different things every day\", \"HTTPS\")", "859 236")]
    [InlineData("Person(a, \"Alice\", \"A long description of forty characters x\")", "316 236")]
    [InlineData("Person(a, \"A very long description of a person that surely needs to be wrapped over several lines of text\", \"x\")", "316 256")]
    [InlineData("Person(a, \"A\", \"many words here many words here many words here many words here many words here many words here many words here many words here\")", "316 260")]
    [InlineData("System(a, \"A\", \"many words here many words here many words here many words here many words here many words here many words here many words here\")", "316 161")]
    public void Mermaid13_ElementTextWrapsAndRelationTextDoesNot(string body, string view) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("C4Context\n" + body + "\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal("0 0 " + view, (string?)XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox"));
    }
}
