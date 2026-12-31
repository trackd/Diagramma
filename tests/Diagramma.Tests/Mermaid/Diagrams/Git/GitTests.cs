using System.Numerics;
using System.Xml.Linq;
using Diagramma.Tests.Mermaid.Parsing.Styles;
namespace Diagramma.Tests.Mermaid.Diagrams.Git;

public sealed class GitTests {
    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    public void Mermaid13_BranchesAndTagsCastTheThemesShadow(string direction) {
        string source = $"gitGraph {direction}:\ncommit id: \"a\" tag: \"v1\"";
        string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(Render(DiagramTheme.Default)).Root!;
        // 13.0.0 (gitneo probe; render/paint.ts boxFilter, tag.filter): the branch label box and the tag carry the theme's
        // drop shadow, 4px 4px 0 black at 0.06 on the default theme. They had none.
        const string filter = "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))";
        Assert.Single(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == "#1f2240" && (string?)element.Attribute("filter") == filter);
        Assert.Single(root.Descendants(svg + "polygon"), element => (string?)element.Attribute("filter") == filter);
        // PNG draws the same shadow from the scene: 4 px right of the box, the white page a little darker.
        XElement box = root.Descendants(svg + "rect").Single(element => (string?)element.Attribute("filter") == filter);
        float Number(string name) {
            return float.Parse((string)box.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }

        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int Red(float x, float y) {
            return raster.Pixels.Span[(((int)y * raster.Width) + (int)x) * 4];
        }

        float right = Number("x") + Number("width"), middle = Number("y") + (Number("height") / 2);
        Assert.InRange(Red(right + 2.5f, middle), 230, 245);
        Assert.Equal(255, Red(right + 6.5f, middle));
        // The classic family sets dropShadow none.
        Assert.DoesNotContain(XDocument.Parse(Render(DiagramTheme.Classic)).Descendants(), static element => element.Attribute("filter") is not null);
        Assert.DoesNotContain(XDocument.Parse(Render(DiagramTheme.Classic)).Descendants(), static element => element.Attribute("fill-opacity") is not null && (string?)element.Attribute("fill") == "#000000");
    }

    // A cherry-pick onto the branch whose head is its source has that parent twice: one arrow (layout/arrows.ts).
    [Fact]
    public void Mermaid13_CherryPickOfTheBranchHead_HasOneLink() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "gitGraph\ncommit id: \"A\"\nbranch feature\ncommit id: \"B\"\ncheckout main\nmerge feature id: \"M\"\nbranch release\ncherry-pick id: \"M\" parent: \"A\"\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(4, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
    }

    // gitgraph.md's cherry-pick of a merge: Mermaid 13's tag names the parent it took (parser/build.ts cherryPick).
    [Fact]
    public void CherryPickOfAMerge_TagNamesItsParent() {
        const string source = "gitGraph\ncommit id: \"ZERO\"\nbranch develop\nbranch release\ncommit id: \"A\"\ncheckout main\ncommit id: \"ONE\"\n"
            + "checkout develop\ncommit id: \"B\"\ncheckout main\nmerge develop id: \"MERGE\"\ncheckout release\ncherry-pick id: \"MERGE\" parent: \"B\"\ncherry-pick id: \"ONE\"";
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] texts = [.. Render(source).Descendants(svg + "text").Select(text => text.Value)];
        Assert.Contains("cherry-pick:MERGE|parent:B", texts);
        Assert.Contains("cherry-pick:ONE", texts);
    }

    [Fact]
    public void Mermaid13_ClassicThemesUseTheClassicFamilyGeometryAndLabels() {
        const string source = "%%{init: {\"theme\": \"forest\", \"themeVariables\": {\"commitLabelColor\": \"#ff0000\", \"tagLabelBorder\": \"#00ff00\"}}}%%\ngitGraph\ncommit id: \"a\" tag: \"v1\"\nbranch feature\ncommit id: \"b\"";
        XElement root = Render(source);
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal(2, root.Descendants(svg + "circle").Count(circle => (string?)circle.Attribute("r") == "10"));
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("stroke-width") == "8");
        Assert.Equal("#ff0000", (string?)Assert.Single(root.Descendants(svg + "text"), text => text.Value == "a").Attribute("fill"));
        Assert.Contains(root.Descendants(svg + "polygon"), polygon => (string?)polygon.Attribute("stroke") == "#00ff00");
        // Branch names sit in boxes of the branch colour, with no outline, in the diagram's font size.
        Assert.Equal("16", (string?)Assert.Single(root.Descendants(svg + "text"), text => text.Value == "main").Attribute("font-size"));
    }

    [Fact]
    public void Mermaid13_ReadsGeometryTokensAndFollowsTheLineColor() {
        const string source = "%%{init: {\"themeVariables\": {\"gitCommitRadius\": 12, \"gitArrowWidth\": 5, \"lineColor\": \"#123456\", \"gitBranchLabelBkg1\": \"#abcdef\"}}}%%\ngitGraph\ncommit id: \"a\"\nbranch feature\ncommit id: \"b\"";
        XElement root = Render(source);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement first = root.Descendants(svg + "circle").First();
        Assert.Equal(12, (float)first.Attribute("r")!);
        Assert.Equal("#123456", (string?)first.Attribute("fill"));
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("stroke-width") == "5");
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("fill") == "#abcdef");
    }

    [Fact]
    public void Mermaid13_DarkTintsBranchLabelBoxesAndDrawsTheFirstBranchInTheLineInk() {
        XElement root = Render("%%{init: {\"theme\": \"dark\"}}%%\ngitGraph\ncommit id: \"a\"\nbranch feature\ncommit id: \"b\"");
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal("#e8e9f7", (string?)root.Descendants(svg + "circle").First().Attribute("fill"));
        // The second slot's outline #2dd4bf mixed into the page at 16 %.
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("fill") == "#173339");
    }

    [Fact]
    public void Mermaid13_TagsAnUntaggedCherryPickWithItsSource() {
        XElement root = Render("gitGraph\ncommit id: \"a\"\nbranch feature\ncommit id: \"b\"\ncheckout main\ncherry-pick id: \"b\"");
        Assert.Contains(root.Descendants(), element => element.Value == "cherry-pick:b" && element.Name.LocalName == "text");
    }

    private static XElement Render(string source) =>
        XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;

    [Fact]
    public void Mermaid13_UsesReferenceCommitSpacingAndRadius() {
        const string source = "gitGraph\ncommit id: \"a\"\nbranch feature\ncommit id: \"b\"\ncheckout main\nmerge feature";
        string rendered = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] circles = XDocument.Parse(rendered).Descendants(svg + "circle").Take(3).ToArray();
        Assert.Equal(3, circles.Length);
        Assert.All(circles, circle => Assert.Equal(7, (float)circle.Attribute("r")!));
        Assert.Equal(50, (float)circles[1].Attribute("cx")! - (float)circles[0].Attribute("cx")!, 0.01f);
        Assert.Equal(90, (float)circles[1].Attribute("cy")! - (float)circles[0].Attribute("cy")!, 0.01f);
        XElement[] texts = XDocument.Parse(rendered).Descendants(svg + "text").ToArray();
        Assert.Equal("10", (string?)Assert.Single(texts, text => text.Value == "a").Attribute("font-size"));
        Assert.Equal("14", (string?)Assert.Single(texts, text => text.Value == "main").Attribute("font-size"));
    }

    [Fact]
    public void Mermaid13_UsesReferenceStrokeWidths() {
        const string source = "gitGraph\ncommit id: \"root\" tag: \"v1\"\nbranch feature\ncommit id: \"work\" type: REVERSE\ncheckout main\ncherry-pick id: \"work\" tag: \"picked\"";
        string rendered = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(rendered).Root!;

        XElement[] outlinedBranches = [.. root.Descendants(svg + "rect").Where(rectangle => rectangle.Attribute("stroke") is not null)];
        Assert.NotEmpty(outlinedBranches);
        Assert.All(outlinedBranches, rectangle => Assert.Equal(2, (float)rectangle.Attribute("stroke-width")!));
        XElement[] paths = [.. root.Descendants(svg + "path").Where(path => path.Attribute("stroke-width") is not null)];
        Assert.NotEmpty(paths);
        Assert.All(paths, path => Assert.Equal(2, (float)path.Attribute("stroke-width")!));

        XElement[] tags = [.. root.Descendants(svg + "polygon").Where(polygon => polygon.Attribute("stroke") is not null)];
        Assert.NotEmpty(tags);
        Assert.All(tags, tag => Assert.Equal(1, (float)tag.Attribute("stroke-width")!));
        float[] whiteLineWidths = [.. root.Descendants(svg + "line")
            .Where(line => (string?)line.Attribute("stroke") == "#ffffff")
            .Select(line => (float)line.Attribute("stroke-width")!)];
        Assert.Contains(1, whiteLineWidths);
        Assert.Contains(root.Descendants(svg + "line"), line => (string?)line.Attribute("stroke") == "#f0f1fe"
            && (string?)line.Attribute("stroke-width") == "2");
    }

    // 13.0.0 (verify-22 probe, forest so the names are measured regular): TB and BT lanes are 50 apart, 40 more with turned ids,
    // and half the name more (diagram-gitgraph layout/place.ts): main at 0, develop at 107.34, feature at 225.35; without
    // turned ids develop is at 67.34. Commits are 50 apart, the first 40 below the label box's top; the drawing is 347 high (339 in BT),
    // and a tag's flag turns 45 degrees with its text.
    [Theory]
    [InlineData("TB", true, new[] { 0, 107.34f, 225.35f }, 347)]
    [InlineData("BT", true, new[] { 0, 107.34f, 225.35f }, 339)]
    [InlineData("TB", false, new[] { 0, 67.34f }, 197)]
    public void Mermaid13_VerticalLanes_StandApartByTheTurnedIdsAndHalfTheName(string direction, bool turned, float[] lanes, int height) {
        string source = "%%{init: {\"theme\": \"forest\", \"gitGraph\": {\"rotateCommitLabel\": " + (turned ? "true" : "false") + "}}}%%\n" +
            $"gitGraph {direction}:\ncommit id:\"ZERO\"\nbranch develop\ncommit id:\"A\"\ncheckout main\ncommit id:\"B\"\n" +
            (lanes.Length > 2 ? "branch feature\ncommit id:\"C\" tag:\"v1\"\ncheckout develop\ncommit id:\"D\"\ncheckout main\nmerge develop\n" : "");
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        Assert.Equal(height, (int)(float)root.Attribute("height")!);
        (float X, float Y)[] bullets = [.. root.Descendants(svg + "circle").Where(static circle => (string?)circle.Attribute("r") == "10")
            .Select(static circle => ((float)circle.Attribute("cx")!, (float)circle.Attribute("cy")!))];
        float[] xs = [.. bullets.Select(bullet => bullet.X - bullets[0].X).Distinct().Order()];
        Assert.Equal(lanes, xs, (a, b) => MathF.Abs(a - b) < 0.02f);
        for (int i = 1; i < bullets.Length; i++)
            Assert.Equal(direction == "BT" ? -50 : 50, bullets[i].Y - bullets[i - 1].Y, 0.01f);
        float boxTop = root.Descendants(svg + "rect").Where(static rect => (string?)rect.Attribute("rx") == "4").Min(static rect => (float)rect.Attribute("y")!);
        if (direction == "TB")
            Assert.Equal(40, bullets[0].Y - boxTop, 0.01f);
        Assert.All(root.Descendants(svg + "text").Where(static text => text.Value is "ZERO" or "A" or "B"),
            text => Assert.Equal(turned, ((string?)text.Attribute("transform"))?.StartsWith("rotate(-45 ", StringComparison.Ordinal) == true));
        if (lanes.Length > 2)
            Assert.StartsWith("rotate(45 ", (string)Assert.Single(root.Descendants(svg + "text"), static text => text.Value == "v1").Attribute("transform")!, StringComparison.Ordinal);
    }

    // Deliberate (deliberate-differences.json, lane spacing): 13.0.0 keeps a TB lane 50 plus half the name from the one before,
    // so a long level id runs across that lane's line between its commits; Diagramma moves the lane out until the id ends 4
    // short of the 8 wide line.
    [Fact]
    public void VerticalLongId_EndsShortOfThePreviousLane() {
        const string source = "%%{init: {\"gitGraph\": {\"rotateCommitLabel\": false}}}%%\ngitGraph TB:\n" +
            "commit id:\"start\"\nbranch dev\ncommit id:\"a commit with a rather long id\"\ncheckout main\nmerge dev";
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        float[] lanes = [.. root.Descendants(svg + "circle").Where(static circle => (string?)circle.Attribute("r") == "10")
            .Select(static circle => (float)circle.Attribute("cx")!).Distinct().Order()];
        XElement id = Assert.Single(root.Descendants(svg + "text"), static text => text.Value == "a commit with a rather long id");
        float left = (float)id.Attribute("x")! - new LabelFont { Size = 10 }.Measure(id.Value);
        Assert.Equal(lanes[0] + 4 + 4, left - 5, 0.5f);
    }

    // 13.0.0 measures commit ids at the theme's fontWeight (diagram-gitgraph layout/env.ts fonts.commit): regular under forest,
    // so ZERO's label box is 27.78 + 4 = 31.78 px wide and the forest TB probe is 320 px wide; the bold measure made it 34.56.
    [Fact]
    public void ClassicIds_AreMeasuredRegular() {
        const string source = "%%{init: {\"theme\": \"forest\", \"gitGraph\": {\"rotateCommitLabel\": false}}}%%\ngitGraph TB:\ncommit id:\"ZERO\"";
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions())).Root!;
        // The level box is drawn as its four corners.
        Assert.Contains(root.Descendants(svg + "polygon"), static polygon => ((string)polygon.Attribute("points")!).Split(' ')
            .Select(static point => float.Parse(point.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture)).ToArray() is { } xs && MathF.Abs(xs.Max() - xs.Min() - 31.78f) < 0.02f);
        Assert.Null(Assert.Single(root.Descendants(svg + "text"), static text => text.Value == "ZERO").Attribute("font-weight"));
    }

    // 13.0.0 turns ids -45 degrees in every direction (diagram-gitgraph layout/labels.ts commitLabel): under the bullet in LR,
    // left of it in TB and BT.
    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void Mermaid13_CommitLabelsRotateInEveryDirectionAndRemainHittable(string direction) {
        const string id = "Long commit label";
        string source = $"gitGraph {direction}:\ncommit id: \"{id}\"";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement text = Assert.Single(root.Descendants(svg + "text"), element => element.Value == id);
        Assert.StartsWith("rotate(-45 ", (string)text.Attribute("transform")!, StringComparison.Ordinal);
        Assert.Equal("end", (string?)text.Attribute("text-anchor"));
        int part = Assert.Single(Enumerable.Range(0, scene.Parts.Count), index => scene.Parts[index].Kind == ScenePartKind.Node);
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        Assert.True(min.X >= 0 && min.Y >= 0);
        Assert.True(max.X <= (float)root.Attribute("width")! && max.Y <= (float)root.Attribute("height")!);
        Assert.Equal(part, scene.HitTest((min + max) / 2));
        // A classic theme turns the label the same way: the layout is Mermaid 13's in every theme.
        string classic = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }), new RasterOptions());
        XElement classicText = Assert.Single(XDocument.Parse(classic).Descendants(svg + "text"), element => element.Value == id);
        Assert.Equal(text.Attribute("transform")?.Value?.Split(' ')[0], classicText.Attribute("transform")?.Value?.Split(' ')[0]);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void Mermaid13_HidesSyntheticMergeAndCherryPickLabelsButKeepsExplicitLabelsAndTags(string direction) {
        string source = $"gitGraph {direction}:\ncommit id: \"root\"\nbranch feature\ncommit id: \"work\"\ncheckout main\ncherry-pick id: \"work\" tag: \"picked\"\nmerge feature id: \"named\"\nbranch other\ncommit id: \"another\"\ncheckout main\nmerge other";
        string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string modern = Render(DiagramTheme.Default);
        Assert.Contains(">root</text>", modern);
        Assert.Contains(">named</text>", modern);
        Assert.Contains(">picked</text>", modern);
        Assert.DoesNotContain(">2-daa66d1</text>", modern);
        Assert.DoesNotContain(">5-b54cda2</text>", modern);
        Assert.DoesNotContain("from work", modern);
        string classic = Render(DiagramTheme.Classic);
        Assert.Contains(">named</text>", classic);
        Assert.Contains(">picked</text>", classic);
        Assert.DoesNotContain(">2-daa66d1</text>", classic);
        Assert.DoesNotContain("from work", classic);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void Mermaid13_DrawsHighlightCherryPickAndTagGlyphs(string direction) {
        string source = $"gitGraph {direction}:\ncommit id: \"root\"\nbranch feature\ncommit id: \"work\" type: HIGHLIGHT\ncheckout main\ncherry-pick id: \"work\" tag: \"picked\"";
        static string Render(string input, DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(input, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        XNamespace svg = "http://www.w3.org/2000/svg";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "rect"), rectangle =>
            (string?)rectangle.Attribute("width") == "8" && (string?)rectangle.Attribute("height") == "8" && (string?)rectangle.Attribute("fill") == "#f0f1fe");
        XElement[] cherries = [.. root.Descendants(svg + "circle").Where(circle => (string?)circle.Attribute("r") == "2.5")];
        Assert.Equal(2, cherries.Length);
        Assert.All(cherries, circle => Assert.Equal("#ffffff", (string?)circle.Attribute("fill")));
        Assert.Equal(2, root.Descendants(svg + "line").Count(line => (string?)line.Attribute("stroke") == "#ffffff"));
        XElement[] cherryPaths = [.. root.Descendants(svg + "path").Where(path => (string?)path.Attribute("stroke") == "#1f2240")];
        Assert.Equal(2, cherryPaths.Length);
        Assert.All(cherryPaths, path => Assert.Null(path.Attribute("stroke-dasharray")));
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("stroke-dasharray") == "4 2");
        XElement tag = Assert.Single(root.Descendants(svg + "polygon"), polygon => (string?)polygon.Attribute("fill") == "#f0f1fe");
        Assert.Equal(6, ((string)tag.Attribute("points")!).Split(' ').Length);
        XElement hole = Assert.Single(root.Descendants(svg + "circle"), circle => (string?)circle.Attribute("r") == "1.5");
        int hit = scene.HitTest(new Vector2((float)hole.Attribute("cx")!, (float)hole.Attribute("cy")!));
        Assert.True(hit >= 0);
        Assert.Contains("picked", scene.Parts[hit].Text);
        Assert.Equal("10", (string?)Assert.Single(root.Descendants(svg + "text"), text => text.Value == "picked").Attribute("font-size"));
        // A classic theme draws the same six-point tag.
        Assert.Contains(XDocument.Parse(Render(source, DiagramTheme.Classic)).Descendants(svg + "polygon"),
            polygon => ((string?)polygon.Attribute("points"))?.Split(' ').Length == 6);

        const string init = "%%{init: {'theme': 'forest', 'themeVariables': {'gitCherryPickInk': '#123456', 'gitTagLabelColor': '#abcdef'}}}%%\n";
        XElement themed = XDocument.Parse(Render(init + source, DiagramTheme.Default)).Root!;
        Assert.Equal(2, themed.Descendants(svg + "circle").Count(circle => (string?)circle.Attribute("r") == "2.75" && (string?)circle.Attribute("fill") == "#123456"));
        Assert.Equal("#abcdef", (string?)Assert.Single(themed.Descendants(svg + "text"), text => text.Value == "picked").Attribute("fill"));
        XElement forest = XDocument.Parse(Render("%%{init: {'theme': 'forest'}}%%\n" + source, DiagramTheme.Default)).Root!;
        Assert.Equal("#321b67", (string?)Assert.Single(forest.Descendants(svg + "text"), text => text.Value == "picked").Attribute("fill"));
    }

    [Fact]
    public void Mermaid13_LongTagStaysInsideTheScene() {
        string source = "gitGraph\ncommit id: \"a\" tag: \"" + new string('W', 120) + "\"";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement tag = Assert.Single(root.Descendants(svg + "polygon"), polygon => (string?)polygon.Attribute("fill") == "#f0f1fe");
        double width = (double)root.Attribute("width")!;
        foreach (string point in ((string)tag.Attribute("points")!).Split(' ')) {
            double x = double.Parse(point.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(x, 0, width);
        }
    }

    [Fact]
    public void Mermaid13_LongRotatedCommitLabelStaysInsideTheScene() {
        string id = new('W', 100);
        PixelScene scene = MermaidDiagram.Arrange($"gitGraph\ncommit id: \"{id}\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Single(root.Descendants(svg + "text"), text => text.Value == id);
        int part = Assert.Single(Enumerable.Range(0, scene.Parts.Count), index => scene.Parts[index].Kind == ScenePartKind.Node);
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        Assert.True(min.X >= 0 && min.Y >= 0);
        Assert.True(max.X <= (float)root.Attribute("width")! && max.Y <= (float)root.Attribute("height")!);
    }

    [Fact]
    public void Mermaid13_UsesNeutralMainBranchAndCyclesColoredBranches() {
        string source = "gitGraph\ncommit\n" + string.Concat(Enumerable.Range(1, 8).Select(i => $"branch b{i}\ncommit\n"));
        string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] fills = XDocument.Parse(Render(DiagramTheme.Default)).Descendants(svg + "circle")
            .Select(circle => (string)circle.Attribute("fill")!).ToArray();
        Assert.Equal(["#1f2240", "#2dd4bf", "#fb923c", "#22d3ee", "#4ade80", "#a78bfa", "#f87171", "#facc15", "#2dd4bf"], fills);
        Assert.DoesNotContain("fill=\"#2dd4bf\"", Render(DiagramTheme.Classic));

        string custom = Render(DiagramTheme.Default with { Git = [0x010203, 0x123456] });
        Assert.Contains("fill=\"#010203\"", custom);
        Assert.Contains("fill=\"#123456\"", custom);

        const string merge = "gitGraph\ncommit\nbranch feature\ncommit\ncheckout main\nmerge feature";
        string mergeSvg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(merge, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        string[] mergeFills = XDocument.Parse(mergeSvg).Descendants(svg + "circle").Select(circle => (string)circle.Attribute("fill")!).ToArray();
        Assert.Equal(["#1f2240", "#2dd4bf", "#1f2240", "#f0f1fe"], mergeFills);
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("TB")]
    [InlineData("BT")]
    public void GitGraph_PreservesBranchesMergeParentsTagsAndCommitKinds(string direction) {
        TextScene scene = MermaidDiagram.ArrangeText("gitGraph " + direction + ":\ncommit id: \"first\"\nbranch feature order: 2\ncommit id: \"second\" type: HIGHLIGHT\ncheckout main\ncommit id: \"third\" type: REVERSE\nmerge feature id: \"merge\" tag: \"v1\"", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        // Mermaid 13's text drawing: a mark for each commit's kind, and a key of the ids with the tags and the merge's parents.
        foreach (char mark in "●◆○◎")
            Assert.Equal(1, scene.ToText().Count(mark));
        Assert.Contains("2  second\n", scene.ToText());
        Assert.Contains("4  merge [v1]  merge third + second", scene.ToText());
        Assert.Contains("feature", scene.ToText());
        string[] rows = scene.ToText().Split('\n');
        int first = Array.FindIndex(rows, row => row.Contains('●')), third = Array.FindIndex(rows, row => row.Contains('○'));
        if (direction == "LR")
            Assert.True(rows[first].IndexOf('●') < rows[third].IndexOf('○'));
        else
            Assert.Equal(direction == "TB", first < third);
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void CherryPick_ValidatesMergeParentAndRetainsItsSourceAssociation() {
        const string source = "gitGraph\ncommit id: \"root\"\nbranch develop\ncommit id: \"work\"\ncheckout main\nmerge develop id: \"merged\"\nbranch release\ncherry-pick id: \"work\"\ncheckout develop\ncherry-pick id: \"merged\" parent: \"root\"";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 })!;
        Assert.NotNull(scene);
        Assert.Equal(2, scene.ToText().Count('★'));
        Assert.Contains("[cherry-pick:work]  pick work onto merged", scene.ToText());
        Assert.Contains("[cherry-pick:merged|parent:root]  pick merged onto work", scene.ToText());
    }

    [Fact]
    public void DenseGitHistory_KeepsSingleCellConnectionsBetweenMarkers() {
        string source = "gitGraph\n" + string.Join('\n', Enumerable.Repeat("commit", 12));
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 64 })!;
        Assert.NotNull(scene);
        Assert.Contains("main   ●──●──●──●──●──●──●──●──●──●──●──●\n", scene.ToText());
        Assert.All(scene.ToText().Split('\n'), line => Assert.InRange(TerminalCells.Measure(line), 0, 64));
    }

    [Theory]
    [InlineData("checkout absent")]
    [InlineData("branch main")]
    [InlineData("commit type: UNKNOWN")]
    [InlineData("commit unknown: yes")]
    [InlineData("commit\nmerge main")]
    [InlineData("commit\nmerge missing")]
    [InlineData("commit id: \"a\"\ncherry-pick id: \"a\"")]
    [InlineData("cherry-pick id: \"absent\"")]
    public void InvalidGitCommands_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("gitGraph\n" + body, out _, new TextLayoutOptions { Width = 100 }));

    [Theory]
    // Mermaid 13 gives a branch without `order:` the order 0 (diagram-gitgraph parser/build.ts branchList), ties as created.
    [InlineData("gitGraph\ncommit\nbranch test1 order: 1\nbranch test2\nbranch test3\ncommit", "main,test2,test3,test1", false)]
    [InlineData("gitGraph\ncommit\nbranch a\nbranch b order: 1\nbranch c\ncommit", "main,a,c,b", false)]
    [InlineData("gitGraph\ncommit\nbranch a order: 2\nbranch b order: 0\nbranch c\ncommit", "main,b,c,a", false)]
    [InlineData("gitGraph\ncommit\nbranch a\nbranch b\nbranch c\ncommit", "main,a,b,c", false)]
    [InlineData("gitGraph TB:\ncommit\nbranch a\nbranch b order: 1\nbranch c\ncommit", "main,a,c,b", true)]
    [InlineData("%%{init: {'gitGraph': {'mainBranchOrder': 2}}}%%\ngitGraph\ncommit\nbranch a\nbranch b order: 3\nbranch c order: 1\ncommit", "a,c,main,b", false)]
    public void Pixels_OrderTheLanesAsMermaidDoes(string source, string expected, bool vertical) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        var lanes = new List<(float At, string Name)>();
        for (int part = 0; part < scene.Parts.Count; part++) {
            if (scene.Parts[part].Kind != ScenePartKind.Group)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(part);
            lanes.Add((vertical ? (min.X + max.X) / 2 : (min.Y + max.Y) / 2, scene.Parts[part].Id!));
        }
        lanes.Sort(static (a, b) => a.At.CompareTo(b.At));
        Assert.Equal(expected, string.Join(',', lanes.ConvertAll(static lane => lane.Name)));
    }

    /// <summary>The graph every theme variable was rendered on with Mermaid 13.0.0: a tag, a highlight, a reverse, a merge, a cherry-pick and ten branches.</summary>
    private const string ThemeProbe = "commit id: \"a\" tag: \"v1\"\nbranch feature\ncommit id: \"b\" type: HIGHLIGHT\ncommit id: \"r\" type: REVERSE\ncheckout main\ncommit id: \"c\"\n" +
        "merge feature id: \"m\" tag: \"rel\"\nbranch hot\ncommit id: \"d\"\ncheckout main\ncherry-pick id: \"d\"\nbranch b4\ncommit id: \"e\"\nbranch b5\ncommit id: \"f\"\n" +
        "branch b6\ncommit id: \"g\"\nbranch b7\ncommit id: \"h\"\nbranch b8\ncommit id: \"i\"\nbranch b9\ncommit id: \"j\"\n";

    private static string ThemeProbeSvg(string theme, string direction, string? variables) {
        string config = (theme == "default" ? "" : "\"theme\": \"" + theme + "\"") + (theme != "default" && variables is not null ? ", " : "") +
            (variables is null ? "" : "\"themeVariables\": {" + variables + "}");
        return Render((config.Length > 0 ? "%%{init: {" + config + "}}%%\n" : "") + "gitGraph " + direction + ":\n" + ThemeProbe).ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>
    /// Each gitGraph theme variable set alone, on Mermaid 13's default theme (the indigo family) and on forest (the classic
    /// family), as 13.0.0 rendered it: <paramref name="drawn"/> is an attribute the variable brings into the drawing, or null
    /// where 13.0.0 draws the same picture with and without it. The classic label colours are not read by the indigo family,
    /// the inks and the label box fills not by the classic one, the vertical label moves not by a horizontal graph, and
    /// <c>gitLaneShift</c> moves the whole drawing and its view box together.
    /// </summary>
    [Theory]
    [InlineData("default", "LR", "commitLabelBackground", "\"#00ff00\"", null)]
    [InlineData("default", "LR", "commitLabelColor", "\"#ff0000\"", null)]
    [InlineData("default", "LR", "commitLabelFontSize", "\"20px\"", "font-size=\"20\"")]
    [InlineData("default", "LR", "commitLineColor", "\"#ff0000\"", "stroke=\"#ff0000\"")]
    [InlineData("default", "LR", "gitArrowWidth", "5", "stroke-width=\"5\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg1", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg2", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg3", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg4", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg5", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg6", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelBkg7", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitBranchLabelOffsetY", "40", null)]
    [InlineData("default", "LR", "gitBranchLabelPaddingX", "30", "width=\"94.68\"")]
    [InlineData("default", "LR", "gitBranchLabelPaddingY", "20", "height=\"40.1\"")]
    [InlineData("default", "LR", "gitBranchLabelRadius", "9", "rx=\"9\"")]
    [InlineData("default", "LR", "gitBranchLabelShiftX", "30", null)]
    [InlineData("default", "LR", "gitCherryPickDotRadius", "1", "r=\"1\"")]
    [InlineData("default", "LR", "gitCherryPickInk", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "gitCommitRadius", "14", "r=\"14\"")]
    [InlineData("default", "LR", "gitHighlightInnerSize", "4", "width=\"4\"")]
    [InlineData("default", "LR", "gitInk", "\"#ff0000\"", "stroke=\"#ff0000\"")]
    [InlineData("default", "LR", "gitLaneShift", "20", null)]
    [InlineData("default", "LR", "gitMergeRadius", "3", "r=\"3\"")]
    [InlineData("default", "LR", "gitReverseCrossSize", "2", "x1=\"215.68\"")]
    [InlineData("default", "LR", "gitTextInk", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "tagBorder", "\"#0000ff\"", null)]
    [InlineData("default", "LR", "tagLabelBackground", "\"#00ff00\"", null)]
    [InlineData("default", "LR", "tagLabelBorder", "\"#0000ff\"", null)]
    [InlineData("default", "LR", "tagLabelColor", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("default", "LR", "tagLabelFontSize", "\"20px\"", "font-size=\"20\"")]
    [InlineData("default", "TB", "gitBranchLabelOffsetY", "40", "height=\"737\"")]
    [InlineData("default", "TB", "gitBranchLabelShiftX", "30", "width=\"891\"")]
    [InlineData("default", "TB", "gitLaneShift", "20", null)]
    [InlineData("forest", "LR", "commitLabelBackground", "\"#00ff00\"", "fill=\"#00ff00\"")]
    [InlineData("forest", "LR", "commitLabelColor", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("forest", "LR", "commitLabelFontSize", "\"20px\"", "font-size=\"20\"")]
    [InlineData("forest", "LR", "commitLineColor", "\"#ff0000\"", "stroke=\"#ff0000\"")]
    [InlineData("forest", "LR", "gitArrowWidth", "5", "stroke-width=\"5\"")]
    [InlineData("forest", "LR", "gitBranchLabelBkg1", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg2", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg3", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg4", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg5", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg6", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelBkg7", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitBranchLabelOffsetY", "40", null)]
    [InlineData("forest", "LR", "gitBranchLabelPaddingX", "30", "width=\"82.67\"")]
    [InlineData("forest", "LR", "gitBranchLabelPaddingY", "20", "height=\"42.4\"")]
    [InlineData("forest", "LR", "gitBranchLabelRadius", "9", "rx=\"9\"")]
    [InlineData("forest", "LR", "gitBranchLabelShiftX", "30", null)]
    [InlineData("forest", "LR", "gitCherryPickDotRadius", "1", "r=\"1\"")]
    [InlineData("forest", "LR", "gitCherryPickInk", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("forest", "LR", "gitCommitRadius", "14", "r=\"14\"")]
    [InlineData("forest", "LR", "gitHighlightInnerSize", "4", "width=\"4\"")]
    [InlineData("forest", "LR", "gitInk", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "gitLaneShift", "20", null)]
    [InlineData("forest", "LR", "gitMergeRadius", "3", "r=\"3\"")]
    [InlineData("forest", "LR", "gitReverseCrossSize", "2", "x1=\"218.81\"")]
    [InlineData("forest", "LR", "gitTextInk", "\"#ff0000\"", null)]
    [InlineData("forest", "LR", "tagBorder", "\"#0000ff\"", "stroke=\"#0000ff\"")]
    [InlineData("forest", "LR", "tagLabelBackground", "\"#00ff00\"", "fill=\"#00ff00\"")]
    [InlineData("forest", "LR", "tagLabelBorder", "\"#0000ff\"", "stroke=\"#0000ff\"")]
    [InlineData("forest", "LR", "tagLabelColor", "\"#ff0000\"", "fill=\"#ff0000\"")]
    [InlineData("forest", "LR", "tagLabelFontSize", "\"20px\"", "font-size=\"20\"")]
    [InlineData("forest", "TB", "gitBranchLabelOffsetY", "40", "height=\"737\"")]
    [InlineData("forest", "TB", "gitBranchLabelShiftX", "30", "width=\"902\"")]
    [InlineData("forest", "TB", "gitLaneShift", "20", null)]
    public void Mermaid13_ThemeVariable_IsReadWhereMermaidReadsIt(string theme, string direction, string key, string value, string? drawn) {
        string plain = ThemeProbeSvg(theme, direction, null), set = ThemeProbeSvg(theme, direction, "\"" + key + "\": " + value);
        if (drawn is null) {
            Assert.Equal(plain, set);
            return;
        }
        Assert.DoesNotContain(drawn, plain, StringComparison.Ordinal);
        Assert.Contains(drawn, set, StringComparison.Ordinal);
    }

    /// <summary>
    /// Mermaid 13 has seven label box slots after the first branch (render/paint.ts slot): <c>gitBranchLabelBkg1</c> fills the
    /// second branch's box and the ninth's, and <c>gitBranchLabelBkg8</c> is not a variable.
    /// </summary>
    [Theory]
    [InlineData("gitBranchLabelBkg1", 2)]
    [InlineData("gitBranchLabelBkg7", 1)]
    [InlineData("gitBranchLabelBkg8", 0)]
    [InlineData("gitBranchLabelBkg12", 0)]
    public void Mermaid13_BranchLabelFills_GoRoundSevenSlots(string key, int boxes) {
        string set = ThemeProbeSvg("default", "LR", "\"" + key + "\": \"#ff0000\"");
        Assert.Equal(boxes, XDocument.Parse(set).Root!.Descendants().Count(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#ff0000"));
    }

    // 13.0.0 (verify-20 probe, nine branches): the ninth box is filled with --_gbk1, the second's tint, on the default and dark
    // themes; it was filled with the slot's solid colour.
    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    public void Mermaid13_NinthBranchLabelBox_TakesTheSecondsTint(string theme) {
        string[] fills = [.. XDocument.Parse(ThemeProbeSvg(theme, "LR", null)).Root!.Descendants()
            .Where(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") != "none" && (string?)element.Attribute("height") == "32.1")
            .Select(static element => (string)element.Attribute("fill")!)];
        Assert.Equal(9, fills.Length);
        Assert.Equal(fills[1], fills[8]);
        Assert.NotEqual(fills[1], fills[2]);
    }

    /// <summary>
    /// <c>gitPaletteColors</c> is not read on a theme with a border palette (Mermaid 13's default and dark), and turns the
    /// branch colours of the classic family's label boxes off; <c>gitNodeColors</c> turns the node colours on there.
    /// </summary>
    [Theory]
    [InlineData("default", "gitPaletteColors", "true", false)]
    [InlineData("default", "gitPaletteColors", "false", false)]
    [InlineData("default", "gitNodeColors", "true", false)]
    [InlineData("forest", "gitPaletteColors", "true", false)]
    [InlineData("forest", "gitPaletteColors", "false", true)]
    [InlineData("forest", "gitNodeColors", "true", true)]
    [InlineData("forest", "gitNodeColors", "false", false)]
    public void Mermaid13_ColourSwitches_ChangeTheDrawingWhereMermaidDoes(string theme, string key, string value, bool changes) =>
        Assert.Equal(changes, ThemeProbeSvg(theme, "LR", null) != ThemeProbeSvg(theme, "LR", "\"" + key + "\": " + value));

    /// <summary>
    /// <c>gitNodeColors: false</c> on Mermaid 13's default and dark themes switches 13.0.0 to v12's classic paint
    /// (render/paint.ts): commit labels on <c>secondaryColor</c> at half opacity in its inverse, tags in <c>primaryColor</c>
    /// behind <c>#171717</c> (dark: <c>#1f2020</c> behind <c>#cccccc</c>), 2-dash lane lines, 3 px reverse crosses and merge
    /// insides in <c>primaryColor</c>, and the label boxes after the first filled in their slot colour.
    /// </summary>
    [Theory]
    [InlineData("default", "#cccccc", "#333333", "#171717")]
    [InlineData("dark", "#1f2020", "#b8b6b6", "#cccccc")]
    public void Mermaid13_NodeColorsOff_DrawsTheClassicPaintOnTheDefaultThemes(string theme, string primary, string labelInk, string tagBorder) {
        var root = XElement.Parse(ThemeProbeSvg(theme, "LR", "\"gitNodeColors\": false"));
        var plain = XElement.Parse(ThemeProbeSvg(theme, "LR", null));
        static IEnumerable<XElement> Named(XElement root, string name) {
            return root.Descendants().Where(element => element.Name.LocalName == name);
        }

        Assert.Contains(Named(root, "polygon"), element => (string?)element.Attribute("fill-opacity") == "0.5");
        Assert.DoesNotContain(Named(plain, "polygon"), element => (string?)element.Attribute("fill-opacity") == "0.5");
        Assert.Contains(Named(root, "text"), element => element.Value == "a" && (string?)element.Attribute("fill") == labelInk);
        Assert.Contains(Named(root, "polygon"), element => (string?)element.Attribute("stroke") == tagBorder);
        Assert.Contains(Named(root, "polygon"), element => (string?)element.Attribute("fill") == primary && element.Attribute("fill-opacity") is null);
        Assert.Contains(Named(root, "path"), element => (string?)element.Attribute("stroke-dasharray") == "2 2");
        Assert.DoesNotContain(Named(plain, "path"), element => (string?)element.Attribute("stroke-dasharray") == "2 2");
        Assert.Contains(Named(root, "line"), element => (string?)element.Attribute("stroke") == primary && (string?)element.Attribute("stroke-width") == "3");
        Assert.Contains(Named(root, "circle"), element => (string?)element.Attribute("r") == "5" && (string?)element.Attribute("fill") == primary);
        // The second branch's box: its slot colour, filled and outlined (one element where it casts a shadow, else a fill and an outline).
        static (string Fill, string Stroke) SecondBox(XElement root) {
            var rects = root.Descendants().Where(static element => element.Name.LocalName == "rect").ToList();
            int outline = rects.Select((rect, index) => (rect, index)).Where(static item => item.rect.Attribute("stroke") is not null).ElementAt(1).index;
            string fill = (string)rects[outline].Attribute("fill")!;
            return (fill == "none" ? (string)rects[outline - 1].Attribute("fill")! : fill, (string)rects[outline].Attribute("stroke")!);
        }
        (string tint, string slot) = SecondBox(plain);
        Assert.NotEqual(slot, tint);
        Assert.Equal((slot, slot), SecondBox(root));
    }

    /// <summary>
    /// A branch label box is the name plus Mermaid 13's boxExtraX 18 and <c>gitBranchLabelPaddingX</c> (16 on the default theme,
    /// 0 classic) across, in every family, the name in the theme's fontSize (diagram-gitgraph layout/labels.ts lanesOf).
    /// </summary>
    [Theory]
    [InlineData("default", 14, true, 34)]
    [InlineData("forest", 16, false, 18)]
    // 13.0.0 sets neo's names in its fontSize 14, regular (env.ts fonts.branch): main's box is 48.34 px; it was 52.67 at 16 px.
    [InlineData("neo", 14, false, 18)]
    public void Mermaid13_BranchLabelBox_IsTheNamePlusBoxExtraAndPadding(string theme, float size, bool bold, float extra) {
        var root = XElement.Parse(ThemeProbeSvg(theme, "LR", null));
        XElement box = root.Descendants().First(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("width") != "100%");
        // 13.0.0: 66.68 across on the default theme, "main" in Arimo bold at 14 px (32.676) and 34.
        float measured = new LabelFont { Size = size }.Measure("main", bold);
        Assert.Equal(measured + extra, (float)box.Attribute("width")!, 0.01f);
    }

    /// <summary>
    /// The redux and neo families as 13.0.0 draws them under the two colour switches (render/paint.ts plain): without the git
    /// palettes (redux's default, <c>gitPaletteColors: false</c> on neo) every branch takes the first branch's ink; with them the
    /// branches after the first take their palette colour, and with the node colours their label boxes are the node fill
    /// behind an outline and the commit labels have no background. Diagramma draws these themes in the nearest classic theme's
    /// colours (the release plan), so this checks which branches share an ink, not the colours.
    /// </summary>
    [Theory]
    [InlineData("redux", null, 1)]
    [InlineData("redux", "\"gitPaletteColors\": true", 4)]
    [InlineData("neo", null, 4)]
    [InlineData("neo", "\"gitPaletteColors\": false", 1)]
    [InlineData("redux-color", null, 4)]
    public void Mermaid13_ReduxAndNeo_ColourTheBranchesAsTheSwitchesSay(string theme, string? variables, int inks) {
        using var context = new MermaidParserContext();
        string config = "\"theme\": \"" + theme + "\"" + (variables is null ? "" : ", \"themeVariables\": {" + variables + "}");
        MermaidDocument document = context.ParseReused("%%{init: {" + config + "}}%%\ngitGraph\ncommit id: \"a\"\nbranch b1\ncommit id: \"b\"\nbranch b2\ncommit id: \"c\"\nbranch b3\ncommit id: \"d\"");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        var bullets = root.Descendants().Where(static element => element.Name.LocalName == "circle" && (string?)element.Attribute("r") is "7" or "10").ToList();
        Assert.Equal(4, bullets.Count);
        Assert.Equal(inks, bullets.Select(static bullet => (string?)bullet.Attribute("fill")).Distinct().Count());
        // Neo has the node colours: no commit label backgrounds.
        if (theme == "neo")
            Assert.DoesNotContain(root.Descendants(), static element => (string?)element.Attribute("fill-opacity") == "0.5");
    }

    /// <summary>
    /// A cherry-pick's body is the first branch's ink with the node colours, else the text colour, on whichever branch it is
    /// made; a highlight in a git palette slot has an outer square in the inverse colour (v12 gitInv), and on the first branch
    /// of a theme with a border palette the node fill behind its ink (render/paint.ts laneOf, cherry).
    /// </summary>
    [Fact]
    public void Mermaid13_CherryPickBodiesAndHighlightSquares_TakeTheirPaint() {
        const string body = "gitGraph\ncommit id: \"a\" type: HIGHLIGHT\nbranch dev\ncommit id: \"b\" type: HIGHLIGHT\ncheckout main\ncommit id: \"c\"\ncheckout dev\ncherry-pick id: \"c\"\n";
        XElement indigo = Render(body), forest = Render("%%{init: {\"theme\": \"forest\"}}%%\n" + body);
        static IEnumerable<XElement> Named(XElement root, string name) {
            return root.Descendants().Where(element => element.Name.LocalName == name);
        }
        // Default: the first branch's highlight is the node fill outlined in the line ink; the cherry-pick on dev is the line ink.
        Assert.Contains(Named(indigo, "rect"), static element => (string?)element.Attribute("fill") == "#f0f1fe" && (string?)element.Attribute("width") == "14");
        Assert.Contains(Named(indigo, "circle"), static element => (string?)element.Attribute("r") == "7" && (string?)element.Attribute("fill") == "#1f2240");
        // Forest: the cherry-pick is in the text colour and each highlight square in 13's gitInv, inverted before it is rounded.
        Assert.Contains(Named(forest, "circle"), static element => (string?)element.Attribute("r") == "10" && (string?)element.Attribute("fill") == "#000000");
        IOrderedEnumerable<string> squares = Named(forest, "rect").Where(static element => (string?)element.Attribute("width") == "20" && (string?)element.Attribute("fill") != "none").Select(static element => (string)element.Attribute("fill")!).Order();
        Assert.Equal(["#6437cb", "#8500cd"], squares);
    }

    /// <summary>
    /// The <c>title</c> statement, as Mermaid 13.0.0 draws it: the last one wins, also over the front matter's title; a
    /// <c>title</c> with no text draws none; blank runs in it are one space (shared parser/common-values.ts titleValue).
    /// </summary>
    [Theory]
    [InlineData("gitGraph\ntitle First\ncommit id: \"a\"\ntitle Release flow\ncommit id: \"b\"", "Release flow")]
    [InlineData("---\ntitle: Front\n---\ngitGraph\ntitle Release flow\ncommit id: \"a\"", "Release flow")]
    [InlineData("---\ntitle: Front\n---\ngitGraph\ncommit id: \"a\"", "Front")]
    [InlineData("gitGraph\n  title   Spaced   out  \ncommit id: \"a\"", "Spaced out")]
    [InlineData("gitGraph\ncommit id: \"a\"\ntitle", null)]
    [InlineData("gitGraph\ncommit id: \"a\"", null)]
    public void Mermaid13_Title_TheLastStatementWinsAndIsDrawnAboveTheGraph(string source, string? title) {
        XElement root = Render(source);
        var texts = root.Descendants().Where(static element => element.Name.LocalName == "text" && element.Value is not ("a" or "b" or "main")).ToList();
        if (title is null) {
            Assert.Empty(texts);
            return;
        }
        XElement drawn = Assert.Single(texts);
        Assert.Equal(title, drawn.Value);
        // Above the graph: over the first commit's label.
        Assert.True((float)drawn.Attribute("y")! < (float)root.Descendants().First(static element => element.Name.LocalName == "text" && element.Value == "a").Attribute("y")!);
    }

    /// <summary>
    /// The header and keyword aliases of Mermaid 13's gitGraph grammar (parser/lexer.ts KEYWORDS), each against the plain
    /// spelling as 13.0.0 draws them: <c>gitGraph:</c> and <c>gitGraph LR:</c> are <c>gitGraph</c>, <c>switch</c> is
    /// <c>checkout</c>, <c>type: NORMAL</c> and a quoted branch name change nothing, a message is not drawn; TB and BT are
    /// their own drawings.
    /// </summary>
    [Theory]
    [InlineData("gitGraph:\n", "checkout", "", true)]
    [InlineData("gitGraph LR:\n", "checkout", "", true)]
    [InlineData("  gitGraph\n", "checkout", "", true)]
    [InlineData("gitGraph\n", "switch", "", true)]
    [InlineData("gitGraph\n", "checkout", " type: NORMAL", true)]
    [InlineData("gitGraph\n", "checkout", " msg: \"note\"", true)]
    [InlineData("gitGraph TB:\n", "checkout", "", false)]
    [InlineData("gitGraph BT:\n", "checkout", "", false)]
    public void Mermaid13_HeaderAndKeywordAliases_DrawTheSameGraph(string header, string checkout, string option, bool same) {
        static string Svg(string header, string checkout, string option) {
            return Render(header + "commit id: \"a\"\nbranch dev\ncommit id: \"b\"\n" + checkout + " main\ncommit id: \"c\"" + option).ToString(SaveOptions.DisableFormatting);
        }

        Assert.Equal(same, Svg("gitGraph\n", "checkout", "") == Svg(header, checkout, option));
    }

    /// <summary>
    /// <c>gitGraph.useMaxWidth</c> is read without a warning and changes no geometry. As 13.0.0 does, <c>true</c> gives the
    /// root the full width with a <c>max-width</c> of the intrinsic width over the same view box, and <c>false</c> the
    /// intrinsic width alone, which is also what a source that does not set it gets here.
    /// </summary>
    [Theory]
    [InlineData("true", "max-width:203px;width:100%;height:auto")]
    [InlineData("false", null)]
    public void Mermaid13_UseMaxWidth_KeepsTheViewBox(string value, string? style) {
        const string body = "gitGraph\ncommit id: \"a\"\nbranch dev\ncommit id: \"b\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"gitGraph\": {\"useMaxWidth\": " + value + "}}}%%\n" + body);
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Empty(document.Diagnostics.ToArray());
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal("203", (string?)root.Attribute("width"));
        Assert.Equal((string?)Render(body).Attribute("viewBox"), (string?)root.Attribute("viewBox"));
        Assert.Equal(style, (string?)root.Attribute("style"));
    }

    /// <summary>The LR probe of the neo and view checks: two commits on two branches.</summary>
    private static string LrProbe(string theme, string body = "commit id:\"ZERO\"\nbranch develop\ncommit id:\"A\"\n") =>
        "%%{init: {\"theme\":\"" + theme + "\"}}%%\ngitGraph\n" + body;

    // 13.0.0 (gitneo probe): an LR view is the drawn bounds plus diagramPadding 8 (diagram-gitgraph layout/layout.ts drawnBounds):
    // the label boxes end 35 before the line's start less gitBranchLabelPaddingX (labels.ts lanesOf), the lines end with half
    // their stroke and the turned ids reach down to their boxes' corners. Neo was 203 x 136, default and dark 222 x 143, forest
    // 210 x 137; the theme probe (ten branches) is 767 x 790 on the default theme and 770 x 790 on forest.
    [Theory]
    [InlineData("neo", false, 220, 146)]
    [InlineData("neo-dark", false, 220, 146)]
    [InlineData("default", false, 223, 152)]
    [InlineData("dark", false, 223, 152)]
    [InlineData("forest", false, 226, 147)]
    [InlineData("default", true, 767, 790)]
    [InlineData("forest", true, 770, 790)]
    public void Mermaid13_LrView_IsTheDrawnBoundsAndThePadding(string theme, bool probe, int width, int height) {
        XElement root = probe ? XElement.Parse(ThemeProbeSvg(theme, "LR", null)) : Render(LrProbe(theme));
        Assert.Equal($"0 0 {width} {height}", (string?)root.Attribute("viewBox"));
    }

    private const string LongIdBody = "commit id:\"ZERO\"\nbranch develop\ncommit id:\"A\" tag:\"v1\"\ncommit id:\"a much longer commit id\"\ncheckout main\ncommit id:\"B\" type: HIGHLIGHT\nmerge develop\n";

    // 13.0.0 (gitneo probe, layout/place.ts lanePitch): a long id on the last lane hangs below it and the lanes stay 90 apart.
    // A gap grows only for the ids of the lane above it (deliberate-differences.json, lane spacing); these were 297 to 309 tall,
    // every gap grown for develop's long id.
    [Theory]
    [InlineData("neo", 370, 217)]
    [InlineData("default", 373, 229)]
    [InlineData("forest", 376, 218)]
    public void Mermaid13_LrLongIdOnTheLastLane_KeepsTheLanePitch(string theme, int width, int height) =>
        Assert.Equal($"0 0 {width} {height}", (string?)Render(LrProbe(theme, LongIdBody)).Attribute("viewBox"));

    // Not Mermaid's (deliberate-differences.json, lane spacing): an id that would be drawn over the next lane's branch name, a
    // commit, a tag or the line between its commits moves that lane out; one that only crosses the dashed line does not, and the
    // lanes stay 90 apart as in 13.0.0 (docs example 12: 605 x 355, which was 456 high here).
    [Theory]
    [InlineData("commit id:\"1\"\ncommit id:\"2\"\ncommit id:\"3\"\n", false)]
    [InlineData("", true)]
    public void LrLongIdAboveALane_WidensTheGapOnlyWhereItMeetsSomething(string before, bool widens) {
        XElement root = Render(LrProbe("default", before + "commit id:\"a much longer commit id\"\nbranch develop\ncommit id:\"A\"\n"));
        float[] rows = [.. root.Descendants().Where(static element => element.Name.LocalName == "circle").Select(static circle => (float)circle.Attribute("cy")!)];
        if (widens)
            Assert.True(rows[^1] - rows[0] > 100);
        else
            Assert.Equal(90, rows[^1] - rows[0], 0.01f);
    }

    /// <summary>The ends of a level text.</summary>
    private static (float Left, float Right) Extent(XElement root, string text, float size) {
        XElement found = Assert.Single(root.Descendants(), element => element.Name.LocalName == "text" && element.Value == text);
        float x = (float)found.Attribute("x")!, width = new LabelFont { Size = size }.Measure(text);
        return (string?)found.Attribute("text-anchor") switch { "middle" => (x - (width / 2), x + (width / 2)), "end" => (x - width, x), _ => (x, x + width) };
    }

    // 13.0.0 steps commits 50 apart whatever they carry (layout/place.ts), so a wide tag alone changes nothing (docs example 15:
    // 900 x 273, 1514 wide here before). Not Mermaid's: the step grows where two tags, or two level ids, of one lane would meet.
    [Theory]
    [InlineData("commit id:\"A\" tag:\"a rather wide tag\"\ncommit id:\"B\"\n", true, 50)]
    [InlineData("commit id:\"A\" tag:\"a rather wide tag\"\ncommit id:\"B\"\ncommit id:\"C\"\ncommit id:\"D\" tag:\"another wide tag\"\n", true, 50)]
    [InlineData("commit id:\"A\" tag:\"a rather wide tag\"\ncommit id:\"B\" tag:\"another wide tag\"\n", true, 0)]
    [InlineData("commit id:\"A\"\ncommit id:\"a rather long identifier\"\ncommit id:\"another long identifier\"\n", false, 0)]
    public void LrStep_GrowsOnlyWhereTwoTextsMeet(string commits, bool turned, float expected) {
        XElement root = Render("%%{init: {\"theme\":\"forest\", \"gitGraph\": {\"rotateCommitLabel\": " + (turned ? "true" : "false") + "}}}%%\ngitGraph\n" + commits);
        float[] xs = [.. root.Descendants().Where(static element => element.Name.LocalName == "circle" && (string?)element.Attribute("r") == "10").Select(static circle => (float)circle.Attribute("cx")!)];
        if (expected > 0) {
            Assert.Equal(expected, xs[1] - xs[0], 0.01f);
            return;
        }
        Assert.True(xs[1] - xs[0] > 50);
        (string first, string second) = turned ? ("a rather wide tag", "another wide tag") : ("a rather long identifier", "another long identifier");
        Assert.True(Extent(root, first, 10).Right < Extent(root, second, 10).Left);
    }

    private const string TwoMerges = "commit id:\"0\"\nbranch hotfix\ncommit id:\"1\"\nbranch develop\ncommit id:\"2\"\ncheckout hotfix\ncommit id:\"3\"\n" +
        "checkout develop\ncommit id:\"4\"\ncheckout main\nmerge hotfix id:\"5\"\ncheckout develop\nmerge hotfix id:\"6\"\n";

    /// <summary>The corner points of the link between two commits, relative to its start.</summary>
    private static Vector2[] LinkPoints(string source, string from, string to) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        int a = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == from), b = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == to);
        int link = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge && part.From == a && part.To == b);
        Vector2[] points = [.. Assert.Single(scene.PartAreas.ToArray(), area => area.Part == link).Points!];
        return [.. points.Select(point => point - points[0])];
    }

    // 13.0.0 (layout/arrows.ts reroute, findLane): a link that would run along a lane past a commit made between its two ends
    // leaves both lanes for a free track, halfway between them (docs examples 11 and 23: hotfix into develop). It ran along the
    // lane, over the other links there. The second such link on the same lanes takes the next free track, 18 nearer the first.
    [Theory]
    [InlineData("LR", true)]
    [InlineData("LR", false)]
    [InlineData("TB", true)]
    [InlineData("BT", true)]
    public void Mermaid13_LinkPastACommit_TakesATrackOfItsOwn(string direction, bool branches) {
        string source = "%%{init: {\"theme\":\"forest\", \"gitGraph\": {\"showBranches\": " + (branches ? "true" : "false") + "}}}%%\ngitGraph " + direction + ":\n" + TwoMerges;
        Vector2[] points = LinkPoints(source, "3", "6");
        Assert.Equal(4, points.Length);
        bool vertical = direction != "LR";
        float Across(Vector2 point) {
            return vertical ? point.X : point.Y;
        }

        float Along(Vector2 point) {
            return vertical ? point.Y : point.X;
        }

        Assert.Equal(0, Along(points[1]), 0.01f);
        Assert.Equal(Along(points[3]), Along(points[2]), 0.01f);
        Assert.Equal(Across(points[3]) / 2, Across(points[1]), 0.01f);
        Assert.Equal(Across(points[1]), Across(points[2]), 0.01f);
        // The merge into main has no commit in its way and still runs along the branch.
        Assert.Equal(3, LinkPoints(source, "3", "5").Length);
    }

    // 13.0.0 (render/render.ts slots): the colours go by the lane, so `order:` moves them (docs example 16: test1 and test3 had
    // each other's colour here).
    [Fact]
    public void Mermaid13_BranchColours_GoByTheLane() {
        XElement root = Render("%%{init: {\"theme\":\"base\"}}%%\ngitGraph\ncommit\nbranch test1 order: 3\nbranch test2 order: 2\nbranch test3 order: 1\n");
        string[] boxes = [.. root.Descendants().Where(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("rx") == "4")
            .OrderBy(static box => (float)box.Attribute("y")!).Select(static box => (string)box.Attribute("fill")!)];
        Assert.Equal(["#ffcb5d", "#cb5dff", "#77a3ff", "#ff7a5d"], boxes);
    }

    // 13.0.0 (diagram-gitgraph parser/build.ts cherryPick): `tag: ""` on a cherry-pick writes no tag, not even its source.
    [Theory]
    [InlineData("", true)]
    [InlineData(" tag:\"\"", false)]
    public void Mermaid13_CherryPickWithAnEmptyTag_NamesNoSource(string tag, bool names) =>
        Assert.Equal(names, Render(LrProbe("default", "commit id:\"Z\"\nbranch develop\ncommit id:\"A\"\ncheckout main\ncherry-pick id:\"A\"" + tag + "\n"))
            .Descendants().Any(static element => element.Name.LocalName == "text" && element.Value == "cherry-pick:A"));

    // 13.0.0 (layout/layout.ts titleOf): the title is 18 px, regular, centred over the drawing, its baseline 25 above the
    // graph's 0, which is 7 over the first lane in the default theme (docs example 1: 473 x 214, 208 high here before).
    [Fact]
    public void Mermaid13_Title_IsEighteenPixelsOverTheFirstLane() {
        XElement root = Render("---\ntitle: Example Git diagram\n---\ngitGraph\n   commit\n   commit\n   branch develop\n   checkout develop\n   commit\n   commit\n   checkout main\n   merge develop\n   commit\n   commit\n");
        Assert.Equal("0 0 473 214", (string?)root.Attribute("viewBox"));
        XElement title = Assert.Single(root.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "Example Git diagram");
        Assert.Equal("18", (string?)title.Attribute("font-size"));
        Assert.Null(title.Attribute("font-weight"));
    }

    // 13.0.0 (render/paint.ts, core specs calloutBorder and calloutTextColor): without the node colours a tag is outlined in
    // primaryBorderColor and written in the primary text colour, classic's pinned; its hole is in the text colour. A
    // cherry-pick's symbol is black in every dark theme (theme/table.ts DARK_INK); it was white on the light bullet.
    [Theory]
    [InlineData("classic", "#c7c7f1", "#131300", "#333333", "#ffffff")]
    [InlineData("forest", "#abb594", "#321b67", "#000000", "#ffffff")]
    [InlineData("neutral", "#d4d4d4", "#111111", "#000000", "#ffffff")]
    [InlineData("classic-dark", "#cccccc", "#e0dfdf", "#cccccc", "#000000")]
    public void Mermaid13_ClassicTags_TakeTheCalloutColours(string theme, string border, string text, string hole, string cherry) {
        XElement root = Render(LrProbe(theme, "commit id:\"Z\"\nbranch develop\ncommit id:\"A\"\ncheckout main\ncherry-pick id:\"A\" tag:\"v1\"\n"));
        Assert.Equal(text, (string?)Assert.Single(root.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "v1").Attribute("fill"));
        Assert.Contains(root.Descendants(), element => element.Name.LocalName == "polygon" && (string?)element.Attribute("stroke") == border);
        XElement[] circles = [.. root.Descendants().Where(static element => element.Name.LocalName == "circle")];
        Assert.Equal(hole, (string?)Assert.Single(circles, static circle => (string?)circle.Attribute("r") == "1.5").Attribute("fill"));
        Assert.Equal(cherry, (string?)circles.First(static circle => (string?)circle.Attribute("r") == "2.75").Attribute("fill"));
    }

    // 13.0.0 (render/paint.ts laneOf): with a border palette (default, dark) an author's git<n> are not a git graph's colours.
    [Fact]
    public void Mermaid13_AuthoredGitPalette_IsNotReadBesideABorderPalette() {
        const string body = "gitGraph\ncommit id:\"Z\"\nbranch develop\ncommit id:\"A\"\n";
        static string[] Bullets(string source) {
            return [.. Render(source).Descendants().Where(static element => element.Name.LocalName == "circle").Select(static circle => (string)circle.Attribute("fill")!)];
        }

        Assert.Equal(Bullets("%%{init: {\"theme\":\"default\"}}%%\n" + body),
            Bullets("%%{init: {\"theme\":\"default\", \"themeVariables\": {\"git0\": \"#ff0000\", \"git1\": \"#00ff00\"}}}%%\n" + body));
    }

    // Not Mermaid's (deliberate-differences.json, level commit labels): with level ids 13.0.0 ends main's box 15 before its
    // first commit plus gitBranchLabelPaddingX, into the bullet; here it ends at least 5 short of the bullet.
    [Theory]
    [InlineData("default")]
    [InlineData("neo")]
    [InlineData("forest")]
    public void LrLevelIds_LabelBoxStandsClearOfTheFirstCommit(string theme) {
        XElement root = Render("%%{init: {\"theme\":\"" + theme + "\", \"gitGraph\": {\"rotateCommitLabel\": false}}}%%\ngitGraph\n" + LongIdBody);
        XElement bullet = root.Descendants().First(static element => element.Name.LocalName == "circle");
        float cx = (float)bullet.Attribute("cx")!, cy = (float)bullet.Attribute("cy")!, r = (float)bullet.Attribute("r")!;
        XElement box = root.Descendants().First(element => element.Name.LocalName == "rect" && (float?)element.Attribute("y") <= cy
            && (float)element.Attribute("y")! + (float)element.Attribute("height")! >= cy && (float)element.Attribute("x")! < cx);
        Assert.True((float)box.Attribute("x")! + (float)box.Attribute("width")! <= cx - r - 5 + 0.01f);
    }

    // 13.0.0 turns an LR id -45 degrees about the commit's raw position, 10 before it, and moves it by v12's width-dependent
    // shift (layout/labels.ts commitLabel): the end of ZERO's text stands 0.06 right of and 17.58 below its bullet, A's 0.62 and
    // 17.86; they were 0 and 20.89, and 0 and 10.34.
    [Theory]
    [InlineData("ZERO", 0.06f, 17.58f)]
    [InlineData("A", 0.62f, 17.86f)]
    public void Mermaid13_LrIds_TurnAboutTheCommitsRawPosition(string id, float dx, float dy) {
        XElement root = Render(LrProbe("neo"));
        XElement[] bullets = [.. root.Descendants().Where(static element => element.Name.LocalName == "circle" && (string?)element.Attribute("r") == "10")];
        XElement text = root.Descendants().Single(element => element.Name.LocalName == "text" && element.Value == id);
        XElement bullet = bullets[id == "ZERO" ? 0 : 1];
        Assert.Equal(dx, (float)text.Attribute("x")! - (float)bullet.Attribute("cx")!, 0.02f);
        Assert.Equal(dy, (float)text.Attribute("y")! - (float)bullet.Attribute("cy")!, 0.02f);
        Assert.StartsWith("rotate(-45 ", (string)text.Attribute("transform")!, StringComparison.Ordinal);
    }

    // 13.0.0 (layout/labels.ts tagsOf): an LR tag's middle is 19.2 above its commit and its tail 12 before the widest tag's half
    // width: v1's flag starts 17.28 left of and 17.2 above A's bullet.
    [Fact]
    public void Mermaid13_LrTag_FlagStandsOverItsCommit() {
        XElement root = Render(LrProbe("neo", "commit id:\"ZERO\"\nbranch develop\ncommit id:\"A\" tag:\"v1\"\n"));
        XElement bullet = root.Descendants().Last(static element => element.Name.LocalName == "circle" && (string?)element.Attribute("r") == "10");
        string first = ((string)root.Descendants().First(static element => element.Name.LocalName == "polygon").Attribute("points")!).Split(' ')[0];
        float[] point = [.. first.Split(',').Select(static value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.Equal(-17.28f, point[0] - (float)bullet.Attribute("cx")!, 0.02f);
        Assert.Equal(-17.2f, point[1] - (float)bullet.Attribute("cy")!, 0.02f);
    }

    /// <summary>
    /// 13.0.0 outlines neo's branch label boxes in the theme's gradient (render/paint.ts boxOutline = theme.outline('nodeBorder');
    /// gitneo probe: stroke="url(#…-gradient)" from #0042eb to #eb0042). SVG writes the gradient and the raster paints the same
    /// colours: blue at the box's left side, red at its right. Without a gradient the outline is nodeBorder.
    /// </summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesBranchLabelBoxesInTheGradient() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init: {\"theme\":\"neo\", \"themeVariables\": {\"dropShadow\": \"none\"}}}%%\ngitGraph\ncommit id:\"ZERO\"\nbranch develop\ncommit id:\"A\"\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { Scale = 4 })).Root!;
        XElement[] boxes = [.. root.Descendants().Where(static e => e.Name.LocalName == "rect" && ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true)];
        Assert.Equal(2, boxes.Length);
        Assert.Contains(root.Descendants(), static e => e.Name.LocalName == "stop" && (string?)e.Attribute("stop-color") == "#0042eb");
        XElement box = boxes[0];
        float Number(string name) {
            return float.Parse((string)box.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }

        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 4 });
        (int R, int G, int B) At(float x, float y) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice((((int)y * raster.Width) + (int)x) * 4, 4);
            return (pixel[0], pixel[1], pixel[2]);
        }
        float middle = Number("y") + (Number("height") / 2);
        (int R, int G, int B) left = At(Number("x"), middle), right = At(Number("x") + Number("width") - 0.5f, middle);
        Assert.True(left is { R: < 30, B: > 200 }, left.ToString());
        Assert.True(right is { R: > 200, B: < 90 }, right.ToString());
        Assert.DoesNotContain(Render(LrProbe("forest")).Descendants(), static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);
    }

    private const string EightBranches = "gitGraph\ncommit id: \"c0\"\nbranch b1\ncommit id: \"c1\" type: HIGHLIGHT\nbranch b2\ncommit id: \"c2\" type: HIGHLIGHT\nbranch b3\ncommit id: \"c3\" type: HIGHLIGHT\n"
        + "branch b4\ncommit id: \"c4\" type: HIGHLIGHT\nbranch b5\ncommit id: \"c5\" type: HIGHLIGHT\nbranch b6\ncommit id: \"c6\" type: HIGHLIGHT\nbranch b7\ncommit id: \"c7\" type: HIGHLIGHT\n";

    /// <summary>
    /// The classic family's branch names (gitneo ink probe, 13.0.0's gitBranchLabel): Mermaid's ink where it has 3 to 1 on the
    /// box, else black or white (deliberate-differences.json). The author's own ink is drawn as given.
    /// </summary>
    [Theory]
    [InlineData("base", null, "#333333 #333333 #333333 #333333 #333333 #333333 #333333 #333333")]
    [InlineData("classic", null, "#ffffff #000000 #000000 #ffffff #000000 #000000 #000000 #000000")]
    [InlineData("classic-dark", null, "#2c2c2c #d3d3d3 #000000 #ffffff #d3d3d3 #d3d3d3 #000000 #000000")]
    [InlineData("forest", null, "#000000 #000000 #000000 #000000 #000000 #000000 #000000 #000000")]
    [InlineData("neutral", null, "#333333 #ffffff #333333 #ffffff #333333 #333333 #333333 #333333")]
    [InlineData("neutral", "gitBranchLabel3: \"#707070\"", "#333333 #ffffff #333333 #707070 #333333 #333333 #333333 #333333")]
    public void Mermaid13_Classic_BranchNamesAreMermaidsInkWhereItReads(string theme, string? variable, string inks) {
        XElement root = Render($"---\nconfig:\n  theme: {theme}{(variable is null ? "" : "\n  themeVariables:\n    " + variable)}\n---\n" + EightBranches);
        string Ink(string name) {
            return (string)root.Descendants().Single(element => element.Name.LocalName == "text" && element.Value == name).Attribute("fill")!;
        }

        Assert.Equal(inks, string.Join(' ', new[] { "main", "b1", "b2", "b3", "b4", "b5", "b6", "b7" }.Select(Ink)));
    }

    /// <summary>
    /// A commit id's ink (gitneo ink probe, 13.0.0): the node border with the node colours, except the text colour in default and
    /// dark; without them the theme's badgeTextColor, in base the inverse of its secondary colour.
    /// </summary>
    [Theory]
    [InlineData("base", "#0b2200")]
    [InlineData("classic-dark", "#b8b6b6")]
    [InlineData("dark", "#e8e9f7")]
    [InlineData("redux-dark", "#ffffff")]
    [InlineData("redux-dark-color", "#ffffff")]
    [InlineData("base\n  themeVariables:\n    secondaryTextColor: \"#123456\"", "#123456")]
    public void Mermaid13_CommitIdsAreMermaidsInk(string theme, string ink) {
        XElement root = Render($"---\nconfig:\n  theme: {theme}\n---\ngitGraph\n  commit id: \"c0\"\n");
        Assert.Equal(ink, (string?)root.Descendants().Single(static element => element.Name.LocalName == "text" && element.Value == "c0").Attribute("fill"));
    }

    /// <summary>
    /// The outer squares of highlights are 13.0.0's gitInv (gitneo ink probe): classic's inverse is of the colour before its second
    /// darkening, and <c>gitInv1</c> sets a square's own.
    /// </summary>
    [Theory]
    [InlineData("classic", "#0000a1 #310093 #934900 #930000 #930049 #009300 #009393")]
    [InlineData("classic\n  themeVariables:\n    gitInv2: \"#123456\"", "#0000a1 #123456 #934900 #930000 #930049 #009300 #009393")]
    [InlineData("forest", "#8500cd #4f2ba4 #3754cb #379ecb #37cbad #cb379e #cb6437")]
    public void Mermaid13_Classic_HighlightSquaresAreGitInv(string theme, string expected) {
        XElement root = Render("---\nconfig:\n  theme: " + theme + "\n---\n" + EightBranches);
        Assert.Equal(expected, string.Join(' ', root.Descendants().Where(static element => element.Name.LocalName == "rect" && (string?)element.Attribute("width") == "20"
            && (string?)element.Attribute("fill") != "none").Select(static element => (string)element.Attribute("fill")!)));
    }

    /// <summary>
    /// <c>themeVariables.strokeWidth</c> is the width of the branch lines and, outside the classic family, of the label boxes and a
    /// reverse commit's cross, as in 13.0.0 (gitneo gsw2 probe); classic's boxes have no outline and its cross is 3 px.
    /// </summary>
    [Theory]
    [InlineData("classic", null, 1, 3)]
    [InlineData("classic", "0.5", 0.5, 3)]
    [InlineData("classic", "12", 12, 3)]
    [InlineData("forest", "12", 12, 3)]
    [InlineData("default", null, 2, 2)]
    [InlineData("default", "0.5", 0.5, 0.5)]
    [InlineData("default", "12", 12, 12)]
    public void Mermaid13_StrokeWidth_IsTheLinesAndTheBoxes(string theme, string? stroke, double line, double cross) {
        string variables = stroke is null ? "" : $"\n  themeVariables:\n    strokeWidth: {stroke}";
        XElement root = Render($"---\nconfig:\n  theme: {theme}{variables}\n---\ngitGraph\n  commit id: \"a\"\n  branch develop\n  commit id: \"b\" type: REVERSE\n");
        static double Width(XElement element) {
            return double.Parse((string)element.Attribute("stroke-width")!, System.Globalization.CultureInfo.InvariantCulture);
        }

        List<XElement> branches = [.. root.Descendants().Where(static element => (string?)element.Attribute("stroke-dasharray") is "2 2" or "4 2")];
        Assert.Equal(2, branches.Count);
        Assert.All(branches, branch => Assert.Equal(line, Width(branch), 2));
        List<XElement> crosses = [.. root.Descendants().Where(static element => element.Name.LocalName == "line")];
        Assert.Equal(2, crosses.Count);
        Assert.All(crosses, part => Assert.Equal(cross, Width(part), 2));
        List<XElement> boxes = [.. root.Descendants().Where(static element => element.Name.LocalName == "rect" && element.Attribute("stroke") is not null)];
        Assert.Equal(theme == "default" ? 2 : 0, boxes.Count);
        Assert.All(boxes, box => Assert.Equal(line, Width(box), 2));
    }

    /// <summary>
    /// Not Mermaid's (deliberate-differences.json, branch names the classic themes' ink cannot be read in): 13.0.0 writes forest's main in white, its
    /// gitBranchLabel0, 1.96 to 1 on the #9bc834 box; here it is black, 10.71 to 1. develop is black in both.
    /// </summary>
    [Fact]
    public void Forest_FirstBranchNameReadsOnItsBox() {
        XElement root = Render(LrProbe("forest"));
        Assert.Equal("#000000", (string?)root.Descendants().Single(static e => e.Name.LocalName == "text" && e.Value == "main").Attribute("fill"));
        Assert.Equal("#000000", (string?)root.Descendants().Single(static e => e.Name.LocalName == "text" && e.Value == "develop").Attribute("fill"));
    }

    /// <summary>
    /// The neo themes as 13.0.0 paints them (render/paint.ts laneOf, specs/neo.ts, neo-dark.ts): the lines in <c>lineColor</c>,
    /// the first branch and its name in <c>nodeBorder</c>, the others in the theme's own git palette with their names in
    /// <c>gitBranchLabel</c>, every label box <c>mainBkg</c> outlined in the theme's blue-to-red gradient. Develop was #2dd4bf,
    /// main's name #333333.
    /// </summary>
    [Theory]
    [InlineData("neo", "#000000", "#000000", "#9b9bbf", "#333333", "#ffffff")]
    [InlineData("neo-dark", "#cccccc", "#cccccc", "#b72682", "#e0dfdf", "#2a2020")]
    public void Mermaid13_Neo_PaintsTheBranchesInItsOwnColours(string theme, string line, string main, string develop, string name, string box) {
        XElement root = Render(LrProbe(theme));
        static IEnumerable<XElement> Named(XElement root, string name) {
            return root.Descendants().Where(element => element.Name.LocalName == name);
        }

        Assert.All(Named(root, "path").Where(static path => (string?)path.Attribute("stroke-dasharray") == "4 2"), path => Assert.Equal(line, (string?)path.Attribute("stroke")));
        Assert.Equal([main, develop], Named(root, "circle").Select(static circle => (string)circle.Attribute("fill")!));
        Assert.Equal(develop, (string?)Named(root, "path").Single(static path => (string?)path.Attribute("stroke-width") == "8").Attribute("stroke"));
        Assert.Equal(main, (string?)Named(root, "text").Single(static text => text.Value == "main").Attribute("fill"));
        Assert.Equal(name, (string?)Named(root, "text").Single(static text => text.Value == "develop").Attribute("fill"));
        var boxes = Named(root, "rect").Where(static rect => (string?)rect.Attribute("rx") == "4").ToList();
        // One element each: the fill, the gradient outline and the theme's shadow.
        Assert.Equal(2, boxes.Count);
        Assert.All(boxes, rect => Assert.Equal((box, "url(#diagramma-outline-0042ebffeb0042ff)"), ((string?)rect.Attribute("fill"), (string?)rect.Attribute("stroke"))));
        // 13.0.0: neo 0 1px 2px black at 0.25, neo-dark 1px 2px 2px grey at 0.2.
        Assert.All(boxes, rect => Assert.Equal(theme == "neo" ? "drop-shadow(0 1px 2px rgb(0 0 0 / 0.25))" : "drop-shadow(1px 2px 2px rgb(185 185 185 / 0.2))", (string?)rect.Attribute("filter")));
    }

    // 13.0.0 (gitneo palette probe, nine branches): the git palette of redux and neo (specs/redux.ts NEO_GIT), redux-dark
    // (REDUX_DARK_GIT) and neo-dark (NEO_DARK_GIT), on the bullets once neither the node colours nor the plain look take them.
    // They drew the default theme's palette.
    [Theory]
    [InlineData("neo", "#7373f8 #9b9bbf #f9f986 #73b5f8 #73f8f8 #73f8b5 #f873f8 #f87373 #7373f8")]
    [InlineData("redux", "#7373f8 #9b9bbf #f9f986 #73b5f8 #73f8f8 #73f8b5 #f873f8 #f87373 #7373f8")]
    [InlineData("neo-dark", "#8b0000 #b72682 #78959e #ae683b #e31515 #a300c7 #fea01c #38bd10 #8b0000")]
    [InlineData("redux-dark", "#000000 #080909 #000000 #000000 #000000 #000000 #000000 #000000 #000000")]
    public void Mermaid13_ReduxAndNeo_HaveTheirOwnGitPalette(string theme, string bullets) {
        var source = new System.Text.StringBuilder("%%{init: {\"theme\":\"" + theme + "\",\"themeVariables\":{\"gitPaletteColors\":true,\"gitNodeColors\":false}}}%%\ngitGraph\ncommit id:\"m0\"\n");
        for (int i = 1; i <= 8; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"branch b{i}\ncommit id:\"c{i}\"\n");
        XElement root = Render(source.ToString());
        Assert.Equal(bullets, string.Join(' ', root.Descendants().Where(static element => element.Name.LocalName == "circle").Select(static circle => (string)circle.Attribute("fill")!)));
    }
}
