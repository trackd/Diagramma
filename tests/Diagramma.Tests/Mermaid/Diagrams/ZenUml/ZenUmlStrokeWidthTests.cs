using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlStrokeWidthTests {
    [Fact]
    public void WarmedGeometryReads_AllocateNothing() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":\"2.5px\"}}}%%\nzenuml\nApi");
        var options = new PixelLayoutOptions();
        void Read() {
            if (ZenUmlConfiguration.ZenUmlThemeGeometry(document, options).StrokeWidth != 2.5f)
                throw new InvalidOperationException("Unexpected source stroke width.");
        }
        Read();
        Assert.Equal(0, Allocations.Measure(Read, warmup: 256));
    }

    [Theory]
    [InlineData("Actor")]
    [InlineData("Boundary")]
    [InlineData("Control")]
    [InlineData("Entity")]
    public void ClassicFigureGlyph_RemainsVisibleWithoutACardBorder(string kind) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":0}}}%%\nzenuml\n@" + kind + " Client"));
        var root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(root.Descendants(), element => element.Name.LocalName is "circle" or "ellipse"
            && element.Attribute("stroke-width") is { } width && (float)width > 0);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.5", 0.5f)]
    [InlineData("2.5", 2.5f)]
    [InlineData("\"3px\"", 3)]
    public void ActorOutline_UsesTheAuthoredWidthIncludingZero(string value, float expected) {
        string source = "%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":" + value + "}}}%%\nzenuml\nApi";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            for (int retry = 0; retry < 2; retry++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
                var root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
                // The first outline is the frame around the drawing.
                XElement border = Assert.Single(root.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("stroke") is not null).Skip(1));
                Assert.Equal(expected, (float)border.Attribute("stroke-width")!);
                Assert.Empty(document.Diagnostics.ToArray());
                Assert.True(document.SourceText.SequenceEqual(source));
            }
        }
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10001")]
    [InlineData("\"NaN\"")]
    [InlineData("\"var(--line)\"")]
    public void InvalidWidth_WarnsAtTheOriginalScalarAndKeepsDefaults(string value) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":" + value + "}}}%%\nzenuml\nApi");
        for (int retry = 0; retry < 2; retry++) {
            (float? Radius, float? GlyphBand, float? StrokeWidth) geometry = ZenUmlConfiguration.ZenUmlThemeGeometry(document, new PixelLayoutOptions());
            Assert.Null(geometry.StrokeWidth);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal(value, document.Text(warning.Span).ToString());
        }
    }

    [Theory]
    [InlineData("zenumlActorRadius")]
    [InlineData("zenumlGlyphBand")]
    [InlineData("zenumlActorStrokeWidth")]
    public void NullGeometry_PreservesTheEarlierValue(string role) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("---\nconfig:\n  themeVariables:\n    " + role + ": 3\n---\n%%{init:{\"themeVariables\":{\"" + role + "\":null}}}%%\nzenuml\nApi");
        (float? Radius, float? GlyphBand, float? StrokeWidth) geometry = ZenUmlConfiguration.ZenUmlThemeGeometry(document, new PixelLayoutOptions());
        Assert.Equal(3, role switch {
            "zenumlActorRadius" => geometry.Radius,
            "zenumlGlyphBand" => geometry.GlyphBand,
            _ => geometry.StrokeWidth,
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CurrentHostContextAndSourceOptOut_ArePreserved() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":\"var(--line)\"}}}%%\nzenuml\nApi");
        foreach (float width in new[] { 0, 2.5f }) {
            var options = new LayoutSettings {
                ResolvedThemeVariables = new Dictionary<string, string> {
                    ["zenumlActorStrokeWidth"] = width == 0 ? "0" : "2.5px",
                }
            };
            Assert.Equal(width, ZenUmlConfiguration.ZenUmlThemeGeometry(document, options).StrokeWidth);
        }
        Assert.Null(ZenUmlConfiguration.ZenUmlThemeGeometry(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }).StrokeWidth);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ModernGlyphs_KeepTheirOwnStrokesWhenTheCardBorderChanges() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init:{\"themeVariables\":{\"zenumlActorStrokeWidth\":4}}}%%\nzenuml\n@Actor Client",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement[] strokes = root.Descendants().Where(element => element.Attribute("stroke-width") is not null).ToArray();
        Assert.Contains(strokes, element => element.Name.LocalName == "rect" && (float)element.Attribute("stroke-width")! == 4);
        Assert.Contains(strokes, element => element.Name.LocalName != "rect" && (float)element.Attribute("stroke-width")! == 1);
    }

    /// <summary>The lines as wide as 13.0.0's: every frame, card, lifeline, message and glyph is 1 px (layout/metrics.ts), and the icon in a fragment's tab 1.5 of its 24 units on 20 px.</summary>
    [Fact]
    public void Lines_AreAsWideAsMermaids() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\ntitle T\n@Actor A\nA->B: hi\nB.run() { if (x) { C.go() } }", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(["1", "1.25"], root.Descendants().Select(static element => (string?)element.Attribute("stroke-width")).OfType<string>().Distinct().Order(StringComparer.Ordinal));
    }
}
