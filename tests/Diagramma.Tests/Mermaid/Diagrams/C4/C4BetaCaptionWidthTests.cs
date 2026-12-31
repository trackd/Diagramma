using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaCaptionWidthTests {
    [Theory]
    [InlineData(false, "TB")]
    [InlineData(false, "BT")]
    [InlineData(false, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "TB")]
    [InlineData(true, "BT")]
    [InlineData(true, "LR")]
    [InlineData(true, "RL")]
    public void IncomingRelationships_KeepClearOfMeasuredWrappedHeaders(bool modern, string direction) {
        string word = string.Concat(Enumerable.Repeat("BoundaryIdentifier", 12));
        string source = "c4-beta\nlegend off\ndirection " + direction + "\ngroup g \"" + word + "\" {\ncontainer a \"API\"\n}\nperson user \"User\"\nuser --> a : \"Uses\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, ref title));
        graph.Draw(new PixelSceneBuilder(), null);
        PixelGraph.Box header = graph.Boxes[0];
        PixelGraph.Box child = graph.Boxes[1];
        Assert.True(header.C4Text!.Name.Lines.Count > 1);
        Assert.Equal(word, string.Concat(header.C4Text.Name.Lines.ToArray().Select(line => line.Text)));
        Assert.True(header.LabelCenter.Y + (header.LabelSize.Y / 2) < child.LabelCenter.Y - (child.LabelSize.Y / 2));
        if (direction == "TB")
            Assert.True(MathF.Abs(header.LabelCenter.X - child.LabelCenter.X) > (header.LabelSize.X / 2) + 1);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitDisabledWrapping_KeepsTitleAndBoundaryWhole(bool modern) {
        string word = new('W', 160);
        string source = "%%{init:{\"wrap\":false}}%%\nc4-beta\nlegend off\ntitle " + word + "\ngroup g \"" + word + "\" {\ncontainer a \"API\"\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var natural = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, natural with { Width = 300 }));
        // The frame's padding closes up on a narrow page; the texts stay on their one line.
        string? title = null;
        float whole = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, natural, ref title)).Graph.Width;
        float tight = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, natural with { Width = 300 }, ref title)).Graph.Width;
        Assert.InRange(tight, 2_000, whole - 1);
        Assert.Equal(first.Parts.Select(part => part.Text), second.Parts.Select(part => part.Text));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RootTitles_WrapAtHostWidthAndRetainOriginalSyntax(bool modern, bool rich) {
        string word = string.Concat(Enumerable.Repeat("ReadableTitle", 18));
        string raw = rich ? "**" + word + "**" : word;
        string source = (rich ? "%%{init:{\"markdownAlwaysOn\":true}}%%\n" : "") + "c4-beta\nlegend off\ntitle " + raw + "\ncontainer a \"API\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.InRange(size.X, 160, 301);
        GeometryLabel[] titleLabels = drawing.Labels.Where(label => label.Value is not "API" and not "[Container]").ToArray();
        Assert.True(titleLabels.Length > 1);
        Assert.Equal(word, string.Concat(titleLabels.Select(label => label.Value)));
        Assert.All(titleLabels, label => {
            Assert.Equal(16, label.FontSize);
            Assert.Equal(rich, (label.Decoration & LabelDecoration.Bold) != 0);
            Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X + 0.1f);
        });
        foreach (Title title in document.Descendants<Title>()) {
            Assert.Equal(raw, title.Text.ToString());
            Assert.Equal(raw, document.Text(title.TextSpan).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void CompoundCaptions_ReserveHeaderSpaceAndOriginalOwnership(bool modern, bool rich, bool nested) {
        string word = string.Concat(Enumerable.Repeat("BoundaryIdentifier", 12));
        string raw = rich ? "`**" + word + "**`" : word;
        string source = "c4-beta\nlegend off\n" + (nested ? "group outer \"Outer\" {\n" : "")
            + "group g \"" + raw + "\" {\ncontainer a \"API\"\n}" + (nested ? "\n}" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(C4BetaLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.True(size.X <= 301, $"The compound header should fit its 300px host; actual {size.X}.");
        PixelScene scene = drawing.Build(size.X, size.Y);
        int group = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "g");
        int child = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "a");
        (Vector2 min, Vector2 max) = scene.PartBounds(group);
        (Vector2 childMin, Vector2 _) = scene.PartBounds(child);
        GeometryLabel[] labels = drawing.Labels.Where(label => word.Contains(label.Value, StringComparison.Ordinal) && label.Value.Length > 0).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(word, string.Concat(labels.Select(label => label.Value)));
        Assert.Equal(word, scene.Parts[group].Text);
        Assert.All(labels, label => {
            Assert.True(label.Left >= min.X && label.Left + label.Width <= max.X + 0.1f);
            Assert.True(label.Y - (label.LineHeight / 2) >= min.Y && label.Y + (label.LineHeight / 2) < childMin.Y);
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal("g", scene.Parts[hit].Id);
        });
        Assert.Contains(raw, document.Text(scene.Parts[group].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
