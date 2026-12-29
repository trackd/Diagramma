using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

/// <summary>
/// The cell drawing is Mermaid 13's outline (diagram-mindmap's ascii.ts, shared/ascii/outline.ts). The cases are Mermaid's own, from
/// packages/conformance/src/mindmap/ascii.spec.ts and the e2e fixtures it reads, and the rules of the outline: labels wrapped at 25 cells
/// (<c>maxNodeWidth</c> 200 px in cells of 8 px), connectors without dashes when the drawing is wider than the columns, and the front
/// matter title centred over it.
/// </summary>
public sealed class MindmapOutlineTests {
    private static string Draw(string source, int width = 80, CellCharset charset = CellCharset.Unicode) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width }));
        return scene.ToText(charset);
    }

    [Fact]
    public void RepeatedNames_StayUnderTheirOwnParents() =>
        Assert.Equal("Plan\n├── Build\n│   └── Cost\n└── Run\n    └── Cost", Draw("mindmap\n  Plan\n    Build\n      Cost\n    Run\n      Cost"));

    [Theory]
    [InlineData(CellCharset.Unicode, "The root\n└── child1\n    ├── child2\n    └── child3")]
    [InlineData(CellCharset.Ascii, "The root\n`-- child1\n    |-- child2\n    `-- child3")]
    public void Grandchildren_AreDrawnInEitherCharset(CellCharset charset, string expected) =>
        Assert.Equal(expected, Draw("mindmap\n  The root\n    child1\n      child2\n      child3", charset: charset));

    [Theory]
    [InlineData(CellCharset.Unicode, '│')]
    [InlineData(CellCharset.Ascii, '|')]
    public void MultilineLabels_ContinueUnderTheirConnector(CellCharset charset, char bar) =>
        Assert.Equal(bar + "   👩‍🔬界", Draw("mindmap\n  Plan\n    Build<br/>👩‍🔬界\n      Draft\n    Run", charset: charset).Split('\n')[2]);

    [Fact]
    public void ADeepBranch_ShortensItsConnectorsToFit() {
        const string source = "mindmap\n  root\n    L1\n      L2\n        L3\n          L4\n            L5\n              L6";
        Assert.Equal("          └ L6", Draw(source, 14).Split('\n')[^1]);
        Assert.Equal("                    └── L6", Draw(source, 80).Split('\n')[^1]);
        Assert.Equal("root", Draw("mindmap\n  root"));
    }

    [Fact]
    public void AnOutlineWiderThanAsked_IsDrawnWhole_AndWarns() {
        // Mermaid 13 draws the narrow outline at 13 columns too, and warns ASCII_TOO_WIDE.
        const string source = "mindmap\n  root\n    L1\n      L2\n        L3\n          L4\n            L5\n              L6";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 13 }));
        Assert.Equal(Draw(source, 14), scene.ToText());
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
        using var fits = new MermaidParserContext();
        MermaidDocument fitting = fits.Parse(source);
        MermaidDiagram.ArrangeText(fitting, new TextLayoutOptions { Width = 14 });
        Assert.DoesNotContain(fitting.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.CellsTooWide);
    }

    [Fact]
    public void LongLabels_WrapAt25Cells_AndALongWordIsSplit() =>
        Assert.Equal(
            "Root node with a long\nlabel that wraps\nsomewhere\n├── Averyveryveryveryverylong\n│   wordthatkeepsgoing more\n└── E",
            Draw("mindmap\n  root((Root node with a long label that wraps somewhere))\n    Averyveryveryveryverylongwordthatkeepsgoing more\n    E"));

    [Fact]
    public void TheFrontMatterTitle_IsCentredOverTheOutline() =>
        Assert.Equal("  A very long mindmap\n    title that wraps\nR\n└ Alpha beta gamma delta\n  epsilon",
            Draw("---\ntitle: A very long mindmap title that wraps\n---\nmindmap\n  R\n    Alpha beta gamma delta epsilon", 20));

    [Fact]
    public void ShapesIconsAndClasses_AreOmitted_AndBlanksCollapse() =>
        Assert.Equal("r\n├── bang\n├── cloud\n├── x y\n└── [x]",
            Draw("mindmap\n  r\n    b))bang((\n    c)cloud(\n    ::icon(fa fa-unknown)\n    :::cls\n    d[\"x   y\"]\n    e[\"[x]\"]"));

    [Theory]
    [InlineData(CellCharset.Unicode, "root\n├ • an item that wraps past\n│   the width\n│   ◦ nested\n├ ◦\n└ ▶")]
    [InlineData(CellCharset.Ascii, "root\n| - an item that wraps past\n|   the width\n|   - nested\n| ◦\n` ▶")]
    public void ListItems_HangUnderTheirText_AndOnlyTheirBulletsAreMarks(CellCharset charset, string expected) =>
        Assert.Equal(expected, Draw("mindmap\n  root\n    a[\"`- an item that wraps past the width\n      - nested`\"]\n    ◦\n    ▶", 24, charset));

    [Fact]
    public void Nodes_AreTextShapesLinkedToTheirParents() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("mindmap\n  root\n    a\n    b"));
        Assert.Equal(3, scene.Shapes.Length);
        Assert.All(scene.Shapes.ToArray(), shape => Assert.Equal(ShapeKind.Text, shape.Kind));
        Assert.Equal([(0, 1), (0, 2)], scene.Links.ToArray().Select(link => (link.From, link.To)));
        Assert.Equal((4, 1), (scene.Shapes.Span[1].X, scene.Shapes.Span[1].Y));
    }
}
