using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

public sealed class KanbanSyntaxTests {
    [Fact]
    public void Mermaid13_UsesReferenceColumnAndCardGeometryAndColors() {
        const string source = "kanban\n  todo[Todo]\n    docs[Write documentation]\n  done[Done]\n    tests[Run tests]";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] rects = XDocument.Parse(Render(DiagramTheme.Default)).Descendants(ns + "rect").ToArray();
        // Mermaid 13's default theme tints a column and outlines it in its slot's color (D909).
        XElement[] columns = [.. rects.Where(rect => (string?)rect.Attribute("fill") is "#fff7ed" or "#ecfeff")];
        Assert.Equal(2, columns.Length);
        Assert.All(columns, rect => {
            Assert.Equal("200", (string?)rect.Attribute("width"));
            Assert.Null(rect.Attribute("fill-opacity"));
        });
        Assert.Equal(5, float.Parse(columns[1].Attribute("x")!.Value, CultureInfo.InvariantCulture)
            - float.Parse(columns[0].Attribute("x")!.Value, CultureInfo.InvariantCulture) - 200);
        Assert.Equal(2, rects.Count(rect => (string?)rect.Attribute("width") == "185" && (string?)rect.Attribute("fill") == "#ffffff"));
        Assert.Equal(2, rects.Count(rect => (string?)rect.Attribute("width") == "185" && (string?)rect.Attribute("stroke") == "#6a6fdc"));
        Assert.Equal(["#fb923c", "#22d3ee"], rects.Where(rect => (string?)rect.Attribute("width") == "200" && rect.Attribute("stroke") is not null)
            .Select(rect => (string?)rect.Attribute("stroke")));
        Assert.DoesNotContain("fill=\"#fff7ed\"", Render(DiagramTheme.Classic), StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_DarkAndSourceColumnColorsAreHonored() {
        const string board = "kanban\n  todo[Todo]\n    docs[Write docs]\n  done[Done]\n    tests[Run tests]";
        static string Render(string source) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        }

        string dark = Render("%%{init: {'theme': 'dark'}}%%\n" + board);
        // The dark theme has no pale fills: a column is its outline at 16 % over the page.
        Assert.Contains("fill=\"#382824\"", dark, StringComparison.Ordinal);
        Assert.Contains("fill=\"#153340\"", dark, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#fb923c\"", dark, StringComparison.Ordinal);
        Assert.Contains("fill=\"#13141f\"", dark, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#8a8ff5\"", dark, StringComparison.Ordinal);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.All(XDocument.Parse(dark).Descendants(ns + "text"), element => Assert.Equal("14", (string?)element.Attribute("font-size")));
        string overridden = Render("%%{init: {'theme': 'dark', 'themeVariables': {'kanbanColumn2': '#123456'}}}%%\n" + board);
        Assert.Contains("fill=\"#123456\"", overridden, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#123456\"", overridden, StringComparison.Ordinal);
        Assert.DoesNotContain("fill=\"#382824\"", overridden, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_CardsPlaceMetadataAndPriorityLikeTheReference() {
        const string board = "kanban\n  todo[Todo]\n    docs[Write documentation]@{assigned: 'Alice', ticket: DOC-42, priority: 'High'}\n    tests[Write tests]@{assigned: 'Bob', priority: 'Low'}\n  done[Done]\n    release[Release]@{priority: 'Very High', ticket: REL-3}";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(board, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string svg = Render(DiagramTheme.Default);
        XNamespace ns = "http://www.w3.org/2000/svg";
        var parsed = XDocument.Parse(svg);
        Assert.Equal("0 0 423 146", (string?)parsed.Root!.Attribute("viewBox"));
        XElement[] elements = parsed.Descendants(ns + "text").ToArray();
        Assert.Equal(["Todo", "Write documentation", "DOC-42", "Alice", "Write tests", "Bob", "Done", "Release", "REL-3"], elements.Select(element => element.Value));
        Assert.All(elements, element => Assert.Equal("14", (string?)element.Attribute("font-size")));
        foreach (string color in new[] { "#ffa500", "#60a5fa", "#ff0000" })
            Assert.Contains($"fill=\"{color}\"", svg, StringComparison.Ordinal);
        XElement[] columns = XDocument.Parse(svg).Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") is "#fff7ed" or "#ecfeff").ToArray();
        // Each column grows with its cards: Todo holds two, Done one, and each card is taller than its 14px lines.
        float todo = float.Parse(columns[0].Attribute("height")!.Value, CultureInfo.InvariantCulture);
        float done = float.Parse(columns[1].Attribute("height")!.Value, CultureInfo.InvariantCulture);
        Assert.True(done > 3 * 14, $"Done is {done} tall");
        Assert.True(todo - done > 2 * 14, $"Todo is {todo}, Done {done}");
        // A classic theme draws the same cards, its Low bar in v12's blue (diagram-kanban theme/table.ts).
        string classic = Render(DiagramTheme.Classic);
        Assert.Equal(elements.Select(element => element.Value), XDocument.Parse(classic).Descendants(ns + "text").Select(element => element.Value));
        Assert.Contains("fill=\"#0000ff\"", classic, StringComparison.Ordinal);
        string customFont = FlatSvg.EncodeToString(MermaidDiagram.Arrange(board, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            Font = new LabelFont { Size = 24 },
        }), new RasterOptions());
        Assert.All(XDocument.Parse(customFont).Descendants(ns + "text"), element => Assert.Equal("21", (string?)element.Attribute("font-size")));
    }

    [Fact]
    public void Mermaid13_LongMetadataDoesNotOverlap() {
        const string source = "kanban\n  todo[Todo]\n    card[Card]@{assigned: 'VeryLongAssigneeName', ticket: VERYLONGTICKETNUMBER}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(KanbanLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel ticket = Assert.Single(scene.Labels, label => label.Value == "VERYLONGTICKETNUMBER");
        GeometryLabel assignee = Assert.Single(scene.Labels, label => label.Value == "VeryLongAssigneeName");
        // One row does not hold the two: the person is on the row under the ticket (Mermaid 13 D647), at the card's right side.
        Assert.True(ticket.Y + (ticket.LineHeight / 2) <= assignee.Y - (assignee.LineHeight / 2) + 0.01f);
        Assert.True(assignee.Left > ticket.Left);
    }

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static KanbanDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<KanbanDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void InlinePercents_AreTextInABareCard() {
        // Mermaid 13's tree lexer takes `%%` as a comment only where a token starts: after a shape, not inside a bare id.
        using MermaidDocument document = Parse("kanban\n  b[B] %% c\n    f %% g");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("B", Assert.Single(All<KanbanColumn>(document)).Label.ToString());
        Assert.Equal("f %% g", Assert.Single(All<KanbanCard>(document)).Label.ToString());
    }

    [Fact]
    public void Tree_HoldsColumnsCardsAndMetadata() {
        const string source = "kanban\n  todo[Todo]\n    docs[Write docs]@{ assigned: 'Alice, Bob', ticket: ISSUE-42, priority: 'High', due: soon }\n    Bare card\n    [Anonymous]\n  done[Done] %% c\n\tcode";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        KanbanDiagram diagram = Diagram(document);
        Assert.Equal("kanban", Text(document, diagram.KeywordSpan));
        Assert.Contains(KanbanParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.KanbanColumn, SyntaxKind.KanbanColumn], Kinds(diagram.Node));
        List<KanbanColumn> columns = All<KanbanColumn>(document);
        Assert.Equal(["Todo", "Done"], columns.Select(column => column.Label.ToString()));
        Assert.EndsWith("[Anonymous]", columns[0].Node.Text.ToString(), StringComparison.Ordinal);
        List<KanbanCard> cards = All<KanbanCard>(document);
        // Mermaid 13: a bare item's text is its id, whatever it holds.
        Assert.Equal(["docs", "Bare card", "", "code"], cards.Select(card => card.Id.ToString()));
        Assert.Equal(["Write docs", "Bare card", "Anonymous", "code"], cards.Select(card => card.Label.ToString()));
        Assert.Equal([true, false, true, false], cards.Select(card => card.HasBrackets));
        // The indent is its length as written: a tab counts one.
        Assert.Equal([4, 4, 4, 1], cards.Select(card => card.Indent));
        Assert.Equal(columns[1].Node, cards[3].Owner.Node);
        List<KanbanMetadata> metadata = All<KanbanMetadata>(document);
        Assert.Equal([KanbanMetadataKind.Assigned, KanbanMetadataKind.Ticket, KanbanMetadataKind.Priority, KanbanMetadataKind.Unknown], metadata.Select(entry => entry.Kind));
        Assert.Equal(["Alice, Bob", "ISSUE-42", "High", "soon"], metadata.Select(entry => entry.Value.ToString()));
        Assert.Equal("due", metadata[3].Key.ToString());
        Assert.All(metadata, entry => Assert.Equal(cards[0].Node, entry.Node.Parent));
        Assert.True(diagram.TryFindItem("docs", out SyntaxNode docs));
        Assert.True(docs.Is<KanbanCard>());
    }

    [Theory]
    [InlineData("kanban\n  todo[Todo]\n a[A]\n    b[B]", DiagnosticCode.InvalidItem)]
    [InlineData("kanban\n  todo[Todo]\n    a[]", DiagnosticCode.InvalidShapeLabel)]
    [InlineData("kanban\n  todo[Todo]\n    a{b}", DiagnosticCode.UnexpectedToken)]
    [InlineData("kanban\n  ::icon(y)\n  todo[Todo]", DiagnosticCode.InvalidItem)]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{assigned: x, assigned: y}", DiagnosticCode.DuplicateDataKey)]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{assigned: 'x}", DiagnosticCode.InvalidYaml)]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{\n}", DiagnosticCode.InvalidAttributes)]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{ shape: Rect }", DiagnosticCode.UnknownShape)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n    later", KanbanParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<KanbanCard>(document).Last().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("kanban\n  todo[Todo]\n    a[A", DiagnosticCode.UnterminatedShape)]
    [InlineData("kanban\n  todo[Todo]\n    a[\"A]", DiagnosticCode.UnterminatedString)]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{assigned: x", DiagnosticCode.InvalidAttributes)]
    public void UnclosedText_RunsToTheEnd(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n    later", KanbanParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("kanban\n  todo[Todo]\n    a b[A]", "a b")]
    [InlineData("kanban\n  todo[Todo]\n    a[A]@{assigned x}", "a")]
    [InlineData("kanban\n  todo[Todo]\n    b@{ 1 }", "b")]
    [InlineData("kanban\n  todo[Todo]\n    b@{\n      - x\n    }", "b")]
    public void MermaidAccepts(string source, string id) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source, KanbanParser.Instance);
        Assert.Empty(Codes(document));
        Assert.Equal(id, Assert.Single(All<KanbanCard>(document)).Id.ToString());
    }

    [Fact]
    public void FirstItem_SetsTheColumnIndentation() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("kanban\n  todo[Todo]\n    a[A]\n  b[B]", KanbanParser.Instance);
        Assert.Empty(Codes(document));
        using MermaidDocument other = new MermaidParserContext().ParseReused("kanban\nx\n  a[A]", KanbanParser.Instance);
        Assert.Empty(Codes(other));
        Assert.Single(All<KanbanCard>(other));
    }

    [Theory]
    [InlineData("kanban\n", 80, DiagnosticCode.EmptyDiagram)]
    [InlineData("kanban\n  todo[&#7;]", 80, DiagnosticCode.InvalidLabelText)]
    [InlineData("kanban\n  todo[Todo]", 11, DiagnosticCode.LayoutFailed)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, KanbanParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(KanbanLayout.Arrange(document, width, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Layout_LimitsItemsToTheSharedLimit() {
        string source = "kanban\n  t[T]\n" + string.Concat(Enumerable.Range(0, MermaidLimits.MaxNodes).Select(i => $"    k{i}[K{i}]\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, KanbanParser.Instance);
        Assert.False(KanbanLayout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("kanban\n");
        for (int i = 0; i < 10; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"  c{i}[Column {i}]\n");
            for (int j = 0; j < 5; j++)
                builder.Append(CultureInfo.InvariantCulture, $"    k{i}x{j}[Card {j}]@{{ assigned: 'Alice', ticket: T-{j}, priority: 'High' }}\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(50, All<KanbanCard>(document).Count);
        Assert.Equal(150, All<KanbanMetadata>(document).Count);
    }

    [Theory]
    [InlineData("root(Root)", "root", "Root")]
    [InlineData("a((b))", "a", "b")]
    [InlineData("c))d((", "c", "d")]
    [InlineData("e{{f}}", "e", "f")]
    [InlineData("i(-j-)", "i", "j-")]
    [InlineData("k-)l(-", "k-", "l")]
    [InlineData("a[x)", "a", "x")]
    [InlineData("m[\"q)\"]", "m", "q)")]
    [InlineData("(card)", "", "card")]
    public void Shapes_TakeAnyOpenerAndCloser(string item, string id, string label) {
        PixelScene scene = MermaidDiagram.Arrange("kanban\n  " + item);
        ScenePart column = Assert.Single(scene.Parts);
        Assert.Equal((id, label), (column.Id, column.Text));
    }

    [Fact]
    public void ShapeData_SkipsYamlComments() {
        PixelScene scene = MermaidDiagram.Arrange("kanban\n a\n  b@{\n  # a note\n  ticket: X # the ticket\n  assigned: y\n  }");
        Assert.Equal("b\nticket: X\nassigned: y", scene.Parts.Single(static part => part.Id == "b").Text);
    }

    /// <summary>A column without an id has its text as its id, with or without quotes (diagram-kanban parser.ts addItem).</summary>
    [Fact]
    public void ColumnWithoutAnIdWrittenAgain_IsTheSameColumn() {
        PixelScene scene = MermaidDiagram.Arrange("kanban\n  [\"Stock\"]\n    a[A]\n  c[Other]\n  [Stock]\n    b[B]\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(["Stock", "Other"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Text));
    }
}
