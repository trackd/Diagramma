using System.Numerics;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockTests {
    [Theory]
    [InlineData("block")]
    [InlineData("block-beta")]
    public void BlockGrid_PreservesColumnsSpansSpacesShapesAndLabeledEdges(string header) {
        TextScene scene = MermaidDiagram.ArrangeText(header + "\ncolumns 3\nA[\"Header\"]:3\nspace:3\nB[\"Web\"] C[\"API\"] D[(\"Database\")]\nA --> B\nB -- \"calls\" --> C\nC --> D\nstyle D fill:#123456", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        SceneShape a = Assert.Single(shapes, node => node.Id == "A");
        SceneShape b = Assert.Single(shapes, node => node.Id == "B");
        SceneShape c = Assert.Single(shapes, node => node.Id == "C");
        SceneShape d = Assert.Single(shapes, node => node.Id == "D");
        Assert.True(a.Width > b.Width * 2);
        Assert.True(b.Y > a.Y + a.Height + 3);
        Assert.Equal(b.Y, c.Y);
        Assert.Equal(c.Y, d.Y);
        Assert.True(b.X < c.X && c.X < d.X);
        Assert.Equal(ShapeKind.Cylinder, d.Kind);
        Assert.Equal(0x123456, d.Style.Fill.Rgb);
        Assert.Equal(3, scene.Links.Length);
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "B" && shapes[link.To].Id == "C" && link.Label == "calls");
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void NestedBlocks_KeepChildrenInsideTheirGroupAndRouteMemberEdges() {
        const string source = "block-beta\ncolumns 1\nDB((\"DB\"))\narrow<[\"&nbsp;&nbsp;\"]>(down)\nblock:G\ncolumns 2\nA[\"One\"] B[\"Two\"]\nend\nspace\nD[\"Finish\"]\nG --> D\nB --> D";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        SceneShape group = Assert.Single(shapes, shape => shape.Id == "G");
        Assert.Equal(ShapeKind.Cluster, group.Kind);
        foreach (SceneShape child in shapes.Where(shape => shape.Id is "A" or "B")) {
            Assert.InRange(child.X, group.X + 1, group.X + group.Width - child.Width - 1);
            Assert.InRange(child.Y, group.Y + 1, group.Y + group.Height - child.Height - 1);
        }
        Assert.Contains(scene.Arrows.ToArray(), arrow => arrow.Direction == '▼' && arrow.AtTip);
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "B" && shapes[link.To].Id == "D");
        Assert.DoesNotContain("&nbsp;", scene.ToText());
    }

    [Theory]
    [InlineData("a[x]")]
    [InlineData("columns 65\nA")]
    [InlineData("accTitle: t\nA")]
    [InlineData("block:G\nA")]
    [InlineData("end\nA")]
    [InlineData("A -->")]
    [InlineData("arrow<[\"\"]>(diagonal)")]
    public void InvalidBlockConstructs_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("block\n" + body, out _, new TextLayoutOptions { Width = 100 }));

    /// <summary>A composite whose blocks all stand elsewhere already is drawn as a block of its own, with its title (13.0.0: 169 by 51).</summary>
    [Fact]
    public void CompositeThatHoldsNothing_IsDrawnAsABlock() {
        PixelScene scene = MermaidDiagram.Arrange("block\nn2\nblock:g[\"T\"]\n  n2\nend\nb\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.InRange(scene.GetSize().Width, 168, 170);
        Assert.Equal(["n2", "T", "b"], scene.Parts.Where(static part => part.Kind is ScenePartKind.Node or ScenePartKind.Group).Select(static part => part.Text));
        Assert.NotNull(MermaidDiagram.Arrange("block\nn2\nblock\n  n2\nend\n"));
    }

    /// <summary>
    /// A composite with nothing in it is its title's band and the padding, and without a title nothing (diagram-block layout/kinds.ts
    /// composite). In a taller row the title stays at its top.
    /// </summary>
    [Theory]
    [InlineData("block:g[\"Mail\"]\ncolumns 4\nend", 52, 43)]
    [InlineData("block:g\ncolumns 4\nend", 10, 10)]
    [InlineData("a\nblock:g[\"Mail\"]\na\nend", 106, 51)]
    public void CompositeWithNothingInIt_IsItsTitlesBand(string blocks, float width, float height) {
        PixelScene scene = MermaidDiagram.Arrange("block\n" + blocks, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (int Width, int Height) size = scene.GetSize();
        Assert.InRange(size.Width, width - 2, width + 2);
        Assert.InRange(size.Height, height - 1, height + 1);
    }

    /// <summary>
    /// A slanted block in a row much taller than it is wide leans by half its width at most: its sides do not cross and it stays in its cell.
    /// </summary>
    [Theory]
    [InlineData("a[/\"x\"/]")]
    [InlineData("a[\\\"x\"\\]")]
    [InlineData("a[/\"x\"\\]")]
    [InlineData("a[\\\"x\"/]")]
    [InlineData("a{{\"x\"}}")]
    [InlineData("a>\"x\"]")]
    public void SlantedBlockInATallRow_KeepsItsSidesApart(string block) {
        PixelScene scene = MermaidDiagram.Arrange($"block\n{block}\nblock:g\ncolumns 1\nb\nc\nd\ne\nf\ng1\nh\ni\nj\nk\nend", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Vector2[] points = scene.PartAreas.ToArray().First(area => scene.Parts[area.Part].Id == "a").Points!;
        float left = points.Min(static point => point.X), right = points.Max(static point => point.X);
        SceneArea neighbour = scene.PartAreas.ToArray().First(area => scene.Parts[area.Part].Id == "g");
        Assert.True(left >= 4.9f && right <= Math.Min(neighbour.Min.X, neighbour.Max.X), $"{left} to {right}, beside {neighbour.Min.X}");
        // No side crosses another: seen from above, the outline is one polygon with all of its area on one side.
        for (int i = 0; i < points.Length; i++) {
            for (int j = i + 2; j < points.Length; j++)
                Assert.False((i, j) != (0, points.Length - 1) && Cross(points[i], points[i + 1], points[j], points[(j + 1) % points.Length]), $"Sides {i} and {j} cross.");
        }

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            return Side(a, b, c) * Side(a, b, d) < -1 && Side(c, d, a) * Side(c, d, b) < -1;
        }

        static float Side(Vector2 a, Vector2 b, Vector2 point) {
            return ((b.X - a.X) * (point.Y - a.Y)) - ((b.Y - a.Y) * (point.X - a.X));
        }
    }

    /// <summary>A block written again takes the new shape and label, also after an arrow, and keeps the columns of its first mention, as in 13.0.0.</summary>
    [Theory]
    [InlineData("a<[\"One\"]>(y) a[\"other\"]", "a[\"other\"]")]
    [InlineData("a<[\"One\"]>(x, down) a((\"other\"))", "a((\"other\"))")]
    [InlineData("a[\"One\"] b a(\"other\"):2", "a(\"other\") b")]
    [InlineData("a[\"One\"]:2 b a(\"other\")", "a(\"other\"):2 b")]
    public void BlockWrittenAgain_IsOneBlock(string twice, string once) {
        var drawn = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.Equal(new ImageRenderer().RenderSvg(MermaidDiagram.Arrange("block\n" + once, drawn)),
            new ImageRenderer().RenderSvg(MermaidDiagram.Arrange("block\n" + twice, drawn)));
    }

    /// <summary>An unnamed link of a block to itself behind a named one, which runs outside the blocks and takes none of the corners.</summary>
    [Theory]
    [InlineData("a -- \"one\" --> a\na --> a", 2)]
    [InlineData("a -- \"one\" --> a\na -- \"two\" --> a\na --> a\na --> a\na -- \"three\" --> a\na --> a", 6)]
    public void LinksOfABlockToItself_MayHaveANameOrNone(string links, int count) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\na\n" + links));
        Assert.Equal(count, scene.Parts.Count(static part => part.Kind == ScenePartKind.Edge));
    }
}
