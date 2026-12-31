using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>What Mermaid 13.0.0's flowchart parser accepts and rejects, with the model it makes of it.</summary>
public sealed class FlowchartMermaid13Tests {
    /// <summary>Nodes (<c>id=label</c>), subgraphs (<c>id{members}</c>) and edges (<c>from&gt;to:label</c>), each in document order.</summary>
    private static string Model(MermaidDocument document) {
        var parts = new List<string>();
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>()) {
            ref FlowchartNodeData data = ref node.Node.Data<FlowchartNodeData>();
            string id = node.Id.ToString(), label = node.HasLabel ? FlowchartTextLayout.DecodeLabel(document, data.Label, data.LabelForm) : id;
            if (!node.IsSubgraph) {
                parts.Add(label == id ? id : $"{id}={label}");
                continue;
            }
            var members = new List<string>();
            foreach (SyntaxNode child in node.Node.Children()) {
                if (child.Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph)
                    members.Add(new FlowchartNode(child).Id.ToString());
            }
            parts.Add($"{id}{(label == id ? "" : "=" + label)}{{{string.Join(',', members)}}}");
        }
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>()) {
            ref FlowchartEdgeData data = ref edge.Node.Data<FlowchartEdgeData>();
            parts.Add($"{edge.From.Id}>{edge.To.Id}:{(edge.HasLabel ? FlowchartTextLayout.DecodeLabel(document, data.Label, data.LabelForm) : "")}");
        }
        return string.Join(' ', parts);
    }

    private static string Parse(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Equal(source, document.Source);
        return Model(document);
    }

    [Theory]
    // A comment is a whole line; directives are cut before comments, and a word they split is one word.
    [InlineData("graph\u2028TD\nA", "A")]
    [InlineData("flowchart LR\nA\n%% c %%{init:\n{}}%% d\nB", "A B")]
    [InlineData("flowchart LR\nA --> B\r\n  %% c\r\nB --> C", "A B C A>B: B>C:")]
    [InlineData("flowchart LR\nA %%{init: {}}%% --> B", "A B A>B:")]
    [InlineData("flowchart LR\nA%%{init: {}}%%B --> C", "AB C AB>C:")]
    [InlineData("flowchart LR\n%%{init: {}}%% A --> B", "A B A>B:")]
    [InlineData("flowchart LR\nsty%%{init: {}}%%le A fill:#f00;\nB", "A B")]
    [InlineData("flowchart LR\nA[\"one\n%% c\ntwo\"]", "A=one\n two")]
    // Text on a link runs to the closing link: separators and brackets are text.
    [InlineData("flowchart LR\nA -- x;y --> B", "A B A>B:x;y")]
    [InlineData("flowchart LR\nA -- x:#y; --> B", "A B A>B:x:#y;")]
    [InlineData("flowchart LR\nA -- #quot;q#quot; and #9829; --> B", "A B A>B:\"q\" and \u2665")]
    [InlineData("flowchart LR\nA == #35; ==> B", "A B A>B:#")]
    [InlineData("flowchart LR\nA -. #amp; .-> B", "A B A>B:&")]
    [InlineData("flowchart LR\nA -->|x;y| B", "A B A>B:x;y")]
    [InlineData("flowchart LR\nA -- a (b --> B", "A B A>B:a (b")]
    // A string may only start a label.
    [InlineData("flowchart LR\nA[\"a\" b]", "A=a b")]
    [InlineData("flowchart LR\nA -- \"x\" y --> B", "A B A>B:x y")]
    // A dash before a tag's bracket is the id's.
    [InlineData("graph TD;A_node-->odd->Vertex Text];", "A_node odd-=Vertex Text A_node>odd-:")]
    // YAML's single quotes.
    [InlineData("flowchart LR\nA@{ shape: 'rect', label: 'it''s, ok' }", "A=it's, ok")]
    public void Accepts(string source, string model) => Assert.Equal(model, Parse(source));

    [Theory]
    [InlineData("subgraph S\nx\nend\nsubgraph S\nx\ny\nend", "S{x,y} x y")]
    [InlineData("subgraph S [First]\nx\nend\nsubgraph S [Second]\ny\nend", "S=First{x,y} x y")]
    [InlineData("subgraph S\nsubgraph S\nx\nend\ny\nend", "S{x,y} x y")]
    [InlineData("subgraph A x\nend", "A x{}")]
    [InlineData("subgraph A\nx\nend\nsubgraph B\nx\nend", "A{x} x B{}")]
    [InlineData("subgraph A\nx\nsubgraph B\nx\nend\nend", "A{B} B{x} x")]
    [InlineData("subgraph A\nb-->B\na\nend\na-->c\nsubgraph B\nc\nend", "A{b,B,a} b B{c} c a b>B: a>c:")]
    [InlineData("A[l] --> B\nsubgraph A\nc\nend", "A{c} c B A>B:")]
    [InlineData("subgraph A [T]\nc\nend\nA[l]-->d", "A=T{c} c d A>d:")]
    [InlineData("subgraph A\nc\nend\nA@{ label: \"new\" }", "A{c} c")]
    public void SubgraphsDeclaredAgain_JoinTheFirst(string body, string model) => Assert.Equal(model, Parse("flowchart LR\n" + body));

    [Theory]
    [InlineData("C# --> F#", "C# F# C#>F#:")]
    [InlineData("a:#b", "a:#b")]
    [InlineData("a`b", "a`b")]
    [InlineData("R&D[Research] --> c", "R&D=Research c R&D>c:")]
    [InlineData("a & b-->c", "a b c a>c: b>c:")]
    [InlineData("a:::k&b-->c", "a c a>c:")]
    [InlineData("a;D;style a background:#fff;style D border:1px solid red;", "a D")]
    public void NodeNames_HoldTheCharactersMermaidReadsInThem(string body, string model) => Assert.Equal(model, Parse("flowchart LR\n" + body));

    [Fact]
    public void SubgraphDeclaredAgain_KeepsItsFirstDirection() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nsubgraph S\ndirection RL\nx\nend\nsubgraph S\ndirection TB\ny\nend");
        Assert.False(document.HasErrors);
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>()) {
            if (node.IsSubgraph)
                Assert.Equal(DiagramDirection.RightToLeft, node.Node.Data<FlowchartNodeData>().Direction);
        }
    }

    [Theory]
    // `%%` behind text is text, not a comment; a comment line is cut with its line break.
    [InlineData("flowchart LR\nA %% c\nB")]
    [InlineData("flowchart LR\nA --> B %% trailing")]
    [InlineData("flowchart LR\nA(x \"y\" z)")]
    [InlineData("flowchart LR\nA[\"a\"\"b\"]")]
    [InlineData("flowchart LR\nA[\"This is a \"()\" in text\"]")]
    [InlineData("flowchart LR\nA -->|a \"b\"| B")]
    [InlineData("flowchart LR\nA -->|a (b)| B")]
    [InlineData("flowchart LR\nA -- a -- b --> B")]
    [InlineData("flowchart LR\nA-->B\nlinkStyle 1 stroke:red")]
    [InlineData("flowchart LR\nA@{ shape: rect_left_inv_arrow }")]
    [InlineData("flowchart LR\nA@{ shape: lean_right }")]
    [InlineData("flowchart LR\nA@{ shape: Rect }")]
    [InlineData("flowchart LR\nA@{ shape: rounded,\n  label: \"x\" }")]
    [InlineData("flowchart LR\nA@{\n shape: rect, label: \"x\"\n}")]
    public void Rejects(string source) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
    }

    [Fact]
    public void LinkStyleNamesALinkWrittenAboveIt() {
        Parse("flowchart LR\nA & B --> C & D\nlinkStyle 3 stroke:red\nlinkStyle default stroke:blue");
        using var context = new MermaidParserContext();
        Assert.Contains(context.ParseReused("flowchart LR\nlinkStyle 0 stroke:red\nA --> B").Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.InvalidLinkStyle);
    }

    [Fact]
    public void CutText_KeepsDirectivesAndSpansWhereTheyAreWritten() {
        const string source = "flowchart LR\n%% one\nA %%{init: {\"theme\":\"dark\"}}%% --> B\n%% two\nB --> C";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        foreach (Directive directive in document.Descendants<Directive>())
            Assert.Equal("{\"theme\":\"dark\"}", directive.Arguments.ToString());
        Assert.Equal(DiagramTheme.ClassicDark.Background, MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme!.Background);
        foreach (FlowchartNode node in document.Descendants<FlowchartNode>())
            Assert.Equal(node.Id.ToString(), node.IdSpan.Of(source).ToString());
    }

    /// <summary>A scene outlives the document it came from, whose cut text is reused by the next parse.</summary>
    [Fact]
    public void Scene_SurvivesTheNextParse() {
        using var context = new MermaidParserContext();
        TextScene scene = MermaidDiagram.ArrangeText(context.ParseReused("flowchart LR\n%% c\nAlpha --> Beta"));
        string before = scene.SourceMemory.ToString();
        context.ParseReused("flowchart LR\n%% c\nOther --> Words");
        Assert.Equal(before, scene.SourceMemory.ToString());
    }

    [Fact]
    public void ReusedContext_ParsesCommentsAndReopenedSubgraphsWithoutAllocating() {
        const string source = "flowchart LR\n%% note\nsubgraph S\nA -- x;y --> B\nend\n%%{wrap}%%\nsubgraph S\nC@{ shape: rect, label: 'c' }\nend\nlinkStyle 0 stroke:red";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }

    [Fact]
    public void Text_ReadsEveryLabelAsMarkdownUnderMarkdownAlwaysOn() {
        // As the pixel path and Mermaid 13's text read them.
        const string source = "---\nconfig:\n  markdownAlwaysOn: true\n---\nflowchart LR\n  A[\"**Bold** and `code`\"] -->|\"*it*\"| B";
        string text = MermaidDiagram.ArrangeText(source)!.ToText(CellCharset.Unicode);
        Assert.Contains("Bold and code", text, StringComparison.Ordinal);
        Assert.Contains(" it ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("*", text, StringComparison.Ordinal);
        Assert.DoesNotContain("`", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("flowchart LR\nA[\"one<br><br>two<br>\"] --> B", 1)]
    [InlineData("flowchart LR\nA[\"`one\n\ntwo\n`\"] --> B", 0)]
    public void Text_DrawsTheLabelLinesMermaid13Draws(string source, int blankRows) {
        // labelSource: a closing <br> and a blank written line go; two <br>s in the middle keep their empty line.
        string[] rows = MermaidDiagram.ArrangeText(source)!.ToText(CellCharset.Unicode).Split('\n');
        int top = Array.FindIndex(rows, row => row.Contains("one", StringComparison.Ordinal));
        int bottom = Array.FindIndex(rows, row => row.Contains("two", StringComparison.Ordinal));
        Assert.Equal(blankRows, bottom - top - 1);
        Assert.StartsWith("└", rows[bottom + 1].TrimStart(), StringComparison.Ordinal);
    }
}
