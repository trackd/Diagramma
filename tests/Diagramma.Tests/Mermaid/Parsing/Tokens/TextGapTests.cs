using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

/// <summary>
/// What a jison lexer matched inside a text without returning a token (<c>accDescr {}</c>, xychart's dead markdown rule) is not
/// part of the label, as in Mermaid 13: the tokens on either side are joined.
/// </summary>
public sealed class TextGapTests {
    private const string DeadRule = "`)                                    { this.pushState(md_string); }\n<md_string>(?:(?!`\").)+                  { return MD_STR; }\n<md_string>(?:`";

    [Theory]
    [InlineData("quadrantChart\nquadrant-1 a accDescr {} b\n", "a b")]
    [InlineData("quadrantChart\nx-axis a accDescr {} b --> c accDescr {} d accDescr {} e\n", "a b")]
    [InlineData("quadrantChart\nx-axis a accDescr {} b --> c accDescr {} d accDescr {} e\n", "c d e")]
    [InlineData("quadrantChart\np accDescr {} q: [0.5, 0.5]\n", "p q")]
    [InlineData("xychart\ntitle a" + DeadRule + " b\nbar [1]", "a b")]
    [InlineData("xychart\ntitle a accDescr {} b\nbar [1]", "a b")]
    [InlineData("xychart\nx-axis t accDescr {} u [c accDescr {} d]\nbar [1]", "t u")]
    [InlineData("xychart\nx-axis t accDescr {} u [c accDescr {} d]\nbar [1]", "c d")]
    public void GlueInsideText_IsNotDrawn(string source, string expected) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] texts = [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(svg + "text")
            .Select(static text => string.Join(' ', text.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)))];
        Assert.Contains(expected, texts);
        Assert.DoesNotContain(texts, static text => text.Contains("accDescr", StringComparison.Ordinal) || text.Contains("md_string", StringComparison.Ordinal));
    }

    [Fact]
    public void PlainText_RecordsNoGap() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("quadrantChart\nquadrant-1 a b\nx-axis c --> d\n");
        Assert.True(document.TableItems<TextGap>().IsEmpty);
        document = context.ParseReused("xychart\ntitle a b\nx-axis [c, d]\nbar [1, 2]");
        Assert.True(document.TableItems<TextGap>().IsEmpty);
    }

    [Fact]
    public void Gap_IsLeftOutOnceWhenTheTextIsReadAgain() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("xychart\nx-axis [c accDescr {} d]\nbar [1]");
        // The categories are read twice: once to check the statement, then for their rows.
        SourceSpan category = default;
        foreach (CartesianCategory node in document.Descendants<CartesianCategory>())
            category = node.Node.Span;
        Assert.Equal("c  d", TextGaps.Text(document, category, stackalloc char[16]).ToString());
        Assert.Equal("c  d", TextGaps.Text(document, category, stackalloc char[2]).ToString());
    }
}
