using System.Numerics;
using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class YamlPixelTests {
    [Fact]
    public void AliasLinks_JoinTheirRowToAPlaceOfTheirOwnBesideTheBoxesLink() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\noriginal: &a {name: A}\ncopy: *a");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        SceneArea route = Assert.Single(scene.PartAreas.ToArray().Where(area => area.Line && document.Text(scene.Parts[area.Part].SourceSpan!.Value).SequenceEqual("*a")));
        Assert.Equal(4, route.Points!.Length);
        // 8 px under where the box's own link comes in, as in Mermaid 13.0.0.
        SceneArea link = Assert.Single(scene.PartAreas.ToArray().Where(area => area.Line && area.Part != route.Part));
        Assert.Equal(link.Points![^1].X, route.Points[^1].X, 2);
        Assert.Equal(link.Points[^1].Y + 8, route.Points[^1].Y, 2);
    }

    /// <summary>References back to the box they are in go round it as Mermaid 13.0.0 leads them, each a stroke of its own.</summary>
    [Fact]
    public void ReferencesBack_GoRoundTheBoxAsInMermaid13() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nk1: &a1\n  k2: *a1\n  k3: *a1\nk4: *a1\n");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Vector2[][] routes = scene.PartAreas.ToArray().Where(area => area.Line && document.Text(scene.Parts[area.Part].SourceSpan!.Value).StartsWith("*")).Select(area => area.Points!).ToArray();
        Assert.Equal([88, 258, 290], routes.Select(Length));
        Assert.Equal([4, 6, 6], routes.Select(points => points.Length));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(3, root.Descendants().Count(element => element.Attribute("stroke-dasharray") is not null));

        static int Length(Vector2[] points) {
            float length = 0;
            for (int i = 1; i < points.Length; i++)
                length += Vector2.Distance(points[i - 1], points[i]);
            return (int)MathF.Round(length);
        }
    }

    /// <summary>A way that crosses two links costs both, also where the search's grid has a line on one of them: this one goes below the box.</summary>
    [Fact]
    public void ReferenceBack_DoesNotCrossALinkForNothing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nroot.extra@{ view: collapsed }\nroot: &rootNode\n  name: alpha\n  next:\n    back: *rootNode\n  extra:\n    hidden: &sub\n      secret: folded\nrefHidden: *sub\n");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
        Vector2[] back = Assert.Single(routes, area => document.Text(scene.Parts[area.Part].SourceSpan!.Value).SequenceEqual("*rootNode")).Points!;
        foreach (SceneArea other in routes.Where(area => area.Points != back)) {
            for (int i = 1; i < back.Length; i++) {
                for (int j = 1; j < other.Points!.Length; j++) {
                    var low = Vector2.Max(Vector2.Min(back[i - 1], back[i]), Vector2.Min(other.Points[j - 1], other.Points[j]));
                    var high = Vector2.Min(Vector2.Max(back[i - 1], back[i]), Vector2.Max(other.Points[j - 1], other.Points[j]));
                    Assert.False(low.X <= high.X && low.Y <= high.Y, $"crosses at {low}");
                }
            }
        }
    }

    [Fact]
    public void BlockStringLabels_KeepIndentationAndAlignParagraphsAtTheLeft() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ntext: |-\n  first\n    indented\n  last");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel first = Assert.Single(builder.Labels.Where(l => l.Value == "first"));
        GeometryLabel indented = Assert.Single(builder.Labels.Where(l => l.Value == "  indented"));
        GeometryLabel last = Assert.Single(builder.Labels.Where(l => l.Value == "last"));
        Assert.Equal(GeometryAnchor.Start, first.Anchor);
        Assert.Equal(first.X, indented.X);
        Assert.Equal(first.X, last.X);
        Assert.True(first.Y < indented.Y && indented.Y < last.Y);
    }

    [Fact]
    public void AliasLabels_CheckDecodedLengthBeforeMaterializingValues() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nname: &longname x\ncopy: *longname");
        Assert.False(JsonLayout.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 8 }, null, out _, out _));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal("*longname", document.Text(error.Span).ToString());
    }
    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void CyclicAliases_DrawDashedReferencesToExistingTables(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ndirection " + direction + "\nroot: &r\n  name: Root\n  self: *r\n  child: &c\n    parent: *r\ncopy: *c");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart[] edges = scene.Parts.Where(p => p.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(5, edges.Length);
        Assert.Equal(3, scene.Parts.Count(p => p.Kind == ScenePartKind.Node && p.From < 0));
        ScenePart[] aliases = edges.Where(p => document.Text(p.SourceSpan!.Value).StartsWith("*")).ToArray();
        Assert.Equal(3, aliases.Length);
        Assert.Equal(2, aliases.Count(p => scene.Parts[p.To].Text == "root"));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("stroke-dasharray", svg);
        SceneArea[] boxes = scene.PartAreas.ToArray().Where(a => !a.Line && scene.Parts[a.Part].From < 0).ToArray();
        (int Width, int Height) size = scene.GetSize();
        foreach (SceneArea route in scene.PartAreas.ToArray().Where(a => a.Line)) {
            Vector2[] points = route.Points!;
            Assert.All(points, point => {
                Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y));
                Assert.InRange(point.X, 0, size.Width);
                Assert.InRange(point.Y, 0, size.Height);
            });
            for (int i = 1; i < points.Length; i++) {
                foreach (SceneArea box in boxes)
                    // A line ends on the border, to the last bit or so.
                    Assert.False(PixelRoutes.Crosses(points[i - 1], points[i], box.Min + new Vector2(0.01f), box.Max - new Vector2(0.01f)));
            }
        }
    }

    [Theory]
    [InlineData("", 4)]
    [InlineData("items@{ view: collapsed }\n", 0)]
    public void FanOutAliases_ConnectOnlyToVisibleTargets(string view, int expectedEdges) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + view + "items: &items [{name: A}, {name: B}]\ncopy: *items");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expectedEdges, scene.Parts.Count(p => p.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, p => p.Text == "copy: *items");
    }

    [Fact]
    public void ScalarAliasesAndBlockStrings_DisplayValuesWithoutExtraTables() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\nnumber: &n 42\ncopy: *n\nempty: &e []\nemptyCopy: *e\ntext: &t |-\n  first\n  second\ntextCopy: *t");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Labels, l => l.Value == "42 (*n)");
        Assert.Contains(builder.Labels, l => l.Value == "[ ] (*e)");
        Assert.Contains(builder.Labels, l => l.Value == "first");
        Assert.Contains(builder.Labels, l => l.Value == "second (*t)");
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle));
    }

    [Theory]
    [InlineData(0, 100000, DiagnosticCode.TooManyEdges)]
    [InlineData(100, 3, DiagnosticCode.TooManyVertices)]
    public void AliasRendering_RespectsEdgeAndRoutingBudgets(int edges, int vertices, DiagnosticCode expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n&r {self: *r}");
        Assert.False(JsonLayout.Arrange(document, new PixelLayoutOptions { MaxEdges = edges, MaxVertices = vertices }, null, out _, out _));
        Assert.Contains(document.Diagnostics.ToArray(), d => d.Code == expected);
    }
    [Theory]
    [InlineData("json", "{\"a\":{\"b\":1}}")]
    [InlineData("yaml", "a: {b: 1}")]
    public void DataDirectives_AfterTheHeaderApplyToBothLanguages(string header, string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(header + "\n%%{init: {\"json\":{\"collapseDepth\":0}}}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.DoesNotContain(scene.Parts, p => p.Kind == ScenePartKind.Edge);
        Assert.Contains(scene.Parts, p => p.Text == "a: {1 key} …");
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void NestedYaml_UsesTheSameTableSemanticsAndSourceOwnership(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ndirection " + direction + "\ntasks:\n  - name: Build\n    ready: true\n  - name: Test\nempty: []\n");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart[] edges = scene.Parts.Where(p => p.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.All(edges, edge => Assert.Equal("tasks: [2 items]", scene.Parts[edge.From].Text));
        Assert.Contains(scene.Parts, p => p.Text == "name: Build");
        Assert.Contains(scene.Parts, p => p.Text == "name: Test");
        Assert.Contains(scene.Parts, p => p.Text == "ready: true");
        Assert.Contains(scene.Parts, p => p.Text == "empty: [ ]");
        foreach (ScenePart? edge in edges)
            Assert.StartsWith("- name:", document.Text(edge.SourceSpan!.Value).TrimStart().ToString());
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "text" && e.Value == "Build");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 50 && raster.Height > 50);
        Assert.True(raster.Pixels.Span.IndexOfAnyExcept(raster.Pixels.Span[0]) >= 0);
    }

    [Fact]
    public void YamlPathsStylesAndDepthControls_ResolveDecodedKeysWithoutExtraTables() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig: {json: {collapseDepth: 0}}\n---\nyaml\n[\"first name\"]@{ view: expanded }\nstyle [\"first name\"].nested.value color:#880000,font-weight:bold\n'first name': {nested: {value: 42}}\nother: {hidden: 1}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel number = Assert.Single(builder.Labels.Where(l => l.Value == "42"));
        Assert.Equal(0x880000, number.Color);
        Assert.Equal(LabelDecoration.Bold, number.Decoration);
        Assert.Contains(builder.Labels, l => l.Value == "{1 key}");
        Assert.Equal(3, builder.Commands.Count(c => c.Kind == PixelCommandKind.FillEllipse && c.B.X == 2));
        Assert.DoesNotContain(builder.Labels, l => l.Value == "hidden");
    }

    [Theory]
    [InlineData("null", "null")]
    [InlineData("''", "\"\"")]
    [InlineData("'a''b'", "a'b")]
    [InlineData("{}", "{ }")]
    [InlineData("[]", "[ ]")]
    public void ScalarAndEmptyYamlRoots_RemainVisible(string value, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\n" + value);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Labels, l => l.Value == expected);
    }

    // diagram-json layout/boxes.ts cell(): only a literal block keeps its line breaks; a folded one is a string, drawn on one
    // line with its trailing break escaped, as Mermaid 13 draws it.
    [Fact]
    public void FoldedBlocks_DrawOnOneLineWhileLiteralBlocksKeepTheirLines() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("yaml\ne: |-\n  line1\n  line2\nf: >\n  folded\n  text\n");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(builder.Labels.Where(l => l.Value == "line1"));
        Assert.Single(builder.Labels.Where(l => l.Value == "line2"));
        Assert.Single(builder.Labels.Where(l => l.Value == "folded text\\n"));
    }

    // Mermaid 13 reads the shared statements (direction, classDef, class, style, accTitle, accDescr) before the YAML document,
    // as it does before a JSON value (diagram-json parser/yaml-statements.ts).
    [Fact]
    public void SharedStatements_BeforeTheYamlDocumentStyleAndDescribeIt() {
        const string source = "yaml\ndirection TB\nclassDef hot fill:#fff5ad\nclass a hot\nstyle a.b color:#aa0000\naccTitle: T\naccDescr: D\na:\n  b: 1\n  c: false\n  d: ~\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("T", scene.AccessibleTitle);
        Assert.Equal("D", scene.AccessibleDescription);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(0xaa0000, Assert.Single(builder.Labels.Where(l => l.Value == "1")).Color);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xfff5ad);
        Assert.Single(builder.Labels.Where(l => l.Value == "false"));
        Assert.Single(builder.Labels.Where(l => l.Value == "null"));
        // TB: the child table sits under the row that owns it.
        Assert.True(builder.Labels.Last(l => l.Value == "a").Y > builder.Labels.First(l => l.Value == "a").Y);
    }
}
