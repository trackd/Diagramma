using System.Globalization;
using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockPixelReadabilityTests {
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Arrange(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(BlockLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (builder.Build(size.X, size.Y), builder, size);
    }
    private static int Find(PixelScene scene, string id) => Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index;
    private static bool Overlaps(Vector2 min, Vector2 max, Vector2 otherMin, Vector2 otherMax) => min.X < otherMax.X && max.X > otherMin.X && min.Y < otherMax.Y && max.Y > otherMin.Y;
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SpacedCycleCaption_UsesTheFreeSegmentBetweenItsEndpointsBeforeAnOutsideDetour(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\ncolumns 3\nDraft space Review\nspace:3\nPublish:3\nDraft -- \"Submit\" --> Review\nReview -- \"Approve\" --> Publish\nPublish -. \"Revise\" .-> Draft", modern);
        (Vector2 Min, Vector2 Max) review = actual.Scene.PartBounds(Find(actual.Scene, "Review"));
        (Vector2 Min, Vector2 Max) publish = actual.Scene.PartBounds(Find(actual.Scene, "Publish"));
        GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == "Approve");
        Assert.True(label.Left > publish.Min.X + ((publish.Max.X - publish.Min.X) / 2));
        Assert.InRange(label.Y - (label.LineHeight / 2), review.Max.Y, publish.Min.Y - label.LineHeight);
        (ScenePart Part, int Index) edge = Assert.Single(actual.Scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge && item.Part.Text == "Approve");
        SceneArea route = Assert.Single(actual.Scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line);
        Assert.True(float.IsFinite(route.Distance(new Vector2(label.Left + (label.Width / 2), label.Y), 0.1f)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongCaption_StaysOnOneLineWithoutCoveringBlocks(bool modern) {
        // Mermaid 13 never wraps a block edge label (diagram-block layout/layout.ts).
        const string caption = "Validate the submitted record before continuing";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\ncolumns 2\nA-- \"" + caption + "\" -->B", modern);
        GeometryLabel[] labels = actual.Builder.Labels.Where(label => label.Value is not "A" and not "B").ToArray();
        Assert.Equal(caption, Assert.Single(labels).Value);
        foreach (GeometryLabel label in labels) {
            Vector2 min = new(label.Left - 3, label.Y - (label.LineHeight / 2)), max = new(label.Left + label.Width + 3, label.Y + (label.LineHeight / 2));
            Assert.InRange(min.X, 0, actual.Size.X);
            Assert.InRange(min.Y, 0, actual.Size.Y);
            Assert.InRange(max.X, 0, actual.Size.X);
            Assert.InRange(max.Y, 0, actual.Size.Y);
            foreach (string id in new[] { "A", "B" }) {
                (Vector2 Min, Vector2 Max) block = actual.Scene.PartBounds(Find(actual.Scene, id));
                Assert.False(Overlaps(min, max, block.Min, block.Max));
            }
        }
        ScenePart edge = Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(caption, edge.Text);
        Assert.Equal("A", actual.Scene.Parts[edge.From].Id);
        Assert.Equal("B", actual.Scene.Parts[edge.To].Id);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongBlockLabel_IsNotWrapped(bool modern) {
        const string label = "a label longer than two hundred pixels of text for sure, really";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\ncolumns 1\na[\"" + label + "\"]", modern);
        Assert.Equal(label, Assert.Single(actual.Builder.Labels).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultipleLinks_KeepDistinctCaptionsAndCorrectEndpoints(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\ncolumns 2\nA-- \"Go\" -->B\nB-- \"Return\" -->A", modern);
        GeometryLabel go = Assert.Single(actual.Builder.Labels, label => label.Value == "Go");
        GeometryLabel back = Assert.Single(actual.Builder.Labels, label => label.Value == "Return");
        static (Vector2 Min, Vector2 Max) Bounds(GeometryLabel label) {
            return (new(label.Left - 3, label.Y - (label.LineHeight / 2)), new(label.Left + label.Width + 3, label.Y + (label.LineHeight / 2)));
        }

        (Vector2 Min, Vector2 Max) first = Bounds(go);
        (Vector2 Min, Vector2 Max) second = Bounds(back);
        Assert.False(Overlaps(first.Min, first.Max, second.Min, second.Max));
        (ScenePart Part, int Index)[] edges = actual.Scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal("A", actual.Scene.Parts[edges[0].Part.From].Id);
        Assert.Equal("B", actual.Scene.Parts[edges[0].Part.To].Id);
        Assert.Equal("B", actual.Scene.Parts[edges[1].Part.From].Id);
        Assert.Equal("A", actual.Scene.Parts[edges[1].Part.To].Id);
        foreach ((ScenePart Part, int Index) edge in edges) {
            GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == edge.Part.Text);
            SceneArea route = Assert.Single(actual.Scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line);
            Assert.True(float.IsFinite(route.Distance(new Vector2(label.Left + (label.Width / 2), label.Y), 0.1f)));
        }
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelfLinkCaption_StaysOutsideItsNodeAndOnTheLoop(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\nA-- \"Next\" -->A", modern);
        (Vector2 Min, Vector2 Max) node = actual.Scene.PartBounds(Find(actual.Scene, "A"));
        GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == "Next");
        Vector2 min = new(label.Left - 3, label.Y - (label.LineHeight / 2)), max = new(label.Left + label.Width + 3, label.Y + (label.LineHeight / 2));
        Assert.False(Overlaps(min, max, node.Min, node.Max));
        (ScenePart Part, int Index) edge = Assert.Single(actual.Scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge);
        Assert.Equal(edge.Part.From, edge.Part.To);
        SceneArea route = Assert.Single(actual.Scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line);
        Assert.True(float.IsFinite(route.Distance(new Vector2(label.Left + (label.Width / 2), label.Y), 0.1f)));
    }
    /// <summary>
    /// A plain edge leaves the gutters at Mermaid 13's 8 px (diagram-block `padding`): probed in Edge, 13.0.0 draws this grid 158 by
    /// 98 with the edge and without it, and the route around B and D runs down the middle of the gutters.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlainEdges_KeepMermaidsGutters(bool modern) {
        const string grid = "block-beta\ncolumns 3\na[\"A\"] b[\"B\"] c[\"C\"]\nd[\"Wide D\"]:2 e[\"E\"]";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) plain = Arrange(grid, modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) routed = Arrange(grid + "\na --> e", modern);
        Assert.Equal(plain.Size.X, routed.Size.X, 0.5f);
        Assert.Equal(plain.Size.Y, routed.Size.Y, 0.5f);
        (ScenePart Part, int Index) edge = Assert.Single(routed.Scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge);
        Vector2[] route = Assert.Single(routed.Scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line).Points!;
        foreach (string id in new[] { "b", "c", "d" }) {
            (Vector2 Min, Vector2 Max) box = routed.Scene.PartBounds(Find(routed.Scene, id));
            for (int i = 1; i < route.Length; i++)
                Assert.False(SegmentInside(route[i - 1], route[i], box.Min + Vector2.One, box.Max - Vector2.One), id);
        }

        static bool SegmentInside(Vector2 a, Vector2 b, Vector2 min, Vector2 max) {
            return (a.X == b.X && a.X > min.X && a.X < max.X && MathF.Max(a.Y, b.Y) > min.Y && MathF.Min(a.Y, b.Y) < max.Y)
            || (a.Y == b.Y && a.Y > min.Y && a.Y < max.Y && MathF.Max(a.X, b.X) > min.X && MathF.Min(a.X, b.X) < max.X);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReverseRoute_AvoidsTheInterveningBlock(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange("block-beta\ncolumns 3\nA B C\nC --> A", modern);
        PixelScene scene = actual.Scene;
        (ScenePart Part, int Index) edge = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge);
        Assert.Equal("C", scene.Parts[edge.Part.From].Id);
        Assert.Equal("A", scene.Parts[edge.Part.To].Id);
        Vector2[] route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line).Points!;
        Assert.True(route.Length > 2);
        (Vector2 Min, Vector2 Max) block = scene.PartBounds(Find(scene, "B"));
        Vector2 min = block.Min + Vector2.One, max = block.Max - Vector2.One;
        for (int i = 1; i < route.Length; i++) {
            Vector2 a = route[i - 1], b = route[i];
            Assert.False(a.X == b.X && a.X > min.X && a.X < max.X && MathF.Max(a.Y, b.Y) > min.Y && MathF.Min(a.Y, b.Y) < max.Y);
            Assert.False(a.Y == b.Y && a.Y > min.Y && a.Y < max.Y && MathF.Max(a.X, b.X) > min.X && MathF.Min(a.X, b.X) < max.X);
        }
    }
    [Theory]
    [InlineData("horizontal", false)]
    [InlineData("horizontal", true)]
    [InlineData("vertical", false)]
    [InlineData("vertical", true)]
    [InlineData("nested", false)]
    [InlineData("nested", true)]
    [InlineData("span", false)]
    [InlineData("span", true)]
    public void EdgeLabels_StayClearOfBlocksWhilePreservingGridAndSpans(string id, bool modern) {
        string source = id switch {
            "horizontal" => "block-beta\ncolumns 2\nA-- \"Next\" -->B",
            "vertical" => "block-beta\ncolumns 1\nA-- \"Next\" -->B",
            "nested" => "block-beta\ncolumns 2\nblock:G\ncolumns 2\nA[\"First\"] B[\"Second\"]\nend\nC[\"Outside\"]\nA-- \"Next\" -->B",
            _ => "block-beta\ncolumns 2\nH[\"Header\"]:2\nA-- \"Next\" -->B",
        };
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(source, modern);
        GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == "Next");
        Vector2 min = new(label.Left - 3, label.Y - (label.LineHeight / 2)), max = new(label.Left + label.Width + 3, label.Y + (label.LineHeight / 2));
        foreach ((ScenePart Part, int Index) item in actual.Scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Node)) {
            (Vector2 Min, Vector2 Max) box = actual.Scene.PartBounds(item.Index);
            Assert.False(Overlaps(min, max, box.Min, box.Max), item.Part.Id);
        }
        Assert.InRange(min.X, 0, actual.Size.X);
        Assert.InRange(min.Y, 0, actual.Size.Y);
        Assert.InRange(max.X, 0, actual.Size.X);
        Assert.InRange(max.Y, 0, actual.Size.Y);
        (Vector2 Min, Vector2 Max) a = actual.Scene.PartBounds(Find(actual.Scene, "A"));
        (Vector2 Min, Vector2 Max) b = actual.Scene.PartBounds(Find(actual.Scene, "B"));
        if (id == "vertical")
            Assert.True(a.Max.Y < b.Min.Y && a.Min.X == b.Min.X);
        else
            Assert.True(a.Max.X < b.Min.X && a.Min.Y == b.Min.Y);
        if (id == "span") {
            (Vector2 Min, Vector2 Max) header = actual.Scene.PartBounds(Find(actual.Scene, "H"));
            Assert.True(header.Max.X - header.Min.X > 2 * (a.Max.X - a.Min.X));
            Assert.True(header.Max.Y < a.Min.Y);
        }
        if (id == "nested") {
            (Vector2 Min, Vector2 Max) group = actual.Scene.PartBounds(Find(actual.Scene, "G"));
            Assert.Equal(a.Min, Vector2.Clamp(a.Min, group.Min, group.Max));
            Assert.Equal(b.Max, Vector2.Clamp(b.Max, group.Min, group.Max));
            (Vector2 Min, Vector2 Max) outside = actual.Scene.PartBounds(Find(actual.Scene, "C"));
            Assert.True(group.Max.X < outside.Min.X);
        }
    }

    /// <summary>An edge's label has the theme's text size: 14 px in a tag of 37.8 by 24.1 px in Mermaid 13.0.0's default theme, 16 in the classic one.</summary>
    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 16)]
    public void EdgeLabel_HasTheThemesTextSize(bool modern, float size) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\n  columns 3\n  e space f\n  e -- \"yes\" --> f", new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        System.Xml.Linq.XElement label = System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Single(static element => element.Name.LocalName == "text" && element.Value == "yes");
        Assert.Equal(size, float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture));
    }

    /// <summary>Links between the same two blocks, both ways, and links of a block to itself: no two run on top of each other for longer than a corner.</summary>
    [Theory]
    [InlineData("columns 2\na b\na --> b\na --> b\nb --> a\na --> b\nb --> a\na --> b", 6)]
    [InlineData("columns 1\na b\na --> b\na --> b\nb --> a\na --> b\nb --> a\na --> b", 6)]
    [InlineData("columns 3\na b c\na --> c\na --> c\nc --> a\na -- \"one\" --> c\nc -- \"two\" --> a", 5)]
    [InlineData("columns 2\na b\na --> a\na --> a\na --> a\na --> a", 4)]
    public void LinksOfTheSameTwoBlocks_HaveATrackEach(string body, int links) {
        PixelScene scene = Arrange("block-beta\n" + body, true).Scene;
        Vector2[][] lines = [.. scene.PartAreas.ToArray().Where(area => area.Line).Select(area => area.Points!)];
        Assert.Equal(links, lines.Length);
        for (int i = 0; i < lines.Length; i++) {
            for (int j = i + 1; j < lines.Length; j++) {
                float shared = 0;
                for (int k = 1; k < lines[i].Length; k++) {
                    for (int m = 1; m < lines[j].Length; m++)
                        shared += Shared(lines[i][k - 1], lines[i][k], lines[j][m - 1], lines[j][m]);
                }

                Assert.True(shared < 16, $"links {i} and {j} share {shared} px");
            }
        }

        static float Shared(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            if (MathF.Abs(a.X - b.X) < 0.1f && MathF.Abs(c.X - d.X) < 0.1f && MathF.Abs(a.X - c.X) < 2)
                return MathF.Max(0, MathF.Min(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) - MathF.Max(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)));
            if (MathF.Abs(a.Y - b.Y) < 0.1f && MathF.Abs(c.Y - d.Y) < 0.1f && MathF.Abs(a.Y - c.Y) < 2)
                return MathF.Max(0, MathF.Min(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) - MathF.Max(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)));
            return 0;
        }
    }

    /// <summary>
    /// A link of a block to itself runs out far enough for its head to stand on the last piece, and two that end on one side enter
    /// apart; in a group, where there is no room for that, it still goes round its block.
    /// </summary>
    [Theory]
    [InlineData("a", 1, 16f)]
    [InlineData("a", 2, 16f)]
    [InlineData("a", 4, 16f)]
    [InlineData("columns 2\na b", 4, 16f)]
    [InlineData("block:g[\"Group\"]\na\nend", 4, 3f)]
    // The middle of a slanted side, and every other point of a round one, is within the block's box.
    [InlineData("columns 3\na[/\"lean\"/] b c", 1, 8f)]
    [InlineData("columns 3\na[/\"lean\"/] b c", 3, 8f)]
    [InlineData("columns 3\na[\\\"lean\"\\] b c", 1, 8f)]
    [InlineData("columns 3\na[\\\"lean\"\\] b c", 3, 8f)]
    [InlineData("columns 3\na[/\"lean\"\\] b c", 1, 8f)]
    [InlineData("columns 3\na[/\"lean\"\\] b c", 3, 8f)]
    [InlineData("columns 3\na[\\\"lean\"/] b c", 1, 8f)]
    [InlineData("columns 3\na[\\\"lean\"/] b c", 3, 8f)]
    [InlineData("columns 3\na((\"lean\")) b c", 1, 8f)]
    [InlineData("columns 3\na((\"lean\")) b c", 3, 8f)]
    [InlineData("columns 3\na[(\"lean\")] b c", 1, 8f)]
    [InlineData("columns 3\na[(\"lean\")] b c", 3, 8f)]
    [InlineData("columns 3\na{\"lean\"} b c", 1, 8f)]
    [InlineData("columns 3\na{\"lean\"} b c", 3, 8f)]
    [InlineData("columns 3\na([\"lean\"]) b c", 1, 8f)]
    [InlineData("columns 3\na([\"lean\"]) b c", 3, 8f)]
    [InlineData("columns 3\na<[\"lean\"]>(right) b c", 1, 8f)]
    [InlineData("columns 3\na<[\"lean\"]>(right) b c", 3, 8f)]
    [InlineData("columns 3\na>\"lean\"] b c", 1, 8f)]
    [InlineData("columns 3\na>\"lean\"] b c", 3, 8f)]
    [InlineData("columns 3\na{{\"lean\"}} b c", 1, 8f)]
    [InlineData("columns 3\na{{\"lean\"}} b c", 3, 8f)]
    public void LinksOfABlockToItself_HaveRoomForTheirHeads(string blocks, int loops, float last) {
        PixelScene scene = Arrange($"block-beta\n{blocks}\n" + string.Concat(Enumerable.Repeat("a --> a\n", loops)), true).Scene;
        Vector2[][] lines = [.. scene.PartAreas.ToArray().Where(area => area.Line).Select(area => area.Points!)];
        Assert.Equal(loops, lines.Length);
        foreach (Vector2[] line in lines) {
            Assert.True(line.Length >= 5, "It goes round a corner.");
            Assert.True(Vector2.Distance(line[^1], line[^2]) >= last, $"The last piece is {Vector2.Distance(line[^1], line[^2])} px");
        }
        for (int i = 0; i < loops; i++) {
            for (int j = i + 1; j < loops; j++)
                Assert.True(Vector2.Distance(lines[i][^1], lines[j][^1]) >= 12, "Two heads stand on each other.");
        }
    }

    /// <summary>Four links of a block to itself, one at each corner, whose heads end above and below everything else: the drawing holds them, whatever their kind.</summary>
    [Theory]
    [InlineData("-->")]
    [InlineData("--x")]
    [InlineData("--o")]
    [InlineData("<-->")]
    [InlineData("x--x")]
    [InlineData("o--o")]
    [InlineData("==>")]
    [InlineData("-.->")]
    public void HeadsOfLinks_StayInsideTheDrawing(string link) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Default, DiagramTheme.Classic, null }) {
            for (int loops = 1; loops <= 4; loops++) {
                using var context = new MermaidParserContext();
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("block-beta\na\n" + string.Concat(Enumerable.Repeat($"a {link} a\n", loops))), new PixelLayoutOptions { DefaultTheme = theme }));
                var svg = System.Xml.Linq.XElement.Parse(FlatSvg.Of(new ImageRenderer().RenderSvg(scene)));
                Vector2 size = new(Number(svg, "width"), Number(svg, "height"));
                int heads = 0;
                foreach (System.Xml.Linq.XElement mark in svg.Descendants()) {
                    switch (mark.Name.LocalName) {
                        case "polygon":
                            foreach (string point in mark.Attribute("points")!.Value.Split(' '))
                                Inside(new(float.Parse(point.Split(',')[0], CultureInfo.InvariantCulture), float.Parse(point.Split(',')[1], CultureInfo.InvariantCulture)), 0);
                            break;
                        case "circle":
                            Inside(new(Number(mark, "cx"), Number(mark, "cy")), Number(mark, "r"));
                            break;
                        case "line":
                            Inside(new(Number(mark, "x1"), Number(mark, "y1")), Number(mark, "stroke-width") / 2);
                            Inside(new(Number(mark, "x2"), Number(mark, "y2")), Number(mark, "stroke-width") / 2);
                            break;
                    }
                }

                Assert.True(heads >= loops, $"{heads} heads of {loops} links");

                void Inside(Vector2 at, float reach) {
                    heads++;
                    Assert.True(at.X - reach >= -0.05f && at.Y - reach >= -0.05f && at.X + reach <= size.X + 0.05f && at.Y + reach <= size.Y + 0.05f, $"{at} with {reach} round it leaves {size}: {loops} links");
                }
            }
        }

        static float Number(System.Xml.Linq.XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The PNG of four loops is as large as the SVG says, and every arrowhead's corners are inked in it: none is cut at the edge.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void HeadsOfLinks_AreWholeInThePng(int scale) {
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("block-beta\na\n" + string.Concat(Enumerable.Repeat("a <--> a\n", 4))), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var image = new ImageRenderer();
        var svg = System.Xml.Linq.XElement.Parse(FlatSvg.Of(image.RenderSvg(scene)));
        var png = Imaging.PngReader.Read(image.RenderPng(scene, new ImageOptions { Raster = new RasterOptions { Scale = scale } }));
        // Both round a size up to whole pixels, the PNG after scaling.
        int width = int.Parse(svg.Attribute("width")!.Value, CultureInfo.InvariantCulture) * scale, height = int.Parse(svg.Attribute("height")!.Value, CultureInfo.InvariantCulture) * scale;
        Assert.InRange(png.Width, width - scale + 1, width);
        Assert.InRange(png.Height, height - scale + 1, height);
        int bytes = 4, heads = 0;
        foreach (System.Xml.Linq.XElement head in svg.Descendants().Where(static mark => mark.Name.LocalName == "polygon")) {
            Vector2[] corners = [.. head.Attribute("points")!.Value.Split(' ').Select(static point => new Vector2(float.Parse(point.Split(',')[0], CultureInfo.InvariantCulture), float.Parse(point.Split(',')[1], CultureInfo.InvariantCulture)))];
            Assert.Equal(3, corners.Length);
            Vector2 center = (corners[0] + corners[1] + corners[2]) / 3;
            int ink = Convert.ToInt32(head.Attribute("fill")!.Value[1..], 16);
            heads++;
            // Near enough to each corner that a head cut by a pixel or two shows, and far enough in to be fully covered.
            foreach (Vector2 corner in corners) {
                Vector2 at = (corner + ((center - corner) * 0.35f)) * scale;
                int pixel = (((int)at.Y * png.Width) + (int)at.X) * bytes;
                Assert.True(((png.Pixels[pixel] << 16) | (png.Pixels[pixel + 1] << 8) | png.Pixels[pixel + 2]) == ink, $"No ink at {at} of {corner}");
            }
        }
        Assert.Equal(8, heads);
    }
}
