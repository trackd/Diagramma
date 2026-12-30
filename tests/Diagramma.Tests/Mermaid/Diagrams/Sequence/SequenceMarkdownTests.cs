using Diagramma.Layout;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>Mermaid 13.0.0 reads a sequence label as markdown when it is written as a quoted markdown string, or under markdownAlwaysOn.</summary>
public sealed class SequenceMarkdownTests {
    private const string On = "---\nconfig:\n  sequence:\n    markdownAlwaysOn: true\n---\n";

    [Theory]
    [InlineData("A->>B: \"`See [RFC 9110](https://httpwg.org/specs/rfc9110.html \"HTTP Semantics\")`\"", ScenePartKind.Edge, "See RFC 9110")]
    [InlineData("A->>B: \"`**m** \\* _n_`\"", ScenePartKind.Edge, "m * n")]
    [InlineData("Note right of A: \"`Review [**guide**](https://mermaid.js.org)`\"", ScenePartKind.Note, "Review guide")]
    [InlineData("participant A as \"`**al**`\"", ScenePartKind.Node, "al")]
    [InlineData("alt \"`**x**`\"\nA->>A: y\nend", ScenePartKind.Group, "alt x")]
    [InlineData("box \"`**bx**`\"\nparticipant A\nend", ScenePartKind.Group, "bx")]
    [InlineData("autonumber\nA->>B: \"`**m**`\"", ScenePartKind.Edge, "1. m")]
    public void QuotedMarkdown_IsRead(string body, ScenePartKind kind, string expected) => AssertPart("sequenceDiagram\n" + body, kind, expected);

    [Theory]
    [InlineData("A->>B: Send **signed** `POST /orders`", ScenePartKind.Edge, "Send signed POST /orders")]
    [InlineData("Note over A: a <b>b</b> **c**", ScenePartKind.Note, "a b c")]
    [InlineData("participant A as **al**", ScenePartKind.Node, "al")]
    [InlineData("participant D@{ \"alias\": \"**da**\" }", ScenePartKind.Node, "da")]
    [InlineData("loop **lp**\nA->>A: y\nend", ScenePartKind.Group, "loop lp")]
    [InlineData("participant __init__", ScenePartKind.Node, "__init__")]
    [InlineData("A->>B: $$a\\,b$$", ScenePartKind.Edge, "$$a\\,b$$")]
    public void AlwaysOn_ReadsEveryLabelButNamesAndMath(string body, ScenePartKind kind, string expected) => AssertPart(On + "sequenceDiagram\n" + body, kind, expected);

    [Theory]
    [InlineData("A->>B: **m**", "**m**")]
    [InlineData("A->>B: `**m**`", "`**m**`")]
    [InlineData("A->>B: \"`a` b`\"", "\"`a` b`\"")]
    public void OtherLabels_StayAsWritten(string body, string expected) => AssertPart("sequenceDiagram\n" + body, ScenePartKind.Edge, expected);

    [Fact]
    public void BracketedCaptions_KeepTheirStyledText() {
        const string source = "sequenceDiagram\nalt \"`is **bold** here`\"\nA->>B: x\nelse \"`an *italic* one`\"\nB->>A: y\nend";
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] labels = [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text")];
        string text = string.Join('|', labels.Select(label => label.Value));
        Assert.Contains("bold", text, StringComparison.Ordinal);
        Assert.Contains("italic", text, StringComparison.Ordinal);
        Assert.Equal((2, 2), (text.Count(c => c == '['), text.Count(c => c == ']')));
        Assert.Contains(labels, label => label.ToString().Contains("bold", StringComparison.Ordinal) && label.ToString().Contains("font-weight", StringComparison.Ordinal));
        Assert.Contains(labels, label => label.ToString().Contains("italic", StringComparison.Ordinal) && label.ToString().Contains("font-style", StringComparison.Ordinal));
    }

    [Fact]
    public void Cells_DrawNoMarks() {
        TextScene scene = MermaidDiagram.ArrangeText(On + "sequenceDiagram\nparticipant A as **al**\nloop **lp**\nA->>B: **msg** x\nend")!;
        Assert.Contains("msg x", scene.ToText());
        Assert.Contains("loop [lp]", scene.ToText());
        Assert.DoesNotContain("**", scene.ToText());
    }

    [Fact]
    public void WrappedMarkdown_StaysStyled() {
        const string source = "%%{init: {\"sequence\": {\"wrap\": true}}}%%\nsequenceDiagram\nA->>B: \"`**one two three four five six seven eight nine ten eleven twelve**`\"\nNote over A,B: \"`**one two three four five six seven eight nine ten eleven twelve**`\"";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.DoesNotContain(scene.Parts, static part => part.Text.Contains('*'));
        Assert.Equal(2, scene.Parts.Count(static part => part.Text.StartsWith("one two three", StringComparison.Ordinal)));
    }

    private static void AssertPart(string source, ScenePartKind kind, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Kind == kind && part.Text == expected);
}
