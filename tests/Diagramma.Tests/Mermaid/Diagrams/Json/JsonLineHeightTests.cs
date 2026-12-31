using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

public sealed class JsonLineHeightTests {
    private static string Source(bool yaml, string styles, int width = 300) =>
        "%%{init: {\"json\":{\"maxValueWidth\":" + width + "}}}%%\n" + (yaml
            ? "yaml\n" + styles + "\nchild:\n  text: |-\n    one\n    two"
            : "json\n{\"child\":{\"text\":\"one two\"}}\n" + styles);

    [Theory]
    [InlineData(false, "2", 20)]
    [InlineData(true, "2", 20)]
    [InlineData(false, "200%", 40)]
    [InlineData(true, "200%", 40)]
    [InlineData(false, "40px", 40)]
    [InlineData(true, "40px", 40)]
    [InlineData(false, "normal", 11.5f)]
    [InlineData(true, "normal", 11.5f)]
    [InlineData(false, "0", 10)]
    [InlineData(true, "0", 10)]
    public void InheritedLineHeight_UsesTheRightFontSizeAndKeepsWrappedRowsReadable(bool yaml, string height, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(yaml, "style child font-size:20px,font-family:monospace,line-height:" + height + "\nstyle child.text font-size:10px", 30));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, WrapWidth = 100 }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel first = Assert.Single(builder.Labels.Where(l => l.Value == "one"));
        GeometryLabel second = Assert.Single(builder.Labels.Where(l => l.Value == "two"));
        Assert.Equal(expected, first.LineHeight, 3);
        Assert.Equal(expected, second.Y - first.Y, 3);
        Assert.Equal(10, first.FontSize);
        Assert.Equal(LabelFont.MonospaceFamily, first.FontFamily);
        GeometryLabel heading = builder.Labels.Last(l => l.Value == "child"); // the key in its row, then the header
        Assert.Equal(height == "normal" ? 23 : height == "0" ? 20 : 40, heading.LineHeight, 3);
    }

    [Theory]
    [InlineData("24px/48px", 48)]
    [InlineData("24px/2", 48)]
    [InlineData("24px / 200%", 48)]
    [InlineData("24px/ normal", 27.6f)]
    [InlineData("24px", 27.6f)]
    public void FontShorthand_ResolvesSlashSpacingAndResetsInheritedLeading(string shorthand, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(true, "style child line-height:90px\nstyle child.text font:italic " + shorthand + " monospace"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel first = Assert.Single(builder.Labels.Where(l => l.Value == "one"));
        GeometryLabel second = Assert.Single(builder.Labels.Where(l => l.Value == "two"));
        Assert.Equal(expected, first.LineHeight, 3);
        Assert.Equal(expected, second.Y - first.Y, 3);
        Assert.Equal(24, first.FontSize);
        Assert.Equal(LabelDecoration.Italic, first.Decoration);
    }

    [Fact]
    public void DirectAndRepeatedLeading_WinsOverLaterClassesAndNormalResets() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(true, "classDef roomy line-height:80px\nstyle child.text line-height:50px,line-height:normal\nclass child.text roomy\nstyle child font-size:20px,line-height:60px"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(23, Assert.Single(builder.Labels.Where(l => l.Value == "one")).LineHeight, 3);
    }

    [Theory]
    [InlineData("line-height:-1")]
    [InlineData("line-height:NaN")]
    [InlineData("line-height:17")]
    [InlineData("line-height:5000px")]
    [InlineData("line-height:calc(2em)")]
    [InlineData("font:italic 24px/-1 monospace")]
    [InlineData("font:24px/ monospace")]
    public void InvalidLeading_PreservesTheLastValidStyleAndOriginalSourceSpan(string invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(true, "style child.text line-height:40px," + invalid));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(invalid, document.Text(warning.Span).ToString());
        Assert.Equal(40, Assert.Single(builder.Labels.Where(l => l.Value == "one")).LineHeight);
        Assert.Equal(16, Assert.Single(builder.Labels.Where(l => l.Value == "one")).FontSize);
    }
}
