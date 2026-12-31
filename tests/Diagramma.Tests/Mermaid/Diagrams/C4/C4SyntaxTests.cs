using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4SyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static C4Diagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<C4Diagram>() : default;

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

    private static List<string> Arguments(SyntaxNode node) {
        var list = new List<string>();
        foreach (SyntaxNode child in node.Children()) {
            if (child.Is<C4Argument>())
                list.Add(child.As<C4Argument>().Value.ToString());
        }

        return list;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsElementsBoundariesRelationshipsAndStyles() {
        const string source = "C4Container\ntitle Banking\nPerson(customer, \"Customer\", \"A, customer\")\nSystem_Boundary(bank, \"Bank\") {\n  Container(web, \"Web\", \"C#\", \"Serves\")\n  ContainerDb_Ext(db, \"DB\")\n}\nRel(customer, web, \"Uses\", \"HTTPS\")\nRelIndex(1, web, db, \"Reads\")\nBiRel(web, db, \"Syncs\")\nUpdateElementStyle(customer, $bgColor=\"#ff0000\")\nUpdateRelStyle(customer, web, $textColor=\"red\", $offsetY=\"-10\")\nUpdateLayoutConfig($c4ShapeInRow=\"3\")";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        C4Diagram diagram = Diagram(document);
        Assert.Equal(C4DiagramKind.Container, diagram.Kind);
        Assert.Contains(C4Parser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.C4Element, SyntaxKind.C4Boundary, SyntaxKind.C4Relationship, SyntaxKind.C4Relationship, SyntaxKind.C4Relationship, SyntaxKind.C4Style, SyntaxKind.C4Style, SyntaxKind.C4Style], Kinds(diagram.Node));
        Assert.Equal("Banking", All<Title>(document).Single().Text.ToString());
        List<C4Element> elements = All<C4Element>(document);
        Assert.Equal([C4ElementKind.Person, C4ElementKind.Container, C4ElementKind.ContainerDbExt], elements.Select(element => element.Kind));
        Assert.Equal(["customer", "web", "db"], elements.Select(element => element.Alias.ToString()));
        Assert.Equal([false, false, true], elements.Select(element => element.IsExternal));
        Assert.Equal(["customer", "Customer", "A, customer"], Arguments(elements[0].Node));
        C4Boundary bank = All<C4Boundary>(document).Single();
        Assert.Equal(C4BoundaryKind.SystemBoundary, bank.Kind);
        Assert.True(bank.IsClosed);
        Assert.Equal([SyntaxKind.C4Argument, SyntaxKind.C4Argument, SyntaxKind.C4Element, SyntaxKind.C4Element], Kinds(bank.Node));
        Assert.EndsWith("}", bank.Node.Text.ToString(), StringComparison.Ordinal);
        Assert.Equal([(C4RelationKind.OneWay, false), (C4RelationKind.OneWay, true), (C4RelationKind.TwoWay, false)], All<C4Relationship>(document).Select(relation => (relation.Kind, relation.HasIndex)));
        List<C4Style> styles = All<C4Style>(document);
        Assert.Equal([C4StyleKind.UpdateElementStyle, C4StyleKind.UpdateRelStyle, C4StyleKind.UpdateLayoutConfig], styles.Select(style => style.Kind));
        List<C4Argument> named = [.. All<C4Argument>(document).Where(argument => argument.IsNamed)];
        Assert.Equal(["$bgColor", "$textColor", "$offsetY", "$c4ShapeInRow"], named.Select(argument => argument.Name.ToString()));
        Assert.Equal(["#ff0000", "red", "-10", "3"], named.Select(argument => argument.Value.ToString()));
        Assert.True(diagram.TryFindElement("bank", out SyntaxNode found));
        Assert.True(found.Is<C4Boundary>());
    }

    [Theory]
    [InlineData("C4Context\nPerson()", DiagnosticCode.InvalidIdentifier)]
    [InlineData("C4Context\nPerson(u, $label=U)", DiagnosticCode.InvalidArguments)]
    [InlineData("C4Context\nPerson(u, $label)", DiagnosticCode.InvalidArguments)]
    [InlineData("C4Context\nPerson(u, $label=\"\")", DiagnosticCode.InvalidArguments)]
    [InlineData("C4Context\nPerson(u, U) System(s, S)", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\nPerson(u, U)\nRel(u, missing, \"x\")", DiagnosticCode.InvalidEdge)]
    [InlineData("C4Context\nBoundary(b, B) {\n}", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\nPerson(u, \"open)", DiagnosticCode.UnterminatedString)]
    [InlineData("C4Context\nUnknown(x, y)", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\nPerson u", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\nBoundary(b, B)", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\nPerson(v, V) {\n}", DiagnosticCode.UnexpectedToken)]
    [InlineData("C4Context\n}", DiagnosticCode.UnmatchedEnd)]
    public void MalformedStatements_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nSystem(later, Later)", C4Parser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<C4Element>(document).Last().Alias.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void UnclosedBoundary_IsReportedAtItsBrace() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("C4Context\nBoundary(b, B) {\n  System(s, S)", C4Parser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnclosedBlock, diagnostic.Code);
        Assert.Equal("{", Text(document, diagnostic.Span));
        Assert.False(All<C4Boundary>(document).Single().IsClosed);
    }

    // Mermaid 13's text draws whatever a style update says: what it cannot draw is dropped with a warning or a note.
    [Theory]
    [InlineData("C4Context\nPerson(u, U)\nUpdateRelStyle(u, u, $textColor=\"red\")", DiagnosticCode.AsciiDropped)]
    [InlineData("C4Context\nPerson(u, U)\nPerson(v, V)\nRel(u, v, x)\nUpdateLayoutConfig($c4ShapeInRow=\"3\")", DiagnosticCode.NotRendered)]
    [InlineData("C4Context\nPerson(u, U)\nUpdateElementStyle(u, $shape=\"x\")", DiagnosticCode.NotRendered)]
    [InlineData("C4Context\nPerson(u, U)\nUpdateElementStyle(missing, $bgColor=\"#ff0000\")", DiagnosticCode.NotRendered)]
    [InlineData("C4Context\nPerson(u, U)\nUpdateElementStyle(u, $bgColor=\"nope\")", DiagnosticCode.AsciiDropped)]
    public void Layout_DrawsStyleUpdates(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, C4Parser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(C4Layout.Arrange(document, 80, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Theory]
    [InlineData("AddElementTag(\"v1\", $bgColor=\"#ff0000\")")]
    [InlineData("AddRelTag(v1)")]
    [InlineData("AddBoundaryTag (\"v1\")")]
    [InlineData("UpdateBoundaryStyle(g, $bgColor=\"red\")")]
    [InlineData("updateBoundaryStyle(g, \"red\")")]
    [InlineData("updateElementStyle(s, $bgColor=\"red\")")]
    [InlineData("updateRelStyle(s, s, $textColor=\"red\")")]
    [InlineData("updateLayoutConfig($c4ShapeInRow=\"2\")")]
    public void MacroMermaidDoesNotKnow_IsRejected(string macro) {
        using MermaidDocument document = Parse("C4Context\nBoundary(g, G) {\n  System(s, S)\n}\n" + macro);
        Assert.Equal(DiagnosticCode.UnexpectedToken, Assert.Single(Codes(document)));
        Assert.True(document.HasErrors);
        Assert.Empty(All<C4Style>(document));
    }

    [Theory]
    [InlineData("C4Context")]
    [InlineData("C4Context\n")]
    public void HeaderAlone_IsRejected(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(DiagnosticCode.EmptyDiagram, Assert.Single(Codes(document)));
        Assert.Null(OrNull.Arrange(document));
        Assert.Single(Codes(document));
    }

    [Theory]
    [InlineData("Person(a b, \"x\")", "a b")]
    [InlineData("Person(a.b-c, \"x\")", "a.b-c")]
    [InlineData("Person(\"a b\", \"x\")", "a b")]
    [InlineData("Person(\" a \", \"x\")", "a")]
    [InlineData("Person(ä/1, \"x\")", "ä/1")]
    public void Aliases_AreAnyText(string call, string alias) {
        using MermaidDocument document = Parse("C4Context\n" + call + "\nSystem(s, S)\nRel(\"" + alias + "\", s, \"uses\")");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(alias, All<C4Element>(document)[0].Alias.ToString());
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void Strings_RunOverLines_AndAreDrawnOnThem() {
        using MermaidDocument document = Parse("C4Context\nPerson(a, \"First\n  Second\")");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("First\nSecond", MermaidDiagram.Arrange(document).Parts[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void EscapedQuotes_StayInTheArgument() {
        using MermaidDocument document = Parse("C4Context\nPerson(a, \"the \\\"A\\\" team\", \"later\")");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["a", "the \\\"A\\\" team", "later"], Arguments(All<C4Element>(document)[0].Node));
    }

    [Fact]
    public void BoundaryBrace_MayStartTheNextLine() {
        using MermaidDocument document = Parse("C4Context\nBoundary(b, B)\n{\nSystem(s, S)\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("s", Assert.Single(All<C4Element>(document)).Alias.ToString());
        Assert.True(Assert.Single(All<C4Boundary>(document)).IsClosed);
    }

    [Fact]
    public void Layout_LimitsBoundaryDepthToTheSharedLimit() {
        const int Depth = MermaidLimits.MaxDepth + 1;
        string source = "C4Context\n" + string.Concat(Enumerable.Range(0, Depth).Select(i => $"Boundary(b{i}, B{i}) {{\n")) + "System(s, S)\n" + string.Concat(Enumerable.Range(0, Depth).Select(_ => "}\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, C4Parser.Instance);
        Assert.False(C4Layout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.NestingTooDeep, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Relationships_MayNameElementsDeclaredLater() =>
        Assert.NotNull(MermaidDiagram.ArrangeText("C4Context\nPerson(u, U)\nRel(u, s, \"later\")\nSystem(s, S)"));

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("C4Container\ntitle Load\nSystem_Boundary(b, \"Boundary\") {\n");
        for (int i = 0; i < 30; i++)
            builder.Append(CultureInfo.InvariantCulture, $"  Container(c{i}, \"Container {i}\", \"C#\", \"Does, things\")\n");
        builder.Append("}\n");
        for (int i = 1; i < 30; i++)
            builder.Append(CultureInfo.InvariantCulture, $"Rel(c{i - 1}, c{i}, \"Calls\", \"HTTPS\")\n");
        builder.Append("UpdateElementStyle(c0, $bgColor=\"#ff0000\")\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(30, All<C4Element>(document).Count);
        Assert.Equal(29, All<C4Relationship>(document).Count);
    }
}
