using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceSeparatorTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T item in document.Descendants<T>())
            result.Add(item);
        return result;
    }

    [Theory]
    [InlineData("sequenceDiagram; participant A; participant B; A->>B: Ping; B-->>A: Pong;")]
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nloop Work\nA->>B: Ping\nend;\nB-->>A: Pong")]
    [InlineData("sequenceDiagram; participant A; participant B; loop Work; A->>B: Ping; end; B-->>A: Pong")]
    [InlineData("sequenceDiagram; participant A; participant B; A->>B: Ping; %% ignored; C->>D: lost\nB-->>A: Pong")]
    public void Separators_PreserveStatementsAndOriginalRanges(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceMessage> messages = All<SequenceMessage>(document);
        Assert.Equal(2, messages.Count);
        Assert.Equal("A->>B: Ping", messages[0].Node.Text.ToString());
        Assert.Equal("B-->>A: Pong", messages[1].Node.Text.ToString());
        Assert.Equal(source.IndexOf("B-->>A", StringComparison.Ordinal), messages[1].Node.Span.Start);
        Assert.Equal(2, All<SequenceParticipant>(document).Count);
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData("#59;")]
    [InlineData("#9829;")]
    [InlineData("#infin;")]
    [InlineData("&amp;")]
    [InlineData("&#59;")]
    public void Entities_AreTextRatherThanSeparators(string entity) {
        string source = "sequenceDiagram; A->>B: Left " + entity + " right; B-->>A: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceMessage> messages = All<SequenceMessage>(document);
        Assert.Equal(2, messages.Count);
        Assert.Contains(entity, messages[0].Node.Text.ToString());
        Assert.Equal("B-->>A: Done", messages[1].Node.Text.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MetadataAndQuotedLabels_ProtectTheirOwnPunctuation(bool modern) {
        const string source = "sequenceDiagram; participant A@{\"type\":\"boundary\",\"alias\":\"First; %% still alias\"}; participant B; A->>B: Read #59; write; B-->>A: Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<SequenceParticipant> participants = All<SequenceParticipant>(document);
        Assert.Equal(2, participants.Count);
        Assert.Contains("First; %% still alias", participants[0].Node.Text.ToString());
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 600 };
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        const string expanded = "sequenceDiagram\nparticipant A@{\"type\":\"boundary\",\"alias\":\"First; %% still alias\"}\nparticipant B\nA->>B: Read #59; write\nB-->>A: Done";
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(expanded, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void InvalidSegment_RecoversAtNextSeparatorAndKeepsBlockSpans(string newline) {
        string source = "sequenceDiagram;loop Work;A->>B: Ping;end;" + newline + "broken;B-->>A: Pong";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(source.IndexOf("broken;", StringComparison.Ordinal) + 6, diagnostic.Span.Start); // Mermaid 13: at the `;` where an arrow should be
        Assert.Equal(2, All<SequenceMessage>(document).Count);
        SequenceBlock block = Assert.Single(All<SequenceBlock>(document));
        Assert.Equal("loop Work;A->>B: Ping;end", block.Node.Text.ToString());
    }
}
