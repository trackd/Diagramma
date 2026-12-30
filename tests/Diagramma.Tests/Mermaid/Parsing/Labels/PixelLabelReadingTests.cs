using System.Numerics;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// Labels in pixels as Mermaid 13's SVG draws them: a journey's and a timeline's are read as the cells read them (only
/// <c>"`…`"</c> is markdown unless <c>markdownAlwaysOn</c> is set, so quotes and bare backticks are drawn as written), and a tag
/// drawn as written shows its <c>="x"</c> attribute quotes as <c>='x'</c> in every type but ZenUML.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class PixelLabelReadingTests {
    private static GeometryLabel[] Labels(string source, DiagramTheme? theme = null, float? availableWidth = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Default, Width = availableWidth }, null, out PixelSceneBuilder scene, out Vector2 _),
            string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        Assert.False(document.HasErrors);
        return [.. scene.Labels];
    }

    private static string[] Values(string source, DiagramTheme? theme = null) => [.. Labels(source, theme).Select(static label => label.Value.Trim())];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JourneyQuotesAndBackticks_AreDrawnAsWritten(bool mermaid13) {
        string[] values = Values("journey\n  title \"T\"\n  section \"S\"\n    `t`: 3: \"A\", `B`", mermaid13 ? DiagramTheme.Default : DiagramTheme.Classic);
        Assert.Contains("\"T\"", values);
        Assert.Contains("\"S\"", values);
        Assert.Contains("`t`", values);
        Assert.Contains("\"A\"", values);
        Assert.Contains("`B`", values);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimelineQuotesAndBackticks_AreDrawnAsWritten(bool mermaid13) {
        string[] values = Values("timeline\n  title \"T\"\n  section \"S\"\n    \"2002\" : `e`", mermaid13 ? DiagramTheme.Default : DiagramTheme.Classic);
        Assert.Contains("\"T\"", values);
        Assert.Contains("\"S\"", values);
        Assert.Contains("\"2002\"", values);
        Assert.Contains("`e`", values);
    }

    [Fact]
    public void AMarkdownString_IsMarkdown() {
        GeometryLabel[] labels = Labels("journey\n  section S\n    \"`**b** t`\": 3: A");
        Assert.Contains(labels, static label => label.Value.Trim() == "b" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains("e", Values("timeline\n  2002 : \"`**e**`\""));
    }

    /// <summary>A timeline's title, sections, periods and events draw their italic in every layout, as journey's do.</summary>
    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "")]
    [InlineData(false, " TD")]
    public void TimelineLabels_DrawTheirStyles(bool mermaid13, string direction) {
        GeometryLabel[] labels = Labels($"timeline{direction}\n  title <i>t</i> x\n  section <i>s</i> x\n    <i>p</i> x : \"`*e* x`\"",
            mermaid13 ? DiagramTheme.Default : DiagramTheme.Classic);
        foreach (string part in (string[])["t", "s", "p", "e"])
            Assert.Contains(labels, label => label.Value.Trim() == part && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(labels, static label => label.Value.Trim() == "x" && (label.Decoration & LabelDecoration.Italic) == 0);
    }

    [Fact]
    public void AnEmptyTimeline_DrawsItsTitlesStyle() =>
        Assert.Contains(Labels("timeline\n  title <b>t</b>"), static label => label.Value.Trim() == "t" && (label.Decoration & LabelDecoration.Bold) != 0);

    /// <summary>
    /// Mermaid 13 breaks a timeline label only between words: a word wider than its column stays whole and widens the column,
    /// so the next column starts after it (D558). Fitting to a narrow width still breaks it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALongTimelineWord_StaysWhole(bool mermaid13) {
        DiagramTheme theme = mermaid13 ? DiagramTheme.Default : DiagramTheme.Classic;
        const string Source = "timeline\n  section <span class=\"s\">Late</span>\n    2004 : averyveryveryveryverylongevent\n  section Next\n    2005 : e";
        GeometryLabel[] labels = Labels(Source, theme);
        GeometryLabel section = Assert.Single(labels, static label => label.Value.Contains("class='s'>Late</span>", StringComparison.Ordinal));
        GeometryLabel longEvent = Assert.Single(labels, static label => label.Value.Trim() == "averyveryveryveryverylongevent");
        GeometryLabel next = Assert.Single(labels, static label => label.Value.Trim() == "2005");
        Assert.True(next.X > section.X + section.Width && next.X > longEvent.X + longEvent.Width, $"{next.X} overlaps the column before it");
        Assert.DoesNotContain(Labels(Source, theme, availableWidth: 160), static label => label.Value.Trim() == "averyveryveryveryverylongevent");
    }

    [Fact]
    public void MarkdownAlwaysOn_ReadsBareBackticksAsCode() {
        const string Settings = "---\nconfig:\n  markdownAlwaysOn: true\n---\n";
        Assert.DoesNotContain(Values(Settings + "journey\n  section S\n    `t` x: 3: A"), static value => value.Contains('`'));
        Assert.DoesNotContain(Values(Settings + "timeline\n  2002 : x `c` y"), static value => value.Contains('`'));
    }

    [Theory]
    [InlineData("flowchart LR\n  A[\"<span class=\"c\">y</span>\"] -->|<span class=\"c\">y</span>| B")]
    [InlineData("classDiagram\n  class A[\"<span class=\"c\">y</span>\"]\n  A --> B : <span class=\"c\">y</span>")]
    [InlineData("stateDiagram-v2\n  A : <span class=\"c\">y</span>\n  A --> B : <span class=\"c\">y</span>")]
    [InlineData("erDiagram\n  A ||--o{ B : \"<span class=\"c\">y</span>\"")]
    [InlineData("C4Context\n  title <span class=\"c\">y</span>\n  Person(a, \"<span class=\"c\">y</span>\", \"<span class=\"c\">y</span>\")")]
    [InlineData("architecture-beta\n  service a(server)[<span class=\"c\">y</span>]")]
    [InlineData("kanban\n  todo[<span class=\"c\">y</span>]\n    t1[<span class=\"c\">y</span>]")]
    [InlineData("pie title <span class=\"c\">y</span>\n  \"<span class=\"c\">y</span>\" : 3\n  \"b\" : 2")]
    [InlineData("journey\n  title <span class=\"c\">y</span>\n  section <span class=\"c\">y</span>\n    <span class=\"c\">y</span>: 3: <span class=\"c\">y</span>")]
    [InlineData("timeline\n  title <span class=\"c\">y</span>\n  2002 : <span class=\"c\">y</span>")]
    [InlineData("mindmap\n  root[<span class=\"c\">y</span>]")]
    [InlineData("quadrantChart\n  title \"<span class=\"c\">y</span>\"\n  x-axis \"<span class=\"c\">y</span>\" --> b\n  quadrant-1 \"<span class=\"c\">y</span>\"")]
    public void ATagDrawnAsWritten_ShowsItsAttributeQuotesAsApostrophes(string source) {
        string drawn = string.Join(' ', Values(source));
        Assert.Contains("class='c'>y</span>", drawn);
        Assert.DoesNotContain("\"c\"", drawn);
    }

    /// <summary>Mermaid 13 draws a section named <c>""</c> with its quotes, in journey and timeline, in pixels and in cells.</summary>
    [Theory]
    [InlineData("journey\n  section \"\"\n    t: 3: A")]
    [InlineData("timeline\n  section \"\"\n    2002 : e")]
    public void ASectionOfEmptyQuotes_IsDrawnWithItsQuotes(string source) {
        Assert.Contains("\"\"", Values(source));
        Assert.True(MermaidDiagram.TryArrangeText(source, out TextScene? cells));
        Assert.Contains("\"\"", cells.ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void ZenUml_KeepsItsAttributeQuotes() =>
        Assert.Contains("class=\"c\">y</span>", string.Join(' ', Values("zenuml\n  title <span class=\"c\">y</span>\n  A->B: <span class=\"c\">y</span>")));
}
