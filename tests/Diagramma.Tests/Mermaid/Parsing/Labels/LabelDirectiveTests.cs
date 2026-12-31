using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>
/// Mermaid 13 cuts every directive from the whole text before a lexer reads it (core parser-kit/source-view.ts, as v12's
/// <c>removeDirectives</c> did), so a directive written inside a label is not part of it: <c>ab%%{init: {}}%%cd</c> is <c>abcd</c>.
/// </summary>
public sealed class LabelDirectiveTests {
    private const string Directive = "%%{init: {}}%%";

    [Theory]
    [InlineData("architecture-beta\nservice a(server)[ab" + Directive + "cd]")]
    [InlineData("C4Context\nPerson(a, \"ab" + Directive + "cd\")")]
    [InlineData("classDiagram\nclass A[\"ab" + Directive + "cd\"]")]
    [InlineData("gitGraph\ncommit id: \"ab" + Directive + "cd\"")]
    [InlineData("packet\n0-15: \"ab" + Directive + "cd\"")]
    [InlineData("pie\n\"ab" + Directive + "cd\" : 5")]
    [InlineData("quadrantChart\nx-axis ab" + Directive + "cd\nPoint: [0.5, 0.5]")]
    [InlineData("radar-beta\naxis a[\"ab" + Directive + "cd\"], b, c\ncurve x{1,2,3}")]
    [InlineData("treemap\n\"ab" + Directive + "cd\": 5")]
    [InlineData("treeView-beta\nab" + Directive + "cd")]
    [InlineData("venn-beta\nset A[\"ab" + Directive + "cd\"]")]
    [InlineData("wardley-beta\ncomponent ab" + Directive + "cd [0.5, 0.5]")]
    [InlineData("wardley-beta\ncomponent \"ab" + Directive + "cd\" [0.5, 0.5]")]
    [InlineData("railroad-ebnf\nrule = \"ab" + Directive + "cd\" ;")]
    [InlineData("railroad-beta\nrule = terminal(\"ab" + Directive + "cd\") ;")]
    [InlineData("cynefin-beta\ncomplex\n  \"ab" + Directive + "cd\"")]
    [InlineData("xychart\nx-axis [\"ab" + Directive + "cd\", b]\nbar [1,2]")]
    public void DirectiveInsideALabel_IsCutFromIt(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">abcd<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("%%{", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("wardley-beta\ncomponent ab" + Directive + "cd [0.5, 0.5]")]
    [InlineData("railroad-ebnf\nrule = \"ab" + Directive + "cd\" ;")]
    [InlineData("cynefin-beta\ncomplex\n  \"ab" + Directive + "cd\"")]
    public void DirectiveCutFromALabel_IsStillRead(string source) {
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        int directives = 0;
        for (int row = 0; row < document.NodeCount; row++)
            directives += document.Row(row).Kind == SyntaxKind.Directive ? 1 : 0;
        Assert.Equal(1, directives);
        Assert.Equal(source, document.Source);
    }
}
