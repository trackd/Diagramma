using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

/// <summary>
/// Cynefin rows checked against Mermaid 13.0.0 (diagram-cynefin parser and limits.spec.ts) and drawn as it draws them in Edge.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed partial class CynefinRowTests {
    private const string Body = "complex \"Experiment\"\ncomplicated \"Analyze\"\nconfusion \"Investigate\"\ncomplex --> complicated: \"Learn\"\n";

    /// <summary><c>cynefin:</c> or <c>cynefin-beta:</c> starts the same drawing as the bare header.</summary>
    [Theory]
    [InlineData("cynefin:")]
    [InlineData("cynefin-beta:")]
    public void HeaderColon_DrawsAsTheHeader(string header) {
        string plain = Svg("cynefin-beta\n" + Body);
        Assert.Equal(plain, Svg(header + "\n" + Body));
    }

    /// <summary>
    /// A word after the colon is stray text: Mermaid 13.0.0 rejects <c>cynefin-beta: anything</c> at <c>anything</c> (column 15)
    /// and <c>cynefin: x y</c> at <c>x</c> (probed with parse), and so does Diagramma.
    /// </summary>
    [Theory]
    [InlineData("cynefin-beta: anything at all", 14)]
    [InlineData("cynefin: x y", 9)]
    public void HeaderColon_RefusesAWordAfterIt(string header, int column) {
        using var context = new MermaidParserContext();
        using MermaidDocument document = context.ParseReused(header + "\n" + Body);
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal(column, document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error).Span.Start);
    }

    /// <summary>
    /// Items count against the node budget and transitions against the edge budget; the first item or transition over it fails
    /// the diagram, rather than being dropped, as Mermaid 13 reports its cap (limits.spec.ts).
    /// </summary>
    [Fact]
    public void Budgets_FailAtTheFirstItemOrTransitionOverThem() {
        using var context = new MermaidParserContext();
        using MermaidDocument items = context.ParseReused("cynefin-beta\ncomplex \"a\" \"b\" \"c\"");
        Assert.Null(OrNull.Arrange(items, new PixelLayoutOptions { MaxNodes = 2 }));
        Assert.Contains(items.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.TooManyNodes);

        using MermaidDocument moves = context.ParseReused("cynefin-beta\ncomplex --> clear\nclear --> chaotic");
        Assert.Null(OrNull.Arrange(moves, new PixelLayoutOptions { MaxEdges = 1 }));
        Assert.Contains(moves.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.TooManyEdges);
        Assert.NotNull(MermaidDiagram.Arrange("cynefin-beta\ncomplex \"a\" \"b\"\ncomplex --> clear", new PixelLayoutOptions { MaxNodes = 2, MaxEdges = 1 }));
    }

    /// <summary>A word too long for its domain breaks in it, as at a narrow width; Mermaid 13 grows the canvas past the domain for it.</summary>
    [Fact]
    public void ALongWord_BreaksInsideItsDomain() {
        string word = string.Concat(Enumerable.Repeat("unbreakable", 9));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"cynefin-beta\nclear \"{word}\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string svg = new ImageRenderer().RenderSvg(scene);
        Assert.DoesNotContain(word, svg);
        MatchCollection lines = LineOfWord().Matches(svg);
        Assert.True(lines.Count > 1);
        Assert.Equal(word, string.Concat(lines.Select(static line => line.Groups[1].Value)));
    }

    [GeneratedRegex(">([unbreakl]{2,})</t")]
    private static partial Regex LineOfWord();

    private static string Svg(string source) =>
        SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)), new RasterOptions());
}
