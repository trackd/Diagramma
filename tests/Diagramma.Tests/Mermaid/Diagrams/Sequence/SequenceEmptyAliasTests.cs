namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceEmptyAliasTests {
    [Theory]
    [InlineData("participant target as")]
    [InlineData("participant target as   ")]
    [InlineData("participant target\tas\t")]
    [InlineData("actor target as")]
    [InlineData("participant target@{\"type\":\"actor\"} as")]
    [InlineData("participant target@{\"alias\":\"Old name\"} as")]
    public void EmptyExternalAlias_RetainsIdentitySourceSpanAndExplicitBlankState(string declaration) {
        string source = "sequenceDiagram\r\n" + declaration + "\r\nclient->>target: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int participants = 0;
        int targets = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            participants++;
            if (participant.Id.SequenceEqual("target")) {
                targets++;
                Assert.False(participant.IsImplicit);
                Assert.True(participant.HasAlias);
                Assert.True(participant.AliasSpan.IsEmpty);
                Assert.Equal(string.Empty, participant.Label.ToString());
                Assert.InRange(participant.AliasSpan.Start, source.Contains(" as", StringComparison.Ordinal)
                    ? source.IndexOf(" as", StringComparison.Ordinal) + 3 : source.IndexOf("\tas", StringComparison.Ordinal) + 3,
                    source.IndexOf("\r\nclient", StringComparison.Ordinal));
                Assert.Equal(declaration.TrimEnd(), document.Text(participant.Node.Span).ToString());
            }
        }
        Assert.Equal(2, participants);
        Assert.Equal(1, targets);
    }

    [Fact]
    public void EmptyAliasReopening_ClearsPreviousTextWithoutCreatingAnotherParticipant() {
        const string source = "sequenceDiagram\nclient->>target: Before\nparticipant target as Original\nparticipant target as\nclient->>target: After";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        int targets = 0;
        foreach (SequenceParticipant participant in document.Descendants<SequenceParticipant>()) {
            if (participant.Id.SequenceEqual("target")) {
                targets++;
                Assert.True(participant.HasAlias);
                Assert.True(participant.Alias.IsEmpty);
                Assert.Equal("participant target as", document.Text(participant.Node.Span).ToString());
            }
        }

        Assert.Equal(1, targets);
    }

    [Fact]
    public void EmptyAlias_RendersOneTargetAndKeepsTheLogicalMessageEndpoint() {
        const string source = "sequenceDiagram\nparticipant client as Client\nparticipant target as\nclient->>target: Read";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
        }));
        ScenePart target = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "target");
        Assert.Equal(string.Empty, target.Text);
        Assert.DoesNotContain(scene.Parts, part => part.Id == "target as");
        ScenePart message = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("target", scene.Parts[message.To].Id);
        Assert.Equal("client", scene.Parts[message.From].Id);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceEmptyAliasAllocationTests {
    [Fact]
    public void WarmedEmptyAliasParsing_DoesNotAllocateNamesOrAliasStrings() {
        const string source = "sequenceDiagram\nparticipant client as Client\nparticipant target as Original\nparticipant target as\nclient->>target: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source), warmup: 256));
        Assert.False(document.HasErrors);
    }
}
