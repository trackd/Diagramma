using System.Text;
using Diagramma.Layout;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Scopes nested in each other end as text. Each is laid out in the widths that those round it may leave it, and past 512 kept
/// drawings the same ones were laid out again at every level, so 17 composite states with regions never ended.
/// </summary>
public sealed class NestedScopeTests {
    private static string Regions(int levels) => Nested("stateDiagram-v2\n", "state s{0} {{\na{0} --> b{0} : t\n--\nc{0} --> d{0}\n", "}\n", levels);

    private static string Nested(string header, string open, string close, int levels) {
        var source = new StringBuilder(header);
        for (int i = 0; i < levels; i++)
            source.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, open, i);
        for (int i = 0; i < levels; i++)
            source.Append(close);
        return source.ToString();
    }

    private static TextScene? Render(string source, int width, out string? error) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width });
        // One scope more than the limit may be laid out, never a drawing's worth of them.
        Assert.InRange(GraphLayout.Router.t_scopeWork, 0, GraphLayout.Router.ScopeLimit + 1_000_000);
        error = null;
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Severity == DiagnosticSeverity.Error)
                error = diagnostic.Message;
        }
        return scene;
    }

    /// <summary>The name stands in the text, and not only as the start of a longer one (`d1` in `d16`).</summary>
    private static void AssertWritten(string name, string cells) {
        int at = -1;
        while ((at = cells.IndexOf(name, at + 1, StringComparison.Ordinal)) >= 0) {
            if (!char.IsAsciiDigit(cells[at + name.Length]))
                return;
        }
        Assert.Fail($"{name} is not in the text");
    }

    [Theory]
    [InlineData(17, 80)]
    [InlineData(13, 2000)]
    [InlineData(13, int.MaxValue)]
    public void StatesWithRegions_AreDrawn(int levels, int width) {
        TextScene? scene = Render(Regions(levels), width, out string? error);
        Assert.Null(error);
        Assert.Equal(((24 * levels) + 2, (12 * levels) + 9), (scene!.Width, scene.Height));
        for (int i = 0; i < levels; i++)
            AssertWritten($"d{i}", scene.ToText());
    }

    [Theory]
    [InlineData(32, 80, "larger than the cell path draws")]
    [InlineData(100, 2000, "nested in too many ways")]
    [InlineData(100, int.MaxValue, "nested in too many ways")]
    public void MoreStatesWithRegions_AreRefusedWithTheReason(int levels, int width, string reason) {
        Assert.Null(Render(Regions(levels), width, out string? error));
        Assert.Contains(reason, error);
        // The next render has a budget of its own.
        Assert.NotNull(Render(Regions(4), 80, out error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData("flowchart TB\n", "a{0} --> b{0}\nsubgraph t{0}\nc{0} --> d{0}\nend\nsubgraph s{0}\n", "end\n")]
    [InlineData("flowchart LR\n", "a{0} -->|x| b{0}\nz --> b{0}\nsubgraph s{0}\n", "end\n")]
    [InlineData("flowchart TB\n", "subgraph s{0}\ndirection LR\na{0} --> b{0} --> c{0}\n", "end\n")]
    [InlineData("stateDiagram-v2\n", "state s{0} {{\na{0} --> b{0} : t\n", "}\n")]
    [InlineData("flowchart TB\n", "subgraph s{0}\nsubgraph t{0}\nc{0} --> d{0}\nend\n", "end\n")]
    [InlineData("classDiagram\n", "namespace n{0} {{\nclass a{0}\nclass b{0}\n", "}\n")]
    [InlineData("C4Context\n", "Boundary(b{0}, \"B{0}\") {{\nSystem(s{0}, \"S\")\nSystem(t{0}, \"T\")\n", "}\n")]
    public void OtherNestedGroups_End(string header, string open, string close) {
        foreach (int levels in (ReadOnlySpan<int>)[17, 32, 100]) {
            foreach (int width in levels == 100 ? (ReadOnlySpan<int>)[80] : [80, 2000, int.MaxValue]) {
                TextScene? scene = Render(Nested(header, open, close, levels), width, out string? error);
                Assert.True(scene is not null || error is not null);
            }
        }
    }

    /// <summary>A scope's drawing kept from an earlier try brings its subgraphs' titles, which are written last: `t4` was lost here.</summary>
    [Theory]
    [InlineData(5, 80)]
    [InlineData(5, 2000)]
    [InlineData(10, 80)]
    public void EverySubgraph_KeepsItsTitle(int levels, int width) {
        TextScene? scene = Render(Nested("flowchart TB\n", "a{0} --> b{0}\nsubgraph t{0}\nc{0} --> d{0}\nend\nsubgraph s{0}\n", "end\n", levels), width, out string? error);
        Assert.Null(error);
        for (int i = 0; i < levels; i++) {
            AssertWritten($"s{i}", scene!.ToText());
            AssertWritten($"t{i}", scene.ToText());
        }
    }
}
