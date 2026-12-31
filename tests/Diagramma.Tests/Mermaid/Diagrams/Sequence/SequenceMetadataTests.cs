using System.Text.Json.Nodes;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceMetadataTests {
    private static JsonArray Corpus() => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Sequence", "metadata.json")))!["cases"]!.AsArray();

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
    public void ParticipantMetadata_MatchesNativeStringsKindsAndRecovery(string id, bool crlf) {
        JsonNode entry = Corpus().Single(item => item!["id"]!.GetValue<string>() == id)!;
        string source = "%% Å😀\n" + entry["source"]!.GetValue<string>();
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(entry["error"]!.GetValue<bool>(), document.HasErrors);
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            Assert.InRange(diagnostic.Span.Start, 0, source.Length);
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length);
        }
        if (document.HasErrors) {
            Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidParticipant);
            int messages = 0;
            foreach (SequenceMessage message in document.Descendants<SequenceMessage>()) {
                messages++;
                Assert.Equal("client", message.From.Id.ToString());
                Assert.Equal("target", message.To.Id.ToString());
                Assert.Equal("Read", message.Text.ToString());
            }
            Assert.Equal(1, messages);
            return;
        }
        Assert.Equal(entry["warnings"]!.GetValue<int>(), document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning));
        JsonArray expected = entry["participants"]!.AsArray();
        int participants = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            participants++;
            JsonNode value = Assert.Single(expected, value => value!["id"]!.GetValue<string>() == participant.Id.ToString())!;
            Assert.Equal(value["label"]!.GetValue<string>().Replace('\t', ' '), participant.GetLabelText());
            Assert.Equal(value["hasAlias"]!.GetValue<bool>(), participant.HasAlias);
            Assert.Equal(value["kind"]!.GetValue<string>() == "actor" ? SequenceParticipantKind.Actor : SequenceParticipantKind.Participant, participant.Kind);
            Assert.Equal(source.AsSpan(participant.LabelSpan.Start, participant.LabelSpan.Length).ToString(), participant.Label.ToString());
        }
        Assert.Equal(expected.Count, participants);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Default, DiagramTheme.Dark }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            foreach (JsonNode? value in expected) {
                string participantId = value!["id"]!.GetValue<string>();
                string label = value["label"]!.GetValue<string>().Replace('\n', ' ').Replace('\t', ' ');
                Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == participantId && part.Text == label);
            }
        }
    }

    [Fact]
    public void EscapedMetadataAlias_KeepsRawInnerSpanAndDrawsDecodedLines() {
        const string raw = """Read \"quoted, value\"\nNext""";
        const string source = "sequenceDiagram\nparticipant target@{\"alias\":\"" + raw + "\",\"type\":\"actor\"}\nclient->>target: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            if (!participant.Id.SequenceEqual("target"))
                continue;
            Assert.Equal(raw, participant.Alias.ToString());
            Assert.Equal(source.IndexOf(raw, StringComparison.Ordinal), participant.AliasSpan.Start);
            Assert.Equal(raw.Length, participant.AliasSpan.Length);
            Assert.Equal("Read \"quoted, value\"\nNext", participant.GetLabelText());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        // The decoded lines, which the participant's width may wrap further (Mermaid 13's one layout in every theme).
        string drawn = string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        Assert.Contains("Read \"quoted, value\" Next", drawn, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidQuotedBrace_IsReadableDespiteRecordedNativeLexerException() {
        const string source = "sequenceDiagram\nparticipant target@{\"alias\":\"Read {value}\"}\nclient->>target: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "target" && part.Text == "Read {value}");
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceMetadataAllocationTests {
    [Theory]
    [InlineData(32)]
    [InlineData(128)]
    public void EscapedMetadataArrangement_MatchesDecodedActorAllocationControl(int length) {
        string value = new('A', length);
        string encoded = string.Concat(Enumerable.Repeat("\\u0041", length));
        string metadata = "sequenceDiagram\nparticipant target@{\"type\":\"actor\",\"alias\":\"" + encoded + "\"}\nclient->>target: Read";
        string control = "sequenceDiagram\nactor target as " + value + "\nclient->>target: Read";
        using var metadataContext = new MermaidParserContext();
        using var controlContext = new MermaidParserContext();
        MermaidDocument metadataDocument = metadataContext.ParseReused(metadata);
        MermaidDocument controlDocument = controlContext.ParseReused(control);
        Assert.False(metadataDocument.HasErrors);
        Assert.False(controlDocument.HasErrors);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene metadataScene = Assert.IsType<PixelScene>(OrNull.Arrange(metadataDocument, options));
        PixelScene controlScene = Assert.IsType<PixelScene>(OrNull.Arrange(controlDocument, options));
        Assert.Equal(controlScene.GetSize(), metadataScene.GetSize());
        Assert.Equal(SvgEncoder.EncodeToString(controlScene, new RasterOptions()), SvgEncoder.EncodeToString(metadataScene, new RasterOptions()));
        Assert.Equal(controlScene.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To)),
            metadataScene.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To)));
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(controlDocument, options), warmup: 256);
        long actual = Allocations.Measure(() => last = OrNull.Arrange(metadataDocument, options), warmup: 256);
        Assert.Equal(baseline, actual);
        GC.KeepAlive(last);
    }

    [Fact]
    public void WarmedMetadataParsingAndIdentityLookup_DoNotAllocateDecodedStrings() {
        const string source = """
            sequenceDiagram
            participant target@{"\u0061lias":"Read \"quoted, value\"\nNext","type":"act\u006fr"}
            client->>target: Read
            """;
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        int found = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source);
            foreach (SequenceDiagram diagram in document.Descendants<SequenceDiagram>()) {
                if (diagram.TryFindParticipant("target", out SequenceParticipant participant) && participant.Kind == SequenceParticipantKind.Actor)
                    found++;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(found > 0);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(2048)]
    public void WarmedMetadataNormalization_AllocatesOnlyTheRequestedResult(int length) {
        string raw = string.Concat(Enumerable.Repeat("\\u0041", length));
        string source = "sequenceDiagram\nparticipant target@{\"alias\":\"" + raw + "\"}\nclient->>target: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        SequenceParticipant participant = default;
        foreach (SequenceParticipant value in document.Descendants<SequenceParticipant>()) {
            if (value.Id.SequenceEqual("target"))
                participant = value;
        }

        Assert.Equal(new string('A', length), participant.GetLabelText());
        string? last = null;
        long baseline = Allocations.Measure(() => last = new string('A', length), warmup: 256);
        long actual = Allocations.Measure(() => last = participant.GetLabelText(), warmup: 256);
        Assert.Equal(baseline, actual);
        GC.KeepAlive(last);
    }
}
