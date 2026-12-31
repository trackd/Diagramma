using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4CaptionTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LegacyTitles_UseSharedHostWrappingAndPreserveOriginalSpans(bool modern, bool rich) {
        string word = string.Concat(Enumerable.Repeat("ReadableTitle", 18));
        string raw = rich ? "**" + word + "**" : word;
        string source = (rich ? "%%{init:{'markdownAlwaysOn':true}}%%\n" : "") + "C4Context\ntitle " + raw + "\nSystem(a,\"API\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.InRange(size.X, 216, 320);
        GeometryLabel[] labels = CaptionLabels(drawing, word);
        Assert.True(labels.Length > 1);
        Assert.Equal(word, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.Equal(16, label.FontSize);
            Assert.Equal(rich, (label.Decoration & LabelDecoration.Bold) != 0);
            Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X + 0.1f);
        });
        int titles = 0;
        foreach (Title title in document.Descendants<Title>()) {
            titles++;
            Assert.Equal(raw, document.Text(title.TextSpan).ToString());
        }
        Assert.Equal(1, titles);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitNoWrap_KeepsTheFullIntrinsicCaption(bool modern, bool scoped) {
        string title = new('W', 160);
        string source = (scoped ? "%%{init:{'c4':{'wrap':false}}}%%\n" : "%%{init:{'wrap':false}}%%\n") + "C4Context\ntitle " + title + "\nSystem(a,\"API\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Single(drawing.Labels, label => label.Value == title);
        Assert.True(size.X > 1000);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyCaptionWrapping_RetainsWholeGraphemeClusters(bool modern) {
        string title = string.Concat(Enumerable.Repeat("e\u0301👩‍💻", 40));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\ntitle " + title + "\nSystem(a,\"API\")");
        Assert.True(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel[] labels = CaptionLabels(drawing, title);
        Assert.True(labels.Length > 1);
        Assert.Equal(title, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.False(char.IsLowSurrogate(label.Value[0]));
            Assert.False(char.IsHighSurrogate(label.Value[^1]));
            Assert.DoesNotContain(label.Value[0], new[] { '\u0301', '\u200d' });
            Assert.NotEqual('\u200d', label.Value[^1]);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingCaption_KeepsNaturalOutput(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\ntitle Architecture\nSystem(a,\"API\")");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { Width = 600 }));
        Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static GeometryLabel[] CaptionLabels(PixelSceneBuilder drawing, string title) => drawing.Labels
        .Where(label => label.Value.Length > 0 && title.Contains(label.Value, StringComparison.Ordinal)).ToArray();
}
