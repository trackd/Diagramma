using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>A line break that the source writes inside a label, as Mermaid 13.0.0 reads it.</summary>
public sealed class BlankLabelLineTests {
    /// <summary>A blank line between written lines is not drawn (core text/label-source.ts <c>labelSource</c>).</summary>
    [Theory]
    [InlineData("xychart\ntitle \"{0}\"\nx-axis [a, b]\nbar [1, 2]")]
    [InlineData("xychart\nx-axis \"{0}\" [a, b]\nbar [1, 2]")]
    [InlineData("xychart\nx-axis [\"{0}\", b]\nbar [1, 2]")]
    [InlineData("xychart\nx-axis [a, b]\nbar \"{0}\" [1, 2]\nline \"x\" [1, 2]")]
    [InlineData("sankey\n\"{0}\",b,3")]
    [InlineData("C4Context\nPerson(a, \"{0}\", \"x\")")]
    public void BlankLine_IsLeftOut(string source) => Assert.Equal(Svg(source, "One\nTwo"), Svg(source, "One\n\nTwo"));

    [Fact]
    public void BlankLine_InATitleIsLeftOut() {
        const string source = "---\ntitle: \"{0}\"\n---\npie\n\"b\": 2";
        Assert.Equal(Svg(source, "One\\nTwo"), Svg(source, "One\\n\\nTwo"));
    }

    /// <summary>An id and a tag of a commit are one line, in which a browser shows a line break as a blank; it used to refuse the diagram.</summary>
    [Theory]
    [InlineData("gitGraph\ncommit id: \"{0}\"")]
    [InlineData("gitGraph\ncommit tag: \"{0}\"")]
    public void LineBreak_InACommitLabelIsABlank(string source) => Assert.Contains("One Two", Svg(source, "One\nTwo"), StringComparison.Ordinal);

    // The accessible title keeps the text as written.
    private static string Svg(string source, string label) {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source.Replace("{0}", label, StringComparison.Ordinal), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        int end = svg.IndexOf("</title>", StringComparison.Ordinal);
        return end < 0 ? svg : svg[end..];
    }
}
