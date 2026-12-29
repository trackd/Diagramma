namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

public sealed class KanbanPaintTests {
    private const string Body = "kanban\n  Todo\n    a[Write]@{ priority: 'Low' }\n  Doing\n    b[Review]\n";

    private static PixelSceneBuilder Painted(string source, DiagramTheme? theme = null) {
        using MermaidDocument document = SceneParser.Parse(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = theme ?? DiagramTheme.Mermaid13 });
        Assert.True(KanbanLowering.Lower(document, options, null, out PixelSceneBuilder scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    private static int[] Fills(PixelSceneBuilder scene) =>
        [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).Select(command => command.Ink.Rgb)];

    private static (int Rgb, float Width)[] Strokes(PixelSceneBuilder scene) =>
        [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle).Select(command => (command.Ink.Rgb, command.Width))];

    [Theory]
    [InlineData(null)]
    [InlineData("forest")]
    [InlineData("neutral")]
    public void PriorityBars_TakeTheFourLevelColorsInEveryTheme(string? theme) {
        // Mermaid 13 diagram-kanban render/paint.ts PRIORITY_COLORS: v12's four constants in every theme.
        string source = (theme is null ? "" : $"---\nconfig:\n  theme: {theme}\n---\n")
            + "kanban\n  c[C]\n    a[A]@{ priority: 'Very High' }\n    b[B]@{ priority: 'High' }\n    d[D]@{ priority: 'Low' }\n    e[E]@{ priority: 'Very Low' }\n";
        int[] fills = Fills(Painted(source, theme is null ? DiagramTheme.Classic : null));
        Assert.Contains(0xff0000, fills);
        Assert.Contains(0xffa500, fills);
        Assert.Contains(0x0000ff, fills);
        Assert.Contains(0xadd8e6, fills);
    }

    [Fact]
    public void Mermaid13_KanbanTintsEachColumnAndOutlinesIt() {
        // Mermaid 13's default theme (D909): column k takes slot k + 1, filled with the slot's tint and outlined 1.5 px in its
        // strong color; `Low` is the softer blue.
        PixelSceneBuilder scene = Painted(Body);
        int[] fills = Fills(scene);
        Assert.Contains(0xfff7ed, fills);
        Assert.Contains(0xecfeff, fills);
        Assert.Contains(0x60a5fa, fills);
        Assert.DoesNotContain(0x0000ff, fills);
        (int Rgb, float Width)[] strokes = Strokes(scene);
        Assert.Contains((0xfb923c, 1.2f), strokes);
        Assert.Contains((0x22d3ee, 1.2f), strokes);
    }

    [Fact]
    public void Mermaid13Dark_KanbanMixesTheOutlineIntoThePage() {
        PixelSceneBuilder scene = Painted(Body, DiagramTheme.Mermaid13Dark);
        int background = DiagramTheme.Mermaid13Dark.Background;
        Assert.Contains(ThemeVariables.Mix(0xfb923c, background, 0.16), Fills(scene));
        Assert.Contains((0xfb923c, 1.2f), Strokes(scene));
    }

    [Fact]
    public void Mermaid13_KanbanReadsAuthoredColumnColors() {
        // `cScale2` paints column 1's fill and outline; `kanbanColumnStroke3` only column 2's outline.
        PixelSceneBuilder scene = Painted("%%{init: {\"themeVariables\": {\"cScale2\": \"#123456\", \"kanbanColumnStroke3\": \"#ff0000\"}}}%%\n" + Body);
        int[] fills = Fills(scene);
        Assert.Contains(0x123456, fills);
        Assert.Contains(0xecfeff, fills);
        (int Rgb, float Width)[] strokes = Strokes(scene);
        Assert.Contains((0x123456, 1.2f), strokes);
        Assert.Contains((0xff0000, 1.2f), strokes);
    }

    private static int[] Inks(PixelSceneBuilder scene) =>
        [.. scene.Labels.Select(label => label.Color)];

    [Theory]
    [InlineData(null)]
    [InlineData("forest")]
    public void ColumnVariables_PaintTheColumnItsOutlineAndItsTitle(string? theme) {
        // diagram-kanban theme/table.ts and render/paint.ts: `kanbanColumn<n>` fills slot n's column (and strokes it, the
        // stroke being the fill), `kanbanColumnStroke<n>` its outline, `kanbanColumnLabel<n>` its title, in every family;
        // `kanbanColumnOutlined` and `kanbanColumnStrokeWidth` outline the columns, `kanbanLowPriorityColor` the Low bar.
        string source = "%%{init: {" + (theme is null ? "" : "\"theme\": \"" + theme + "\", ")
            + "\"themeVariables\": {\"kanbanColumn2\": \"#203040\", \"kanbanColumnStroke3\": \"#00aa00\", \"kanbanColumnLabel3\": \"#aa0000\", "
            + "\"kanbanColumnOutlined\": \"true\", \"kanbanColumnStrokeWidth\": \"3\", \"kanbanLowPriorityColor\": \"#ff00ff\"}}}%%\n" + Body;
        PixelSceneBuilder scene = Painted(source);
        int[] fills = Fills(scene);
        Assert.Contains(0x203040, fills);
        Assert.Contains(0xff00ff, fills);
        (int Rgb, float Width)[] strokes = Strokes(scene);
        Assert.Contains((0x203040, 2.4f), strokes);
        Assert.Contains((0x00aa00, 2.4f), strokes);
        int[] inks = Inks(scene);
        // `Todo` on #203040: the page's dark text misses AA there, so the white that reads.
        Assert.Contains(0xffffff, inks);
        Assert.Contains(0xaa0000, inks);
    }

    [Fact]
    public void Mermaid13_ColumnTitlesTakeTheInkThatReadsOnTheirFill() {
        // `kanbanColumnLabel<n>` = contrast(kanbanColumn<n>, textColor, contrast(kanbanColumn<n>, #000000, #ffffff)).
        PixelSceneBuilder scene = Painted("%%{init: {\"themeVariables\": {\"kanbanColumn2\": \"#101010\"}}}%%\n" + Body);
        int[] inks = Inks(scene);
        Assert.Contains(0xffffff, inks);
        Assert.Contains(DiagramTheme.Mermaid13.Text, inks);
    }

    [Fact]
    public void Mermaid13_UnoutlinedColumnsDrawNoOutline() {
        PixelSceneBuilder scene = Painted("%%{init: {\"themeVariables\": {\"kanbanColumnOutlined\": \"false\"}}}%%\n" + Body);
        Assert.DoesNotContain(Strokes(scene), stroke => stroke.Rgb == 0xfb923c);
    }

    [Fact]
    public void Mermaid13_ClassicThemeKeepsItsSolidColumns() {
        PixelSceneBuilder scene = Painted("%%{init: {\"theme\": \"forest\"}}%%\n" + Body);
        Assert.DoesNotContain(0xfff7ed, Fills(scene));
        Assert.DoesNotContain(Strokes(scene), stroke => stroke.Rgb == 0xfb923c);
        Assert.Contains(0x0000ff, Fills(scene));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("forest")]
    [InlineData("dark")]
    public void Mermaid13_CardsAreOutlinedOnePixelWide(string? theme) {
        // Mermaid 13 strokes a card 1 px (diagram-kanban layout/metrics.ts:94); recorded widths draw at RasterOptions.LineWidth.
        string source = (theme is null ? "" : "%%{init: {\"theme\": \"" + theme + "\"}}%%\n") + Body;
        (int Rgb, float Width)[] strokes = Strokes(Painted(source));
        // The classic family strokes its two columns too, 1 px in their fill (render/paint.ts `strokes`).
        Assert.Equal(theme is "forest" ? 4 : 2, strokes.Count(stroke => stroke.Width == 0.8f));
        Assert.DoesNotContain(strokes, stroke => stroke.Width == 1);
        Assert.Equal(1f, 0.8f * new RasterOptions().LineWidth, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnresolvedIcons_DrawTheUnknownIconSquareBesideTheTitle(bool modern) {
        // Mermaid 13 draws an icon no extension resolves as v12's `?` square, #087ebf with a white `?`, in the slot beside the
        // title, one title line square (diagram-kanban render/assets.ts `drawIcon`, layout/layout.ts `placeHeader`); a blank
        // reference is no icon.
        using MermaidDocument document = SceneParser.Parse("kanban\n  Todo\n    ::icon(fa fa-list)\n    a[Write docs]\n    ::icon(fa fa-book)\n    b[Plain]\n    ::icon( )\n");
        PixelLayoutOptions options = new() { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        Assert.True(KanbanLowering.Lower(document, options, null, out PixelSceneBuilder built, out _));
        float line = (modern ? 14 : 16) * 1.15f;
        var squares = built.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == 0x087ebf).ToArray();
        Assert.Equal(2, squares.Length);
        Assert.All(squares, square => Assert.Equal(line, square.B.X - square.A.X, 0.01f));
        var svg = System.Xml.Linq.XDocument.Parse(Diagramma.Imaging.SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options)), new RasterOptions()));
        var marks = svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value == "?").ToArray();
        Assert.Equal(2, marks.Length);
        Assert.All(marks, mark => Assert.Equal("#FFFFFF", ((string?)mark.Attribute("fill"))?.ToUpperInvariant()));
        var title = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Write docs");
        float titleX = float.Parse(title.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(squares, square => square.B.X < titleX && titleX - square.B.X < line);
    }

    /// <summary>`@{ icon }` draws on a column and on a card, as `::icon()` does (13.0.0 layout/layout.ts `placeHeader`).</summary>
    [Fact]
    public void MetadataIcons_AreDrawnOnColumnsAndCards() {
        var svg = System.Xml.Linq.XDocument.Parse(Diagramma.Imaging.SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
            MermaidDiagram.Arrange("kanban\n  a@{ icon: star }\n    b@{ icon: 'pack:name' }\n    c")), new RasterOptions()));
        Assert.Equal(2, svg.Descendants().Count(static element => element.Name.LocalName == "text" && element.Value == "?"));
        Assert.Equal(2, svg.Descendants().Count(static element => (string?)element.Attribute("fill") == "#087ebf"));
    }
}
