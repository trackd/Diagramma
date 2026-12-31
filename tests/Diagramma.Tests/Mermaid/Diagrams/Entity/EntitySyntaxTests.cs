using Diagramma.Mermaid;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

public sealed class EntitySyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string S(ReadOnlySpan<char> text) => text.ToString();

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static EntityDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<EntityDiagram>() : default;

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

    private static TextScene Render(string source, int width = 80) {
        TextScene? scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width });
        Assert.NotNull(scene);
        return scene;
    }

    [Fact]
    public void Header_IsRoutedThroughThePipeline() {
        using MermaidDocument document = Parse("%% c\nerDiagram\nA ||--o{ B : has");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("erDiagram", Text(document, Diagram(document).KeywordSpan));
        Assert.Equal(2, Diagram(document).Node.Line);
        Assert.Contains(EntityParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.EntityNode, SyntaxKind.EntityNode, SyntaxKind.EntityRelationship], Kinds(Diagram(document).Node));
    }

    [Theory]
    [InlineData("||", "||", EntityCardinality.ExactlyOne, EntityCardinality.ExactlyOne, EdgeCardinality.ExactlyOne, EdgeCardinality.ExactlyOne)]
    [InlineData("|o", "o|", EntityCardinality.ZeroOrOne, EntityCardinality.ZeroOrOne, EdgeCardinality.ZeroOrOne, EdgeCardinality.ZeroOrOne)]
    [InlineData("}o", "o{", EntityCardinality.ZeroOrMore, EntityCardinality.ZeroOrMore, EdgeCardinality.ZeroOrMore, EdgeCardinality.ZeroOrMore)]
    [InlineData("}|", "|{", EntityCardinality.OneOrMore, EntityCardinality.OneOrMore, EdgeCardinality.OneOrMore, EdgeCardinality.OneOrMore)]
    public void Relationships_RecordBothCardinalities(string left, string right, EntityCardinality from, EntityCardinality to, object fromEdgeCase, object toEdgeCase) {
        var fromEdge = (EdgeCardinality)fromEdgeCase;
        var toEdge = (EdgeCardinality)toEdgeCase;
        foreach (string line in new[] { "--", ".." }) {
            string source = $"erDiagram\nCUSTOMER {left}{line}{right} ORDER : places";
            using MermaidDocument document = Parse(source);
            Assert.Empty(document.Diagnostics.ToArray());
            EntityRelationship relationship = All<EntityRelationship>(document).Single();
            Assert.Equal((from, to, line == "--"), (relationship.FromCardinality, relationship.ToCardinality, relationship.IsIdentifying));
            Assert.Equal(left + line + right, Text(document, relationship.OperatorSpan));
            Assert.Equal(("CUSTOMER", "ORDER", "places"), (S(relationship.From), S(relationship.To), S(relationship.Label)));
            Link link = Render(source).Links.Span[0];
            Assert.Equal((fromEdge, toEdge, line == ".."), (link.FromCardinality, link.ToCardinality, link.Dotted));
        }
    }

    [Fact]
    public void Entities_RecordAliasesQuotesAndAttributes() {
        const string source = "erDiagram\nc[Customer] {\n  int id PK, FK \"primary key\"\n  string name\n  string email UK\n}\nc ||--o{ \"Order table\"[Orders] : \"places\"";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        EntityDeclaration declaration = All<EntityDeclaration>(document).Single();
        Assert.True(declaration.HasAlias);
        Assert.Equal("Customer", Text(document, declaration.AliasSpan));
        Assert.True(declaration.HasBody);
        Assert.Equal(source[10..(source.IndexOf('}') + 1)], S(declaration.Node.Text));
        Assert.Equal([SyntaxKind.EntityField, SyntaxKind.EntityField, SyntaxKind.EntityField], Kinds(declaration.Node));
        List<EntityField> fields = All<EntityField>(document);
        Assert.Equal(("int", "id", "PK, FK", EntityKeys.Primary | EntityKeys.Foreign, "primary key"),
            (Text(document, fields[0].TypeSpan), Text(document, fields[0].NameSpan), Text(document, fields[0].KeysSpan), fields[0].Keys, Text(document, fields[0].CommentSpan)));
        Assert.Equal((EntityKeys.None, ""), (fields[1].Keys, Text(document, fields[1].CommentSpan)));
        Assert.Equal(EntityKeys.Unique, fields[2].Keys);
        Assert.Equal("c", S(fields[0].Owner.Name));
        Assert.True(Diagram(document).TryFindEntity("Order table", out EntityNode order));
        Assert.True(order.NameForm == TextForm.Quoted);
        Assert.Equal("Order table", Text(document, order.NameSpan));
        TextScene scene = Render(source, 120);
        Assert.Contains("Customer", scene.ToText());
        Assert.Contains("Orders", scene.ToText());
        Assert.Matches(@"│ int *│ id *│ PK", scene.ToText());
    }

    [Fact]
    public void QuotedAndBareNames_AreOneEntity() {
        using MermaidDocument document = Parse("erDiagram\nA ||--o{ \"A\" : self\n\"A\" {\nint x\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(All<EntityNode>(document));
    }

    [Fact]
    public void Styles_DirectionAndInlineClasses() {
        const string source = "erDiagram\ndirection LR\nA ||--o{ B : has\nC:::cold {\nint x\n}\nclassDef hot fill:#f00\nclassDef cold fill:#00f\nclass A hot";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(DiagramDirection.LeftToRight, All<EntityDirection>(document).Single().Direction);
        Assert.Equal(2, All<StyleClassDefinition>(document).Count);
        Assert.Single(All<StyleClassAssignment>(document));
        StyleClassReference reference = All<StyleClassReference>(document).Single();
        Assert.Equal(("cold", "C"), (S(reference.Name), S(reference.Owner.As<EntityNode>().Name)));
        SceneShape[] shapes = Render(source, 160).Shapes.ToArray();
        Assert.Equal(TextColor.FromRgb(255, 0, 0), shapes.Single(shape => shape.Id == "A").Style.Fill);
        Assert.Equal(TextColor.FromRgb(0, 0, 255), shapes.Single(shape => shape.Id == "C").Style.Fill);
    }

    [Theory]
    [InlineData("erDiagram\n}", DiagnosticCode.UnmatchedEnd)]
    [InlineData("erDiagram\nA {\nint id", DiagnosticCode.UnclosedBlock)]
    [InlineData("erDiagram\nA {\nmissingType\n}", DiagnosticCode.InvalidAttribute)]
    [InlineData("erDiagram\nA ||--?? B : x", DiagnosticCode.InvalidEdge)]
    [InlineData("erDiagram\nA oo--|| B : x", DiagnosticCode.InvalidEdge)]
    [InlineData("erDiagram\nA ||--o{ B", DiagnosticCode.InvalidEdgeLabel)]
    [InlineData("erDiagram\nA[open", DiagnosticCode.UnbalancedBracket)]
    [InlineData("erDiagram\n\"\" ||--o{ B : x", DiagnosticCode.InvalidIdentifier)]
    [InlineData("erDiagram\nA ; c", DiagnosticCode.InvalidIdentifier)]
    [InlineData("erDiagram\n\"Blo%rf\"", DiagnosticCode.InvalidIdentifier)]
    [InlineData("erDiagram\nBOOK {\nstring 0author\n}", DiagnosticCode.InvalidAttribute)]
    [InlineData("erDiagram\nBOOK {\nstring a~b\u2028}", DiagnosticCode.InvalidAttribute)]
    [InlineData("erDiagram\nA\n%%\nB", DiagnosticCode.UnexpectedToken)]
    [InlineData("erDiagram\naccTitle:", DiagnosticCode.UnexpectedToken)]
    [InlineData("erDiagram\nstyle A fill:rgb(1,2,3)", DiagnosticCode.InvalidStyle)]
    [InlineData("erDiagram\nA ||--o{ B : x;", DiagnosticCode.InvalidIdentifier)]
    [InlineData("erDiagram\nclassDef onlyname", DiagnosticCode.InvalidStyle)]
    public void MalformedInput_ReportsOneDiagnostic(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal([code], Codes(document));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Mermaid13Lexing_SplitsStatementsAndCutsInlineDirectives() {
        using MermaidDocument document = Parse("erDiagram\u2028A\nbuzz foo[\"batman\"]\nC %%{init: {\n%% c\n\"theme\": \"dark\"}}%% ||--o{ D : x\naccTitle:\nTitle");
        Assert.False(document.HasErrors);
        Assert.Equal(["A", "buzz", "foo", "C", "D"], All<EntityNode>(document).Select(node => S(node.Name)));
        Assert.Single(All<EntityRelationship>(document));
    }

    [Theory]
    [InlineData("erDiagram\nB Direction rl x", DiagramDirection.RightToLeft)]
    [InlineData("erDiagram\nx direction LR direction tb", DiagramDirection.TopToBottom)]
    public void DirectionAnywhereOnALine_MakesItADirectionStatement(string source, DiagramDirection direction) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(direction, Assert.Single(All<EntityDirection>(document)).Direction);
        Assert.Empty(All<EntityRelationship>(document));
    }

    [Theory]
    [InlineData("erDiagram\nA ||--o{ B : x direction NS", "x direction NS")]
    [InlineData("erDiagram\nA one or more to many B : direction tb", "direction tb")]
    public void DirectionInARelationshipLabel_KeepsTheRelationship(string source, string label) {
        // Deliberate difference: Mermaid 13 reads the whole line as a direction and drops the relationship.
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Empty(All<EntityDirection>(document));
        Assert.Equal(label, S(Assert.Single(All<EntityRelationship>(document)).Label));
    }

    [Fact]
    public void UnquotedLabelWithBlanks_StaysOneLabel() {
        // Deliberate difference: Mermaid 13 reads `two` as the label and `words` as another entity.
        using MermaidDocument document = Parse("erDiagram\nA ||--o{ B : two words");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["A", "B"], All<EntityNode>(document).Select(node => S(node.Name)));
        Assert.Equal("two words", S(Assert.Single(All<EntityRelationship>(document)).Label));
    }

    [Fact]
    public void LineSeparatorBeforeAComment_DoesNotMergeNames() {
        // Deliberate difference: Mermaid 13 reads U+2028 there as text, so `%% c` starts no comment and the comment's line
        // joins the next one: one entity `A\u2028B`.
        using MermaidDocument document = Parse("erDiagram\nA\u2028%% c\nB");
        Assert.Equal(["A", "B"], All<EntityNode>(document).Select(node => S(node.Name)));
    }

    [Fact]
    public void HostileInput_ParsesInLinearTime() {
        string blank = "erDiagram" + new string('\n', 65536) + "A";
        string directives = "erDiagram\n" + string.Concat(Enumerable.Repeat("A %%{init: {\n", 10000));
        string directions = "erDiagram\n" + string.Concat(Enumerable.Repeat("direction ", 20000)) + "LR";
        string labels = "erDiagram\n" + string.Concat(Enumerable.Repeat("A one or more to many B : direction LR\n", 10000))
            + "A" + string.Concat(Enumerable.Repeat(" to", 20000)) + " : direction LR";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using (MermaidDocument document = Parse(blank))
            Assert.False(document.HasErrors);
        using (MermaidDocument document = Parse(directives)) { }
        using (MermaidDocument document = Parse(directions))
            Assert.Single(All<EntityDirection>(document));
        using (MermaidDocument document = Parse(labels)) { }
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Fact]
    public void QuotedDirection_StaysText() {
        using MermaidDocument document = Parse("erDiagram\nA { string x \"direction LR\" }");
        Assert.Empty(All<EntityDirection>(document));
        Assert.Single(All<EntityField>(document));
    }

    [Fact]
    public void MalformedInput_ResumesAtTheNextLine() {
        using MermaidDocument document = Parse("erDiagram\nA ; c\nB ||--o{ C : x\nC ||--?? D : y\nC ||--|| D : z");
        Assert.Equal([DiagnosticCode.InvalidIdentifier, DiagnosticCode.InvalidEdge], Codes(document));
        Assert.Equal(2, All<EntityRelationship>(document).Count);
        Assert.Equal((2, 3), document.GetLineColumn(document.Diagnostics[0].Span.Start));
    }

    [Fact]
    public void Layout_DropsAStyleItCannotRead() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\nA ||--o{ B : x\nclassDef bad fill:nope");
        Assert.False(document.HasErrors);
        Assert.True(EntityLayout.Arrange(document, 80, out _));
        Assert.Equal([DiagnosticCode.AsciiDropped], Codes(document).Where(static found => found != DiagnosticCode.StyleValueDropped));
    }

    [Fact]
    public void LoweringLimits_Attributes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("erDiagram\nA {\n" + string.Join('\n', Enumerable.Range(0, 129).Select(i => $"int f{i}")) + "\n}");
        Assert.False(EntityLayout.Arrange(document, 240, out _));
        Assert.Equal([DiagnosticCode.TooManyStatements], Codes(document));
    }

    private static string Large(int count) {
        var builder = new StringBuilder("erDiagram\n");
        for (int i = 0; i < count; i++) {
            builder.Append('E').Append(i).Append(" ||--o{ E").Append(i + 1).Append(" : has\n");
            if (i % 10 == 0)
                builder.Append('E').Append(i).Append("[Entity] {\nint id PK \"key\"\nstring name UK\n}\n");
        }

        builder.Append("classDef hot fill:#f00\nclass E0 hot\n");
        return builder.ToString();
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        string source = Large(100);
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(0, allocated);
        Assert.Equal(100, All<EntityRelationship>(document).Count);
        Assert.Equal(20, All<EntityField>(document).Count);
        Assert.Equal(101, All<EntityNode>(document).Count);
    }

    [Fact]
    public void Enumeration_DoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Large(50));
        int Walk() {
            int total = 0;
            foreach (EntityRelationship relationship in document.Descendants<EntityRelationship>())
                total += relationship.From.Length + relationship.Label.Length + (int)relationship.ToCardinality;
            foreach (EntityDeclaration declaration in document.Descendants<EntityDeclaration>())
                foreach (SyntaxNode child in declaration.Node.Children())
                    total += (int)child.Kind;
            foreach (EntityField field in document.Descendants<EntityField>())
                total += field.NameSpan.Length + (int)field.Keys;
            return total;
        }

        int expected = Walk();
        int actual = 0;
        Assert.Equal(0, Allocations.Measure(() => actual = Walk()));
        Assert.Equal(expected, actual);
    }
}
