using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

/// <summary>Block syntax rows checked against Mermaid 13.0.0 (probed with parse, and drawn in Edge).</summary>
[Collection(SerialImaging.Name)]
public sealed class BlockRowTests {
    /// <summary>
    /// Block diagrams have no <c>accTitle</c>, <c>accDescr</c> or <c>linkStyle</c>, and <c>default</c> and <c>interpolate</c> start
    /// no statement: Mermaid 13.0.0 refuses each at the offset given (parse: line and column), and so does Diagramma.
    /// </summary>
    [Theory]
    [InlineData("block-beta\n  accTitle: x\n  a", 13)]
    [InlineData("block-beta\n  accDescr: x\n  a", 13)]
    [InlineData("block-beta\n  accDescr {\n x\n }\n  a", 25)]
    [InlineData("block-beta\n  a\n  accDescr }", 26)]
    [InlineData("block-beta\n  a\n  linkStyle 0 stroke:red", 17)]
    [InlineData("block-beta\n  a\n  default", 17)]
    [InlineData("block-beta\n  a\n  interpolate basis", 17)]
    public void ReservedWords_AreRefusedWhereMermaid13RefusesThem(string source, int offset) {
        using var context = new MermaidParserContext();
        using MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal(offset, document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    /// <summary>
    /// The drawn statements of Mermaid 13's syntax probe: <c>columns</c> sets the grid, <c>space</c> leaves a cell, a composite
    /// holds its blocks, <c>classDef</c> and <c>class</c> and <c>style</c> paint a block, a block arrow points its way, and edges
    /// (with a <c>-- "text" --></c> label) join blocks; every block, composite and edge keeps a part.
    /// </summary>
    [Fact]
    public void SyntaxProbe_DrawsEveryStatement() {
        const string source = "block-beta\n  columns 3\n  a[\"Start\"] space b((\"Round\"))\n  block:grp:2\n    columns 2\n    c d\n  end\n"
            + "  e>\"Flag\"]\n  f<[\"Arrow\"]>(right)\n  a --> b\n  b -- \"label\" --> c\n  d --- e\n"
            + "  classDef hot fill:#f96,stroke:#333,stroke-width:3px\n  class a hot\n  style b fill:#9cf,stroke:#036\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#ff9966", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#99ccff", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, scene.Parts.Count(static p => p.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, static p => p.Kind == ScenePartKind.Group && p.Id == "grp");
        string[] nodes = [.. scene.Parts.Where(static p => p.Kind == ScenePartKind.Node).Select(static p => p.Id).Order(StringComparer.Ordinal)];
        Assert.Equal(["a", "b", "c", "d", "e", "f"], nodes);
        Assert.Contains("label", svg, StringComparison.Ordinal);
        // a and b share the first row with a space between them; the composite spans two columns of the second.
        (Vector2 Min, Vector2 Max) a = Bounds(scene, "a"), b = Bounds(scene, "b"), grp = Bounds(scene, "grp");
        Assert.True(MathF.Abs(a.Min.Y + a.Max.Y - (b.Min.Y + b.Max.Y)) < 1);
        Assert.True(b.Min.X - a.Max.X > a.Max.X - a.Min.X);
        Assert.True(grp.Min.Y > a.Max.Y);
        Assert.True(grp.Max.X - grp.Min.X > 1.5f * (a.Max.X - a.Min.X));
    }

    /// <summary>
    /// A block wider than the rest of its row keeps its width past the last column and the next one starts a row (diagram-block
    /// layout/grid.ts <c>gridAdvance</c>); its composite is wide enough to hold it (deliberate).
    /// </summary>
    [Fact]
    public void BlockWiderThanItsRow_KeepsItsWidthInsideItsComposite() {
        PixelScene scene = MermaidDiagram.Arrange("block\n  columns 1\n  A:1\n  B:2\n  C:3");
        float Wide(string id) {
            return Bounds(scene, id).Max.X - Bounds(scene, id).Min.X;
        }

        Assert.Equal((2 * Wide("A")) + 8, Wide("B"), 0.1f);
        Assert.Equal((3 * Wide("A")) + 16, Wide("C"), 0.1f);
        Assert.Equal(Bounds(scene, "A").Min.X, Bounds(scene, "C").Min.X, 0.1f);

        scene = MermaidDiagram.Arrange("block\n  block:g\n    columns 2\n    x y:3\n    z\n  end\n  out");
        ((Vector2 Min, Vector2 Max) group, (Vector2 Min, Vector2 Max) wide, (Vector2 Min, Vector2 Max) next, (Vector2 Min, Vector2 Max) beside) = (Bounds(scene, "g"), Bounds(scene, "y"), Bounds(scene, "z"), Bounds(scene, "out"));
        Assert.Equal(Bounds(scene, "x").Min.Y, wide.Min.Y, 0.1f);
        Assert.True(next.Min.Y > wide.Max.Y && wide.Max.X < group.Max.X && group.Max.X < beside.Min.X);
    }

    /// <summary>A carriage return ends a label's line; blank lines and the breaks at the end go (core text/label-source.ts), and a run of blanks is one.</summary>
    [Theory]
    [InlineData("x\n  y\n", "x\n y")]
    [InlineData("x\n\n  y", "x\n y")]
    [InlineData("x\ry", "x\ny")]
    [InlineData("x<br><br>y<br>", "x\n\ny")]
    public void Label_KeepsTheLinesMermaid13Draws(string label, string expected) =>
        Assert.Equal(expected, Assert.Single(MermaidDiagram.Arrange($"block\n  a[\"{label}\"]").Parts).Text);

    /// <summary>
    /// <c>block.padding</c> is the gap between cells and around a composite's blocks (diagram-block layout/grid.ts:
    /// <c>span · maxW + (span − 1) · padding</c>, containers <c>xSize · (maxW + padding) + padding</c>), as 13.0.0 draws
    /// padding 30 in Edge: the gap between two blocks widens with it.
    /// </summary>
    [Fact]
    public void Padding_WidensTheGapsBetweenCells() {
        const string body = "block-beta\n  columns 2\n  block:g\n    a b\n  end\n  c\n";
        static float Gap(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
            return Bounds(scene, "b").Min.X - Bounds(scene, "a").Max.X;
        }
        float narrow = Gap(body), wide = Gap("---\nconfig:\n  block:\n    padding: 30\n---\n" + body);
        Assert.InRange(wide - narrow, 20, 24);
    }

    /// <summary>
    /// The sizes 13.0.0 draws (measured in Chromium, default theme): a composite padded 8 px, a spanning block, spaces around the
    /// blocks, columns past the last block, every shape, and block arrows.
    /// </summary>
    [Theory]
    [InlineData("block\n  a :2", 62, 51)]
    [InlineData("block\n  block:g[\"L\"]:2\n    a\n  end", 78, 91)]
    [InlineData("block\n  columns 3\n  a", 54, 51)]
    [InlineData("block\n  space a space", 54, 51)]
    [InlineData("block\n  columns 3\n  a:3\n  block:group1:2\n    columns 2\n    h i j k\n  end\n  g\n  block:group2:3\n    l m n o p q r\n  end", 398, 339)]
    [InlineData("block\n  id1>\"This is the text in the box\"]", 217, 51)]
    [InlineData(AllShapes, 488, 1036)]
    public void Sizes_AreMermaids(string source, float width, float height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        (int drawnWidth, int drawnHeight) = scene.GetSize();
        Assert.InRange(drawnWidth, width - 1, width + 1);
        Assert.InRange(drawnHeight, height - 1, height + 1);
    }

    private const string AllShapes = """
        block
          columns 4
          a["Start"]:2 b{"Choice"} c(("C"))
          block:group["Group"]:2
            columns 2
            d[("Store")] e(["Stadium"]) f{{"Hex"}}:2
          end
          g<["Next"]>(right, down) h<["All"]>(x, y)
          i<["R"]>(right) j<["L"]>(left):2 k<["U"]>(up)
          l<["D"]>(down) m<["X"]>(x) n<["Y"]>(y) o((("D")))
          p[/"Lean"/] q[\"Lean"\] r[/"Trap"\] s[\"Trap"/]
          t[["Sub"]] u>"Odd"] v("Round") w<["T"]>(x,up)
          a --> b
          b -.-> g
        """;

    /// <summary>An arrow's part is its outline: 13.0.0's heads are half the height deep to a side, and the drawing ends at the outline.</summary>
    [Fact]
    public void SideArrow_HasMermaidsHead() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\n  a<[\"Go\"]>(right)", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Vector2[] outline = Assert.Single(scene.PartAreas.ToArray()).Points!;
        float left = outline.Min(static p => p.X), right = outline.Max(static p => p.X), top = outline.Min(static p => p.Y), bottom = outline.Max(static p => p.Y);
        Assert.Equal(5, left, 0.01f);
        Assert.Equal(scene.GetSize().Width - 5, right, 1f);
        Assert.Contains(outline, p => MathF.Abs(p.X - (right - ((bottom - top) / 2))) < 0.01f && p.Y == top);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Id == id)
                return scene.PartBounds(i);
        }

        throw new InvalidOperationException(id);
    }
    /// <summary>A route around a block that turns in the gutter before its arrowhead widens that one gutter for the head, and so does a line with two.</summary>
    [Theory]
    [InlineData("a b c\nd e f\na --> b", "8 8 8")]
    [InlineData("a b c\nd e f\na --> c", "8 26 8")]
    [InlineData("a b c\nd e f\na --- c", "8 8 8")]
    [InlineData("a b c\nd e f\nc --> a", "26 8 8")]
    [InlineData("a b c\nd e f\na <--> b", "34 8 8")]
    [InlineData("a b c\nd e f\na <--> d", "8 8 34")]
    [InlineData("a space c\nd e f\na <--> c", "8 8 8")]
    public void Arrowheads_WidenOnlyTheirGutter(string source, string gutters) => Label_WidensOnlyItsGutter(source, gutters);

    /// <summary>
    /// The head of a labelled link round a block has its gutter too, but not where the wider gutter sends the link another way: there
    /// only the label's is wide.
    /// </summary>
    [Theory]
    [InlineData("a b c\nd e f\nh i j\na -- \"yes\" --> h", 59, 8, 26)]
    [InlineData("block:g:3\ncolumns 3\na b c\nd e f\nend\nh i j\na -- \"yes\" --> c", 8, 26, 45)]
    [InlineData("a b c\nd e f\na -- \"yes\" --> c", 8, 8, 45)]
    public void LabelledDetour_HasRoomForItsHead(string source, int first, int second, int row) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\ncolumns 3\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        (Vector2 Min, Vector2 Max) a = Bounds(scene, "a");
        (Vector2 Min, Vector2 Max) b = Bounds(scene, "b");
        (Vector2 Min, Vector2 Max) c = Bounds(scene, "c");
        (Vector2 Min, Vector2 Max) d = Bounds(scene, "d");
        // The rows before the link's end: where it goes down past a block, the second gap.
        float gap = source.Contains("--> h", StringComparison.Ordinal) ? Bounds(scene, "h").Min.Y - d.Max.Y : d.Min.Y - a.Max.Y;
        Assert.Equal((first, second, row), ((int)MathF.Round(b.Min.X - a.Max.X), (int)MathF.Round(c.Min.X - b.Max.X), (int)MathF.Round(gap)));
    }

    /// <summary>A label widens the one gutter it stands in; the others stay at <c>block.padding</c>, 8 px (deliberate, block edges).</summary>
    [Theory]
    [InlineData("a b c\nd e f\na -- \"yes\" --> b", "59 8 8")]
    [InlineData("a b c\nd e f\na -- \"yes\" --> e", "8 8 45")]
    [InlineData("a b c\nd e f\na --> b", "8 8 8")]
    [InlineData("a space c\nd e f\na -- \"yes\" --> c", "8 8 8")]
    [InlineData("a b c\nd e f\na -- \"yes\" --> c", "8 8 45")]
    public void Label_WidensOnlyItsGutter(string source, string gutters) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\ncolumns 3\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        (Vector2 _, Vector2 a) = Bounds(scene, "a");
        (Vector2 Min, Vector2 Max) d = Bounds(scene, "d");
        (Vector2 Min, Vector2 Max) e = Bounds(scene, "e");
        (Vector2 Min, Vector2 Max) f = Bounds(scene, "f");
        Assert.Equal(gutters, FormattableString.Invariant($"{MathF.Round(e.Min.X - d.Max.X)} {MathF.Round(f.Min.X - e.Max.X)} {MathF.Round(d.Min.Y - a.Y)}"));
    }

    [Theory]
    [InlineData("columns 3\na b c\na -- \"yes\" --> c")]
    [InlineData("columns 1\na\nb\nc\na -- \"yes\" --> c")]
    [InlineData("columns 3\na b c\nd e f\nh i j\na -- \"a longer label\" --> h\nb -- \"no\" --> i")]
    [InlineData("columns 2\nblock:g\ncolumns 2\na b\nc d\nend\ne\nf\nb -- \"in\" --> e\nc -- \"down\" --> f")]
    public void Label_CoversNoBlock(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int labels = 0;
        foreach (SceneArea label in scene.PartAreas) {
            if (label.Line || scene.Parts[label.Part].Kind != ScenePartKind.Edge)
                continue;
            labels++;
            foreach (ScenePart part in scene.Parts.Where(static part => part.Kind == ScenePartKind.Node)) {
                (Vector2 Min, Vector2 Max) block = Bounds(scene, part.Id);
                Assert.False(label.Min.X < block.Max.X && label.Max.X > block.Min.X && label.Min.Y < block.Max.Y && label.Max.Y > block.Min.Y, part.Id);
            }
        }
        Assert.NotEqual(0, labels);
    }

    /// <summary>The labels of two edges between the same blocks do not stand right above each other, where they read as one.</summary>
    [Fact]
    public void TextLabelsOfAPairOfEdges_HaveARowBetweenThem() {
        string[] rows = MermaidDiagram.ArrangeText("block-beta\ncolumns 2\nA-- \"Go\" -->B\nB-- \"Return\" -->A")!.ToText(CellCharset.Unicode).Split('\n');
        int Row(string label) {
            return Array.FindIndex(rows, row => row.Contains(label, StringComparison.Ordinal));
        }

        Assert.True(Math.Abs(Row("Go") - Row("Return")) > 1, string.Join('\n', rows));
    }

    /// <summary>The text has each column as wide as its widest block needs, and a composite's columns fill it, as in Mermaid 13's text.</summary>
    [Fact]
    public void TextColumns_AreAsWideAsTheirBlocks() => Assert.Equal(
        """
        ┌──────────────────┐    ┌──────────────────┐
        │       One        │───▶│       Two        │
        └──────────────────┘    └──────────────────┘


        ┌──────────────────┐
        │A title           │
        │                  │
        │  ┌───┐    ┌───┐  │
        │  │ c │    │ d │  │
        │  └───┘    └───┘  │
        │                  │
        └──────────────────┘
        """, MermaidDiagram.ArrangeText("block\ncolumns 2\na[\"One\"] b[\"Two\"]\nblock:g[\"A title\"]\nc d\nend\na --> b", new TextLayoutOptions { Width = 160 })!.ToText(CellCharset.Unicode), ignoreLineEndingDifferences: true);

    /// <summary>A composite in one of many columns takes the room its blocks need, and the drawing no more than that; the text refused it.</summary>
    [Fact]
    public void TextOfACompositeInOneColumn_IsDrawn() =>
        Assert.Equal(89, MermaidDiagram.ArrangeText("block\ncolumns 5\nblock:g\nn1[\"A block of some width\"] n2 n3\nend", new TextLayoutOptions { Width = 160 })!.Width);
}
