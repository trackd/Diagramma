using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockMixedArrowTests {
    private static BlockMention Arrow(MermaidDocument document) {
        foreach (BlockMention mention in document.Descendants<BlockMention>()) {
            if (mention.Arrow is not null)
                return mention;
        }

        throw new InvalidOperationException("Missing block arrow.");
    }

    // The sizes 13.0.0 draws: a label of plain spaces has no size (its svg text measures 0 by 0), one of no-break spaces a line's height.
    [Theory]
    [InlineData(" ", "right", 16, 16)]
    [InlineData(" ", "x", 24, 16)]
    [InlineData(" ", "down", 24, 12)]
    [InlineData("&nbsp;", "right", 24, 32)]
    [InlineData("&nbsp;", "down", 40, 28)]
    public void ArrowWithABlankLabel_IsAsLargeAsMermaidDrawsIt(string label, string direction, float width, float height) {
        using var context = new MermaidParserContext();
        PixelScene? scene = OrNull.Arrange(context.ParseReused($"block\n  columns 3\n  A r<[\"{label}\"]>({direction}) B\n"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(static part => part.Id == "r"));
        // The bounds hold the outline's width too.
        Assert.InRange(max.X - min.X, width - 0.5f, width + 2.5f);
        Assert.InRange(max.Y - min.Y, height - 0.5f, height + 2.5f);
    }

    [Theory]
    [InlineData("x, down", BlockArrowDirection.DownLeftRight)]
    [InlineData("down,x", BlockArrowDirection.DownLeftRight)]
    [InlineData("up, left", BlockArrowDirection.UpLeft)]
    [InlineData("right, up", BlockArrowDirection.UpRight)]
    [InlineData("down, left", BlockArrowDirection.DownLeft)]
    [InlineData("right, down", BlockArrowDirection.DownRight)]
    [InlineData("y,left", BlockArrowDirection.UpDownLeft)]
    [InlineData("y,right", BlockArrowDirection.UpDownRight)]
    [InlineData("up,x", BlockArrowDirection.UpLeftRight)]
    [InlineData("x,y", BlockArrowDirection.All)]
    [InlineData("up,up,left", BlockArrowDirection.UpLeft)]
    [InlineData("up, down", BlockArrowDirection.UpDown)]
    [InlineData("left, right", BlockArrowDirection.LeftRight)]
    [InlineData(",down", BlockArrowDirection.Down)]
    public void MixedDirections_KeepTypedMeaningAndSource(string directions, BlockArrowDirection expected) {
        string source = "block\n  a<[\"Route\"]>(" + directions + ")\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        BlockMention arrow = Arrow(document);
        Assert.Equal(expected, arrow.Arrow);
        Assert.Equal(directions, document.Text(arrow.ArrowDirectionsSpan).ToString());
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme });
            Assert.NotNull(scene);
            XNamespace ns = "http://www.w3.org/2000/svg";
            XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
            Assert.Contains(root.Descendants(ns + "text"), element => element.Value == "Route");
            XElement polygon = root.Descendants(ns + "polygon").First();
            Vector2[] vertices = polygon.Attribute("points")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(point => point.Split(','))
                .Select(point => new Vector2(float.Parse(point[0], CultureInfo.InvariantCulture), float.Parse(point[1], CultureInfo.InvariantCulture)))
                .ToArray();
            Assert.All(vertices, point => {
                Assert.True(float.IsFinite(point.X));
                Assert.True(float.IsFinite(point.Y));
            });
            if (BlockArrows.IsMixed(expected)) {
                int part = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "a").Index;
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
                int mask = BlockArrows.Mask(expected);
                // The part is the outline, whose heads reach `block.padding` (8 px) past the body.
                bounds.Min -= new Vector2((mask & 4) == 0 ? 8 : 0, (mask & 1) == 0 ? 8 : 0);
                bounds.Max += new Vector2((mask & 8) == 0 ? 8 : 0, (mask & 2) == 0 ? 8 : 0);
                Vector2 center = (bounds.Min + bounds.Max) / 2;
                foreach ((int bit, Vector2 tip) in new[] {
                    (1, new Vector2(center.X, bounds.Min.Y)),
                    (2, new Vector2(center.X, bounds.Max.Y)),
                    (4, new Vector2(bounds.Min.X, center.Y)),
                    (8, new Vector2(bounds.Max.X, center.Y)),
                }) {
                    bool present = vertices.Any(point => Vector2.Distance(point, tip) < 0.1f);
                    Assert.Equal((mask & bit) != 0, present);
                }
            }
        }
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument reused = context.ParseReused(source);
        Assert.False(reused.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("x, sideways")]
    [InlineData("x,,down")]
    [InlineData("x,")]
    public void InvalidDirection_ReportsOriginalRangeAndRecovers(string directions) {
        string source = "block\na<[\"Route\"]>(" + directions + ")\nlater[\"Later\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidDirection, diagnostic.Code);
        // Mermaid's lexer stops at the first character no direction rule takes, then reads on to the `)`.
        Assert.Contains(document.Text(diagnostic.Span).ToString(), directions, StringComparison.Ordinal);
        Assert.Contains("later", document.SourceText.ToString());
        bool recovered = false;
        foreach (BlockMention mention in document.Descendants<BlockMention>())
            recovered |= mention.Id.SequenceEqual("later");
        Assert.True(recovered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedArrow_RelationshipMeetsTheUnheadedBody(bool modern) {
        const string source = "block\ncolumns 2\na<[\"Review\"]>(up,left) b[\"Next\"]\na --> b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(BlockLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        int node = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "a").Index;
        int edge = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Edge).Index;
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
        SceneArea route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge && area.Line);
        Vector2 contact = new(bounds.Max.X, (bounds.Min.Y + bounds.Max.Y + 8) / 2);
        // The arrow's area is its outline, which ends at the body where a side has no head. The straight edge is clipped at the arrow's outline, so the contact is exact to rounding.
        Assert.InRange(route.Distance(contact, 0.1f), 0, 1e-3f);
    }

    [Theory]
    // Mermaid 13's text marks each side a mixed arrow names (block.md#18 `(x, down)`); the text refused it (UnsupportedAttribute).
    [InlineData("x, down", "◀▶▼")]
    [InlineData("up, left", "▲◀")]
    [InlineData("y, right", "▲▼▶")]
    public void Text_DrawsAHeadOnEachNamedSide(string directions, string heads) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("block\n  a<[\"Route\"]>(" + directions + ")");
        string text = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode);
        Assert.False(document.HasErrors);
        Assert.Contains("Route", text, StringComparison.Ordinal);
        foreach (char head in "▲▼◀▶")
            Assert.Equal(heads.Contains(head), text.Contains(head));
    }
}
