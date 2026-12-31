using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

public sealed class GraphGeometryConfigurationTests {
    [Theory]
    [InlineData("nodeSpacing", false)]
    [InlineData("nodeSpacing", true)]
    [InlineData("rankSpacing", false)]
    [InlineData("rankSpacing", true)]
    public void EntitySpacing_SeparatesSiblingsOrRanks(string key, bool modern) {
        const string body = "erDiagram\nA ||--|| B : first\nA ||--|| C : second";
        PixelScene small = Render("er", "\"" + key + "\":20", body, modern);
        PixelScene large = Render("er", "\"" + key + "\":140", body, modern);
        if (key == "nodeSpacing") {
            Assert.True(MathF.Abs(Bounds(large, "B").Min.X - Bounds(large, "C").Min.X)
                > MathF.Abs(Bounds(small, "B").Min.X - Bounds(small, "C").Min.X));
        }
        else {
            Assert.True(Bounds(large, "B").Min.Y - Bounds(large, "A").Max.Y
                > Bounds(small, "B").Min.Y - Bounds(small, "A").Max.Y);
        }
    }

    [Fact]
    public void InvalidMetrics_WarnOnceAtTheirAuthoredValueAndKeepTheDefault() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"architecture\":{\"iconSize\":-1}}}%%\narchitecture-beta\nservice A(server)[Alpha]");
        PixelScene? first = null;
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            first ??= scene;
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal("-1", document.Text(diagnostic.Span).ToString());
        }
        PixelScene defaults = Render("architecture", "", "architecture-beta\nservice A(server)[Alpha]", true);
        Assert.Equal(Size(defaults, "A"), Size(first!, "A"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchitectureIconSize_ResizesServicesAndKeepsTheJunctionStraight(bool modern) {
        const string body = "architecture-beta\nservice a(server)[API]\njunction j\nservice b(database)[Data]\na:R -- L:j\nj:R --> L:b";
        PixelScene small = Render("architecture", "\"iconSize\":40", body, modern);
        PixelScene large = Render("architecture", "\"iconSize\":120", body, modern);
        Assert.True(Size(large, "a").X > Size(small, "a").X);
        Assert.True(Size(large, "a").Y > Size(small, "a").Y);
        foreach (PixelScene? scene in new[] { small, large }) {
            SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
            Assert.Equal(2, routes.Length);
            Assert.All(routes.SelectMany(route => route.Points!), point => Assert.Equal(routes[0].Points![0].Y, point.Y, 2));
            Assert.Equal(routes[0].Points![^1], routes[1].Points![0]);
        }
    }

    [Theory]
    [InlineData("architecture", "architecture-beta\nservice A(server)[Alpha]", false)]
    [InlineData("architecture", "architecture-beta\nservice A(server)[Alpha]", true)]
    [InlineData("class", "classDiagram\nclass A", false)]
    [InlineData("class", "classDiagram\nclass A", true)]
    [InlineData("er", "erDiagram\nA", false)]
    [InlineData("er", "erDiagram\nA", true)]
    public void DiagramPadding_MovesTheContentWithoutResizingIt(string family, string body, bool modern) {
        string key = family == "architecture" ? "padding" : "diagramPadding";
        PixelScene small = Render(family, "\"" + key + "\":10", body, modern);
        PixelScene large = Render(family, "\"" + key + "\":50", body, modern);
        Assert.Equal(Size(small, "A").X, Size(large, "A").X, 2);
        Assert.Equal(Size(small, "A").Y, Size(large, "A").Y, 2);
        (Vector2 Min, Vector2 Max) before = Bounds(small, "A");
        (Vector2 Min, Vector2 Max) after = Bounds(large, "A");
        Assert.Equal(40, after.Min.X - before.Min.X, 2);
        Assert.Equal(40, after.Min.Y - before.Min.Y, 2);
    }

    [Theory]
    [InlineData("class", "classDiagram\nclass A", "padding", false)]
    [InlineData("class", "classDiagram\nclass A", "padding", true)]
    [InlineData("er", "erDiagram\nA {\nstring name\n}", "entityPadding", false)]
    [InlineData("er", "erDiagram\nA {\nstring name\n}", "entityPadding", true)]
    [InlineData("block", "block-beta\ncolumns 2\nA[\"Alpha\"] B[\"Beta\"]", "padding", false)]
    // A modern theme pads a block in px, whatever `block.padding` (ThemeTests.BlockPadding_MovesOnlyThePaddingsTheThemeWritesInIt).
    [InlineData("mindmap", "mindmap\nA[Alpha]\n  B[Beta]", "padding", false)]
    // Mermaid 13 pads its theme shapes by fixed px (layout/metrics.ts); `mindmap.padding` reaches a bang in every theme.
    [InlineData("mindmap", "mindmap\nA))Alpha((\n  B[Beta]", "padding", true)]
    public void NodePadding_IncreasesTheLabelContainer(string family, string body, string key, bool modern) {
        PixelScene small = Render(family, "\"" + key + "\":4", body, modern);
        PixelScene large = Render(family, "\"" + key + "\":30", body, modern);
        Assert.True(Size(large, "A").X > Size(small, "A").X);
        Assert.True(Size(large, "A").Y > Size(small, "A").Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntityMinimumWidth_ReservesTheRequestedTableWidth(bool modern) {
        PixelScene scene = Render("er", "\"minEntityWidth\":300", "erDiagram\nA {\nstring name\n}", modern);
        Assert.True(Size(scene, "A").X >= 300);
        Assert.Contains(scene.Parts, part => part.Id == "A" && part.SourceSpan.HasValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    // Mermaid 13 leaves out every empty compartment (diagram-class layout/box.ts): probed with 13.0.0 in Edge, a class with one
    // attribute is 82 px tall, its name and its attribute, and 106 without the setting.
    public void ClassHideEmpty_RemovesEachEmptyCompartment(bool modern) {
        PixelScene shown = Render("class", "\"hideEmptyMembersBox\":false", "classDiagram\nclass A", modern);
        PixelScene hidden = Render("class", "\"hideEmptyMembersBox\":true", "classDiagram\nclass A", modern);
        Assert.True(Size(shown, "A").Y > Size(hidden, "A").Y);
        const string members = "classDiagram\nclass A {\n+string name\n}";
        float withEmpty = Size(Render("class", "\"hideEmptyMembersBox\":false", members, modern), "A").Y;
        float without = Size(Render("class", "\"hideEmptyMembersBox\":true", members, modern), "A").Y;
        // The methods compartment, two paddings of 12, is gone.
        Assert.Equal(24, withEmpty - without, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MindmapMaximumWidth_WrapsTheLabelIntoMoreLines(bool modern) {
        const string body = "mindmap\nA[Many useful words in a readable root label]";
        PixelScene wide = Render("mindmap", "\"maxNodeWidth\":500", body, modern);
        PixelScene narrow = Render("mindmap", "\"maxNodeWidth\":120", body, modern);
        Assert.True(Size(narrow, "A").Y > Size(wide, "A").Y);
        Assert.True(Size(narrow, "A").X < Size(wide, "A").X);
        Assert.Contains("readable", XDocument.Parse(SvgEncoder.EncodeToString(narrow, new RasterOptions())).Root!.Value, StringComparison.Ordinal);
    }

    private static PixelScene Render(string family, string settings, string body, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"" + family + "\":{" + settings + "}}}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) => scene.PartBounds(
        Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Id == id).index);
    private static Vector2 Size(PixelScene scene, string id) {
        (Vector2 Min, Vector2 Max) bounds = Bounds(scene, id);
        return bounds.Max - bounds.Min;
    }
}
