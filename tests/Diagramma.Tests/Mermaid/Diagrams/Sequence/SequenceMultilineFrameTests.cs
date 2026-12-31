using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceMultilineFrameTests {
    private const string Source = "sequenceDiagram\nparticipant A\nparticipant B\nloop outer first<br/>outer last\nopt inner first<br/>inner last\nA->>B: Read\nend\nend\nA->>B: Complete";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MultilineFrameHeadings_StayInsideTheirFramesAndClearNestedText(bool modern, bool configured) {
        string source = configured ? "%%{init: {\"sequence\":{\"boxTextMargin\":7,\"labelBoxHeight\":25}}}%%\n" + Source : Source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size, out SequencePixelLayout? chart));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel[] headings = drawing.Labels.Where(label => label.Value.Contains("first", StringComparison.Ordinal) || label.Value.Contains("last", StringComparison.Ordinal)).ToArray();
        Assert.Equal(4, headings.Length);
        for (int index = 0; index < headings.Length; index++) {
            GeometryLabel label = headings[index];
            SequencePixelLayout.Frame frame = chart.Frames[label.Value.Contains("outer", StringComparison.Ordinal) ? 0 : 1];
            Assert.True(label.Y - (label.LineHeight / 2) >= frame.Top - 0.01f);
            Assert.True(label.Y + (label.LineHeight / 2) <= frame.Bottom + 0.01f);
            for (int other = index + 1; other < headings.Length; other++)
                Assert.True(MathF.Abs(label.Y - headings[other].Y) >= MathF.Min(label.LineHeight, headings[other].LineHeight) - 0.01f);
        }
        GeometryLabel read = Assert.Single(drawing.Labels, label => label.Value == "Read");
        Assert.True(read.Y - (read.LineHeight / 2) >= headings.Max(label => label.Y + (label.LineHeight / 2)));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.SourceSpan is { } span && source.AsSpan(span.Start, span.Length).StartsWith("loop "));
        Assert.Contains("outer first", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
    }
}
