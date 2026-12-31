namespace Diagramma.Tests.Mermaid;

public sealed class TypedChildrenTests {
    private static T First<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        foreach (T node in document.Descendants<T>())
            return node;
        throw new InvalidOperationException();
    }

    private static int Count<T>(SyntaxChildren<T> children) where T : struct, ISyntaxNode<T> {
        int count = 0;
        foreach (T _ in children)
            count++;
        return count;
    }

    [Fact]
    public void NamedEnumerators_YieldOnlyTheirChildren() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass Box {\n  <<interface>>\n  +int size\n  +add(T item) bool\n}");
        ClassDeclaration box = First<ClassDeclaration>(document);
        Assert.Equal(2, Count(box.Members));
        Assert.Equal(1, Count(box.Annotations));

        document = context.ParseReused("erDiagram\nA {\n  int id PK\n  string name\n}");
        Assert.Equal(["id", "name"], First<EntityDeclaration>(document).Fields.ToList(field => field.Name.ToString()));

        document = context.ParseReused("timeline\nsection One\n2020 : a : b\n     : c\n2021 : d");
        TimelineSection section = First<TimelineSection>(document);
        Assert.Equal(2, Count(section.Periods));
        Assert.Equal(["a", "b", "c"], First<TimelinePeriod>(document).Events.ToList(item => item.Text.ToString()));

        document = context.ParseReused("xychart\nx-axis [a, b]\nbar [1, 2]");
        Assert.Equal(2, Count(First<CartesianSeries>(document).Values));
    }

    [Fact]
    public void Children_OfTDoesNotEnterNestedScopes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA\nsubgraph S\n  B\n  subgraph T\n    C\n  end\nend");
        FlowchartSubgraph s = First<FlowchartSubgraph>(document);
        var ids = new List<string>();
        foreach (FlowchartNode node in s.Node.Children<FlowchartNode>())
            ids.Add(node.Id.ToString());
        Assert.Equal(["B", "T"], ids);
        Assert.Equal(0, Count(s.Node.Children<FlowchartEdge>()));
    }

    [Fact]
    public void Children_EnumerationAllocatesNothing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass Box {\n  +int a\n  +int b\n}");
        ClassDeclaration box = First<ClassDeclaration>(document);
        Assert.Equal(0, Allocations.Measure(() => Count(box.Members)));
    }
}

internal static class SyntaxChildrenExtensions {
    internal static List<string> ToList<T>(this SyntaxChildren<T> children, Func<T, string> select) where T : struct, ISyntaxNode<T> {
        var list = new List<string>();
        foreach (T child in children)
            list.Add(select(child));
        return list;
    }
}
