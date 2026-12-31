using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// A journey's and a timeline's labels in cells, as Mermaid 13's label reader takes them: only <c>"`…`"</c> is markdown unless
/// <c>markdownAlwaysOn</c> is set (and then bare backticks are a code span), so quotes and bare backticks are drawn as written; a front matter title loses its blank lines.
/// </summary>
public sealed class CellLabelReadingTests {
    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) =>
        Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source)).ToText(charset);

    [Theory]
    [InlineData(CellCharset.Unicode, "\"S\"\n`t`  3  ●●●  \"A\", ▶")]
    [InlineData(CellCharset.Ascii, "\"S\"\n`t`  3  ***  \"A\", ▶")]
    public void JourneyQuotesAndBackticks_AreDrawnAsWritten(CellCharset charset, string expected) =>
        Assert.Equal(expected, Draw("journey\n  section \"S\"\n    `t`: 3: \"A\", ▶", charset));

    [Fact]
    public void TimelineQuotesAndBackticks_AreDrawnAsWritten() =>
        Assert.Equal("\"2002\"\n└─ `e`", Draw("timeline\n  \"2002\" : `e`"));

    [Fact]
    public void MarkdownAlwaysOn_ReadsEveryLabelAsMarkdown() =>
        Assert.Equal("a **b**\n2002\n└─ x c y", Draw("---\nconfig:\n  markdownAlwaysOn: true\n---\ntimeline\n  section `a **b**`\n    2002 : x `c` y"));

    [Fact]
    public void AFrontMatterTitle_LosesItsBlankLines() =>
        Assert.Equal("a\nb c\n\ns\nt  3  ●●●  A", Draw("---\ntitle: \"a\\n\\nb  c\"\n---\njourney\n  section s\n    t: 3: A"));
}
