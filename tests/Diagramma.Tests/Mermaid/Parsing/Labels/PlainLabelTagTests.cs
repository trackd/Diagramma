using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// The tags of a label give its words their style whether the type reads its labels as markdown or not (Mermaid 13's
/// <c>labelSource</c>): <c>markdownAlwaysOn</c> only says what <c>**</c> and <c>_</c> are.
/// </summary>
public sealed class PlainLabelTagTests {
    private const string One = "<b>bold</b> <i>ital</i> H<sub>2</sub>O";
    private const string Two = "<b>bold</b> <i>ital</i><br>next H<sub>2</sub>O";

    public static TheoryData<string, int> Labels => new() {
        { "architecture-beta\n  group g(cloud)[¤]\n  service a(server)[¤] in g\n  service b(server)[b] in g\n  a:R -[¤]- L:b", 3 },
        { "requirementDiagram\nrequirement \"¤\" {\nid: 1\ntext: \"¤\"\n}", 2 },
        { "sequenceDiagram\nparticipant A as ¤\nparticipant B@{\"alias\": \"¤\"}\nactor C\nA->>B: ¤\nnote over A: ¤\nloop ¤\nB->>C: x\nend", 7 },
        { "erDiagram\nA[\"¤\"] {\n  int n \"¤\"\n}\nA ||--o{ B : \"¤\"", 3 },
        { "classDiagram\nclass A[\"¤\"] {\n  +x ¤\n}\nnote for A \"¤\"", 3 },
        { "flowchart TB\na[\"¤\"] -- \"¤\" --> b", 2 },
    };

    [Theory]
    [MemberData(nameof(Labels))]
    public void Tags_StyleTheirWords_WithMarkdownOnAndOff(string source, int labels) {
        foreach (string label in new[] { One, Two })
            foreach (string always in new[] { "true", "false" }) {
                string text = "---\nconfig:\n  markdownAlwaysOn: " + always + "\n---\n" + source.Replace("¤", label, StringComparison.Ordinal);
                PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(text, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
                Run[] drawn = Runs(scene);
                Assert.Equal(labels, drawn.Count(static run => run.Value.Trim() == "bold" && run.Bold));
                Assert.Equal(labels, drawn.Count(static run => run.Value.Trim() == "ital" && run.Italic));
                float size = drawn.First(static run => run.Value.Trim() == "ital").Size;
                Assert.Equal(labels, drawn.Count(run => run.Value == "2" && run.Size < size));
            }
    }

    [Theory]
    [InlineData("architecture-beta\n  service a(server)[**a** <b>bold</b>]", "**a**")]
    [InlineData("sequenceDiagram\nA->>B: **a** <b>bold</b>", "**a**")]
    [InlineData("requirementDiagram\nrequirement r {\ntext: \"**a** <b>bold</b>\"\n}", "Text: **a**")]
    [InlineData("erDiagram\nA {\nint n \"**a** <b>bold</b>\"\n}", "**a**")]
    public void WithMarkdownOff_ItsMarksStayAsWritten(string source, string written) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  markdownAlwaysOn: false\n---\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains(Runs(scene), run => run.Value.Trim() == written);
        Assert.Contains(Runs(scene), static run => run.Value.Trim() == "bold" && run.Bold);
    }

    [Fact]
    public void MarkdownString_IsReadWithMarkdownOff() {
        foreach (string source in new[] { "requirementDiagram\nrequirement r {\ntext: \"`**bold** x`\"\n}", "erDiagram\nA {\nint n \"`**bold** x`\"\n}" }) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  markdownAlwaysOn: false\n---\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            Assert.Contains(Runs(scene), static run => run.Value.Trim() == "bold" && run.Bold);
        }
    }

    /// <summary>A name in angle brackets is no tag, and a line break alone needs no styled text.</summary>
    [Theory]
    [InlineData("List<string>", "List<string>")]
    [InlineData("a < b", "a < b")]
    [InlineData("one<br/>two", "one")]
    public void NoStyle_LeavesTheTextWhole(string label, string drawn) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nA->>B: " + label, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains(Runs(scene), run => run.Value == drawn && !run.Bold && !run.Italic);
    }

    private readonly record struct Run(string Value, bool Bold, bool Italic, float Size);

    private static Run[] Runs(PixelScene scene) => [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()
        .Where(static element => element.Name.LocalName == "text")
        .Select(static text => new Run(text.Value, text.Attribute("font-weight")?.Value == "bold", text.Attribute("font-style")?.Value == "italic",
            float.Parse(text.Attribute("font-size")!.Value, CultureInfo.InvariantCulture)))];
}
