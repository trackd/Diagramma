using System.Text.Json.Nodes;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceIdentifierTests {
    [Fact]
    public void LiteralQuoteIdentity_IsNotTreatedAsAnUnclosedQuotedScalar() {
        const string source = "sequenceDiagram\nparticipant \"unfinished";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int participants = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            participants++;
            Assert.Equal("\"unfinished", participant.Id.ToString());
            Assert.Equal(participant.IdSpan, participant.LabelSpan);
            Assert.Equal(source.IndexOf('"'), participant.IdSpan.Start);
        }
        Assert.Equal(1, participants);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    private static JsonArray Corpus() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Sequence", "identifiers.json")))!["cases"]!.AsArray();

    public static TheoryData<string> Cases() {
        var result = new TheoryData<string>();
        foreach (JsonNode? item in Corpus())
            result.Add(item!["id"]!.GetValue<string>());
        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void NativeCompatibleIdentifiers_RetainIdentityLabelsEndpointsAndOriginalUtf16Ranges(string id) {
        JsonNode entry = Corpus().Single(item => item!["id"]!.GetValue<string>() == id)!;
        string source = entry["source"]!.GetValue<string>();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        JsonArray expectedParticipants = entry["participants"]!.AsArray();
        int participants = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            JsonNode expected = expectedParticipants[participants++]!;
            string expectedId = expected["id"]!.GetValue<string>();
            Assert.Equal(expectedId, participant.Id.ToString());
            Assert.Equal(expected["label"]!.GetValue<string>(), participant.Label.ToString());
            Assert.False(participant.IsImplicit);
            Assert.Equal(source.IndexOf(expectedId, StringComparison.Ordinal), participant.IdSpan.Start);
            Assert.Equal(expectedId.Length, participant.IdSpan.Length);
            Assert.Equal(expectedId, document.Text(participant.IdSpan).ToString());
        }
        Assert.Equal(expectedParticipants.Count, participants);
        int messages = 0;
        foreach (SequenceMessage message in document.Descendants<SequenceMessage>()) {
            JsonNode expected = entry["messages"]![messages++]!;
            Assert.Equal(expected["from"]!.GetValue<string>(), message.From.Id.ToString());
            Assert.Equal(expected["to"]!.GetValue<string>(), message.To.Id.ToString());
            Assert.Equal(expected["text"]!.GetValue<string>(), message.Text.ToString());
            Assert.Equal(source[(source.LastIndexOf('\n') + 1)..], document.Text(message.Node.Span).ToString());
        }
        Assert.Equal(entry["messages"]!.AsArray().Count, messages);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void NativeCompatibleIdentifiers_KeepRetainedPixelEndpointsInModernLightAndDark(string id) {
        JsonNode entry = Corpus().Single(item => item!["id"]!.GetValue<string>() == id)!;
        string source = entry["source"]!.GetValue<string>();
        string expectedFrom = entry["participants"]![0]!["id"]!.GetValue<string>();
        foreach (DiagramTheme theme in new[] { DiagramTheme.Default, DiagramTheme.Dark }) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
            ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
            Assert.Equal(2, nodes.Length);
            Assert.Contains(nodes, part => part.Id == expectedFrom && part.Text == "Label");
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal(expectedFrom, scene.Parts[edge.From].Id);
            Assert.Equal("sink", scene.Parts[edge.To].Id);
            Assert.InRange(edge.SourceSpan!.Value.Start, 0, source.Length);
            Assert.True(edge.SourceSpan.Value.End <= source.Length);
        }
    }

    [Fact]
    public void CanonicallyEquivalentUnicodeSpelling_RemainsTwoAuthoredIdentities() {
        const string source = "sequenceDiagram\nparticipant Å as Composed\nparticipant A\u030a as Decomposed\nÅ->>A\u030a: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int participants = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>())
            participants++;
        Assert.Equal(2, participants);
        int messages = 0;
        foreach (SequenceMessage message in document.Descendants<SequenceMessage>()) {
            messages++;
            Assert.Equal("Å", message.From.Id.ToString());
            Assert.Equal("A\u030a", message.To.Id.ToString());
            Assert.NotEqual(message.From.Node.Index, message.To.Node.Index);
        }
        Assert.Equal(1, messages);
    }

    [Theory]
    [InlineData(0xd800)]
    [InlineData(0xdc00)]
    [InlineData(0xfffe)]
    [InlineData(0xffff)]
    public void InvalidUtf16Identity_ReportsItsAuthoredRangeAndRetainsFollowingInteraction(int value) {
        string invalid = "invalid" + (char)value;
        string source = "sequenceDiagram\nparticipant " + invalid + " as Label\nparticipant sink\nsender->>sink: Recover";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidIdentifier, diagnostic.Code);
        Assert.Equal(invalid, document.Text(diagnostic.Span).ToString());
        int messages = 0;
        foreach (SequenceMessage message in document.Descendants<SequenceMessage>()) {
            messages++;
            Assert.Equal("sender", message.From.Id.ToString());
            Assert.Equal("sink", message.To.Id.ToString());
            Assert.Equal("Recover", message.Text.ToString());
        }
        Assert.Equal(1, messages);
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>())
            Assert.False(participant.Id.SequenceEqual(invalid));
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceIdentifierAllocationTests {
    [Fact]
    public void WarmedUnicodeAndPunctuationIdentityParsingAndLookup_DoNotAllocateNameStrings() {
        const string source = "sequenceDiagram\nparticipant node😀 as Label\nparticipant A\u0301 as Other\nnode😀->>A\u0301: Read\nA\u0301->>node😀: Return";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        int found = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source);
            foreach (SequenceDiagram diagram in document.Descendants<SequenceDiagram>()) {
                if (diagram.TryFindParticipant("node😀", out _))
                    found++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(found > 0);
    }
}
