using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>
/// Class boxes, heads, namespaces and note crossings on the cell path, as Mermaid 13's text output draws them (diagram-class's ascii.ts,
/// ascii/edges.ts and layout/box.ts).
/// </summary>
public sealed class ClassCellCompartmentTests {
    private static string Draw(string source, CellCharset charset = CellCharset.Unicode) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        return scene.ToText(charset);
    }

    [Fact]
    public void ClassWithoutMembers_HasBothCompartmentsEmpty() =>
        Assert.Equal("""
            ┌───┐
            │ A │
            ├───┤
            │   │
            ├───┤
            │   │
            └───┘
            """, Draw("classDiagram\nclass A"));

    [Fact]
    public void GenericType_StandsBehindALabelAndPairsByField() {
        string text = Draw("classDiagram\nclass Box~T~[\"Mail\"] {\n~age: Map~K, V~\nrun(a: List~T~, b)\n}\nBox~U~ --> Other");
        Assert.Contains("Mail<T>", text);
        Assert.Contains("~age: Map<K, V>", text);
        Assert.Contains("run(a: List<T>, b)", text);
        Assert.DoesNotContain("<U>", text);
    }

    [Fact]
    public void Members_GoAttributesFirstThenMethods() =>
        Assert.Equal("""
            ┌────────┐
            │   A    │
            ├────────┤
            │ +int x │
            ├────────┤
            │ +run() │
            │ +go()  │
            └────────┘
            """, Draw("classDiagram\nclass A {\n +run()\n +int x\n +go()\n}"));

    [Theory]
    [InlineData("class A {\n +run()\n}", "│   A    │\n├────────┤\n│        │\n├────────┤\n│ +run() │")]
    [InlineData("class A {\n +int x\n}", "│   A    │\n├────────┤\n│ +int x │\n├────────┤\n│        │")]
    public void EmptyCompartment_IsOneBlankRow(string body, string rows) => Assert.Contains(rows, Draw("classDiagram\n" + body));

    [Theory]
    [InlineData("class A", "┌───┐\n│ A │\n└───┘")]
    [InlineData("class A {\n +run()\n}", "┌────────┐\n│   A    │\n├────────┤\n│ +run() │\n└────────┘")]
    [InlineData("class A {\n +int x\n}", "┌────────┐\n│   A    │\n├────────┤\n│ +int x │\n└────────┘")]
    public void HideEmptyMembersBox_LeavesEmptyCompartmentsOut(string body, string drawing) =>
        Assert.Equal(drawing, Draw("---\nconfig:\n  class:\n    hideEmptyMembersBox: true\n---\nclassDiagram\n" + body));

    [Theory]
    [InlineData(CellCharset.Unicode, "►", "◄")]
    [InlineData(CellCharset.Ascii, ">", "<")]
    public void HeadsAcrossTheFlow_AreMermaidsHeads(CellCharset charset, string right, string left) {
        string drawing = Draw("classDiagram\ndirection LR\nA --> B\nC <-- B", charset);
        Assert.Contains(right, drawing);
        Assert.Contains(left, drawing);
        Assert.DoesNotContain("▶", drawing);
        Assert.DoesNotContain("◀", drawing);
    }

    [Fact]
    public void NamespaceDrawing_StartsAtItsFirstRowAndColumnWithMembersInsideTheBox() {
        string drawing = Draw("classDiagram\nclass Animal {\n +String name\n +eat()*\n}\nAnimal <|-- Dog\nnamespace Home {\n class Owner\n}\nOwner --> Dog : walks\n");
        string[] rows = drawing.Split('\n');
        Assert.NotEqual("", rows[0].Trim());
        Assert.Contains(rows, row => row.StartsWith('┌') || row.StartsWith('│'));
        // The method row is inside the box: a rule above it and the bottom border under it.
        int method = Array.FindIndex(rows, row => row.Contains("+eat()*", StringComparison.Ordinal));
        int column = rows[method].IndexOf("+eat()*", StringComparison.Ordinal) - 2;
        Assert.Equal('├', rows[method - 1][column]);
        Assert.Equal('└', rows[method + 1][column]);
    }

    [Fact]
    public void NoteEdge_IsKeyedWhereItCrossesARelation() {
        string drawing = Draw("classDiagram\nA --> C\nA --> D\nA --> E\nnote for D \"n\"\nnote for C \"m\"\nnote for E \"o\"\nF --> C\nF --> E\n");
        string[] key = [.. drawing.Split('\n').Where(row => row.StartsWith('×'))];
        Assert.Equal(4, key.Length);
        Assert.EndsWith(" note1 to C", key[0], StringComparison.Ordinal);
        Assert.EndsWith(" A to E", key[1], StringComparison.Ordinal);
        Assert.Equal(key[0][..key[0].IndexOf(')', StringComparison.Ordinal)], key[1][..key[1].IndexOf(')', StringComparison.Ordinal)]);
    }
}
