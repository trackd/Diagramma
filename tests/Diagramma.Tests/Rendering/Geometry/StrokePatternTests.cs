using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using Diagramma.Tests.Imaging;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;

namespace Diagramma.Tests.Rendering.Geometry;

/// <summary>
/// CSS dash arrays (<c>stroke-dasharray</c>, <c>stroke-dashoffset</c>) as Mermaid 13.0.0 keeps them and a browser draws
/// them: the pattern, the parser, the scene, the SVG writer and the painter.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class StrokePatternTests {
    private static string Svg(string source, int scale = 1) =>
        SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions { Scale = scale });

    private static string Lengths(StrokePattern pattern) {
        var lengths = new float[pattern.Count];
        for (int i = 0; i < lengths.Length; i++)
            lengths[i] = pattern[i];
        return string.Join(' ', lengths.Select(static length => length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    // ----- the pattern

    [Fact]
    public void AnOddNumberOfLengthsIsRepeatedOnce() {
        var pattern = new StrokePattern([5, 3, 2]);
        Assert.Equal("5 3 2 5 3 2", Lengths(pattern));
        Assert.Equal(20, pattern.Period);
        Assert.False(pattern.IsSolid);
        Assert.Equal("4 4", Lengths(new StrokePattern([4])));
        Assert.Equal("6 2 1 2", Lengths(new StrokePattern([6, 2, 1, 2])));
    }

    [Fact]
    public void LengthsThatAddUpToNothingAreASolidLine() {
        Assert.True(new StrokePattern([0, 0, 0]).IsSolid);
        Assert.True(new StrokePattern(0, 0).IsSolid);
        Assert.True(default(StrokePattern).IsSolid);
        Assert.True(new StrokePattern([]).IsSolid);
        // A dash of no length with a gap is a line nobody sees, not a solid one.
        Assert.False(new StrokePattern(0, 4).IsSolid);
    }

    [Fact]
    public void PatternsCompareByTheirLengthsAndOffset() {
        StrokePattern pair = (6f, 2f);
        Assert.Equal(new StrokePattern(6, 2), pair);
        Assert.Equal(new StrokePattern([6, 2, 1, 2]), new StrokePattern([6, 2, 1, 2]));
        Assert.Equal(new StrokePattern([6, 2, 1, 2]).GetHashCode(), new StrokePattern([6, 2, 1, 2]).GetHashCode());
        Assert.NotEqual(new StrokePattern([6, 2, 1, 2]), new StrokePattern([6, 2, 1, 2], offset: 3));
        Assert.NotEqual(new StrokePattern(6, 2), new StrokePattern([6, 2, 6, 2]));
        Assert.True(new StrokePattern([1, 2, 3]) == new StrokePattern([1, 2, 3, 1, 2, 3]));
        Assert.Equal("6 2 1 2 @3", new StrokePattern([6, 2, 1, 2], 3).ToString());
    }

    [Fact]
    public void APatternIsValidWhenNoLengthIsNegativeOrNotANumber() {
        Assert.True(new StrokePattern([6, 2, 1]).IsValid);
        Assert.False(new StrokePattern([6, -2, 1]).IsValid);
        Assert.False(new StrokePattern(float.NaN, 2).IsValid);
        Assert.False(new StrokePattern(2, 2, float.PositiveInfinity).IsValid);
    }

    [Fact]
    public void ScalingAViewOfASceneScalesEveryLengthAndTheOffset() {
        StrokePattern pattern = new StrokePattern([6, 2, 1, 2], 3).Scaled(2);
        Assert.Equal("12 4 2 4", Lengths(pattern));
        Assert.Equal(6, pattern.Offset);
        Assert.Equal(new StrokePattern(8, 6, 2), new StrokePattern(4, 3, 1).Scaled(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StrokePattern([1, 2, 3, 4])[4]);
    }

    // ----- the parser (core/src/svg/declarations.ts `dash`, style.ts RE_LENGTH)

    [Theory]
    [InlineData("4 2", "4 2")]
    [InlineData("4,2", "4 2")]
    [InlineData(" 4 ,  2 ", "4 2")]
    [InlineData("5", "5 5")]
    [InlineData("10 4 2 4", "10 4 2 4")]
    [InlineData("9 3 3", "9 3 3 9 3 3")]
    [InlineData("4px 2PX 1", "4 2 1 4 2 1")]
    [InlineData("6pt 3pt", "8 4")]
    [InlineData("1in", "96 96")]
    [InlineData("1pc 2.54cm 25.4mm", "16 96 96 16 96 96")]
    // A browser computes em on a shape at 13.0.0's 14 px, ex and ch at half that, and rem at the page's 16 px.
    [InlineData("1em 0.5em", "14 7")]
    [InlineData("2ex 1ch 1rem", "14 7 16 14 7 16")]
    public void DashArraysAreReadAsABrowserComputesThem(string value, string expected) {
        Assert.True(StyleRegistry.Dash(value, out StrokePattern pattern));
        Assert.Equal(expected, Lengths(pattern));
        Assert.False(pattern.IsSolid);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("NONE")]
    [InlineData("0")]
    [InlineData("0 0 0")]
    // 13.0.0 writes a negative length, which no browser draws as a pattern: the line is solid.
    [InlineData("-5 5")]
    [InlineData("5 3 -1")]
    public void SolidValuesAreReadAsASolidLine(string value) {
        Assert.True(StyleRegistry.Dash(value, out StrokePattern pattern));
        Assert.True(pattern.IsSolid);
    }

    [Theory]
    // 13.0.0 drops a value that is no length list, one of more than 32 lengths, and a backslash outside a flowchart classDef.
    [InlineData("")]
    [InlineData("dashed")]
    [InlineData("4 two")]
    [InlineData("9\\,3")]
    [InlineData("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23 24 25 26 27 28 29 30 31 32 33")]
    public void ValuesNotDrawnAreRejected(string value) => Assert.False(StyleRegistry.Dash(value, out _));

    [Fact]
    public void AFlowchartClassDefKeepsAnEscapedCommaAsAComma() {
        Assert.True(StyleRegistry.Dash("9\\,3\\,1", out StrokePattern pattern, escapedCommas: true));
        Assert.Equal("9 3 1 9 3 1", Lengths(pattern));
        Assert.True(StyleRegistry.Dash("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23 24 25 26 27 28 29 30 31 32", out pattern));
        Assert.Equal(32, pattern.Count);
    }

    [Theory]
    [InlineData("6", 6)]
    [InlineData("-6px", -6)]
    [InlineData("0.5em", 7)]
    [InlineData("3pt", 4)]
    public void DashOffsetsAreLengths(string value, float expected) {
        Assert.True(StyleRegistry.DashLength(value, out float offset));
        Assert.Equal(expected, offset, 4);
    }

    // ----- per diagram type: the scene and the SVG

    [Theory]
    [InlineData("flowchart LR\nA --> B\nstyle A stroke-dasharray:10 4 2 4", "10 4 2 4")]
    [InlineData("flowchart LR\nA --> B\nclassDef c stroke-dasharray:9\\,3\\,1\nclass A c", "9 3 1 9 3 1")]
    [InlineData("flowchart LR\nA --> B\nlinkStyle 0 stroke-dasharray:9 3 3", "9 3 3 9 3 3")]
    [InlineData("flowchart LR\nsubgraph G [Group]\nA\nend\nstyle G stroke-dasharray:8 2 2 2", "8 2 2 2")]
    [InlineData("swimlane-beta LR\nA --> B\nlinkStyle 0 stroke-dasharray:6 2 1", "6 2 1 6 2 1")]
    [InlineData("stateDiagram-v2\nA --> B\nclassDef dd stroke-dasharray:10 3 2 3\nclass A dd", "10 3 2 3")]
    [InlineData("classDiagram\nA --> B\nstyle A stroke-dasharray:10 3 2 3", "10 3 2 3")]
    [InlineData("block\na b\nstyle a stroke-dasharray:10 3 2 3", "10 3 2 3")]
    [InlineData("treemap-beta\n\"Budget\":::dd\n  \"Build\": 6:::dd\n  \"Test\": 3\nclassDef dd stroke:#c00,stroke-dasharray:10 3 2 3;", "10 3 2 3")]
    [InlineData("usecase-beta\nactor Customer\nsystemBoundary Shop\nBrowse(\"Browse\")\nend\nCustomer --> Browse\nstyle Browse stroke-dasharray:10 3 2 3", "10 3 2 3")]
    public void TypesThatReadADashArrayDrawItWhole(string source, string expected) {
        Assert.Contains($"stroke-dasharray=\"{expected}\"", Svg(source));
        PixelScene scene = MermaidDiagram.Arrange(source);
        string scaled = string.Join(' ', expected.Split(' ').Select(static length => (float.Parse(length, System.Globalization.CultureInfo.InvariantCulture) * 2).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Contains($"stroke-dasharray=\"{scaled}\"", SvgEncoder.EncodeToString(scene, new RasterOptions { Scale = 2 }));
    }

    [Theory]
    // Deliberate: Mermaid 13's entity and requirement parsers drop the blanks in a style, so there "10 3 2 3" is one length, 10323.
    [InlineData("erDiagram\nA ||--o{ B : has\nstyle A stroke-dasharray:10 3 2 3")]
    [InlineData("requirementDiagram\nrequirement r1 {\nid: 1\n}\nstyle r1 stroke-dasharray:10 3 2 3")]
    public void EntityAndRequirementStylesKeepTheirLengthsApart(string source) =>
        Assert.Contains("stroke-dasharray=\"10 3 2 3\"", Svg(source));

    [Fact]
    public void UsecaseActorsDashEveryPartOfTheFigure() {
        string svg = Svg("usecase-beta\nactor Customer\nsystemBoundary Shop\nBrowse(\"Browse\")\nend\nCustomer --> Browse\nclassDef dd stroke-dasharray:6 2 2\nclass Customer dd");
        // The head and the four lines.
        Assert.Equal(5, svg.Split("stroke-dasharray=\"6 2 2 6 2 2\"").Length - 1);
    }

    [Fact]
    public void ALongerPatternIsKeptBesideThePointsAndAPairOnTheCommand() {
        var builder = new PixelSceneBuilder();
        builder.StrokeLine(new(0, 0), new(100, 0), 0x112233, 2, new StrokePattern(6, 2));
        builder.StrokeLine(new(0, 10), new(100, 10), 0x112233, 2, new StrokePattern([6, 2, 1]));
        builder.StrokeLine(new(0, 20), new(100, 20), 0x112233, 2, new StrokePattern(6, 2, 3));
        builder.StrokeLine(new(0, 30), new(100, 30), 0x112233, 2, new StrokePattern([0, 0, 0]));
        PixelCommand[] commands = [.. builder.Commands];
        Assert.Equal((6f, 2f), commands[0].Pattern);
        Assert.Null(commands[0].DashList);
        Assert.Null(commands[1].Pattern);
        Assert.Equal((0, 6), commands[1].DashList);
        Assert.Equal((7, 2), commands[2].DashList);
        Assert.False(commands[3].Dotted);
        Assert.Null(commands[3].Pattern);
        Assert.Null(commands[3].DashList);
        // Each list is its offset and then its lengths.
        Assert.Equal([0, 6, 2, 1, 6, 2, 1, 3, 6, 2], builder.Dashes.Span.ToArray());
        PixelScene scene = builder.Build(100, 40);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions { Scale = 2 });
        Assert.Contains("stroke-dasharray=\"12 4\"", svg);
        Assert.Contains("stroke-dasharray=\"12 4 2 12 4 2\"", svg);
        Assert.Contains("stroke-dasharray=\"12 4\" stroke-dashoffset=\"6\"", svg);
    }

    [Fact]
    public void AnIncludedSceneKeepsItsLongerPatterns() {
        var inner = new PixelSceneBuilder();
        inner.StrokeLine(new(0, 0), new(50, 0), 0x112233, 2, new StrokePattern([5, 1, 2]));
        var outer = new PixelSceneBuilder();
        outer.StrokeLine(new(0, 0), new(50, 0), 0x112233, 2, new StrokePattern([4, 1, 1, 1]));
        outer.Include(inner, new Vector2(0, 20));
        Assert.Equal((5, 6), outer.Commands[1].DashList);
        string svg = SvgEncoder.EncodeToString(outer.Build(60, 30), new RasterOptions());
        Assert.Contains("stroke-dasharray=\"4 1 1 1\"", svg);
        Assert.Contains("stroke-dasharray=\"5 1 2 5 1 2\"", svg);
    }

    [Fact]
    public void TheSvgWritesTheOffsetOfALinkStyle() {
        string svg = Svg("flowchart LR\nA --> B\nA --> C\nlinkStyle 0 stroke-dasharray:12 6\nlinkStyle 1 stroke-dasharray:12 6,stroke-dashoffset:6\nstyle A stroke-dasharray:10 5,stroke-dashoffset:5");
        Assert.Contains("stroke-dasharray=\"12 6\" stroke-dashoffset=\"6\"", svg);
        Assert.Contains("stroke-dasharray=\"10 5\" stroke-dashoffset=\"5\"", svg);
        Assert.Equal(2, svg.Split("stroke-dashoffset=").Length - 1);
    }

    [Fact]
    public void AClassOffsetMovesAStyleDash() {
        string svg = Svg("flowchart LR\nA --> B\nclassDef c stroke-dashoffset:4\nclass A c\nstyle A stroke-dasharray:6 3 1");
        Assert.Contains("stroke-dasharray=\"6 3 1 6 3 1\" stroke-dashoffset=\"4\"", svg);
    }

    // ----- the painter (PNG and terminal images)

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ThePainterDrawsEveryDashAndGapOfALongerPattern(int scale) {
        // 6 on, 2 off, 2 on, 2 off: ink at 0-6 and 8-10, none at 6-8 and 10-12, then again from 12.
        var builder = new PixelSceneBuilder();
        builder.StrokeLine(new(10, 10), new(110, 10), 0x000000, 2, new StrokePattern([6, 2, 2, 2]));
        var raster = new RgbaRaster();
        builder.Build(120, 20).Rasterize(raster, new RasterOptions { Scale = scale });
        bool Inked(float along) => Dark(raster, (int)((10 + along) * scale), 10 * scale);
        foreach (float dash in new[] { 1f, 3, 5, 9, 13, 15, 21 })
            Assert.True(Inked(dash), $"dash at {dash}");
        foreach (float gap in new[] { 7f, 11, 19, 23 })
            Assert.False(Inked(gap), $"gap at {gap}");
    }

    [Fact]
    public void ThePainterStartsThePatternAtItsOffset() {
        // 6 on, 6 off from 3 into it: ink at 0-3, none at 3-9, ink at 9-15.
        var builder = new PixelSceneBuilder();
        builder.StrokeLine(new(10, 10), new(110, 10), 0x000000, 2, new StrokePattern(6, 6, 3));
        var raster = new RgbaRaster();
        builder.Build(120, 20).Rasterize(raster);
        Assert.True(Dark(raster, 11, 10));
        Assert.False(Dark(raster, 16, 10));
        Assert.True(Dark(raster, 22, 10));
        Assert.False(Dark(raster, 28, 10));
    }

    [Fact]
    public void ThePainterDrawsAZeroGapAsOneDash() {
        var builder = new PixelSceneBuilder();
        builder.StrokeLine(new(10, 10), new(110, 10), 0x000000, 2, new StrokePattern([4, 0, 4, 4]));
        var raster = new RgbaRaster();
        builder.Build(120, 20).Rasterize(raster);
        // The two dashes meet at 4 with no seam between them.
        Assert.Equal(255, ImagingSamples.Alpha(raster, 14, 10));
        Assert.False(Dark(raster, 20, 10));
    }

    // SVG 2, 8.9: a percentage is of the diagonal over the root of 2. The viewport's units take the drawing as the viewport.
    [Theory]
    [InlineData("10%", 0f, new[] { 40f })]
    [InlineData("5vw", 0f, new[] { 28f })]
    [InlineData("5VH", 0f, new[] { 4f })]
    [InlineData("10% 5vw 3 1", -10f, new[] { 40f, 28f, 3f, 1f })]
    public void ARelativeLengthIsOfTheDrawingsSize(string value, float offset, float[] expected) {
        PixelScene scene = MermaidDiagram.Arrange($"flowchart LR\nA --> B\nlinkStyle 0 stroke-dasharray:{value},stroke-dashoffset:{(offset == 0 ? "0" : "-2.5%")}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        // The expected lengths are for a drawing of 560 x 80, scaled to what this one is.
        string[] box = svg.Split("viewBox=\"")[1].Split('"')[0].Split(' ');
        float width = float.Parse(box[2], CultureInfo.InvariantCulture), height = float.Parse(box[3], CultureInfo.InvariantCulture);
        float across = width / 560, down = height / 80, both = MathF.Sqrt(((width * width) + (height * height)) / 2) / 400;
        string[] drawn = svg.Split("stroke-dasharray=\"")[1].Split('"')[0].Split(' ');
        string[] written = value.Split(' ');
        for (int i = 0; i < expected.Length; i++) {
            string unit = written[i].TrimStart("0123456789".ToCharArray()).ToLowerInvariant();
            Assert.Equal(expected[i] * (unit switch { "%" => both, "vw" => across, "vh" => down, _ => 1 }), float.Parse(drawn[i], CultureInfo.InvariantCulture), 0.06f); // The view box is whole pixels.
        }
        if (offset != 0)
            Assert.Equal(offset * both, float.Parse(svg.Split("stroke-dashoffset=\"")[1].Split('"')[0], CultureInfo.InvariantCulture), 0.06f); // The view box is whole pixels.
    }

    [Fact]
    public void AnOffsetAloneMovesOnlyALineWithDashesOfItsOwn() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("flowchart LR\nA -.-> B --> C\nstyle A stroke-dashoffset:4\nlinkStyle 0,1 stroke-dashoffset:4", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Single(svg.Split("stroke-dasharray=\"2 2\" stroke-dashoffset=\"4\"")[1..]);
        Assert.Single(svg.Split("stroke-dasharray")[1..]);
    }

    private static bool Dark(RgbaRaster raster, int x, int y) => ImagingSamples.Alpha(raster, x, y) > 128;
}
