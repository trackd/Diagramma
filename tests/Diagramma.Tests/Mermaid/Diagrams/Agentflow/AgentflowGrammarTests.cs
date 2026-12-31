using Diagramma.Mermaid;
using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Agentflow;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>Whole sources, accepted or refused, and read into the same nodes, flows and edges, as Mermaid 13.0.0 does.</summary>
public sealed class AgentflowGrammarTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "grammar.json")));
    private static readonly JsonElement[] s_cases = [.. Corpus.RootElement.GetProperty("cases").EnumerateArray()];

    public static TheoryData<string> Cases() => new(s_cases.Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void Source_IsReadAsMermaidDoes(string id) {
        JsonElement entry = s_cases.Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        using MermaidDocument document = SceneParser.Parse(source);
        // Read here alone: a `;` ends a style with a `#` colour too (deliberate-differences.json).
        Assert.Equal(entry.GetProperty("error").GetBoolean() && id is not ("ends-5" or "ends-7"), document.HasErrors);
        Assert.Equal(source, document.Source);
        if (entry.GetProperty("error").GetBoolean())
            return;
        var nodes = new List<string>();
        var flows = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            (node.IsFlow ? flows : nodes).Add($"{node.Id} = {Drawn(node.GetLabelText())} in {(node.TryGetParent(out AgentflowNode parent) ? parent.Id.ToString() : "")}");
        Assert.Equal(Names(entry, "nodes", "label"), nodes.Order(StringComparer.Ordinal));
        Assert.Equal(Names(entry, "flows", "title"), flows.Order(StringComparer.Ordinal));
        var edges = new List<string>();
        foreach (AgentflowEdge edge in document.Descendants<AgentflowEdge>())
            edges.Add($"{Id(edge.From)} > {Id(edge.To)}");
        Assert.Equal(entry.GetProperty("edges").EnumerateArray()
            .Select(edge => $"{edge.GetProperty("from").GetString()} > {edge.GetProperty("to").GetString()}"), edges);
        Assert.NotNull(MermaidDiagram.Arrange(document));

        // An edge's id used as a link end is no node.
        string Id(AgentflowNode node) {
            ref readonly FlowchartNodeData data = ref document.Table<FlowchartNodeData>().Items[document.Row(node.Node.Index).Payload];
            return data.GeneratedId ?? document.Text(data.Id).ToString();
        }
    }

    private static IEnumerable<string> Names(JsonElement entry, string list, string label) => entry.GetProperty(list).EnumerateArray()
        .Select(node => $"{node.GetProperty("id").GetString()} = {Drawn(node.GetProperty(label).GetString()!)} in {node.GetProperty("parent").GetString()}").Order(StringComparer.Ordinal);

    // Mermaid changes line ends and entities before it parses, we do when the label is drawn.
    private static string Drawn(string label) => MermaidText.Decode(label).ReplaceLineEndings("\n");

    /// <summary>What Mermaid accepts but we do not draw is reported, not dropped without a word.</summary>
    [Theory]
    [InlineData("agentflow\nflow f[T]\na\nend\nconnector f[Other]", DiagnosticCode.NotRendered, "Other")]
    [InlineData("agentflow\na@{ shape: icon }", DiagnosticCode.AgentflowShapeUnsupported, "icon")]
    [InlineData("agentflow\na e1@--> b\ne1 --> c", null, "e1")]
    public void UndrawnPart_HasAWarning(string source, DiagnosticCode? code, string text) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.False(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning
            && (code is null || diagnostic.Code == code) && document.Text(diagnostic.Span).Contains(text, StringComparison.Ordinal));
    }

    /// <summary>A label that is never closed is read again behind its first line, with what was cut from it still in its place.</summary>
    [Theory]
    [InlineData("a[x%%c\nfoo --> bar", "bar foo")]
    [InlineData("a[x%%{q}%%c\nfoo --> bar", "bar foo")]
    [InlineData("a[\"x%%{q}%%c\nfoo --> bar", "bar foo")]
    [InlineData("a-->|x%%c\nfoo --> bar", "a bar foo")]
    [InlineData("a -- \"x%%{q}%%c\nfoo --> bar", "a bar foo")]
    [InlineData("click a \"x%%{q}%%c\nfoo --> bar", "bar foo")]
    [InlineData("click a \"u\" \"x%%{q}%%c\nfoo --> bar", "bar foo")]
    [InlineData("flow \"x%%{q}%%c\nfoo --> bar\nend", "bar foo")]
    [InlineData("flow f[x%%{q}%%c\nfoo --> bar\nend", "bar f foo")]
    [InlineData("connector f[x%%{q}%%c\nfoo --> bar", "bar foo")]
    public void UnclosedLabel_LeavesTheNextLinesAsWritten(string body, string ids) {
        using MermaidDocument document = SceneParser.Parse("agentflow\n" + body);
        Assert.True(document.HasErrors);
        var found = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>()) {
            string id = node.Id.ToString();
            if (!id.Contains('\n')) // the name that has no end
                found.Add(id);
        }
        Assert.Equal(ids, string.Join(' ', found.Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData("flow f[a\nfoo\nend\nf --> b")]
    [InlineData("flow f[\"a\nfoo\nend\nf --> b")]
    [InlineData("flow f[a(b]\nfoo\nend\nf --> b")]
    public void BrokenTitle_LeavesTheFlowItsId(string body) {
        using MermaidDocument document = SceneParser.Parse("agentflow\n" + body);
        Assert.True(document.HasErrors);
        var nodes = new List<AgentflowNode>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add(node);
        Assert.Equal("f", Assert.Single(nodes, node => node.IsFlow).Id.ToString());
        Assert.Equal("f", (Assert.Single(nodes, node => node.Id.SequenceEqual("foo")).TryGetParent(out AgentflowNode parent) ? parent.Id.ToString() : null));
    }

    [Fact]
    public void FlowOpenedTwice_TakesTheDirectionOfTheOneThatEndsLast() {
        using MermaidDocument document = SceneParser.Parse("agentflow\nflow f\ndirection LR\nflow f\ndirection TB\nend\nend");
        Assert.False(document.HasErrors);
        foreach (FlowchartSubgraph flow in document.Descendants<FlowchartSubgraph>())
            Assert.Equal(DiagramDirection.LeftToRight, flow.Direction);
    }

    /// <summary>However a source is cut off, every span stays in it and every text can be read.</summary>
    [Theory]
    [InlineData("agentflow LR\nflow f[\"`M`\"]\nflow \"`g`\"\na[\"x\"]\nend\nend")]
    [InlineData("agentflow\nflow \"`M`\" [\"`t`\"]@{ view: collapsed }\nend\nconnector \"`c`\"[\"`t`\"]")]
    [InlineData("agentflow\na[\"`m`\"] e1@-- \"`x`\" --> b((y)):::k & c{{\"z\"}} -->|\"`p`\"| d@{ shape: tool, label: \"q\" }")]
    [InlineData("agentflow\nclick a,b href \"u\" \"t\" _blank\nclick a call f(x) \"t\"\nstyle a fill:#f00;\nclassDef k fill:red\nlinkStyle 0 stroke:red")]
    [InlineData("agentflow\naccTitle: T\naccDescr { a\nb }\na[x%%{q}%% %% c\ny] -- l%%{q}%%m --> b\nflow f%%{q}%%g[t%%c\nu]\na\nend")]
    [InlineData("agent%%{x}%%flow\r\na@{\r\n label: |\r\n  x\r\n}\r\nglobal\r\nb[/ \"q\" /]\r\nend")]
    public void TruncatedSource_KeepsEverySpanInside(string source) {
        for (int length = 0; length <= source.Length; length++) {
            string cut = source[..length];
            using MermaidDocument document = SceneParser.Parse(cut);
            for (int row = 0; row < document.NodeCount; row++) {
                SourceSpan span = document.Row(row).Span;
                Assert.True(span.Start >= 0 && span.End <= cut.Length, $"Row {row} of '{cut}'.");
            }
            foreach (Diagnostic diagnostic in document.Diagnostics)
                Assert.True(diagnostic.Span.Start >= 0 && diagnostic.Span.End <= cut.Length, $"{diagnostic.Code} in '{cut}'.");
            foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
                _ = $"{node.Id}{node.GetLabelText()}{document.Text(node.IdSpan)}";
            foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
                _ = document.Text(node.LabelSpan);
            foreach (AgentflowEdge edge in document.Descendants<AgentflowEdge>())
                _ = edge.Id.ToString();
            foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>())
                _ = $"{edge.Label}{document.Text(edge.LabelSpan)}";
            foreach (Click click in document.Descendants<Click>())
                _ = $"{click.Value}{click.Tooltip}{click.Arguments}";
            OrNull.Arrange(document);
        }
    }

    /// <summary>Where we keep what Mermaid loses: a class name behind an id with a comma belongs to that id.</summary>
    [Fact]
    public void ClassBehindAnIdWithAComma_IsKept() {
        using MermaidDocument document = SceneParser.Parse("agentflow\na,b:::k");
        Assert.False(document.HasErrors);
        var nodes = new List<string>();
        foreach (AgentflowNode node in document.Descendants<AgentflowNode>())
            nodes.Add($"{node.Id}:{string.Join(' ', node.Classes.ToArray())}");
        Assert.Equal(["a,b:k"], nodes);
    }

    /// <summary>Sources without links, flows or generated ids take no memory of their own once the context has grown.</summary>
    [Theory]
    [InlineData("agentflow LR\na[One]\nb(Two)\nc{\"Three\"}")]
    [InlineData("agentflow LR\nstyle a fill:red\nclassDef k fill:red,stroke:blue\nlinkStyle default stroke:red")]
    [InlineData("agentflow LR\naccTitle: T\naccDescr: D\n%% c\na%%{init: {}}%%b")]
    [InlineData("agentflow LR\na@{ label: \"x y\", k: 1 }")]
    [InlineData("agentflow LR\na@{\n  k: v\n  j: 2\n}")]
    [InlineData("agentflow LR\na[x %% c\ny]")]
    public void Reparse_AllocatesNothing(string source) {
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }
}
