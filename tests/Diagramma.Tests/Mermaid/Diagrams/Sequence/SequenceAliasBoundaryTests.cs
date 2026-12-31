using System.Text.Json.Nodes;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceAliasBoundaryTests {
    private static JsonArray Corpus() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Sequence", "alias-boundaries.json")))!["cases"]!.AsArray();

    public static TheoryData<string, bool> Cases() {
        var result = new TheoryData<string, bool>();
        foreach (JsonNode? item in Corpus()) {
            result.Add(item!["id"]!.GetValue<string>(), false);
            result.Add(item["id"]!.GetValue<string>(), true);
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void MetadataLookingExternalAlias_RemainsLiteralWithOriginalRanges(string id, bool crlf) {
        JsonNode entry = Corpus().Single(item => item!["id"]!.GetValue<string>() == id)!;
        string source = entry["source"]!.GetValue<string>();
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        string label = entry["label"]!.GetValue<string>();
        SequenceParticipantKind kind = entry["kind"]!.GetValue<string>() == "actor" ? SequenceParticipantKind.Actor : SequenceParticipantKind.Participant;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int found = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            if (!participant.Id.SequenceEqual("target"))
                continue;
            found++;
            Assert.False(participant.IsImplicit);
            Assert.True(participant.HasAlias);
            Assert.Equal(kind, participant.Kind);
            Assert.Equal(label, participant.Alias.ToString());
            Assert.Equal(label, participant.Label.ToString());
            Assert.Equal(participant.AliasSpan, participant.LabelSpan);
            Assert.Equal(source.LastIndexOf(label, StringComparison.Ordinal), participant.AliasSpan.Start);
            Assert.Equal(label.Length, participant.AliasSpan.Length);
            Assert.Equal(label, document.Text(participant.AliasSpan).ToString());
            Assert.True(participant.Node.Span.Start <= participant.AliasSpan.Start);
            Assert.True(participant.Node.Span.End >= participant.AliasSpan.End);
        }
        Assert.Equal(1, found);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Default, DiagramTheme.Dark }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "target" && part.Text == label);
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal("client", scene.Parts[edge.From].Id);
            Assert.Equal("target", scene.Parts[edge.To].Id);
        }
    }

    [Fact]
    public void ActuallyUnclosedMetadata_StillReportsItsSourceAndRecoversFollowingMessage() {
        const string source = "sequenceDiagram\nparticipant target@{\nclient->>target: Recover";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidParticipant, error.Code);
        // At the end of the text, as Mermaid's lexer reads the settings to there.
        Assert.Equal(new SourceSpan(source.Length, 0), error.Span);
        int messages = 0;
        foreach (SequenceMessage message in document.Descendants<SequenceMessage>()) {
            messages++;
            Assert.Equal("client", message.From.Id.ToString());
            Assert.Equal("target", message.To.Id.ToString());
            Assert.Equal("Recover", message.Text.ToString());
        }
        Assert.Equal(1, messages);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceAliasBoundaryAllocationTests {
    [Fact]
    public void WarmedExternalAliasBoundaryParsing_DoesNotAllocateTokens() {
        const string source = "sequenceDiagram\nparticipant target as Value @{type:actor}\nparticipant client as @{\nclient->>target: Read";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        int found = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source);
            foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
                if (participant.Alias.SequenceEqual("Value @{type:actor}"))
                    found++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(found > 0);
    }
}
