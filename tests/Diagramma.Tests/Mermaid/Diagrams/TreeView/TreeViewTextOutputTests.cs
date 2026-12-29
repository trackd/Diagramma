using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

/// <summary>
/// Tree view text output: Mermaid 13's tree(1) outline (diagram-treeview's ascii.ts), descriptions in a column after the widest name,
/// and a one-cell gutter that marks a highlighted row (<c>▶</c>, <c>&gt;</c> in ASCII) when any row is highlighted.
/// </summary>
public sealed class TreeViewTextOutputTests {
    private const string Highlighted = "treeView-beta\nsrc/\n  App.tsx :::highlight ## main\n  index.js\nREADME.md";

    private static string Draw(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        return Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);
    }

    /// <summary>
    /// The text drawing keeps Mermaid 13's default limits, 10,000 nodes and 100 levels under a top node (limits.spec.ts), reported at
    /// the first node over either. A tree 100 levels deep is wider than the 240 columns of the cell path (a deliberate difference).
    /// </summary>
    [Theory]
    [InlineData(101, 0, 101)]
    [InlineData(0, 10_000, -1)]
    [InlineData(0, 10_001, 10_000)]
    public void Text_KeepsMermaid13sDefaultLimits(int depth, int count, int offending) {
        string[] lines = depth > 0
            ? [.. Enumerable.Range(0, depth + 1).Select(i => new string(' ', i + 1) + "n")]
            : [.. Enumerable.Repeat(" n", count)];
        string source = "treeView-beta\n" + string.Join('\n', lines);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        if (offending < 0) {
            Assert.NotNull(scene);
            Assert.False(document.HasErrors);
            return;
        }
        Assert.Null(scene);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(depth > 0 ? DiagnosticCode.NestingTooDeep : DiagnosticCode.TooManyNodes, error.Code);
        Assert.Equal("treeView-beta\n".Length + lines.Take(offending).Sum(line => line.Length + 1) + lines[offending].IndexOf('n', StringComparison.Ordinal), error.Span.Start);
    }

    [Fact]
    public void Highlight_MarksItsRowInTheGutter() {
        Assert.Equal("""
             src/
            ▶├── App.tsx   main
             └── index.js
             README.md
            """, Draw(Highlighted, CellCharset.Unicode));
    }

    [Fact]
    public void Highlight_InAscii_IsTheOutlineWithAnAngleMark() {
        Assert.Equal("""
             src/
            >|-- App.tsx   main
             `-- index.js
             README.md
            """, Draw(Highlighted, CellCharset.Ascii));
    }

    [Fact]
    public void NoHighlight_HasNoGutter() {
        Assert.Equal("""
            src/
            └── index.js
            """, Draw("treeView-beta\nsrc/\n  index.js", CellCharset.Unicode));
    }
}
