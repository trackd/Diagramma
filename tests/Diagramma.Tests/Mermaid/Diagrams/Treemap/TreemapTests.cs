using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

public sealed class TreemapTests {
    [Fact]
    public void Mermaid13_LabelsDrawTagsBreaksAndMarkdownStringsAsStyledRuns() {
        // layout/text.ts readTreemapLabel: tags draw, \n breaks, "`…`" is markdown; a section header keeps its first line and `...`.
        const string source = "treemap-beta\ntitle T <b>B</b>\n\"S <i>i</i><br>next\"\n  \"`L **bold**`\": 10\n  \"one\\ntwo\": 5";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Contains(scene.Labels, label => label.Value == "B" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(scene.Labels, label => label.Value.Trim() == "i" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(scene.Labels, label => label.Value.Trim() == "...");
        Assert.DoesNotContain(scene.Labels, label => label.Value.Contains("next", StringComparison.Ordinal));
        Assert.Contains(scene.Labels, label => label.Value.Trim() == "bold" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.DoesNotContain(scene.Labels, label => label.Value.Contains("**", StringComparison.Ordinal) || label.Value.Contains('<'));
        Assert.Contains(scene.Labels, label => label.Value.Trim() == "one");
        Assert.Contains(scene.Labels, label => label.Value.Trim() == "two");
    }

    [Fact]
    public void Mermaid13_TreemapUsesThemeTextAndReferenceHeaderTypography() {
        const string source = "treemap-beta\n\"Budget\":::parent\n  \"Build\": 6\n  \"Test\": 3:::child\nclassDef parent fill:#7777ff\nclassDef child fill:#77dd77,color:#123456";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel header = Assert.Single(scene.Labels, label => label.Value == "Budget");
        GeometryLabel total = Assert.Single(scene.Labels, label => label.Value == "9");
        GeometryLabel build = Assert.Single(scene.Labels, label => label.Value == "Build");
        GeometryLabel test = Assert.Single(scene.Labels, label => label.Value == "Test");
        Assert.Equal(DiagramTheme.Default.Text, header.Color);
        Assert.Equal(DiagramTheme.Default.Text, build.Color);
        Assert.Equal(0x123456, test.Color);
        Assert.Equal(12, header.FontSize);
        Assert.Equal(10, total.FontSize);
        Assert.Equal(LabelDecoration.Italic, total.Decoration);
    }

    [Fact]
    public void Text_ListsNoRowForAnItemWithNeitherANameNorAValue() {
        static string List(string source) => string.Join('\n', MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode).Split('\n').Where(line => line.Length > 0 && char.IsAsciiDigit(line[0])).Select(line => line.TrimEnd()));
        Assert.Equal("", List("treemap\n\"\": 1\n''"));
        Assert.Equal("1  Named", List("treemap\n\"\": 1\n''\n\"Named\"\n\"Last\": 2"));
        Assert.Equal("1    0", List("treemap\n\"\": 1\n\"\": 0"));
    }

    private static PixelSceneBuilder Painted(string source, DiagramTheme? theme = null) {
        using MermaidDocument document = SceneParser.Parse(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = theme ?? DiagramTheme.Default });
        Assert.True(TreemapLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    private static PixelCommand[] Commands(PixelSceneBuilder scene, PixelCommandKind kind) => [.. scene.Commands.Where(command => command.Kind == kind)];

    [Fact]
    public void Mermaid13_TreemapTintsEachSlotAndOutlinesIt() {
        // Mermaid 13's default theme: a section on its slot's pale fill, a leaf on a stronger tint, both opaque and outlined at
        // 1.5 px in the slot's color; the title is 14 px and not bold. Sections take slots, and are drawn, largest first.
        PixelSceneBuilder scene = Painted("treemap\ntitle Budget\n\"Small\"\n  \"s\": 1\n\"Big\"\n  \"b\": 10");
        PixelCommand[] fills = Commands(scene, PixelCommandKind.FillRectangle);
        Assert.Equal([new RgbaColor(0xfdf4ff), new RgbaColor(0xf9dcfd), new RgbaColor(0xf0fdfa), new RgbaColor(0xc8f4ee)],
            fills.Skip(fills.Length - 4).Select(command => command.Ink));
        PixelCommand[] strokes = Commands(scene, PixelCommandKind.StrokeRectangle);
        Assert.Equal([0xe879f9, 0xe879f9, 0x2dd4bf, 0x2dd4bf], strokes.Select(command => command.Ink.Rgb));
        Assert.All(strokes, command => Assert.Equal(1.2f, command.Width, 3));
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Budget");
        Assert.Equal(14, title.FontSize);
        Assert.Equal(LabelDecoration.None, title.Decoration & LabelDecoration.Bold);
    }

    [Fact]
    public void Mermaid13_TreemapSquarifiesLargestFirstWhereMermaidPlacesEachRectangle() {
        // Mermaid 13's tiling of this source on its 1000 × 400 canvas (packages/diagram-treemap/src/layout/tiles.ts, d3's
        // treemapSquarify with ratio φ over siblings sorted largest first), drawn depth first: x, y, width, height.
        PixelSceneBuilder scene = Painted("treemap\n\"Section 1\"\n  \"Leaf 1.1\": 12\n  \"Section 1.2\"\n    \"Leaf 1.2.1\": 12\n" +
            "\"Section 2\"\n  \"Leaf 2.1\": 20\n  \"Leaf 2.2\": 25\n  \"Leaf 2.3\": 12");
        (float X, float Y, float W, float H)[] mermaid = [
            (10, 35, 687, 355), (20, 70, 287, 310), (317, 70, 370, 190), (317, 270, 370, 110),
            (707, 35, 283, 355), (717, 70, 126, 310), (853, 70, 127, 310), (863, 105, 107, 265),
        ];
        PixelCommand[] strokes = Commands(scene, PixelCommandKind.StrokeRectangle);
        Assert.Equal(mermaid.Length, strokes.Length);
        System.Numerics.Vector2 offset = strokes[0].A - new System.Numerics.Vector2(10, 35);
        for (int i = 0; i < mermaid.Length; i++) {
            System.Numerics.Vector2 at = strokes[i].A - offset, size = strokes[i].B - strokes[i].A;
            Assert.Equal(mermaid[i], (at.X, at.Y, size.X, size.Y));
        }
    }

    [Fact]
    public void Mermaid13_TreemapReadsItsThemeVariables() {
        const string body = "treemap\ntitle Budget\n\"A\"\n  \"a\": 10\n\"B\"\n  \"b\": 5\n\"Page\": 1";
        PixelSceneBuilder scene = Painted("%%{init: {\"themeVariables\": {\"cScalePeer0\": \"#ff0000\", \"treemapSectionFill1\": \"#00ff00\", " +
            "\"treemapLeafFill0\": \"#0000ff\", \"cScaleLeafLabel1\": \"#123456\", \"treemapSectionLabelColor\": \"#654321\", " +
            "\"treemapLeafLabelColor\": \"#abcdef\", \"treemapTitleColor\": \"#111111\", \"treemap\": {\"titleColor\": \"#222222\", \"titleFontSize\": \"20px\"}, " +
            "\"treemapSectionStrokeWidth\": 4, \"treemapSectionFillOpacity\": 0.5, \"treemapSectionStrokeOpacity\": 0.25}}}%%\n" + body);
        PixelCommand[] fills = Commands(scene, PixelCommandKind.FillRectangle);
        Assert.Contains(new RgbaColor(0xfdf4ff, 128), fills.Select(command => command.Ink));
        Assert.Contains(new RgbaColor(0x00ff00, 128), fills.Select(command => command.Ink));
        Assert.Contains(new RgbaColor(0x0000ff), fills.Select(command => command.Ink));
        PixelCommand[] strokes = Commands(scene, PixelCommandKind.StrokeRectangle);
        Assert.Contains(strokes, command => command.Ink == new RgbaColor(0xff0000, 64) && MathF.Abs(command.Width - 3.2f) < 1e-4f);
        Assert.Contains(strokes, command => command.Ink == new RgbaColor(0xff0000) && MathF.Abs(command.Width - 1.2f) < 1e-4f);
        Assert.All(new[] { "A", "B" }, name => Assert.Equal(0x654321, Assert.Single(scene.Labels, label => label.Value == name).Color));
        Assert.Equal(0xabcdef, Assert.Single(scene.Labels, label => label.Value == "a").Color);
        Assert.Equal(0x123456, Assert.Single(scene.Labels, label => label.Value == "b").Color);
        Assert.Equal(0xabcdef, Assert.Single(scene.Labels, label => label.Value == "Page").Color);
        // The flat name wins over themeVariables.treemap.titleColor; the nested size applies.
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Budget");
        Assert.Equal(0x111111, title.Color);
        Assert.Equal(20, title.FontSize);
    }

    [Fact]
    public void Mermaid13_TreemapUntintedAndClassicFamilies() {
        const string body = "treemap\n\"A\"\n  \"a\": 10";
        // treemapTinted: false draws the cScale slot opaque, its leaf outlined in it; the section keeps its outline.
        PixelSceneBuilder plain = Painted("%%{init: {\"themeVariables\": {\"treemapTinted\": false, \"cScale0\": \"#ff8800\"}}}%%\n" + body);
        Assert.Equal([0xff8800, 0xff8800], Commands(plain, PixelCommandKind.FillRectangle)[^2..].Select(command => command.Ink.Rgb));
        Assert.All(Commands(plain, PixelCommandKind.StrokeRectangle), command => Assert.Equal(0xff8800, command.Ink.Rgb));
        // The classic family (here forest) draws v12's translucent rects: a section stroked in its color 10% darker.
        PixelSceneBuilder forest = Painted("%%{init: {\"theme\": \"forest\"}}%%\n" + body);
        Assert.Equal([153, 77], Commands(forest, PixelCommandKind.FillRectangle)[^2..].Select(command => (int)command.Ink.Alpha));
        PixelCommand[] strokes = Commands(forest, PixelCommandKind.StrokeRectangle);
        Assert.Equal(102, strokes[0].Ink.Alpha);
        Assert.Equal([1.6f, 2.4f], strokes.Select(command => MathF.Round(command.Width, 3)));
        Assert.True(Diagramma.Layout.Pixels.Drawing.PixelChart.Luminance(strokes[0].Ink.Rgb) < Diagramma.Layout.Pixels.Drawing.PixelChart.Luminance(strokes[1].Ink.Rgb));
    }

    [Theory]
    [InlineData("borderWidth", "5")]
    [InlineData("valueFontSize", "30")]
    [InlineData("labelFontSize", "30")]
    public void Mermaid13_TreemapKeysMermaidDoesNotDrawChangeNothing(string key, string value) {
        // Mermaid 13.0.0 keeps these schema keys but draws the same with or without them.
        const string body = "treemap\n\"A\"\n  \"a\": 10\n  \"b\": 4";
        PixelSceneBuilder plain = Painted(body), configured = Painted("%%{init: {\"treemap\": {\"" + key + "\": " + value + "}}}%%\n" + body);
        Assert.Equal(plain.Commands.ToArray(), configured.Commands.ToArray());
        Assert.Equal(plain.Labels.Select(label => (label.Value, label.FontSize)), configured.Labels.Select(label => (label.Value, label.FontSize)));
    }

    [Fact]
    public void PixelTreemap_WideDefaultKeepsFixtureLeavesInOneRow() {
        const string source = "treemap-beta\n\"Budget\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out var size));
        PixelCommand[] leaves = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == 0x8686ff && command.Ink.Alpha is > 0 and < 128)];
        Assert.Equal(3, leaves.Length);
        Assert.True(size.X > size.Y * 2);
        Assert.All(leaves, leaf => Assert.Equal(leaves[0].A.Y, leaf.A.Y, 3));
        Assert.True(leaves[0].B.X <= leaves[1].A.X && leaves[1].B.X <= leaves[2].A.X);
        Assert.All(new[] { "Build", "Test", "Docs" }, name => Assert.Contains(scene.Labels, label => label.Value == name && label.FontSize > 16));
        GeometryLabel build = Assert.Single(scene.Labels.Where(label => label.Value == "Build"));
        GeometryLabel value = Assert.Single(scene.Labels.Where(label => label.Value == "6"));
        Assert.True(value.Y - build.Y >= build.FontSize * 0.8f);
        // Mermaid 13 strokes each classic leaf in its fill, 3 px in the drawing (2.4 scene units under its 1.25 scale).
        Assert.Equal(3, scene.Commands.Count(command => command.Kind == PixelCommandKind.StrokeRectangle && MathF.Abs(command.Width - 2.4f) < 0.01f && command.Ink.Rgb == 0x8686ff));
    }

    [Theory]
    [InlineData("treemap\n\"r\" \n  \"a\": 1", 11)] // a blank at the end of a line: Mermaid's STRAY_BLANK, at the blank
    [InlineData("treemap\n\"r\" %% c\n  \"a\": 1", 11)] // a blank before a comment
    [InlineData("treemap\n\"r\"\n   \n  \"a\": 1", 12)] // a line of blanks
    [InlineData("treemap\n\"Root\"\n  \"a\":\n  \"b\": 2", 24)] // a missing value: at the row on the next line
    public void Mermaid13_FirstErrorStartsWhereMermaidPoints(string source, int start) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Equal(start, document.Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PixelTreemap_UsesMermaidSectionAndLeafOpacity(bool themed) {
        const string source = "treemap-beta\n\"Root\"\n  \"Group\"\n    \"Leaf\": 2\n  \"Other\": 1";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = themed ? DiagramTheme.Classic : DiagramTheme.Terminal }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        Assert.Equal([153, 153, 77, 77], fills.Select(command => (int)command.Ink.Alpha));
    }

    [Fact]
    public void PixelTreemap_RespectsIndividualClassOpacityWithoutInheritingIt() {
        const string source = "treemap-beta\n\"Root\":::parent\n  \"Green\": 2:::child\n  \"Unstyled\": 1\nclassDef parent fill:#ff0000,fill-opacity:0.7\nclassDef child fill:#00ff00,fill-opacity:90%";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        Assert.Equal([new RgbaColor(0xff0000, 179), new RgbaColor(0x00ff00, 230), new RgbaColor(0x8686ff, 77)], fills.Select(command => command.Ink));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PixelTreemap_ClassesStyleOnlyTheirOwnItem() {
        const string source = "treemap-beta\n\"Parent\":::parent\n  \"Unstyled\": 3\n  \"Explicit\": 2:::child\nclassDef parent fill:#ff0000,stroke:#ff0000,color:#ff0000,font-weight:bold\nclassDef child fill:#00ff00,stroke:#0000ff,color:#0000ff";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        Assert.Equal([0xff0000, 0x8686ff, 0x00ff00], fills.Select(command => command.Ink.Rgb));
        Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Ink.Rgb == 0xff0000));
        Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Ink.Rgb == 0x0000ff));
        Assert.Contains(scene.Labels, label => label.Value == "Unstyled" && label.Color != 0xff0000 && label.Decoration == LabelDecoration.None);
        Assert.Contains(scene.Labels, label => label.Value == "Explicit" && label.Color == 0x0000ff && label.Decoration == LabelDecoration.None);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Mermaid13_RepeatedClassDefAddsStyles_AndTheClassFollowsTheNameOrTheValue() {
        // Rendered with 13.0.0 (verify-19): the section, the leaf whose class follows its value and the top-level leaf all
        // take the fill and stroke, and the second classDef line adds the label colour to them.
        const string source = "treemap-beta\nclassDef hot fill:#f96,stroke:#333,stroke-width:3px\nclassDef hot color:#fff\n\"Budget\":::hot\n  \"Ops\": 30:::hot\n  \"Dev\": 50\n\"Other\": 20:::hot";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(3, scene.Commands.Count(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == 0xff9966));
        Assert.Equal(3, scene.Commands.Count(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Ink.Rgb == 0x333333));
        Assert.All(["Budget", "Ops", "Other"], name => Assert.Contains(scene.Labels, label => label.Value == name && label.Color == 0xffffff));
        Assert.Contains(scene.Labels, label => label.Value == "Dev" && label.Color != 0xffffff);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Mermaid13_TheLastTitleWins() {
        const string source = "treemap-beta\ntitle First\n\"Budget\"\n  \"Ops\": 30\ntitle Budget 2026\n\"Other\": 20";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Contains(scene.Labels, label => label.Value == "Budget 2026");
        Assert.DoesNotContain(scene.Labels, label => label.Value == "First");
    }

    [Fact]
    public void Treemap_DefaultClassAppliesOnlyWhenExplicitlyAssigned() {
        const string source = "treemap-beta\n\"Parent\"\n  \"Unstyled\": 3\n  \"Default\": 2:::default\n  \"Other\": 1:::other\nclassDef default fill:#ff0000,color:#00ff00\nclassDef other fill:#0000ff";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        Assert.Equal([0x8686ff, 0x8686ff, 0xff0000, 0x0000ff], fills.Select(command => command.Ink.Rgb));
        Assert.Contains(scene.Labels, label => label.Value == "Default" && label.Color == 0x00ff00);

        TextScene cells = MermaidDiagram.ArrangeText(source)!;
        Area[] areas = cells.Areas.ToArray();
        Assert.True(areas[0].Style.Fill.IsDefault);
        Assert.True(areas[1].Style.Fill.IsDefault);
        Assert.Equal(0xff0000, areas[2].Style.Fill.Rgb);
        Assert.Equal(0x0000ff, areas[3].Style.Fill.Rgb);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 255)]
    [InlineData("0.3", 77)]
    public void PixelTreemap_UsesExplicitOpacityForLeaves(string opacity, byte expected) {
        string source = $"treemap-beta\n\"Leaf\": 1:::custom\nclassDef custom fill:#123456,fill-opacity:{opacity}";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder scene, out _));
        PixelCommand fill = Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle));
        Assert.Equal(new RgbaColor(0x123456, expected), fill.Ink);
    }

    [Fact]
    public void PixelTreemap_ReportsUnsupportedFillOpacity() {
        const string source = "treemap-beta\n\"Leaf\": 1:::custom\nclassDef custom fill:#123456,fill-opacity:inherit";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder scene, out _));
        PixelCommand fill = Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle));
        Assert.Equal(new RgbaColor(0x123456, 77), fill.Ink);
        Assert.Equal([DiagnosticCode.StyleValueDropped], document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(80)]
    public void Text_TilesKeepTheirValuesAndTheirOutlinesTheirColours(int width) {
        const string source = "treemap-beta\n\"A\": 1\n\"B\": 3";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width })!;
        Assert.Equal(source, scene.Source);
        Area[] areas = scene.Areas.ToArray();
        Assert.Equal([1d, 3d], areas.Select(area => area.Value));
        Assert.InRange(areas[1].Width * areas[1].Height / (areas[0].Width * areas[0].Height), 2.5, 3.5);
        Assert.Contains("A  1", scene.ToText());
        Assert.Contains("B  3", scene.ToText());
        Assert.NotEqual(areas[0].Style.Stroke.Rgb, areas[1].Style.Stroke.Rgb);
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        Raster raster = scene.Rasterize(4, 8);
        TextStyle plain = TextStyle.Plain;
        foreach (Area area in areas) {
            int x = (int)area.X, y = (int)area.Y;
            Assert.Equal(area.Style.Stroke.Rgb, scene.CellStyle(x, y, plain).Foreground.Rgb);
            // The name is in the terminal's own colours.
            Assert.Equal((plain.Foreground.Rgb, plain.Background.Rgb), (scene.CellStyle(x + 1, y + 1, plain).Foreground.Rgb, scene.CellStyle(x + 1, y + 1, plain).Background.Rgb));
            byte pixel = raster.Pixels.Span[(y * 8 * raster.Width) + (x * 4) + 2];
            Assert.Equal(area.Style.Stroke.Rgb, raster.Palette.Span[pixel]);
        }
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void Text_HierarchyKeepsTotalsAndEachTileStandsInItsSection() {
        const string source = "treemap-beta\n\"Root\"\n  \"Group\":::warning\n    \"Small\": 1\n    \"Large\": 3\n  \"Other\": 4\nclassDef warning fill:#f96,stroke:#333,color:#000;";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Area[] areas = scene.Areas.ToArray();
        Assert.Equal([8d, 4d, 1d, 3d, 4d], areas.Select(area => area.Value));
        foreach (Area area in areas.Where(area => area.Parent >= 0)) {
            Area parent = areas[area.Parent];
            Assert.InRange(area.X, parent.X + 1, parent.X + parent.Width - 1 - area.Width);
            Assert.InRange(area.Y, parent.Y + 2, parent.Y + parent.Height - 1 - area.Height);
        }
        Assert.Equal((0xff9966, 0x333333), (areas[1].Style.Fill.Rgb, areas[1].Style.Stroke.Rgb));
        Assert.All(new[] { 0, 2, 3, 4 }, i => Assert.True(areas[i].Style.Fill.IsDefault));
        // What stands on the group's fill is drawn in black, which reads on it.
        Area large = areas[3];
        Assert.Equal(0x000000, large.Style.Stroke.Rgb);
        TextStyle name = scene.CellStyle((int)large.X + 1, (int)large.Y + 1, TextStyle.Plain);
        Assert.Equal((0x000000, 0xff9966), (name.Foreground.Rgb, name.Background.Rgb));
        Assert.Contains("Root  8", scene.ToText());
    }

    [Fact]
    public void Text_TinyAndZeroLeavesAreListedWithTheirValues() {
        TextScene scene = MermaidDiagram.ArrangeText("treemap\n\"Large\": 1000000\n\"Tiny\": .001\n\"Zero\": 0", new TextLayoutOptions { Width = 40 })!;
        Area[] areas = scene.Areas.ToArray();
        Assert.Equal([1000000, .001, 0], areas.Select(area => area.Value));
        Assert.All(areas[1..], area => Assert.Equal(0, area.Width * area.Height));
        Assert.EndsWith("1  Tiny  0.001\n2  Zero  0", Rows(scene));
    }

    private static string Rows(TextScene scene) => string.Join('\n', scene.ToText().Split('\n').Select(row => row.TrimEnd()));

    // Mermaid 13's own drawing (packages/conformance/src/treemap/fixtures/market.unicode.txt).
    [Fact]
    public void Text_IsMermaids() {
        const string source = """
            ---
            config:
              treemap:
                valueFormat: '.1%'
            ---
            treemap
              title Market share
              "Region A"
                "Alpha": 0.312
                "Beta": 0.188
              "Region B"
                "Gamma": 0.27
                "Delta": 0.23
            """;
        Assert.EndsWith("""
            ┌─────────────────────────┐┌─────────────────────────┐
            │Region A  50.0%          ││Region B  50.0%          │
            │┌─────────────┐ ┌───────┐││┌───────────────────────┐│
            ││Alpha  31.2% │ │1      ││││Gamma  27.0%           ││
            ││             │ │       ││││                       ││
            ││             │ │       ││││                       ││
            ││             │ │       ││││                       ││
            ││             │ │       ││││                       ││
            ││             │ │       │││└───────────────────────┘│
            ││             │ │       │││┌───────────────────────┐│
            ││             │ │       ││││Delta  23.0%           ││
            ││             │ │       ││││                       ││
            ││             │ │       ││││                       ││
            ││             │ │       ││││                       ││
            │└─────────────┘ └───────┘││└───────────────────────┘│
            └─────────────────────────┘└─────────────────────────┘
            1  Region A / Beta  18.8%
            """.ReplaceLineEndings("\n"), Rows(MermaidDiagram.ArrangeText(source)!));
    }

    [Theory]
    [InlineData(12)]
    [InlineData(17)]
    [InlineData(54)]
    [InlineData(200)]
    public void Text_EveryNameAndValueStandsOnceAtAnyWidth(int width) {
        const string source = "treemap\n\"Größe\"\n  \"東京\": 21\n  \"👩‍👩‍👧 kin\": 22\n  \"deep\"\n    \"deeper\"\n      \"deepest\": 23\n\"none\": 0";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width })!;
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        // Without the outlines and the blanks a wrapped row adds; a name before a `/` is a section's in the list.
        string text = new([.. scene.ToText().Where(c => c is not ('│' or '─' or '┌' or '┐' or '└' or '┘' or ' ' or '\n'))]);
        foreach (string item in (string[])["東京21", "👩‍👩‍👧kin22", "deepest23", "deeper23", "deep23", "none0", "Größe66"])
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, System.Text.RegularExpressions.Regex.Escape(item)));
        string ascii = scene.ToText(CellCharset.Ascii);
        Assert.DoesNotContain(ascii, c => c is >= '─' and <= '╿');
        Assert.Contains("+", ascii);
    }

    [Fact]
    public void Text_WithoutAnAreaIsTheListAlone() {
        static string Text(string source) => Rows(MermaidDiagram.ArrangeText(source)!);
        Assert.Equal("1  s\n2  s / a  0\n3  b  0", Text("treemap\n\"s\"\n  \"a\": 0\n\"b\": 0"));
        // One tile is the whole drawing.
        Assert.Equal(16, Text("treemap\n\"a\": 1").Split('\n').Length);
        Assert.DoesNotContain("1", Text("---\nconfig:\n  treemap:\n    showValues: false\n---\ntreemap\n\"a\": 1"));
    }

    [Fact]
    public void Text_TooManyRowsAreRefused() {
        string source = "treemap\n\"big\": 1000000\n" + string.Concat(Enumerable.Range(0, 600).Select(i => $"\"n{i}\": 0\n"));
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.False(TreemapLayout.Arrange(document, 80, null, out _));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.LayoutFailed);
    }

    // Past 2^500 the products of the tiling overflow (layout/tiles.ts, D402): the tiles keep their proportions.
    [Fact]
    public void VeryLargeValues_AreTiledAsSmallOnes() {
        static IEnumerable<(double, double, double, double)> Tiles(string power) => MermaidDiagram.ArrangeText($"treemap\n\"a\": 4{power}\n\"b\": 2{power}\n\"c\": 1{power}")!
            .Areas.ToArray().Select(area => (area.X, area.Y, area.Width, area.Height));
        Assert.Equal(Tiles(string.Empty), Tiles(new string('0', 300)));
    }

    [Theory]
    [InlineData("\"A\": -1")]
    [InlineData("\"A\": NaN")]
    [InlineData("\"A\": Infinity")]
    [InlineData("\"A\": 1 trailing")]
    [InlineData("\"Root\"\n  \"A\": 1e308\n  \"B\": 1e308")]
    public void InvalidTreemapData_RetainsSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("treemap-beta\n" + body, out _));

    // The view Mermaid 13.0.0 draws takes in half the outer cells' outline, a section's or a leaf's (diagram-treemap layout/layout.ts
    // computeBounds), and a title keeps its band and the hidden root's header over the first section.
    [Theory]
    [InlineData("default", "treemap\n\"A\"\n  \"x\": 10\n  \"y\": 20", 998, 373)]
    [InlineData("classic", "treemap\n\"x\": 3\n\"y\": 1", 999, 374)]
    [InlineData("default", "treemap\ntitle My budget\n\"A\"\n  \"x\": 10\n  \"y\": 20", 998, 429)]
    public void View_TakesInHalfTheOuterOutline(string theme, string source, float width, float height) {
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"---\nconfig:\n  theme: {theme}\n---\n{source}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string[] view = ((string)System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox")!).Split(' ');
        Assert.Equal(width, float.Parse(view[2], System.Globalization.CultureInfo.InvariantCulture), 1f);
        Assert.Equal(height, float.Parse(view[3], System.Globalization.CultureInfo.InvariantCulture), 1f);
    }

    /// <summary>13.0.0 draws a leaf's label in whole pixels, whatever its style's size comes to.</summary>
    [Theory]
    [InlineData("larger", "45")]
    [InlineData("smaller", "31")]
    [InlineData("1.3em", "49")]
    [InlineData("20.5px", "20")]
    [InlineData("55.7px", "55")]
    public void ALeafsAuthoredSize_IsInWholePixels(string size, string drawn) {
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("treemap-beta\n\"A\"\n  \"leaf\": 10:::big\n  \"other\": 20\nclassDef big font-size:" + size,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Matches("font-size=\"" + drawn + "\"[^>]*>leaf<", FlatSvg.EncodeToString(scene, new RasterOptions()));
    }

    /// <summary>In a leaf narrowed to its page the value stays inside the border, and at 8 px or more where the leaf has the room.</summary>
    [Theory]
    [InlineData("treemap-beta\n\"a\": 1")]
    [InlineData("treemap-beta\n\"Main\"\n  \"A\": 20\n  \"B\": 12")]
    public void NarrowLeaf_KeepsItsValueReadableInside(string source) {
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        System.Xml.Linq.XNamespace ns = "http://www.w3.org/2000/svg";
        var root = System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        static float Value(System.Xml.Linq.XElement element, string name) => float.Parse((string?)element.Attribute(name) ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        var boxes = root.Descendants(ns + "rect").Where(static rect => ((string?)rect.Attribute("width"))?.EndsWith('%') != true).ToArray();
        Assert.All(root.Descendants(ns + "text"), text => {
            float size = Value(text, "font-size"), y = Value(text, "y"), x = Value(text, "x");
            Assert.True(size >= 8, $"{text.Value} is {size} px");
            Assert.DoesNotContain(boxes, box => Value(box, "x") < x && x < Value(box, "x") + Value(box, "width")
                && Value(box, "y") + Value(box, "height") is var bottom && bottom > y - (size * 0.36f) && bottom < y + (size * 0.36f));
        });
    }

    /// <summary>A section's name too wide for its header, less the room of its total, is cut with `...` (diagram-treemap layout/layout.ts `sectionLabel`), plain or styled.</summary>
    [Theory]
    [InlineData("A section whose name is far too long for the narrow box it gets in this treemap", true, "A section whose name is far too long for the narrow ...")]
    [InlineData("A section whose name is far too long for the narrow box it gets in this treemap", false, null)]
    [InlineData("A <i>section</i> whose name is far too long for the narrow box it gets in this treemap", true, null)]
    [InlineData("Short", true, "Short")]
    public void LongSectionName_IsCutToItsHeader(string name, bool values, string? shown) {
        string source = $"---\nconfig:\n  treemap:\n    showValues: {(values ? "true" : "false")}\n---\ntreemap\n\"{name}\"\n  \"One\": 30\n  \"Two\": 2\n\"Wide section\"\n  \"Three\": 50\n  \"Four\": 1";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel[] header = [.. scene.Labels.Where(label => label.FontSize == 12 && name.StartsWith(label.Value.Trim().TrimEnd('.').Trim(), StringComparison.Ordinal) || label.Value.EndsWith("...", StringComparison.Ordinal))];
        Assert.NotEmpty(header);
        if (shown is not null)
            Assert.Equal(shown, Assert.Single(header).Value);
        else
            Assert.EndsWith("...", header[^1].Value, StringComparison.Ordinal);
        Assert.Equal(values, scene.Labels.Any(label => label.Value == "32"));
    }

    /// <summary>A `nodeWidth` and `nodeHeight` of 0 are 13.0.0's canvas of 960 by 500 (layout/metrics.ts `fallbackWidth`), without the hidden root's room.</summary>
    [Fact]
    public void NoNodeSize_IsTheFallbackCanvas() {
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  treemap:\n    nodeWidth: 0\n    nodeHeight: 0\n---\ntreemap\n\"Fruit\"\n  \"Apples\": 40\n  \"Pears\": 25"));
        Assert.Equal((958, 473), scene.GetSize());
    }
}
