using Diagramma.Layout;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// The cell path reads up to Mermaid 13's limits (<see cref="MermaidLimits"/>), not the old per-type caps; the few types that
/// keep a tighter cap say which and why.
/// </summary>
public sealed class SharedLimitsTests : IDisposable {
    private readonly MermaidParserContext _context = new();

    public void Dispose() => _context.Dispose();

    private MermaidDocument Parse(string source) => _context.Parse(source);

    private static string Lines(string header, int count, Func<int, string> line) {
        var source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < count; i++)
            source.Append(line(i)).Append('\n');
        return source.ToString();
    }

    [Fact]
    public void SequenceWithSeventeenParticipants_DrawsCells() {
        // The old cap was 16 participants: the 17th left the terminal with no drawing.
        MermaidDocument document = Parse(Lines("sequenceDiagram", 17, i => string.Create(CultureInfo.InvariantCulture, $"p{i}->>p{(i + 1) % 17}: m")));
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 240 });
        Assert.True(scene is not null, string.Join("; ", document.Diagnostics.ToArray()));
    }

    [Fact]
    public void SequenceWithManyMessagesAndNotes_DrawsCells() {
        // Past the old caps of 128 events and 32 notes.
        MermaidDocument document = Parse(Lines("sequenceDiagram", 150, i => i % 3 == 0 ? "Note over a: n" : "a->>b: m"));
        TextScene? scene = MermaidDiagram.ArrangeText(document);
        Assert.True(scene is not null, string.Join("; ", document.Diagnostics.ToArray()));
    }

    [Fact]
    public void FlowchartPastTheOldDepthAndLabelCaps_DrawsCells() {
        var source = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < 9; i++)
            source.Append(CultureInfo.InvariantCulture, $"subgraph g{i}\n");
        source.Append("a[\"").Append('x', 600).Append("\"] --> b\n");
        for (int i = 0; i < 9; i++)
            source.Append("end\n");
        MermaidDocument document = Parse(source.ToString());
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 240 });
        Assert.True(scene is not null, string.Join("; ", document.Diagnostics.ToArray()));
    }

    [Fact]
    public void GraphPastTheLayeredCellLayout_ReportsTooManyNodesWithTheReason() {
        MermaidDocument document = Parse(Lines("flowchart TD", MermaidLimits.MaxLayeredNodes + 1, i => string.Create(CultureInfo.InvariantCulture, $"n{i}")));
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Contains("1,024", error.Message, StringComparison.Ordinal);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    /// <summary>
    /// Mermaid 13.0.0 counts the nodes of these types alone: with <c>limits.maxNodes</c> 2 it draws each of them, and refuses a third
    /// node. Groups have as much room of their own here, so that a source of nothing but groups stays bounded too.
    /// </summary>
    [Theory]
    [InlineData("flowchart TB", "subgraph g{0}\n{1}end\n", "n{0} --> n{0}\n")]
    [InlineData("agentflow-beta TB", "flow g{0}[\"G\"]\n{1}end\n", "n{0}[\"N\"]\n")]
    [InlineData("classDiagram", "namespace G{0} {{\n{1}}}\n", "class n{0}\n")]
    [InlineData("erDiagram", "subgraph g{0}\n{1}end\n", "n{0}\n")]
    public void NodesAndGroups_HaveABudgetEach(string header, string group, string node) {
        Assert.True(Draws(2, 2));
        Assert.False(Draws(3, 2));
        Assert.False(Draws(2, 3));

        // A group past the nodes names one of them again; the nodes past the groups stand alone.
        bool Draws(int nodes, int groups) {
            var source = new StringBuilder(header).Append('\n');
            for (int i = 0; i < groups; i++)
                source.AppendFormat(CultureInfo.InvariantCulture, group, i, string.Format(CultureInfo.InvariantCulture, node, i % nodes));
            for (int i = groups; i < nodes; i++)
                source.AppendFormat(CultureInfo.InvariantCulture, node, i);
            MermaidDocument document = Parse(source.ToString());
            bool drawn = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 2 }) is not null;
            DiagnosticCode[] errors = [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Code)];
            Assert.Equal(drawn ? [] : [DiagnosticCode.TooManyNodes], errors);
            return drawn;
        }
    }

    [Fact]
    public void AsManyNodesAsMermaidTakes_DrawInGroups() {
        MermaidDocument document = Parse(Lines("flowchart TB", 2500, i => string.Create(CultureInfo.InvariantCulture, $"subgraph g{i}\na{i} --> b{i}\nc{i} --> d{i}\nend")));
        Assert.True(MermaidDiagram.Arrange(document) is not null, string.Join("; ", document.Diagnostics.ToArray()));
    }

    [Fact]
    public void BlockPastItsOwnCap_ReportsTheCapAndWhy() {
        MermaidDocument document = Parse(Lines("block-beta\ncolumns 8", BlockLowering.MaxNodes + 1, i => string.Create(CultureInfo.InvariantCulture, $"b{i}")));
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = MermaidLimits.MaxNodes }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Contains("At most 10,000 blocks", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Mermaid 13's edges, among few blocks and among all it draws: the search for ways stops at its budget, and a warning says how many edges run straight.</summary>
    [Theory]
    [InlineData(1000)]
    [InlineData(10_000)]
    public void BlockAtMermaidsLimits_DrawsWithDefaultOptions(int blocks) {
        string nodes = Lines("block-beta\ncolumns 40", blocks, i => string.Create(CultureInfo.InvariantCulture, $"b{i}"));
        MermaidDocument document = Parse(Lines(nodes.TrimEnd('\n'), 5000, i => string.Create(CultureInfo.InvariantCulture, $"b{i * 7 % blocks} --> b{((i * 13) + 5) % blocks}")));
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        Assert.Equal(5000, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
    }

    [Fact]
    public void LabelPastTheSharedLabelLimit_IsRefused() {
        MermaidDocument document = Parse("mindmap\n  root[\"" + new string('x', MermaidLimits.MaxLabelLength + 1) + "\"]\n");
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
