using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

[Collection(SerialAllocations.Name)]
public sealed class PixelLabelWhitespaceTests {
    public static TheoryData<string> Sources => new() {
        "flowchart LR\nA[\"Read\trecord\"] -->|\"Use\tit\"| B[Save]",
        "swimlane-beta LR\nsubgraph Client\nA[\"Read\trecord\"]\nend\nsubgraph Server\nB[Save]\nend\nA -->|\"Use\tit\"| B",
        "sequenceDiagram\nparticipant A as Read\trecord\nparticipant B\nA->>B: Save\trecord\nNote over A,B: Plain\tnote",
        "stateDiagram-v2\nstate \"Read\trecord\" as A\nA --> B: Save\trecord\nnote right of A: Plain\tnote",
        "stateDiagram-v2\nA : Read\trecord\nA : Save\trecord\nA --> B: Done",
        "stateDiagram-v2\nA --> B\nnote right of A\nRead\trecord\nSave\trecord\nend note",
        "classDiagram\nclass A[\"Read\trecord\"]\nA : +string Value\nA --> B : Save\trecord",
        "erDiagram\nA[\"Read\trecord\"]\nB[\"Save record\"]\nA ||--o{ B : \"Use\tit\"",
        "C4Context\nPerson(p,\"Read\trecord\")\nSystem(s,\"Save record\")\nRel(p,s,\"Use\tit\")",
        "c4-beta\nlegend off\nperson p \"Read\trecord\"\nsoftwareSystem s \"Save record\"\np --> s : \"Use\tit\"",
        "mindmap\n  root((Read\trecord))\n    Child[Save\trecord]",
        "flowchart LR\nA[\"`**Read\trecord**`\"] -->|\"Use\tit\"| B[Save]",
        "stateDiagram-v2\nstate \"`**Read\trecord**`\" as A\nA --> B: Done",
    };

    [Theory]
    [MemberData(nameof(Sources))]
    public void LiteralTabs_KeepMeaningGeometryAndAuthoredSource(string source) {
        string spaced = source.Replace('\t', ' ');
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default, DiagramTheme.Dark }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
            PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(spaced, options));
            Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            Assert.Equal(expected.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)),
                actual.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)));
            bool rawTab = false;
            foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
                rawTab |= node.Text.Contains('\t');
            Assert.True(rawTab);
            Assert.Empty(document.Diagnostics.ToArray());
        }
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
    }

    [Theory]
    [InlineData("flowchart LR\nA -->|\"Bad&#7;label\"| B")]
    [InlineData("stateDiagram-v2\nstate \"Bad&#7;label\" as A")]
    [InlineData("mindmap\nroot((Bad&#7;label))")]
    public void OtherControls_AreDroppedAsMermaidDrawsThem(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(scene.Parts, part => part.Text == "Badlabel");
    }
}
