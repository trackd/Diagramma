using System.Globalization;

namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>A layout past <see cref="PixelLayoutOptions.MaxVertices"/> names that limit, in every type and engine that lays a graph out; no other failure does. The swimlane type has a work budget instead.</summary>
public sealed class LayoutBudgetTests {
    private static readonly (string Type, string Source)[] s_graphs = [
        ("flowchart", "flowchart LR\na[A] --> b[B]\nb --> c[C]"),
        ("agentflow", "agentflow-beta\nA --> B\nB --> C"),
        ("class", "classDiagram\nA <|-- B\nB <|-- C"),
        ("state", "stateDiagram-v2\nA --> B\nB --> C"),
        ("er", "erDiagram\nA ||--o{ B : has\nB ||--o{ C : has"),
        ("requirement", "requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\ntype: x\n}\nelement c {\ntype: x\n}\nb - satisfies -> a\nc - satisfies -> a"),
        ("usecase", "usecase-beta\nactor A\nA --> B\nA --> C"),
        ("mindmap", "mindmap\n  root\n    a\n    b"),
        ("json", "json\n{\"a\":{\"b\":{\"c\":1}}}"),
    ];

    public static TheoryData<string, string> Graphs() {
        var data = new TheoryData<string, string>();
        foreach ((string type, _) in s_graphs) {
            foreach (string engine in new[] { "default", "layered", "grid", "tidy-tree", "swimlane", "compass" }) {
                // A flowchart in lanes is laid out as the swimlane type is.
                if ((type, engine) is not ("flowchart", "swimlane"))
                    data.Add(type, engine);
            }
        }

        data.Add("architecture", "layered");
        data.Add("architecture", "grid");
        data.Add("architecture", "tidy-tree");
        data.Add("c4", "default");
        data.Add("c4-beta", "default");
        return data;
    }

    private static string Source(string type, string engine) {
        string source = type switch {
            "architecture" => "architecture-beta\nservice a(server)[A]\nservice b(server)[B]\nservice c(server)[C]\na:R -- L:b\nb:R -- L:c",
            "c4" => "C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nPerson(c, \"C\")\nRel(a, b, \"x\")\nRel(b, c, \"x\")",
            "c4-beta" => "c4-beta\ncontainer a \"A\"\ncontainer b \"B\"\ncontainer c \"C\"\na --> b\nb --> c",
            _ => s_graphs.First(graph => graph.Type == type).Source,
        };
        return engine == "default" ? source : $"---\nconfig:\n  layout: {engine}\n---\n{source}";
    }

    [Theory]
    [MemberData(nameof(Graphs))]
    public void LayoutPastMaxVertices_NamesTheLimitAndDrawsWithMore(string type, string engine) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(type, engine));
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxVertices = 2 }));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.TooManyVertices, error.Code);
        // The limit, and what this graph has, which is always more.
        const string Needs = "The layout needs at least ", Allows = " boxes, border crossings and bends, and PixelLayoutOptions.MaxVertices allows 2;";
        Assert.StartsWith(Needs, error.Message, StringComparison.Ordinal);
        Assert.Contains(Allows, error.Message, StringComparison.Ordinal);
        Assert.InRange(int.Parse(error.Message[Needs.Length..error.Message.IndexOf(Allows, StringComparison.Ordinal)], CultureInfo.InvariantCulture), 3, 100);
        Assert.True(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.False(document.HasErrors);
    }

    /// <summary>The budgets that the graphs of all types share name themselves too.</summary>
    [Theory]
    [InlineData(DiagnosticCode.TooManyNodes)]
    [InlineData(DiagnosticCode.TooManyEdges)]
    public void SharedBudget_NamesItself(DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\nactor A\nA --> B\nA --> C");
        Assert.False(document.HasErrors);
        var options = new PixelLayoutOptions();
        options = code == DiagnosticCode.TooManyNodes ? options with { MaxNodes = 2 } : options with { MaxEdges = 1 };
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Equal(code, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    /// <summary>A layout that was past the limit is no reason for the next one's failure, on the same thread.</summary>
    [Fact]
    public void FailureOfAnotherKind_DoesNotNameTheLimit() {
        using var context = new MermaidParserContext();
        Assert.Null(OrNull.Arrange(context.ParseReused(Source("flowchart", "default")), new PixelLayoutOptions { MaxVertices = 2 }));
        MermaidDocument document = context.ParseReused("%%{init: {'eventmodeling': {'padding': '3e9'}}}%%\neventmodeling");
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal(DiagnosticCode.LayoutFailed, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.False(Diagramma.Mermaid.Diagrams.MermaidLimits.FailRoute(document, default));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.TooManyVertices);
    }
}
