using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaWidthTests {
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void AuthoredWidthAndDisabledWrapping_KeepTheirIntrinsicOutput(bool modern, int setting) {
        string config = setting switch { 0 => "\"c4\":{\"width\":700}", 1 => "\"c4\":{\"wrap\":false}", _ => "\"wrap\":false" };
        string source = "%%{init:{" + config + "}}%%\nc4-beta\nlegend off\ncontainer a \"" + new string('W', 160) + "\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural with { Width = 300 }));
        Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedHostFont_KeepsCompleteGraphemesAndItsMeasuredSize(bool modern) {
        string word = string.Concat(Enumerable.Repeat("A\u030A\U0001F469\u200D\U0001F4BB", 60));
        string source = "c4-beta\nlegend off\ncontainer a \"" + word + "\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 20 };
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300, Font = font };
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, options, ref title));
        PixelText text = Assert.Single(graph.Boxes).Text;
        Assert.Equal(font.Family, text.Font.Family);
        Assert.Equal(17.5f, text.Font.Size);
        Assert.Equal(word, string.Concat(text.Lines.ToArray().Select(line => line.Text)));
        var boundaries = StringInfo.ParseCombiningCharacters(word).Append(word.Length).ToHashSet();
        int at = 0;
        foreach ((string Text, float Width) line in text.Lines) {
            at += line.Text.Length;
            Assert.Contains(at, boundaries);
        }
        Assert.True(graph.Graph.Width <= 301);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void RichLongFields_KeepTheirStylesAndSemanticSections(bool modern, int field) {
        string word = string.Concat(Enumerable.Repeat("ReadableIdentifier", 12));
        string rich = "\"`**" + word + "**`\"";
        string source = "c4-beta\nlegend off\ncontainer a " + (field == 0 ? rich : "\"API\"")
            + " " + (field == 1 ? rich : "\"Description\"") + " " + (field == 2 ? rich : "\"C#\"");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.InRange(size.X, 160, 301);
        Assert.Contains(word, Assert.Single(drawing.Build(size.X, size.Y).Parts).Text);
        GeometryLabel[] runs = drawing.Labels.Where(label => word.Contains(label.Value, StringComparison.Ordinal) && label.Value.Length > 0).ToArray();
        Assert.True(runs.Length > 1);
        Assert.Equal(word, string.Concat(runs.Select(label => label.Value)));
        Assert.All(runs, label => Assert.True((label.Decoration & LabelDecoration.Bold) != 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(false, "BT")]
    [InlineData(false, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "TB")]
    [InlineData(true, "BT")]
    [InlineData(true, "LR")]
    [InlineData(true, "RL")]
    public void Wrapping_TurnsSidewaysDownAndKeepsRelationshipOwnership(bool modern, string direction) {
        string source = "c4-beta\nlegend off\ndirection " + direction + "\ncontainer a \"" + new string('W', 160) + "\"\ncontainer b \"Storage\"\na --> b : \"Writes\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, ref title));
        Vector2 from = graph.Graph.Items[0].Center;
        Vector2 to = graph.Graph.Items[1].Center;
        // A sideways drawing too wide for a page under 640 px runs down (core/src/layout/layered/index.ts).
        Assert.True(direction == "BT" ? from.Y > to.Y : from.Y < to.Y);
        PixelGraph.Line edge = Assert.Single(graph.Lines);
        Assert.Equal("a --> b : \"Writes\"", source.Substring(edge.SourceSpan!.Value.Start, edge.SourceSpan.Value.Length));
        Assert.Equal(14, graph.Boxes[0].Text.Font.Size);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ImplicitLongCards_FitHostWidthsWithoutLosingTheirFields(bool modern, bool nested) {
        foreach (string name in new[] { "A service responsible for accepting customer orders and coordinating reliable delivery with external partners", string.Concat(Enumerable.Repeat("UnbreakableIdentifier", 12)) }) {
            string source = "c4-beta\nlegend off\n" + (nested ? "group g \"Delivery\" {\n" : "") + "container a \"" + name + "\"" + (nested ? "\n}" : "");
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            Assert.True(C4BetaLayout.Arrange(document, options, null, out _, out Vector2 size));
            Assert.True(size.X <= 301, $"The implicit card should fit 300px, actual {size.X}.");
            ScenePart item = Assert.Single(scene.Parts, part => part.Id == "a");
            Assert.Equal(name + "\n[Container]", item.Text);
            Assert.Equal("container a \"" + name + "\"", source.Substring(item.SourceSpan!.Value.Start, item.SourceSpan.Value.Length));
            string? title = null;
            PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, options, ref title));
            Assert.Equal(14, graph.Boxes[nested ? 1 : 0].Text.Font.Size);
            Assert.True(graph.Boxes[nested ? 1 : 0].Text.Lines.Count > 1);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    /// <summary>A card is at least 216 px wide with a margin of 10 round the drawing, a view 236 wide in 13.0.0 (diagram-c4 beta/metrics.ts); a host's own margin wins.</summary>
    [Fact]
    public void Defaults_AreMermaid13s() {
        const string Source = "c4-beta context\nperson a \"A\"\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        PixelScene wide = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Margin = 30 }));
        Assert.Equal(236, scene.GetSize().Width);
        Assert.Equal(276, wide.GetSize().Width);
    }
}
