using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// Blanks inside a label as Mermaid 13.0.0 draws them (core text/label.ts <c>collapsed</c> and <c>tidy</c>, text/label-source.ts
/// <c>RE_BLANK_LINES</c>): a run of spaces and tabs is one space, and a blank line of the source is no line.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class LabelBlankTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Theory]
    [InlineData("flowchart LR\n A[\"a  b\"] -->|c \t d| B[x]\n", "a b|c d")]
    [InlineData("flowchart LR\n A[\"<b>a </b> b\"]\n", "a b")]
    [InlineData("classDiagram\n class A[\"a  b\"]\n A : +foo  bar\n", "a b|+foo bar")]
    [InlineData("stateDiagram-v2\n A: a  b\n A --> B: c  d\n", "a b|c d")]
    [InlineData("kanban\n t[a  b]\n  x[c  d]\n", "a b|c d")]
    [InlineData("mindmap\n root((a  b))\n", "a b")]
    [InlineData("pie title a  b\n \"c  d\": 1\n \"e\": 2\n", "a b|c d")]
    [InlineData("sankey\na  b,c  d,3\n", "a b 3|c d 3")]
    [InlineData("treemap-beta\n\"a  b\"\n  \"c  d\": 3\n", "a b|c d")]
    [InlineData("zenuml\n title a  b\n A.foo()\n", "a b")]
    // A railroad string is what the grammar matches, a commit's id, a tag and a tree view's name are names, and JSON shows data:
    // 13.0.0 keeps their blanks as written.
    [InlineData("gitGraph\n commit id: \"a  b\" tag: \"c  d\"\n", "a  b|c  d")]
    [InlineData("treeView-beta\n \"a  b\"\n", "a  b")]
    [InlineData("railroad-beta\nr = sequence(terminal(\"c  d\"), nonterminal(\"e  f\")) ;\n", "c  d|e  f")]
    [InlineData("json\n{\"a  b\":\"c  d\"}\n", "a  b|c  d")]
    public void Mermaid13_RunOfBlanks_IsOneBlank(string source, string expected) {
        // A styled label is drawn in runs, each its own text element.
        string[] drawn = [.. Draw(source).Descendants(Svg + "text").Select(static text => text.Value)];
        string all = string.Concat(drawn);
        Assert.All(expected.Split('|'), label => Assert.Contains(label, label == "a b" && !drawn.Contains(label) ? all : string.Join('|', drawn), StringComparison.Ordinal));
        Assert.Equal(expected.Contains("  ", StringComparison.Ordinal), all.Contains("  ", StringComparison.Ordinal));
    }

    // Two names that differ only in blanks stay two nodes.
    [Fact]
    public void FoldedNames_StayApart() {
        XElement svg = Draw("sankey\na  b,c,3\na b,c,2\n");
        Assert.Equal(["a b 2", "a b 3"], svg.Descendants(Svg + "text").Select(static text => text.Value).Where(static text => text.StartsWith('a')).Order());
    }

    [Fact]
    public void WardleyNamesWithOtherBlanks_AreTwoComponents() {
        const string source = "wardley-beta\ncomponent \"a  b\" [0.5, 0.5]\ncomponent \"a b\" [0.2, 0.2]\n\"a  b\" -> \"a b\"\n";
        XElement svg = Draw(source);
        Assert.Equal(2, svg.Descendants(Svg + "text").Count(static text => text.Value == "a b"));
        Assert.Equal(1, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)).Parts.Count(static part => part.Kind == ScenePartKind.Edge));
        string text = MermaidDiagram.ArrangeText(source).ToText(CellCharset.Unicode);
        Assert.Equal(2, text.Split("a b  (component)").Length - 1);
    }

    [Fact]
    public void XyCategoriesWithOtherBlanks_StayApartInText() {
        string text = MermaidDiagram.ArrangeText("xychart\nx-axis [\"a  b\", \"a b\"]\nbar [1, 2]\n").ToText(CellCharset.Unicode);
        Assert.Contains(text.Split('\n'), static line => line.Split("a b").Length == 3);
        Assert.DoesNotContain("(a b, 1)", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("radar-beta\naxis B[\"x\n\ny\"], C, D\ncurve c{1,2,3}\n", "radar-beta\naxis B[\"x\ny\"], C, D\ncurve c{1,2,3}\n")]
    [InlineData("pie\n \"x\n\ny\": 1\n \"e\": 2\n", "pie\n \"x\ny\": 1\n \"e\": 2\n")]
    [InlineData("architecture-beta\n service s(server)[\"x\n\ny\"]\n", "architecture-beta\n service s(server)[\"x\ny\"]\n")]
    [InlineData("classDiagram\n class A[\"x\n\ny\"]\n", "classDiagram\n class A[\"x\ny\"]\n")]
    public void Mermaid13_BlankSourceLineInALabel_IsNoLine(string blank, string plain) => Assert.Equal(Draw(plain).ToString(), Draw(blank).ToString());

    // `<br><br>` is written, so its empty line stays.
    [Fact]
    public void Mermaid13_WrittenEmptyLine_Stays() =>
        Assert.NotEqual(Draw("radar-beta\naxis B[\"x<br>y\"], C, D\ncurve c{1,2,3}\n").ToString(), Draw("radar-beta\naxis B[\"x<br><br>y\"], C, D\ncurve c{1,2,3}\n").ToString());

    // A blank at the end of a section's name cannot be seen, so the section goes on (deliberate-differences.json).
    [Fact]
    public void JourneySection_WithABlankAtItsEnd_IsTheSameSection() =>
        Assert.Equal(Draw("journey\n section A\n  x: 3: Me\n section A\n  y: 4: Me\n").ToString(), Draw("journey\n section A\n  x: 3: Me\n section A  \n  y: 4: Me\n").ToString());

    [Theory]
    [InlineData("stroke-dasharray:4 2", false)]
    [InlineData("stroke-width:3", false)]
    [InlineData("stroke:#ff0000,stroke-dasharray:4 2", true)]
    public void Mermaid13_JsonRow_IsOutlinedOnlyWithAStroke(string style, bool outlined) {
        string plain = Draw("json\n{\"a\":1,\"b\":2}\n").ToString();
        Assert.Equal(outlined, Draw($"json\n{{\"a\":1,\"b\":2}}\nstyle a {style}\n").ToString() != plain);
    }

    private static XElement Draw(string source) => XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
}
