using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Parsing.Styles;
using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Rendering.Scenes;

public sealed class SceneTests {
    private const string Flowchart = "flowchart TD\nA[Start] --> B{Ready?}\nB -->|yes| C(Run)\nB -.->|no| D[Stop]";

    /// <summary>
    /// A comb whose teeth cross one row twice each, with the two sides. 100 teeth fit the 256 crossings a row's scratch
    /// holds; 200 do not, and are filled by the same rule.
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(127)]
    [InlineData(200)]
    [InlineData(700)]
    public void ScenePath_FillsARowWithAnyNumberOfCrossings(int teeth) {
        var points = new ScenePoint[(teeth * 2) + 3];
        for (int tooth = 0; tooth < teeth; tooth++) {
            points[tooth * 2] = new(tooth, 0.25);
            points[(tooth * 2) + 1] = new(tooth + 0.5, 2.75);
        }
        points[teeth * 2] = new(teeth, 0.25);
        points[(teeth * 2) + 1] = new(teeth, 3.5);
        points[(teeth * 2) + 2] = new(0, 3.5);
        var path = new ScenePath(points, new SceneStyle { Fill = TextColor.FromRgb(0x336699) }, true);

        for (int tooth = 1; tooth < teeth; tooth++) {
            Assert.True(path.Contains(tooth + 0.05, 1), $"at tooth {tooth}");
            Assert.False(path.Contains(tooth + 0.5, 1), $"between teeth at {tooth}");
        }

        var scene = new TextScene(teeth + 1, 4, string.Empty, string.Empty, [], [], [], [], [], paths: new[] { path });
        var raster = new Raster();
        scene.Rasterize(4, 4, raster);
        ReadOnlySpan<byte> row = raster.Pixels.Span.Slice(4 * raster.Width, raster.Width);
        for (int tooth = 1; tooth < teeth; tooth++) {
            Assert.NotEqual(0, row[tooth * 4]);
            Assert.Equal(0, row[(tooth * 4) + 2]);
        }

        // Half a cell along, the teeth are on the cell centers of row 1.
        ScenePath shifted = path with { OffsetX = 0.5 };
        var styles = new TextStyle[teeth + 1];
        shifted.StyleRow(1, styles);
        var slots = new CellCanvas.CellSlot[(teeth + 1) * 4];
        shifted.PaintCells(slots, teeth + 1, 4);
        for (int tooth = 1; tooth < teeth; tooth++) {
            Assert.Equal('█', slots[teeth + 1 + tooth].Glyph);
            Assert.NotEqual(default, styles[tooth]);
        }
    }

    /// <summary>
    /// A text drawing's rounded corners (a railroad terminal and its track's turns, <c>╭╮╰╯</c>) are stroked for the cell rasters as
    /// a square corner is: both lines run into the corner's cell, so a raster draws no gap where the track turns.
    /// </summary>
    [Fact]
    public void RoundedCorners_JoinTheirLinesInTheStrokes() {
        TextScene scene = MermaidDiagram.ArrangeText("railroad-ebnf-beta\nrule = \"a\", [ b ] ;", new TextLayoutOptions { Width = 160 });
        string[] rows = scene.ToText().Split('\n');
        SceneStroke[] strokes = scene.Strokes.ToArray();
        int corners = 0;
        for (int y = 0; y < rows.Length; y++) {
            for (int x = 0; x < rows[y].Length; x++) {
                if (rows[y][x] is not ('╭' or '╮' or '╰' or '╯'))
                    continue;
                corners++;
                Assert.Contains(strokes, stroke => stroke.Y1 == y && stroke.Y2 == y && (stroke.X1 == x || stroke.X2 == x) && stroke.X1 != stroke.X2);
                Assert.Contains(strokes, stroke => stroke.X1 == x && stroke.X2 == x && (stroke.Y1 == y || stroke.Y2 == y) && stroke.Y1 != stroke.Y2);
            }
        }
        Assert.Equal(6, corners);
    }

    [Fact]
    public void Sixel_EncodesKnownRunsEmptyFramesAndSkippedBands() {
        byte[] pixels = new byte[12 * 13];
        Array.Fill(pixels, (byte)1, 0, 12);
        pixels[^1] = 1;
        string encoded = new Raster(12, 13, pixels).ToSixel();
        Assert.Contains("!12@", encoded);
        Assert.Equal(pixels, Decode(encoded, 12, 13));
        var empty = new Raster(3, 7, new byte[21]);
        Assert.Equal(empty.Pixels.ToArray(), Decode(empty.ToSixel(), 3, 7));
    }

    [Fact]
    public void ParseMermaid_RetainsGeometryAndNativeUnicodeLabels() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("flowchart LR\nA[\"漢字 é 👩‍💻\"] --> B(Done)"));
        Assert.Equal(2, scene.Shapes.Length);
        Assert.Equal("A", scene.Shapes.Span[0].Id);
        Assert.Equal("B", scene.Shapes.Span[1].Id);
        Link link = Assert.Single(scene.Links.ToArray());
        Assert.Equal(0, link.From);
        Assert.Equal(1, link.To);
        Assert.True(link.Directed);
        Assert.False(link.Dotted);
        Assert.InRange(link.FirstStroke + link.StrokeCount, 1, scene.Strokes.Length);
        Assert.Single(scene.Arrows.ToArray());
        Assert.NotEmpty(scene.Strokes.ToArray());
        Assert.Contains(scene.Labels.ToArray(), label => label.Text.Contains("漢字 é 👩‍💻", StringComparison.Ordinal));
        Assert.Contains("flowchart LR", scene.Source);
        Assert.Contains("漢字 é 👩‍💻", scene.ToText());
        Assert.False(MermaidDiagram.TryArrangeText("unknownDiagram\nAlice->>Bob: hello", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.ArrangeText(Flowchart, new TextLayoutOptions { Width = 7 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.TryArrangeText(Flowchart, out _, new TextLayoutOptions { Width = 7 }));
    }

    [Fact]
    public void Parse_ThrowsWithTheFirstError_WhereTryParseReturnsFalse() {
        Assert.True(MermaidDiagram.TryArrangeText(Flowchart, out TextScene? scene));
        Assert.Equal(scene.ToText(), MermaidDiagram.ArrangeText(Flowchart).ToText());

        const string Invalid = "pie\n\"A\": x";
        Assert.False(MermaidDiagram.TryArrangeText(Invalid, out scene));
        Assert.Null(scene);
        using var context = new MermaidParserContext();
        Diagnostic error = context.ParseReused(Invalid).Diagnostics.ToArray().First(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        MermaidException format = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(Invalid));
        Assert.Equal("SYNTAX", format.Code);
        Assert.Equal(error, format.Diagnostics.Span[0]);
        Assert.Equal(DiagnosticFormatter.Format(Invalid, error), format.Message);

        string large = "flowchart TD\nA --> B\n%% " + new string('x', Diagramma.Mermaid.Parsing.SceneParser.MaxCellSourceLength);
        MermaidException limit = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(large));
        Assert.Equal(DiagnosticCode.SourceTooLarge, limit.Diagnostics.Span[0].Code);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 5)]
    [InlineData(8, 16)]
    public void Sixel_DecodesToTheExactRasterIncludingPartialBands(int cellWidth, int cellHeight) {
        TextScene scene = MermaidDiagram.ArrangeText(Flowchart)!;
        Raster raster = scene.Rasterize(cellWidth, cellHeight);
        Assert.Equal(scene.Width * cellWidth, raster.Width);
        Assert.Equal(scene.Height * cellHeight, raster.Height);
        string encoded = raster.ToSixel(0xff0000);
        Assert.Contains("#1;2;100;0;0", encoded);
        Assert.Contains((byte)1, raster.Pixels.ToArray());
        Assert.Equal(raster.Pixels.ToArray(), Decode(encoded, raster.Width, raster.Height));
        // Native text cells must remain unpainted; no bitmap font or image codec is involved.
        foreach (SceneLabel label in scene.Labels.Span) {
            for (int row = label.Y * cellHeight; row < (label.Y + 1) * cellHeight; row++) {
                int length = TerminalCells.Measure(label.Text) * cellWidth;
                Assert.All(raster.Pixels.Slice((row * raster.Width) + (label.X * cellWidth), length).ToArray(), pixel => Assert.Equal(0, pixel));
            }
        }
    }

    [Fact]
    public void Sixel_RejectsInvalidMetricsAndBoundsAllocation() {
        TextScene scene = MermaidDiagram.ArrangeText(Flowchart)!;
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(10, 257));
        TextScene large = MermaidDiagram.ArrangeText("flowchart TD\nA[Long node label] --> B --> C --> D --> E --> F --> G --> H")!;
        Assert.Throws<MermaidException>(() => large.Rasterize(128, 256));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Rasterize(2, 2).ToSixel(-1));
    }

    [Fact]
    public void Raster_DecisionOutlineLeavesRoomForNativeLabels() {
        TextScene scene = MermaidDiagram.ArrangeText(Flowchart)!;
        SceneShape decision = Assert.Single(scene.Shapes.ToArray(), shape => shape.Kind == ShapeKind.Decision);
        Raster raster = scene.Rasterize(10, 20);
        int left = (decision.X * 10) + 5;
        int right = ((decision.X + decision.Width - 1) * 10) + 5;
        int top = (decision.Y * 20) + 10;
        int bottom = ((decision.Y + decision.Height - 1) * 20) + 10;
        // A quarter of the way down the outline's upper left side, clear of the label's row: a flowchart's decision is three cells
        // high, as Mermaid 13's text-form box is, so its label's row crosses the outline's middle; the line steps a pixel either way.
        int cx = (left + right) / 2, cy = (top + bottom) / 2;
        int x = cx - ((cx - left) / 4);
        int y = top + ((cy - top) / 4);
        Assert.Contains((byte)1, new[] { raster.Pixels.Span[((y - 1) * raster.Width) + x], raster.Pixels.Span[(y * raster.Width) + x], raster.Pixels.Span[((y + 1) * raster.Width) + x] });
    }


    private static byte[] Decode(string encoded, int width, int height) {
        Assert.StartsWith("\x1bP0;1q", encoded);
        Assert.EndsWith("\x1b\\", encoded);
        byte[] pixels = new byte[width * height];
        int index = StyleTests.SkipRasterAttributes(encoded);
        int x = 0;
        int y = 0;
        while (index < encoded.Length - 2) {
            char command = encoded[index++];
            if (command == '#') {
                while (index < encoded.Length && (char.IsAsciiDigit(encoded[index]) || encoded[index] == ';'))
                    index++;
            }
            else if (command == '-') {
                y += 6;
                x = 0;
            }
            else if (command == '$') {
                x = 0;
            }
            else {
                int repeat = 1;
                if (command == '!') {
                    int start = index;
                    while (char.IsAsciiDigit(encoded[index]))
                        index++;
                    repeat = int.Parse(encoded.AsSpan(start, index - start), CultureInfo.InvariantCulture);
                    command = encoded[index++];
                }
                Assert.InRange(command, '?', '~');
                int mask = command - '?';
                for (int column = 0; column < repeat; column++, x++) {
                    Assert.InRange(x, 0, width - 1);
                    for (int bit = 0; bit < 6; bit++) {
                        if ((mask & (1 << bit)) != 0) {
                            Assert.InRange(y + bit, 0, height - 1);
                            pixels[((y + bit) * width) + x] = 1;
                        }
                    }
                }
            }
        }
        return pixels;
    }
}
