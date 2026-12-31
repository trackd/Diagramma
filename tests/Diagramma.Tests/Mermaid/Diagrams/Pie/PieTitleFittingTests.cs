using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PieTitleFittingTests {
    private const string Caption = "A longer readable title with many complete words describing distribution";

    [Theory]
    [InlineData(300, 16)]
    [InlineData(600, 16)]
    [InlineData(300, 24)]
    [InlineData(600, 24)]
    public void WidthHint_WrapsLongTitlesWithoutShrinkingFontsOrCoveringThePlot(int width, int fontSize) {
        string source = "pie title " + Caption + "\n\"Alpha\": 1\n\"Beta\": 2";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            Width = width,
            Font = new LabelFont { Size = fontSize },
        };
        Assert.True(PieLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] labels = drawing.Labels.Where(label => label.FontSize == fontSize * 25f / 16).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(Caption, string.Join(' ', labels.Select(label => label.Value)));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(Caption, scene.AccessibleTitle);
        Assert.All(labels, label => Assert.True(label.Y + (label.LineHeight / 2) < scene.Chart!.Plot.Min.Y));
        Assert.All(drawing.Labels, label => {
            Assert.InRange(label.Left, 0, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Y);
        });
        if (fontSize == 16)
            Assert.True(drawing.Labels.Min(label => label.FontSize) * width / size.X >= 8);
        Assert.Equal(new[] { "\"Alpha\": 1", "\"Beta\": 2" }, scene.Parts.Select(part => document.Text(part.SourceSpan!.Value).ToString()));
        Assert.Empty(document.Diagnostics.ToArray());
        var renderer = new ImageRenderer();
        string retained = renderer.RenderSvg(scene);
        context.ParseReused("pie title Other\n\"Fresh\": 1");
        Assert.Equal(retained, renderer.RenderSvg(scene));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("top")]
    [InlineData("bottom")]
    [InlineData("center")]
    public void WrappedTitles_ReserveRoomWithEveryLegendPlacement(string position) {
        string source = "%%{init:{'pie':{'legendPosition':'" + position + "'}}}%%\npie title " + Caption + "\n\"Alpha\": 1\n\"Beta\": 2";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        Assert.True(PieLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] title = drawing.Labels.Where(label => label.FontSize == 25).ToArray();
        Assert.True(title.Length > 1);
        float bottom = title.Max(label => label.Y + (label.LineHeight / 2));
        Assert.All(drawing.Labels.Where(label => label.Value is "Alpha" or "Beta"), label => Assert.True(label.Y - (label.LineHeight / 2) > bottom));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(scene.Chart!.Plot.Min.Y > bottom);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LongUnbreakableTitle_KeepsEveryCharacterWhenAWidthIsRequested() {
        string title = new('W', 100);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie title " + title + "\n\"Alpha\": 1");
        Assert.True(PieLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] labels = drawing.Labels.Where(label => label.FontSize == 25).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(title, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => Assert.True(label.Width <= 450));
        Assert.True(drawing.Labels.Min(label => label.FontSize) * 300 / size.X >= 8);
    }

    [Theory]
    [InlineData("pie title Short\n\"Alpha\": 1", 300)]
    [InlineData("pie title Short\n\"Alpha\": 1", 1200)]
    [InlineData("pie\n\"Alpha\": 1", 300)]
    [InlineData("pie title A longer readable title with many complete words describing distribution\n\"Alpha\": 1", 1200)]
    public void TitlesThatAlreadyFit_KeepTheirOrdinaryDrawing(string source, int width) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene ordinary = MermaidDiagram.Arrange(source, options);
        PixelScene hinted = MermaidDiagram.Arrange(source, options with { Width = width });
        var renderer = new ImageRenderer();
        Assert.Equal(renderer.RenderSvg(ordinary), renderer.RenderSvg(hinted));
    }

    [Fact]
    public void FrontMatterCaption_WrapsWithoutChangingItsAccessibleText() {
        string source = "---\ntitle: " + Caption + "\n---\npie\n\"Alpha\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        Assert.True(PieLayout.Arrange(document, options, Caption, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] labels = drawing.Labels.Where(label => label.FontSize == 25).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(Caption, string.Join(' ', labels.Select(label => label.Value)));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(Caption, scene.AccessibleTitle);
        Assert.True(labels.Max(label => label.Y + (label.LineHeight / 2)) < scene.Chart!.Plot.Min.Y);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    public void AuthoredTitleBreaks_KeepTheirLinesAndClearThePlot(int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie title First<br/>Second\n\"Alpha\": 1");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width > 0 ? width : null };
        Assert.True(PieLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] labels = drawing.Labels.Where(label => label.FontSize == 25).ToArray();
        Assert.Equal(new[] { "First", "Second" }, labels.Select(label => label.Value));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(labels.Max(label => label.Y + (label.LineHeight / 2)) < scene.Chart!.Plot.Min.Y);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// 13.0.0's view: the union of the canvas and what is drawn (layout.ts Box). A title wider than the canvas adds no margin, one
    /// higher than its baseline at 25 grows the drawing upwards, and shares written past the canvas widen it.
    /// </summary>
    [Theory]
    [InlineData("pie title This title is somewhat long for a pie chart with small labels\n\"a\": 3", 642, 450)]
    [InlineData("---\nconfig:\n  themeVariables:\n    pieTitleTextSize: 40px\n---\npie title Pets\n\"a\": 3", 522, 462)]
    [InlineData("---\nconfig:\n  pie:\n    textPosition: 2\n---\npie\n\"Alpha\": 3\n\"Beta\": 4\n\"Gamma\": 5", 722, 602)]
    [InlineData("pie title Pets\n\"a\": 3\n\"b\": 4", 522, 450)]
    public void Mermaid13_View_IsWhatIsDrawn(string source, float width, float height) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string view = (string)System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox")!;
        float[] box = [.. view.Split(' ').Select(static part => float.Parse(part, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.InRange(box[2], width - 1, width + 1);
        Assert.InRange(box[3], height - 1, height + 1);
    }
}
