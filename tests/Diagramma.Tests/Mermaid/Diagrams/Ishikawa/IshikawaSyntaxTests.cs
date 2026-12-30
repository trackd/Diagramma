using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Ishikawa;

[Collection(SerialAllocations.Name)]
public sealed class IshikawaSyntaxTests {
    /// <summary>Each line's depth and text.</summary>
    private static string[] Lines(MermaidDocument document) {
        var lines = new List<string>();
        foreach (IshikawaNode node in document.Descendants<IshikawaNode>()) {
            int depth = 0;
            for (SyntaxNode above = node.Node; above.Parent.Is<IshikawaNode>(); above = above.Parent)
                depth++;
            lines.Add(depth + ":" + node.Text.ToString());
        }
        return [.. lines];
    }

    [Theory]
    [InlineData("ishikawa Effect\n a\n  b", "0:Effect", "1:a", "2:b")]
    [InlineData("ISHIKAWA-beta\n   Effect\na\n b", "0:Effect", "1:a", "2:b")]
    [InlineData("ishikawa-beta%% comment\nE\n a", "0:E", "1:a")]
    [InlineData("ishikawa\u2028E\n a", "0:E", "1:a")]
    [InlineData("%%\n\nishikawa\nE", "0:E")]
    [InlineData("ishikawa\nE\n ishikawas", "0:E", "1:ishikawas")]
    [InlineData("ishikawa\nE\naccTitle: x\ntitle y", "0:E", "1:accTitle: x", "1:title y")]
    [InlineData("ishikawa\r\nE\r\n a\r\n\r\n  b", "0:E", "1:a", "2:b")]
    public void Lines_AreTheEffectAndItsCauses(string source, params string[] lines) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(lines, Lines(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("ishikawa\nE\n\ta\n  b\n   c", "0:E", "1:a", "2:b", "3:c")]
    [InlineData("ishikawa\nE\n    a\n  b\n   c\n      d", "0:E", "1:a", "1:b", "1:c", "2:d")]
    public void Indents_CountEachBlankOnce_FromTheFirstCause(string source, params string[] lines) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(lines, Lines(document));
    }

    [Theory]
    [InlineData("ishikawa\nE\n a\n\n\n b")]
    [InlineData("ishikawa\nE\n a\n   \n \n b")]
    [InlineData("ishikawa\nE\n a\n%%\n b")]
    [InlineData("ishikawa\nE\n a\n%%\n%%\n%%\n b")]
    public void BlankAndCommentLines_MayStandBetweenCauses(string source) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["0:E", "1:a", "1:b"], Lines(document));
    }

    [Theory]
    [InlineData("ishikawa\n\nE\n a", "E")]
    [InlineData("ishikawa \nE\n a", "E")]
    [InlineData("ishikawa\nE\n%%\n\n a", "a")]
    public void TextAfterAnUnpairedBlankLine_IsAnErrorButRead(string source, string at) {
        using MermaidDocument document = SceneParser.Parse(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.UnexpectedToken, at), (diagnostic.Code, document.Text(diagnostic.Span).ToString()));
        Assert.Equal(["0:E", "1:a"], Lines(document));
        Assert.Null(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("ishikawa\nE\n Ishikawa x\n a", "Ishikawa x")]
    [InlineData("ishikawa\nE\nishikawa-beta\n a", "ishikawa-beta")]
    [InlineData("ishikawa\nE\n\n\nishikawa\n a", "ishikawa")]
    public void ALineWithTheKeyword_IsAnErrorOnce(string source, string at) {
        using MermaidDocument document = SceneParser.Parse(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.UnexpectedToken, at), (diagnostic.Code, document.Text(diagnostic.Span).ToString()));
        Assert.Equal(["0:E", "1:a"], Lines(document));
    }

    /// <summary>Mermaid 13's keyword ends in <c>\b</c>, and what is glued to it is the effect's text.</summary>
    [Theory]
    [InlineData("ishikawa-betax\n a", "-betax")]
    [InlineData("ishikawa:\n a", ":")]
    [InlineData("ishikawa-\n a", "-")]
    [InlineData("ISHIKAWA-BETA;\n a", ";")]
    public void TextGluedToTheHeader_IsTheEffect(string source, string effect) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.False(document.HasErrors);
        Assert.Equal(["0:" + effect, "1:a"], Lines(document));
    }

    [Fact]
    public void HeaderAlone_IsAnError() {
        using MermaidDocument document = SceneParser.Parse("ishikawa");
        Assert.Equal(DiagnosticCode.EmptyDiagram, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void InlineDirectives_AreNotDrawn() =>
        Assert.Equal(["E", "ab"], MermaidDiagram.Arrange("ishikawa\nE\n a%%{init: {}}%%b").Parts.Select(static part => part.Text));

    [Theory]
    [InlineData("ishikawa\n\"E\"\n \"a\" b \"c\"", "\"E\"", "\"a\" b \"c\"")]
    [InlineData("ishikawa\n`E`\n fa:fa-car", "`E`", "fa:fa-car")]
    [InlineData("ishikawa\n**E**\n \"`a *b*`\"", "**E**", "a b")]
    [InlineData("%%{init: {\"markdownAlwaysOn\": true}}%%\nishikawa\n**E**\n \"a *b*\"", "E", "\"a b\"")]
    [InlineData("---\nconfig:\n  ishikawa:\n    markdownAlwaysOn: true\n---\nishikawa\n**E**\n - a", "E", "\u2022 a")]
    public void Texts_AreDrawnAsWritten_ButForMarkdownStrings(string source, params string[] texts) =>
        Assert.Equal(texts, MermaidDiagram.Arrange(source).Parts.Select(static part => part.Text));

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("ishikawa-beta\nEffect\n");
        for (int i = 0; i < 40; i++)
            builder.Append(' ', 1 + (i % 4)).Append("cause ").Append(i).Append("\n%%\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        Assert.Empty(context.Parse(source).Diagnostics.ToArray());
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
        Assert.Equal(41, Lines(context.Parse(source)).Length);
    }

    /// <summary>
    /// The head is outlined in the line colour, as the spine (13.0.0 styles: <c>stroke: var(--_l)</c>, lineColor): #1f2240 in
    /// the default theme, #333333 in the classic one, #e8e9f7 in dark.
    /// </summary>
    [Theory]
    [InlineData("", 0x1f2240)]
    [InlineData("---\nconfig:\n  theme: dark\n---\n", 0xe8e9f7)]
    public void Head_IsOutlinedInTheLineColour(string front, int line) {
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(front + "ishikawa-beta\n  Effect\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new Diagramma.Rendering.RasterOptions());
        Assert.Contains("fill=\"none\" stroke=\"#" + line.ToString("x6", System.Globalization.CultureInfo.InvariantCulture) + "\"", svg, StringComparison.Ordinal);
        string classic = Diagramma.Imaging.SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("ishikawa-beta\n  Effect\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic })), new Diagramma.Rendering.RasterOptions());
        Assert.Contains("fill=\"none\" stroke=\"#333333\"", classic, StringComparison.Ordinal);
    }
}
