using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassNoteBudgetTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DecodedNoteBudget_CountsLineBreaksAndRetainsRetrySpans(bool targeted, bool block) {
        string encoded = block ? "&#65;&#66;\n&#67;&#68;" : "&#65;&#66;&#10;&#67;&#68;";
        string source = Source(encoded, targeted);
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.False(document.HasErrors);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 4 }));
            var error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(encoded, document.Text(error.Span).ToString());
            Assert.Equal(source.IndexOf(encoded, StringComparison.Ordinal), error.Span.Start);
        }
        foreach (int budget in new[] { 5, 6 }) {
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = budget }));
            var note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
            Assert.Equal("AB\nCD", note.Text);
            Assert.Equal(source[SourcePrefix.Length..], document.Text(note.SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LongMultilineNotes_PreserveAllTextInBothAppearances(bool targeted, bool modern) {
        string line = string.Join(' ', Enumerable.Repeat("Readable", 45));
        string text = line + "\n" + line;
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(text, targeted));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions {
            Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic,
            AvailableWidth = 600,
        }));
        var note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(text, note.Text);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "A");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EncodedSupplementaryText_UsesDecodedUtf16Budget(bool block) {
        string encoded = string.Concat(Enumerable.Repeat("&#128512;", 65));
        string decoded = string.Concat(Enumerable.Repeat("\U0001F600", 65));
        if (block) {
            encoded += "\nEnd";
            decoded += "\nEnd";
        }
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(encoded, true));
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = decoded.Length - 1 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = decoded.Length }));
        Assert.Equal(decoded, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedControls_AreDroppedAsMermaidDrawsThem(bool block) {
        string text = block ? "First\n&#7;" : "First&#7;";
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(text, true));
        for (int retry = 0; retry < 2; retry++)
            Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CellRendering_RetainsExistingSingleAndMultilinePolicies(bool block) {
        int half = (MermaidLimits.MaxLabelLength / 2) + 1;
        string text = block ? new string('A', half) + "\n" + new string('B', half) : new string('A', (half * 2) + 1);
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(text, true));
        Assert.False(ClassLowering.Lower(document, 100, out _));
        Assert.Equal(block ? DiagnosticCode.LabelTooLong : DiagnosticCode.LayoutFailed, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyNotes_RemainValidAtTheMinimumHostBudget(bool targeted) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(string.Empty, targeted));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 1 }));
        Assert.Equal(string.Empty, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NoteAndHeaderBudgets_AreAppliedIndependently() {
        using var context = new MermaidParserContext();
        var document = context.Parse("classDiagram\nclass A[\"LongerLabel\"]\nnote for A \"ok\"");
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 10 }));
        Assert.Equal(DiagnosticCode.TextTooLong, Assert.Single(document.Diagnostics.ToArray()).Code);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 11 }));
        Assert.Equal("LongerLabel", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.Equal("ok", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private const string SourcePrefix = "classDiagram\nclass A\n";
    private static string Source(string text, bool targeted) => SourcePrefix + (targeted ? "note for A \"" : "note \"") + text + "\"";
}
