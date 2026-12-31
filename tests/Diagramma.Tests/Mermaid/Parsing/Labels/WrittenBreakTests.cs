using Diagramma.Mermaid;
using System.Buffers;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>A written <c>\n</c> (a backslash and an <c>n</c>) breaks the line in every label, as Mermaid 13.0.0's label reader does.</summary>
public sealed class WrittenBreakTests {
    [Theory]
    [InlineData(@"a\nb", "a\nb")]
    [InlineData(@"a\Nb", "a\nb")]
    [InlineData(@"a\n\nb", "a\n\nb")]
    [InlineData(@"a \n\n ", "a")]
    [InlineData(@"\na", "\na")]
    [InlineData(@"C:\\new\test", "C:\\\new\\test")]
    [InlineData(@"$$\nu$$", @"$$\nu$$")]
    [InlineData(@"a\nb $$\nu$$ c\nd", "a\nb $$\\nu$$ c\nd")]
    [InlineData(@"$$$\nu", "$$$\nu")]
    [InlineData(@"a&#92;nb", @"a\nb")]
    [InlineData(@"a#92;nb", @"a\nb")]
    public void Decode_BreaksOutsideMath(string text, string expected) {
        Assert.Equal(expected, MermaidText.Decode(text));
        var writer = new ArrayBufferWriter<char>();
        MermaidText.Decode(text, writer);
        Assert.Equal(expected, writer.WrittenSpan.ToString());
    }

    [Fact]
    public void Decode_WrittenBreaksToABufferAllocatesNothing() {
        var writer = new ArrayBufferWriter<char>(64);
        long bytes = Allocations.Measure(() => {
            writer.ResetWrittenCount();
            MermaidText.Decode(@"one\ntwo $$\nu$$", writer);
        });
        Assert.Equal(0, bytes);
    }

    [Theory]
    [InlineData("flowchart LR\nA[a\\nb] -->|c\\nd| B", ScenePartKind.Node, "a\nb")]
    [InlineData("flowchart LR\nA[a\\nb] -->|c\\nd| B", ScenePartKind.Edge, "c\nd")]
    [InlineData("flowchart LR\nsubgraph S[\"a\\nb\"]\nA\nend", ScenePartKind.Group, "a\nb")]
    [InlineData("flowchart LR\nA[\"`**a**\\n- b\\n  - c`\"]", ScenePartKind.Node, "a\n• b\n◦ c")]
    [InlineData("flowchart LR\nA[\"<b>a</b>\\nb\"]", ScenePartKind.Node, "a\nb")]
    [InlineData("flowchart LR\nA[\"$$\\nu$$ a\\n<b>b</b>\"]", ScenePartKind.Node, "$$\\nu$$ a\nb")]
    [InlineData("stateDiagram-v2\na: x\\ny", ScenePartKind.Node, "x\ny")]
    [InlineData("stateDiagram-v2\na: x\na: y\\nz", ScenePartKind.Node, "x\ny\nz")]
    [InlineData("stateDiagram-v2\na --> b: x\\ny", ScenePartKind.Edge, "x\ny")]
    [InlineData("classDiagram\nclass A[\"x\\ny\"]\nA : +m\\nn~T~", ScenePartKind.Node, "x\ny\n+m\nn<T>")]
    [InlineData("classDiagram\nclass A\nnote for A \"x\\ny\"", ScenePartKind.Note, "x\ny")]
    [InlineData("erDiagram\nA ||--o{ B : \"x\\ny\"", ScenePartKind.Edge, "x\ny")]
    [InlineData("erDiagram\nA {\nstring n \"x\\ny\"\nint m\n}", ScenePartKind.Node, "A\nstring n \"x y\"\nint m")]
    [InlineData("mindmap\n  root((a\\nb))", ScenePartKind.Node, "a\nb")]
    [InlineData("timeline\nsection s\\nt\n2020 : a\\nb", ScenePartKind.Node, "a\nb")]
    [InlineData("architecture-beta\nservice a(server)[x\\ny]", ScenePartKind.Node, "x\ny")]
    [InlineData("block-beta\na[\"x\\ny\"]", ScenePartKind.Node, "x\ny")]
    [InlineData("C4Context\nPerson(a, \"x\\ny\", \"z\")", ScenePartKind.Node, "x\ny\n[Person]\nz")]
    [InlineData("kanban\n  c[C]\n    a[x\\ny]", ScenePartKind.Node, "x\ny")]
    [InlineData("requirementDiagram\nrequirement \"a\\nb\" {\nid: 1\ntext: \"x\\ny\"\n}", ScenePartKind.Node, "<<Requirement>>\na\nb\nID: 1\nText: x\ny")]
    [InlineData("sankey-beta\na\\nb,c,3", ScenePartKind.Node, "a\nb")]
    public void Labels_BreakAtAWrittenBreak(string source, ScenePartKind kind, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Kind == kind && part.Text == expected);

    /// <summary>Sequence text keeps its lines on one part line; what matters is that no backslash is left.</summary>
    [Theory]
    [InlineData("sequenceDiagram\nparticipant A as x\\ny\nA->>A: z", "x y")]
    [InlineData("sequenceDiagram\nA->>B: x\\ny", "x y")]
    [InlineData("sequenceDiagram\nNote over A: x\\ny", "x y")]
    public void SequenceLabels_BreakAtAWrittenBreak(string source, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Text == expected);

    [Fact]
    public void GitLabels_KeepAnEscapedBackslash() {
        PixelScene scene = MermaidDiagram.Arrange("gitGraph\ncommit id: \"a\\\\nb\" tag: \"c\\\\nd\"\n");
        Assert.Contains(scene.Parts, part => part.Text == "a\\nb\nc\\nd");
    }
}
