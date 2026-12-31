using System.Numerics;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequencePixelTextBudgetTests {
    [Theory]
    [InlineData("message")]
    [InlineData("note")]
    [InlineData("rich-note")]
    [InlineData("participant")]
    [InlineData("box")]
    [InlineData("fragment")]
    [InlineData("title")]
    public void PixelLabels_UseTheHostDecodedBudgetAndKeepTheirSource(string role) {
        string label = string.Concat(Enumerable.Repeat("Account ", 80)).TrimEnd();
        string source = Source(role, label);
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxLabelLength = label.Length };
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            Assert.Empty(document.Diagnostics.ToArray());
            string svg = new ImageRenderer().RenderSvg(scene);
            Assert.Contains("Account", svg, StringComparison.Ordinal);
            Assert.All(scene.Parts, part => {
                Assert.True(part.SourceSpan.HasValue);
                Assert.InRange(part.SourceSpan.Value.Start, 0, source.Length);
                Assert.InRange(part.SourceSpan.Value.End, 0, source.Length);
            });
            Assert.Null(OrNull.Arrange(document, options with { MaxLabelLength = label.Length - 1 }));
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
            Assert.Equal(role == "rich-note" ? "<b>" + label + "</b>" : label, document.Text(diagnostic.Span).ToString());
            Assert.NotNull(MermaidDiagram.Arrange(document, options));
            Assert.Empty(document.Diagnostics.ToArray());
            document = context.ParseReused(source);
            Assert.NotNull(MermaidDiagram.Arrange(document, options));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntityAndMarkupBudgets_CountVisibleTextAndRetainTheRawRange(bool rich) {
        string raw = string.Concat(Enumerable.Repeat("#87;", 600));
        string label = rich ? "<b>" + raw + "</b>" : raw;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nNote over A: " + label);
        var options = new PixelLayoutOptions { MaxLabelLength = 600 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(new string('W', 600), Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.Null(OrNull.Arrange(document, options with { MaxLabelLength = 599 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(label, document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("message")]
    [InlineData("note")]
    [InlineData("participant")]
    public void CellLabels_KeepTheirExistingRestriction(string role) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(role, new string('W', MermaidLimits.MaxLabelLength + 1)));
        Assert.False(SequenceTextLayout.Arrange(document, 80, out _));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Fact]
    public void ControlCharacters_AreDroppedAsMermaidDrawsThem() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("note", "Read#1;account"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1000 }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
        Assert.Contains(scene.Parts, part => part.Text == "Readaccount");
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void LongTitles_WrapToTheHostWithoutShrinkingFontsOrClipping(bool modern, int width) {
        string title = string.Concat(Enumerable.Repeat("Account history ", 40)).TrimEnd();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\ntitle " + title + "\nA->>B: Read");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] rows = drawing.Labels.Where(label => label.Value.StartsWith("Account", StringComparison.Ordinal) || label.Value.StartsWith("history", StringComparison.Ordinal)).ToArray();
        Assert.True(rows.Length > 1);
        Assert.Equal(title, string.Join(' ', rows.Select(label => label.Value)));
        Assert.All(rows, label => {
            Assert.InRange(label.Left, 0, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X);
            Assert.InRange(label.Width, 0, width - 16 + 1);
            Assert.Equal(modern ? 14 : 16, label.FontSize);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisabledWrapping_AndAbsentHostPreserveIntrinsicTitleWidth(bool modern) {
        string title = string.Concat(Enumerable.Repeat("Account history ", 40)).TrimEnd();
        foreach (bool host in new[] { false, true }) {
            string source = (host ? "%%{init:{\"sequence\":{\"wrap\":false}}}%%\n" : "") + "sequenceDiagram\ntitle " + title + "\nA->>B: Read";
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = host ? 300 : null };
            Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
            GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == title);
            Assert.True(label.Width > 300);
            Assert.True(size.X > 300);
        }
    }

    private static string Source(string role, string label) => "%%{init:{'sequence':{'wrap':true}}}%%\nsequenceDiagram\n" + (role switch {
        "message" => "A->>B: " + label,
        "note" => "Note over A,B: " + label,
        "rich-note" => "Note over A,B: <b>" + label + "</b>",
        "participant" => "participant A as " + label + "\nA->>B: Read",
        "box" => "box Purple " + label + "\nparticipant A\nend\nA->>B: Read",
        "fragment" => "loop " + label + "\nA->>B: Read\nend",
        "title" => "title " + label + "\nA->>B: Read",
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    });
}
