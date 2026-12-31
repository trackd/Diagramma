using Diagramma.Mermaid;
using System.Reflection;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Json;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid;

/// <summary>The naming rules of STRUCTURE.md that a handle can be checked against, and the members that follow from them.</summary>
public sealed class SyntaxNamesTests {
    public static TheoryData<Type> Handles() {
        var types = new TheoryData<Type>();
        foreach (Type type in typeof(MermaidDocument).Assembly.GetExportedTypes()) {
            if (type is { IsValueType: true, IsGenericType: false, IsEnum: false } && type.Namespace!.StartsWith("Diagramma.Mermaid.", StringComparison.Ordinal)
                && type.GetProperty("Node")?.PropertyType == typeof(SyntaxNode))
                types.Add(type);
        }
        return types;
    }

    [Theory]
    [MemberData(nameof(Handles))]
    public void EveryHandle_FollowsTheRules(Type type) {
        const BindingFlags own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        Assert.Empty(type.GetConstructors());
        foreach (PropertyInfo property in type.GetProperties(own)) {
            string name = property.Name;
            Assert.False(name.StartsWith("Normalized", StringComparison.Ordinal), name + ": decoded text is GetXText().");
            Assert.NotEqual(typeof(string), property.PropertyType);
            Assert.NotEqual(typeof(SourceSpan?), property.PropertyType);
            if (property.PropertyType == typeof(bool))
                Assert.True(name.StartsWith("Is", StringComparison.Ordinal) || name.StartsWith("Has", StringComparison.Ordinal), name);
            // A keyword's span may have a HasX in place of a text.
            if (property.PropertyType == typeof(SourceSpan) && name.EndsWith("Span", StringComparison.Ordinal))
                Assert.True(type.GetProperty(name[..^4]) is not null || type.GetProperty("Has" + name[..^4]) is not null, name + " has no text.");
        }
    }

    private static T Only<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        T? only = null;
        foreach (T node in document.Descendants<T>()) {
            Assert.Null(only);
            only = node;
        }
        return only!.Value;
    }

    [Theory]
    [InlineData("flowchart LR\nA x==x B", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Cross, FlowchartArrowHead.Cross)]
    [InlineData("flowchart LR\nA -.- B", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.None)]
    [InlineData("flowchart LR\nA ~~~ B", FlowchartEdgeStroke.Invisible, FlowchartArrowHead.None, FlowchartArrowHead.None)]
    [InlineData("block\nA ==> B", FlowchartEdgeStroke.Thick, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("block\nA -.-> B", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("block\nA-- \"x\" --o B", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Circle)]
    public void FlowchartAndBlockLinks_SayTheSame(string source, FlowchartEdgeStroke line, FlowchartArrowHead from, FlowchartArrowHead to) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        (FlowchartEdgeStroke, FlowchartArrowHead, FlowchartArrowHead) actual;
        if (source.StartsWith("block", StringComparison.Ordinal)) {
            BlockEdge edge = Only<BlockEdge>(document);
            actual = (edge.Line, edge.FromEnd, edge.ToEnd);
        }
        else {
            FlowchartEdge edge = Only<FlowchartEdge>(document);
            actual = (edge.Line, edge.FromEnd, edge.ToEnd);
        }
        Assert.Equal((line, from, to), actual);
    }

    [Fact]
    public void ArchitectureAndUsecaseEnds_UseTheSameValues() {
        using var context = new MermaidParserContext();
        ArchitectureEdge edge = Only<ArchitectureEdge>(context.ParseReused("architecture-beta\nservice a\nservice b\na:R --> L:b"));
        Assert.Equal((FlowchartArrowHead.None, FlowchartArrowHead.Arrow, false, false), (edge.FromEnd, edge.ToEnd, edge.IsFromGroup, edge.IsToGroup));
        UsecaseRelation relation = Only<UsecaseRelation>(context.ParseReused("usecase-beta\nactor A\nA --> Buy"));
        Assert.Equal((FlowchartArrowHead.None, FlowchartArrowHead.Arrow, false), (relation.FromEnd, relation.ToEnd, relation.HasId));
    }

    [Fact]
    public void OptionalText_SaysWhetherItIsThere() {
        using var context = new MermaidParserContext();
        bool[] ids = new bool[2];
        int at = 0;
        foreach (FlowchartEdge edge in context.ParseReused("flowchart LR\nA e1@--> B\nB --> C").Descendants<FlowchartEdge>())
            ids[at++] = edge.HasId;
        Assert.Equal([true, false], ids);
        Assert.True(Only<BlockEdge>(context.ParseReused("block\nA -- \"x\" --> B")).HasLabel);
        Assert.False(Only<BlockEdge>(context.ParseReused("block\nA --> B")).HasLabel);
        Assert.True(Only<ClassRelation>(context.ParseReused("classDiagram\nA --> B : x")).HasLabel);
        Assert.False(Only<ClassRelation>(context.ParseReused("classDiagram\nA --> B")).HasLabel);
        const string git = "gitGraph\ncommit\nbranch b\ncommit\ncheckout main\nmerge b";
        Assert.False(Only<GitMerge>(context.ParseReused(git)).HasId);
        Assert.True(Only<GitMerge>(context.ParseReused(git + " id: \"m\"")).HasId);
        StateNote note = Only<StateNote>(context.ParseReused("stateDiagram-v2\na\nnote \"text\" as n1"));
        Assert.True(note.HasId);
        Assert.Equal("n1", note.Id.ToString());
        Assert.False(Only<StateNote>(context.ParseReused("stateDiagram-v2\na\nnote right of a : text")).HasId);
        bool found = false;
        foreach (JsonDatum datum in context.ParseReused("json-beta\n{ \"a\": 1 }").Descendants<JsonDatum>())
            found |= datum.HasReferenceName || !datum.ReferenceNameSpan.IsEmpty;
        Assert.False(found);
    }

    [Fact]
    public void WhatMayBeMissing_IsTriedFor() {
        using var context = new MermaidParserContext();
        EntityRelationship relationship = Only<EntityRelationship>(context.ParseReused("erDiagram\nA ||--o{ B : has"));
        Assert.True(relationship.TryGetFrom(out EntityNode from));
        Assert.True(relationship.TryGetTo(out EntityNode to));
        Assert.Equal(("A", "B", "A", "B"), (from.Name.ToString(), to.Name.ToString(), relationship.From.ToString(), relationship.To.ToString()));

        MermaidDocument zen = context.ParseReused("zenuml\nA.run()");
        Assert.False(Only<ZenUmlDiagram>(zen).TryGetStarter(out _));
        ZenUmlStatement call = Only<ZenUmlStatement>(zen);
        Assert.False(call.TryGetFrom(out _));
        Assert.True(call.TryGetTo(out ZenUmlParticipant receiver));
        Assert.Equal("A", receiver.GetNameText());
        Assert.False(receiver.TryGetGroup(out _));
        Assert.False(receiver.TryGetCreation(out _));
        Assert.Equal(("run", "run"), (call.Method.ToString(), call.GetMethodText()));

        foreach (AgentflowNode node in context.ParseReused("agentflow\na --> b").Descendants<AgentflowNode>())
            Assert.False(node.TryGetCollapsedInto(out _));
    }

    [Fact]
    public void Autonumber_HasOneNumberForItsStartAndStep() {
        using var context = new MermaidParserContext();
        SequenceAutonumber numbers = Only<SequenceAutonumber>(context.ParseReused("sequenceDiagram\nautonumber 1.5 0.5\nA->>B: x"));
        Assert.Equal((1.5, 0.5), (numbers.Start, numbers.Step));
        numbers = Only<SequenceAutonumber>(context.ParseReused("sequenceDiagram\nautonumber\nA->>B: x"));
        Assert.Equal((null, null), (numbers.Start, numbers.Step));
    }

    [Theory]
    [InlineData("pie\ntitle T\n\"a\": 1")]
    [InlineData("gantt\ntitle T")]
    [InlineData("journey\ntitle T")]
    [InlineData("timeline\ntitle T")]
    [InlineData("packet\ntitle T\n0-3: \"a\"")]
    [InlineData("quadrantChart\ntitle T")]
    [InlineData("radar-beta\ntitle T\naxis a, b, c")]
    [InlineData("xychart-beta\ntitle T\nbar [1]")]
    [InlineData("C4Context\ntitle T")]
    [InlineData("c4-beta\ntitle T")]
    [InlineData("sequenceDiagram\ntitle T")]
    public void EveryTypesTitle_IsATitle(string source) {
        using var context = new MermaidParserContext();
        Title title = Only<Title>(context.ParseReused(source));
        Assert.Equal((SyntaxKind.Title, "T", "T"), (title.Node.Kind, title.Text.ToString(), title.GetText()));
    }

    [Theory]
    [InlineData(DiagramType.Flowchart, "flowchart", "graph")]
    [InlineData(DiagramType.Sequence, "sequenceDiagram")]
    [InlineData(DiagramType.ClassDiagram, "classDiagram")]
    [InlineData(DiagramType.StateDiagram, "stateDiagram-v2", "stateDiagram")]
    [InlineData(DiagramType.EntityDiagram, "erDiagram")]
    [InlineData(DiagramType.Gantt, "gantt")]
    [InlineData(DiagramType.PieChart, "pie")]
    [InlineData(DiagramType.XyChart, "xychart", "xychart-beta")]
    [InlineData(DiagramType.Quadrant, "quadrantChart")]
    [InlineData(DiagramType.Radar, "radar-beta")]
    [InlineData(DiagramType.Sankey, "sankey", "sankey-beta")]
    [InlineData(DiagramType.Treemap, "treemap", "treemap-beta")]
    [InlineData(DiagramType.Timeline, "timeline")]
    [InlineData(DiagramType.Journey, "journey")]
    [InlineData(DiagramType.Kanban, "kanban")]
    [InlineData(DiagramType.Mindmap, "mindmap")]
    [InlineData(DiagramType.GitGraph, "gitGraph")]
    [InlineData(DiagramType.Requirements, "requirementDiagram")]
    [InlineData(DiagramType.Architecture, "architecture-beta")]
    [InlineData(DiagramType.Block, "block", "block-beta")]
    [InlineData(DiagramType.C4, "C4Context", "C4Container", "C4Component", "C4Dynamic", "C4Deployment", "c4-beta")]
    [InlineData(DiagramType.Packet, "packet", "packet-beta")]
    [InlineData(DiagramType.Info, "info")]
    [InlineData(DiagramType.Agentflow, "agentflow", "agentflow-beta")]
    [InlineData(DiagramType.Cynefin, "cynefin", "cynefin-beta")]
    [InlineData(DiagramType.EventModeling, "eventmodeling")]
    [InlineData(DiagramType.Ishikawa, "ishikawa", "ishikawa-beta")]
    [InlineData(DiagramType.Json, "json", "json-beta", "yaml", "yaml-beta")]
    [InlineData(DiagramType.Railroad, "railroad-beta", "railroad-ebnf-beta", "railroad-abnf-beta", "railroad-peg-beta")]
    [InlineData(DiagramType.Swimlane, "swimlane-beta")]
    [InlineData(DiagramType.TreeView, "treeView-beta")]
    [InlineData(DiagramType.UseCase, "usecase-beta")]
    [InlineData(DiagramType.Venn, "venn-beta")]
    [InlineData(DiagramType.Wardley, "wardley-beta")]
    [InlineData(DiagramType.ZenUml, "zenuml")]
    public void Type_IsWhatTheFirstLineNames(DiagramType type, params string[] headers) {
        using var context = new MermaidParserContext();
        foreach (string header in headers) {
            Assert.Equal(type, context.ParseReused(header + "\n").Type);
            Assert.Equal(type, context.ParseReused("---\ntitle: T\n---\n%% comment\n" + header + "\n").Type);
        }
        Assert.Null(context.ParseReused("nothing").Type);
        Assert.Null(context.ParseReused("").Type);
    }

    /// <summary>A type has the name of the call that starts it in code. Mermaid's `info` has nothing to build.</summary>
    [Fact]
    public void DiagramType_HasTheNamesOfTheCalls() {
        string[] calls = [.. typeof(MermaidDiagram).GetMethods().Where(static m => m.IsStatic && m.ReturnType.IsAssignableTo(typeof(MermaidBuilder))).Select(static m => m.Name).Distinct()];
        Assert.Equal(Enum.GetNames<DiagramType>().Where(static name => name != nameof(DiagramType.Info)).Order(StringComparer.Ordinal), calls.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("flowchart LR\nA & B --> C & A\nC --> A")]
    [InlineData("agentflow\nA & B --> C & A\nC --> A")]
    public void FlowchartLinks_SayWhereEachNamesItsEnds(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        int line = source.IndexOf('A', source.IndexOf('\n')), last = source.LastIndexOf('C');
        var links = new List<(int From, int To)>();
        foreach (FlowchartEdge edge in document.Descendants<FlowchartEdge>()) {
            Assert.Equal(edge.From.Id.ToString(), document.Text(edge.FromSpan).ToString());
            Assert.Equal(edge.To.Id.ToString(), document.Text(edge.ToSpan).ToString());
            links.Add((edge.FromSpan.Start, edge.ToSpan.Start));
        }
        Assert.Equal([(line, line + 10), (line, line + 14), (line + 4, line + 10), (line + 4, line + 14), (last, last + 6)], links);
    }

    [Fact]
    public void SequenceBoxes_AreNumberedInOrder() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nbox Same\nparticipant A\nend\nbox Same\nparticipant B\nend");
        var ordinals = new List<int>();
        foreach (SequenceBox box in document.Descendants<SequenceBox>())
            ordinals.Add(box.Ordinal);
        Assert.Equal([0, 1], ordinals);
    }

    [Fact]
    public void Parse_GivesADocumentOfTheCallersOwn() {
        MermaidDocument first = MermaidDocument.Parse("pie\n\"a\" : x"), second = MermaidDocument.Parse("flowchart LR\nA --> B".AsSpan());
        Assert.Equal(DiagramType.PieChart, first.Type);
        Assert.True(first.HasErrors);
        Assert.Equal(DiagramType.Flowchart, second.Type);
        first.Dispose();
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.HasErrors);
        Assert.True(MermaidDiagram.TryArrange(second, out _));
        second.Dispose();
        Assert.Throws<ArgumentNullException>(() => MermaidDocument.Parse((string)null!));
    }

    [Fact]
    public void ADisposedDocument_SaysSo() {
        var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"a\" : x");
        Assert.True(document.HasErrors);
        document.Dispose(); // the context's: it stays
        Assert.True(document.HasErrors);
        Assert.True(context.ParseReused("pie\n\"a\" : x").HasErrors);
        context.Dispose();
        context.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.HasErrors);
        Assert.Throws<ObjectDisposedException>(() => document.Source);
        Assert.Throws<ObjectDisposedException>(() => document.GetDiagnostics());
        Assert.Throws<ObjectDisposedException>(() => document.Type);
        Assert.Throws<ObjectDisposedException>(() => document.Root);
        Assert.Throws<ObjectDisposedException>(() => document.GetLineColumn(0));
        Assert.Throws<ObjectDisposedException>(() => document.TryGetTitle(out _));
        Assert.Throws<ObjectDisposedException>(() => OrNull.Arrange(document));
        Assert.Throws<ObjectDisposedException>(() => context.ParseReused("pie"));
    }

    [Fact]
    public void DefaultSequences_AreEmpty() {
        foreach (SyntaxNode _ in default(SyntaxChildren))
            Assert.Fail("A default list has no children.");
        foreach (FlowchartNode _ in default(SyntaxChildren<FlowchartNode>))
            Assert.Fail("A default list has no children.");
        foreach (FlowchartNode _ in default(SyntaxDescendants<FlowchartNode>))
            Assert.Fail("A default list has no descendants.");
    }

    [Fact]
    public void AStructuredYamlKey_HasAHandle() {
        using var context = new MermaidParserContext();
        JsonKey key = Only<JsonKey>(context.ParseReused("yaml\n{[1, 2]: value}"));
        Assert.Equal("[1, 2]", key.Node.Text.ToString());
        Assert.Equal("[1, 2]", key.Value.RawText.ToString());
    }
}
