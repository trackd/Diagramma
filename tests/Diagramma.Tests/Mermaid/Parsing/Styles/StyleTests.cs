using Diagramma.Mermaid;
using System.Globalization;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

public sealed class StyleTests {
    [Fact]
    public void Styles_CombineDefaultsClassesInlineClassesAndDirectOverrides() {
        const string source = "flowchart TD\nA[Styled]:::hot --> B[Other]\nclassDef default stroke:#333\nclassDef hot fill:rgb(10,20,30),color:white,font-weight:bold\nclassDef extra font-style:italic\nclass A extra\nstyle A fill:#123,stroke-width:2px";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        SceneShape a = scene.Shapes.ToArray().Single(shape => shape.Id == "A");
        Assert.Equal(0x112233, a.Style.Fill.Rgb);
        Assert.Equal(0x333333, a.Style.Stroke.Rgb);
        Assert.Equal(0xffffff, a.Style.Color.Rgb);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic, a.Style.Decoration);
        Assert.Equal((byte)2, a.Style.StrokeWidth);
        SceneLabel label = scene.Labels.ToArray().Single(item => item.Text == "Styled");
        TextStyle style = scene.CellStyle(label.X, label.Y, TextStyle.Plain);
        Assert.Equal(0xffffff, style.Foreground.Rgb);
        Assert.Equal(0x112233, style.Background.Rgb);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic, style.Decoration);
        TextStyle border = scene.CellStyle(a.X, a.Y, TextStyle.Plain);
        Assert.Equal(0x333333, border.Foreground.Rgb);
        Assert.True(border.Decoration.HasFlag(LabelDecoration.Bold));
        Assert.Equal(-1, scene.Shapes.ToArray().Single(shape => shape.Id == "B").Style.Fill.Rgb);
    }

    [Fact]
    public void StyledRaster_PreservesFillStrokePaletteAndTransparentCurvedCorners() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA((Circle))\nstyle A fill:#369,stroke:#f00,color:#fff")!;
        Assert.NotNull(scene);
        Raster raster = scene.Rasterize(4, 8);
        SceneShape shape = scene.Shapes.Span[0];
        Assert.Contains(0x336699, raster.Palette.ToArray());
        Assert.Contains(0xff0000, raster.Palette.ToArray());
        int x = (shape.X * 4) + 2;
        int y = (shape.Y * 8) + 4;
        Assert.Equal(0, raster.Pixels.Span[(y * raster.Width) + x]);
        Assert.Contains(raster.Pixels.ToArray(), pixel => pixel > 1 && raster.Palette.Span[pixel] == 0x336699);
        Assert.Contains(raster.Pixels.ToArray(), pixel => pixel > 1 && raster.Palette.Span[pixel] == 0xff0000);
        SceneLabel label = scene.Labels.Span[0];
        for (int row = label.Y * 8; row < (label.Y + 1) * 8; row++) {
            for (int column = label.X * 4; column < (label.X + TerminalCells.Measure(label.Text)) * 4; column++)
                Assert.Equal(0, raster.Pixels.Span[(row * raster.Width) + column]);
        }
        TextStyle corner = scene.CellStyle(shape.X, shape.Y, TextStyle.Plain);
        Assert.Equal(-1, corner.Background.Rgb);
    }

    [Theory]
    [InlineData("fill:rgb(256,0)")]
    [InlineData("fill:#ggg")]
    [InlineData("stroke-width:5%")]
    [InlineData("filter:url(remote)")]
    [InlineData("font-size:120px")]
    [InlineData("stroke-dasharray:5 5")]
    public void UnsupportedOrInvalidCss_IsDroppedFromTheDrawingWithAWarning(string css) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA\nstyle A " + css);
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.AsciiDropped);
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B\nclassDef hot fill:#f00\nclass A hot")]
    [InlineData("classDiagram\nA --> B\nclassDef hot fill:#f00\ncssClass A hot")]
    [InlineData("erDiagram\nA ||--|| B : has\nclassDef hot fill:#f00\nclass A hot")]
    public void SharedStyles_ApplyAcrossGraphDiagramFamilies(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(0xff0000, scene.Shapes.ToArray().Single(shape => shape.Id == "A").Style.Fill.Rgb);
    }

    [Fact]
    public void IndexedSixel_RoundTripsEveryPaletteIndexAndWritesWithoutWarmAllocations() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA[One] --> B[Two]\nstyle A fill:#f00,stroke:#00f\nstyle B fill:#0f0,stroke:#333")!;
        Assert.NotNull(scene);
        Raster raster = scene.Rasterize(4, 8);
        string sixel = raster.ToSixel();
        Assert.Equal(raster.Pixels.ToArray(), Decode(sixel, raster.Width, raster.Height));
        using var writer = new TextBufferWriter(sixel.Length + 100);
        long bytes = Allocations.Measure(() => {
            writer.Clear();
            SixelRenderer.WriteSixel(raster, writer);
        });
        Assert.Equal(0, bytes);
        Assert.Equal(sixel, writer.WrittenSpan.ToString());
    }

    [Theory]
    [InlineData("pie\n\"A\": 3\n\"B\": 1")]
    [InlineData("treemap-beta\n\"A\": 3\n\"B\": 1")]
    [InlineData("sankey-beta\nSource,A,6\nSource,B,3")]
    [InlineData("radar-beta\naxis A,B,C\ncurve a{1,2,3}")]
    [InlineData("xychart\nx-axis [A,B,C]\nbar [2,5,8]\nline [3,4,9]")]
    [InlineData("gantt\nTask: 2026-11-20, 2d")]
    [InlineData("sequenceDiagram\nA->>B: Read\nB-->>A: Result")]
    [InlineData("flowchart TD\nsubgraph G [Group]\nA --> B\nend\nB --> C")]
    public void PreparedFamilySixel_WritesToReusedBufferWithoutAllocating(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Raster raster = scene.Rasterize(4, 8);
        string expected = raster.ToSixel();
        using var writer = new TextBufferWriter(expected.Length + 100);
        long bytes = Allocations.Measure(() => {
            writer.Clear();
            SixelRenderer.WriteSixel(raster, writer);
        });
        Assert.Equal(0, bytes);
        Assert.True(writer.WrittenSpan.SequenceEqual(expected));
        Assert.Equal(raster.Pixels.ToArray(), Decode(expected, raster.Width, raster.Height));
    }

    /// <summary>
    /// Index just past the <c>"Pan;Pad;Ph;Pv</c> raster attributes. Registers are defined lazily,
    /// so graphics new lines for leading blank bands can precede the first '#'.
    /// </summary>
    internal static int SkipRasterAttributes(string value) {
        int index = value.IndexOf('"', StringComparison.Ordinal) + 1;
        Assert.True(index > 0, "Missing raster attributes.");
        while (index < value.Length && (char.IsAsciiDigit(value[index]) || value[index] == ';'))
            index++;
        return index;
    }

    internal static byte[] Decode(string value, int width, int height) {
        byte[] result = new byte[width * height];
        int index = SkipRasterAttributes(value);
        int x = 0;
        int y = 0;
        byte color = 0;
        while (index < value.Length - 2) {
            char command = value[index++];
            if (command == '#') {
                int start = index;
                while (char.IsAsciiDigit(value[index]))
                    index++;
                color = byte.Parse(value.AsSpan(start, index - start), CultureInfo.InvariantCulture);
                if (value[index] == ';') {
                    while (index < value.Length && (char.IsAsciiDigit(value[index]) || value[index] == ';'))
                        index++;
                }
                continue;
            }
            if (command == '-') {
                y += 6;
                x = 0;
                continue;
            }
            if (command == '$') {
                x = 0;
                continue;
            }
            int repeat = 1;
            if (command == '!') {
                int start = index;
                while (char.IsAsciiDigit(value[index]))
                    index++;
                repeat = int.Parse(value.AsSpan(start, index - start), CultureInfo.InvariantCulture);
                command = value[index++];
            }
            Assert.InRange(command, '?', '~');
            for (int column = 0; column < repeat; column++, x++) {
                Assert.InRange(x, 0, width - 1);
                for (int bit = 0; bit < 6; bit++) {
                    if (((command - '?') & (1 << bit)) == 0)
                        continue;
                    Assert.InRange(y + bit, 0, height - 1);
                    result[((y + bit) * width) + x] = color;
                }
            }
        }
        return result;
    }
}
