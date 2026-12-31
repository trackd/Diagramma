using Diagramma.Mermaid;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string S(ReadOnlySpan<char> text) => text.ToString();

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static ClassDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<ClassDiagram>() : default;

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
        using MermaidDocument document = Parse("%% c\nclassDiagram\nA --> B");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("classDiagram", Text(document, Diagram(document).KeywordSpan));
        Assert.Equal(2, Diagram(document).Node.Line);
        using MermaidDocument v2 = Parse("classDiagram-v2\nA --> B");
        Assert.Empty(v2.Diagnostics.ToArray());
        Assert.Contains(ClassParser.Instance, MermaidPipeline.Default.Parsers);
    }

    [Fact]
    public void Declaration_RecordsGenericsLabelAndBody() {
        const string source = "classDiagram\nclass Box~T~[\"Container\"] {\n  <<interface>>\n  +List~T~ values\n  +add(T item) bool$\n  -size()*\n}\nBox : #int count";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ClassDeclaration declaration = All<ClassDeclaration>(document).Single();
        Assert.Equal("Box", S(declaration.Owner.Id));
        Assert.Equal("T", Text(document, declaration.GenericsSpan));
        Assert.True(declaration.HasLabel);
        Assert.Equal("Container", Text(document, declaration.LabelSpan));
        Assert.True(declaration.HasBody);
        Assert.Equal(source[13..source.IndexOf("}\n", StringComparison.Ordinal)] + "}", S(declaration.Node.Text));
        Assert.Equal([SyntaxKind.ClassAnnotation, SyntaxKind.ClassMember, SyntaxKind.ClassMember, SyntaxKind.ClassMember], Kinds(declaration.Node));
        Assert.Equal([SyntaxKind.ClassNode, SyntaxKind.ClassDeclaration, SyntaxKind.ClassMember], Kinds(Diagram(document).Node));

        List<ClassMember> members = All<ClassMember>(document);
        Assert.Equal((ClassMemberVisibility.Public, ClassMemberKind.Attribute, "List~T~ values"), (members[0].Visibility, members[0].Kind, Text(document, members[0].NameSpan)));
        Assert.Equal((ClassMemberKind.Method, "add", "T item", "bool", ClassMemberClassifier.Static),
            (members[1].Kind, Text(document, members[1].NameSpan), Text(document, members[1].ParametersSpan), Text(document, members[1].ReturnTypeSpan), members[1].Classifier));
        Assert.Equal((ClassMemberVisibility.Private, ClassMemberClassifier.Abstract, ""), (members[2].Visibility, members[2].Classifier, Text(document, members[2].ParametersSpan)));
        Assert.Equal((ClassMemberVisibility.Protected, "#int count"), (members[3].Visibility, S(members[3].Text)));
        Assert.Equal("interface", S(All<ClassAnnotation>(document).Single().Name));

        TextScene scene = Render(source);
        Assert.Matches("«interface» *│\n *│ *Container<T> ", scene.ToText());
        Assert.Contains("+List<T> values", scene.ToText());
        Assert.Contains("#int count", scene.ToText());
    }

    [Fact]
    public void Annotations_InEveryForm() {
        using MermaidDocument document = Parse("classDiagram\nclass A\n<<service>> A\nB : <<entity>>\nclass C {\n<<enum>>\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["service", "entity", "enum"], All<ClassAnnotation>(document).Select(annotation => S(annotation.Name)));
        Assert.Equal(["A", "B", "C"], All<ClassAnnotation>(document).Select(annotation => S(annotation.Owner.Id)));
    }

    [Theory]
    [InlineData("<|--", ClassRelationEnd.Inheritance, ClassRelationEnd.None, ClassLineStyle.Solid, RelationKind.Inheritance, true)]
    [InlineData("--|>", ClassRelationEnd.None, ClassRelationEnd.Inheritance, ClassLineStyle.Solid, RelationKind.Inheritance, false)]
    [InlineData("<|..", ClassRelationEnd.Inheritance, ClassRelationEnd.None, ClassLineStyle.Dashed, RelationKind.Realization, true)]
    [InlineData("..|>", ClassRelationEnd.None, ClassRelationEnd.Inheritance, ClassLineStyle.Dashed, RelationKind.Realization, false)]
    [InlineData("*--", ClassRelationEnd.Composition, ClassRelationEnd.None, ClassLineStyle.Solid, RelationKind.Composition, false)]
    [InlineData("--*", ClassRelationEnd.None, ClassRelationEnd.Composition, ClassLineStyle.Solid, RelationKind.Composition, true)]
    [InlineData("o--", ClassRelationEnd.Aggregation, ClassRelationEnd.None, ClassLineStyle.Solid, RelationKind.Aggregation, false)]
    [InlineData("--o", ClassRelationEnd.None, ClassRelationEnd.Aggregation, ClassLineStyle.Solid, RelationKind.Aggregation, true)]
    [InlineData("-->", ClassRelationEnd.None, ClassRelationEnd.Arrow, ClassLineStyle.Solid, RelationKind.Association, false)]
    [InlineData("<--", ClassRelationEnd.Arrow, ClassRelationEnd.None, ClassLineStyle.Solid, RelationKind.Association, true)]
    [InlineData("..>", ClassRelationEnd.None, ClassRelationEnd.Arrow, ClassLineStyle.Dashed, RelationKind.Dependency, false)]
    [InlineData("<..", ClassRelationEnd.Arrow, ClassRelationEnd.None, ClassLineStyle.Dashed, RelationKind.Dependency, true)]
    [InlineData("--", ClassRelationEnd.None, ClassRelationEnd.None, ClassLineStyle.Solid, RelationKind.Association, false)]
    [InlineData("..", ClassRelationEnd.None, ClassRelationEnd.None, ClassLineStyle.Dashed, RelationKind.Association, false)]
    public void Relations_RecordBothEndsAndLowerToTheirKind(string op, ClassRelationEnd fromEnd, ClassRelationEnd toEnd, ClassLineStyle line, object kindCase, bool reversed) {
        var kind = (RelationKind)kindCase;
        string source = $"classDiagram\nA \"1\" {op} \"0..*\" B : uses";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ClassRelation relation = All<ClassRelation>(document).Single();
        Assert.Equal((fromEnd, toEnd, line, op), (relation.FromEnd, relation.ToEnd, relation.Line, Text(document, relation.OperatorSpan)));
        Assert.Equal(("A", "B", "1", "0..*", "uses"), (S(relation.From.Id), S(relation.To.Id), Text(document, relation.FromCardinalitySpan), Text(document, relation.ToCardinalitySpan), S(relation.Label)));
        Assert.False(relation.IsTwoWay);
        Link link = Render(source).Links.Span[0];
        Assert.Equal(kind, link.Relation);
        // Mermaid 13 keeps each multiplicity at its own class, the marker's side included (diagram-class's ascii/edges.ts).
        Assert.Equal(("1", "0..*"), (link.FromMultiplicity, link.ToMultiplicity));
        Assert.Equal(reversed && link.Directed, link.FromArrow);
    }

    [Theory]
    [InlineData("o..", ClassRelationEnd.Aggregation, ClassRelationEnd.None, ClassLineStyle.Dashed)]
    [InlineData("*..", ClassRelationEnd.Composition, ClassRelationEnd.None, ClassLineStyle.Dashed)]
    [InlineData("..o", ClassRelationEnd.None, ClassRelationEnd.Aggregation, ClassLineStyle.Dashed)]
    [InlineData("..*", ClassRelationEnd.None, ClassRelationEnd.Composition, ClassLineStyle.Dashed)]
    [InlineData("<|..*", ClassRelationEnd.Inheritance, ClassRelationEnd.Composition, ClassLineStyle.Dashed)]
    public void Relations_ComposeAnyMarkerWithEitherLine(string op, ClassRelationEnd fromEnd, ClassRelationEnd toEnd, ClassLineStyle line) {
        using MermaidDocument document = Parse($"classDiagram\nClass1 {op} Class02");
        Assert.Empty(document.Diagnostics.ToArray());
        ClassRelation relation = All<ClassRelation>(document).Single();
        Assert.Equal(("Class1", "Class02", op), (S(relation.From.Id), S(relation.To.Id), Text(document, relation.OperatorSpan)));
        Assert.Equal((fromEnd, toEnd, line), (relation.FromEnd, relation.ToEnd, relation.Line));
    }

    [Theory]
    [InlineData("<|--|>")]
    [InlineData("*--*")]
    [InlineData("o--o")]
    [InlineData("<-->")]
    [InlineData("<..>")]
    [InlineData("()--")]
    [InlineData("--()")]
    public void TwoWayAndLollipopRelations_DrawBothEnds(string op) {
        string source = $"classDiagram\nA {op} B";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ClassRelation relation = All<ClassRelation>(document).Single();
        Assert.Equal(op, Text(document, relation.OperatorSpan));
        Assert.True(relation.IsTwoWay || relation.FromEnd == ClassRelationEnd.Lollipop || relation.ToEnd == ClassRelationEnd.Lollipop);
        Assert.True(ClassLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Empty(Codes(document));
        // A lollipop's interface is its name alone, its circle at the end of the line (diagram-class's ascii/edges.ts).
        if (op.Contains("()", StringComparison.Ordinal))
            Assert.Contains("○", scene!.ToText());
    }

    // Mermaid 13's relationStatement takes a quoted multiplicity on either side of any relation, the lollipop's among them, and
    // no other text: each verdict is mermaid13's parse of the line.
    [Theory]
    [InlineData("Port \"1\" ()-- \"1..*\" Plug", true)]
    [InlineData("Port ()-- \"1\" Plug : fits", true)]
    [InlineData("Port \"1\" --() \"2\" Plug", true)]
    [InlineData("Port ()--() Plug", true)]
    [InlineData("Port \"1\" ().. \"2\" Plug", true)]
    [InlineData("Port \"1\" () -- \"2\" Plug", true)]
    [InlineData("Port \"1\" ()- \"2\" Plug", false)]
    [InlineData("Port (  )-- Plug", false)]
    [InlineData("Port ()-- Plug \"2\"", false)]
    public void LollipopMultiplicities_FollowMermaid13(string line, bool valid) {
        using MermaidDocument document = Parse("classDiagram\n  " + line);
        Assert.Equal(valid, document.Diagnostics.Length == 0);
        if (valid)
            Assert.True(ClassLayout.Arrange(document, 80, out _));
    }

    // Each end as mermaid13 reads the line (its prepared class layout's startMarker and endMarker), and the names it mentions: a
    // lollipop's is its interface's.
    [Theory]
    [InlineData("A () -- B", ClassRelationEnd.Lollipop, ClassRelationEnd.None, "A B")]
    [InlineData("A -- () B", ClassRelationEnd.None, ClassRelationEnd.Lollipop, "A B")]
    [InlineData("A <| -- B", ClassRelationEnd.Inheritance, ClassRelationEnd.None, "A B")]
    [InlineData("A -- |> B", ClassRelationEnd.None, ClassRelationEnd.Inheritance, "A B")]
    [InlineData("A |>-- B", ClassRelationEnd.Inheritance, ClassRelationEnd.None, "A B")]
    [InlineData("A --<| B", ClassRelationEnd.None, ClassRelationEnd.Inheritance, "A B")]
    [InlineData("A -- > B", ClassRelationEnd.None, ClassRelationEnd.Arrow, "A B")]
    [InlineData("A > -- B", ClassRelationEnd.Arrow, ClassRelationEnd.None, "A B")]
    [InlineData("A -- < B", ClassRelationEnd.None, ClassRelationEnd.Arrow, "A B")]
    [InlineData("A  *  --  *  B", ClassRelationEnd.Composition, ClassRelationEnd.Composition, "A B")]
    [InlineData("A o -- B", ClassRelationEnd.Aggregation, ClassRelationEnd.None, "A B")]
    [InlineData("A -- o B", ClassRelationEnd.None, ClassRelationEnd.Aggregation, "A B")]
    [InlineData("Ao-- B", ClassRelationEnd.None, ClassRelationEnd.None, "Ao B")]
    [InlineData("A --oB", ClassRelationEnd.None, ClassRelationEnd.None, "A oB")]
    [InlineData("Foo -- Bar", ClassRelationEnd.None, ClassRelationEnd.None, "Foo Bar")]
    [InlineData("A ()  ..  B", ClassRelationEnd.Lollipop, ClassRelationEnd.None, "A B")]
    public void RelationMarkers_MayStandApartFromTheirLine(string line, ClassRelationEnd fromEnd, ClassRelationEnd toEnd, string classes) {
        using MermaidDocument document = Parse("classDiagram\n  " + line);
        Assert.Empty(document.Diagnostics.ToArray());
        ClassRelation relation = All<ClassRelation>(document).Single();
        Assert.Equal((fromEnd, toEnd), (relation.FromEnd, relation.ToEnd));
        Assert.Equal(classes, string.Join(' ', All<ClassNode>(document).Select(node => S(node.Id))));
    }

    [Fact]
    public void Notes_TargetedMultiLineAndFloating() {
        const string source = "classDiagram\nA --> B\nnote for A \"one\"\nnote for B \"first\n  second\"\nnote \"floating\"";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<ClassNote> notes = All<ClassNote>(document);
        Assert.Equal("one", S(notes[0].Text));
        Assert.True(notes[0].TryGetTarget(out ClassNode a));
        Assert.Equal("A", S(a.Id));
        Assert.Equal("first\n  second", S(notes[1].Text));
        Assert.Equal("note for B \"first\n  second\"", S(notes[1].Node.Text));
        Assert.False(notes[2].HasTarget);
        Assert.True(ClassLayout.Arrange(document, 80, out _));
        Assert.Empty(Codes(document));
        string cells = Render(source).ToText();
        Assert.Contains("second", cells);
        Assert.Contains("floating", cells);
    }

    [Fact]
    public void Namespaces_HoldTheirClassesAndRenderAsClusters() {
        const string source = "classDiagram\nA --> B\nnamespace Shapes {\nclass A\nclass Circle\n}\nCircle --> B";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        ClassNamespace shapes = All<ClassNamespace>(document).Single();
        Assert.Equal("Shapes", S(shapes.Name));
        Assert.Equal("namespace Shapes {\nclass A\nclass Circle\n}", S(shapes.Node.Text));
        Assert.True(Diagram(document).TryFindClass("A", out ClassNode moved));
        Assert.True(moved.TryGetNamespace(out ClassNamespace owner));
        Assert.Equal(shapes.Node, owner.Node);
        Assert.True(Diagram(document).TryFindClass("B", out ClassNode b));
        Assert.False(b.TryGetNamespace(out _));
        TextScene scene = Render(source, 120);
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Kind == ShapeKind.Cluster);
        Assert.Contains("Shapes", scene.ToText());
    }

    [Fact]
    public void Styles_ClassDefCssClassAndInlineClasses() {
        const string source = "classDiagram\nA --> B\nclass C:::cold\nclass D:::cold\nclassDef hot fill:#f00\nclassDef cold fill:#00f\ncssClass \"A,B\" hot\nstyle D stroke:#0f0\ndirection LR";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, All<StyleClassDefinition>(document).Count);
        StyleClassAssignment css = All<StyleClassAssignment>(document).Single();
        Assert.True(css.IsCssClass);
        Assert.Equal("A,B", Text(document, css.TargetsSpan));
        Assert.Single(All<StyleStatement>(document));
        Assert.Equal(["cold", "cold"], All<StyleClassReference>(document).Select(item => S(item.Name)));
        Assert.Equal(DiagramDirection.LeftToRight, All<ClassDirection>(document).Single().Direction);
        SceneShape[] shapes = Render(source, 160).Shapes.ToArray();
        Assert.Equal(TextColor.FromRgb(255, 0, 0), shapes.Single(shape => shape.Id == "A").Style.Fill);
        Assert.Equal(TextColor.FromRgb(0, 0, 255), shapes.Single(shape => shape.Id == "C").Style.Fill);
        Assert.Equal(TextColor.FromRgb(0, 0, 255), shapes.Single(shape => shape.Id == "D").Style.Fill);
    }

    [Fact]
    public void Interactions_AreKeptAndReportedAsInfo() {
        using MermaidDocument document = Parse("classDiagram\nA --> B\nclick A href \"https://example.com\"\ncallback B \"fn\"\nlink A \"x\"");
        Assert.Equal([(ClickAction.Link, "https://example.com"), (ClickAction.Callback, "fn"), (ClickAction.Link, "x")], All<Click>(document).Select(item => (item.Action, S(item.Value))));
        Assert.True(ClassLayout.Arrange(document, 80, out _));
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(DiagnosticCode.CallbackIgnored, Assert.Single(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Code);
        Assert.All(diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Warning), diagnostic => Assert.Equal((DiagnosticSeverity.Info, DiagnosticCode.NotRendered), (diagnostic.Severity, diagnostic.Code)));
    }

    [Theory]
    [InlineData("classDiagram\n}", DiagnosticCode.UnmatchedEnd)]
    [InlineData("classDiagram\nclass A {\n+x", DiagnosticCode.UnclosedBlock)]
    [InlineData("classDiagram\nnamespace N {\nclass A", DiagnosticCode.UnclosedBlock)]
    [InlineData("classDiagram\nnote for A \"open", DiagnosticCode.UnclosedBlock)]
    [InlineData("classDiagram\nnote for \"x\"", DiagnosticCode.InvalidNote)]
    [InlineData("classDiagram\nclass A[\"label\"", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nA~ --> B", DiagnosticCode.UnbalancedBracket)]
    [InlineData("classDiagram\nA \"1\" --> \"2 B", DiagnosticCode.UnterminatedString)]
    [InlineData("classDiagram\n<<bad name>> A", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\ntitle \"Inline title\"", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nnamespace N", DiagnosticCode.InvalidSubgraph)]
    [InlineData("classDiagram\ndirection XX", DiagnosticCode.InvalidDirection)]
    [InlineData("classDiagram\nclassDef onlyname", DiagnosticCode.InvalidStyle)]
    [InlineData("classDiagram\nclick a$ href x", DiagnosticCode.InvalidClick)]
    [InlineData("classDiagram extra", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\n%% nothing", DiagnosticCode.EmptyDiagram)]
    [InlineData("classDiagram\nnote", DiagnosticCode.InvalidNote)]
    [InlineData("classDiagram\nnote x", DiagnosticCode.InvalidNote)]
    [InlineData("classDiagram\nnote : x", DiagnosticCode.InvalidNote)]
    [InlineData("classDiagram\nA :", DiagnosticCode.InvalidLabelText)]
    [InlineData("classDiagram\nA --> B :", DiagnosticCode.InvalidLabelText)]
    [InlineData("classDiagram\nA : foo(a: int)", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\nA --> B : x;", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\nbar:::x", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nA : bar:::x", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\nbar~List~int~~", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\nclass A~B~C~", DiagnosticCode.UnexpectedToken)]
    [InlineData("classDiagram\nA --> N..bar", DiagnosticCode.InvalidIdentifier)]
    [InlineData("classDiagram\nA --> .bar", DiagnosticCode.InvalidIdentifier)]
    public void MalformedInput_ReportsOneDiagnostic(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal([code], Codes(document));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    // A line of a class body is one MEMBER token to Mermaid 13.0.0, `:::` and nested `~` included; `A : bar:::x` is refused.
    [Theory]
    [InlineData("bar:::x")]
    [InlineData("+bar:::x")]
    [InlineData("bar~List~int~~")]
    [InlineData("foo() List~List~int~~")]
    public void Mermaid13_ClassBody_TakesTheLineAsItIs(string member) {
        using MermaidDocument document = Parse($"classDiagram\nclass A {{\n {member}\n}}");
        Assert.Empty(Codes(document));
    }

    // Mermaid's `%%` comment takes the line break with it, so only directives it takes out may follow the header word.
    [Theory]
    [InlineData("classDiagram %% c\nA", false)]
    [InlineData("classDiagram %%{}%%\nA", false)]
    [InlineData("classDiagram%%{}%%\nA", false)]
    [InlineData("classDiagram %%{:x}%%\nA", false)]
    [InlineData("classDiagram %%{b c\nA", false)]
    [InlineData("classDiagram %%{a}%%%%{b c\nA", false)]
    [InlineData("classDiagram %%{a}%% %% x\nA", false)]
    [InlineData("classDiagram %%{ a }%%\nA", true)]
    [InlineData("classDiagram %%{a}%%%%{b}%%\nA", true)]
    [InlineData("classDiagram %%{a}%%\n%%{b c\nA", true)]
    [InlineData("classDiagram %%{init: {\"theme\":\"dark\"}}%%\nA", true)]
    [InlineData("classDiagram\nA %% c\nB", true)]
    public void HeaderComments_AreRejectedAsInMermaid(string source, bool accepted) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(accepted, !document.HasErrors);
    }

    [Theory]
    [InlineData("classDiagram\nA --> N.bar", "N.bar")]
    [InlineData("classDiagram\nA --> N.bar~T~", "N.bar")]
    [InlineData("classDiagram\nN.bar \"1\" --> \"2\" A : uses", "N.bar")]
    [InlineData("classDiagram\nclass N.bar:::x", "N.bar")]
    [InlineData("classDiagram\nN.bar : +x", "N.bar")]
    [InlineData("classDiagram\nclass N.bar\nnote for N.bar \"x\"", "N.bar")]
    public void DottedClassNames_AreOneNameAsInMermaid(string source, string id) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Codes(document));
        Assert.Contains(id, All<ClassNode>(document).Select(node => S(node.Id)));
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("classDiagram\nnote\"x\"")]
    [InlineData("classDiagram\nnotebook : x")]
    [InlineData("classDiagram\nA : x#59; y")]
    [InlineData("classDiagram\nA --> B : x #35; y")]
    [InlineData("classDiagram\nclass A { x: int; }")]
    [InlineData("classDiagram\nclass A {\nnote for B \"x\"\n}")]
    [InlineData("classDiagram\naccTitle: t")]
    public void NotesAndLabels_AcceptWhatMermaid13Does(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Codes(document));
    }

    [Fact]
    public void MalformedInput_ResumesAtTheNextLine() {
        using MermaidDocument document = Parse("classDiagram\ntitle \"Inline title\"\nB --> C\n<<x y>> C\nC --> D");
        Assert.Equal([DiagnosticCode.InvalidIdentifier, DiagnosticCode.InvalidIdentifier], Codes(document));
        Assert.Equal(2, All<ClassRelation>(document).Count);
        Assert.Equal((2, 7), document.GetLineColumn(document.Diagnostics[0].Span.Start));
    }

    [Fact]
    public void LoweringLimits_MembersAndNotes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A {\n" + string.Join('\n', Enumerable.Range(0, 129).Select(i => $"+m{i}")) + "\n}");
        Assert.False(ClassLayout.Arrange(document, 240, out _));
        Assert.Equal([DiagnosticCode.TooManyStatements], Codes(document));
        document = context.ParseReused("classDiagram\nA --> B\n" + string.Join('\n', Enumerable.Range(0, ClassLayout.MaxNotes + 1).Select(i => $"note for A \"n{i}\"")));
        Assert.False(ClassLayout.Arrange(document, 240, out _));
        Assert.Equal([DiagnosticCode.TooManyStatements], Codes(document));
        document = context.ParseReused("classDiagram\nA --> B\nnote for A \"start\n" + string.Join('\n', Enumerable.Repeat(new string('m', 60), (ClassLayout.MaxNoteLength / 60) + 1)) + "\"");
        Assert.False(ClassLayout.Arrange(document, 240, out _));
        Assert.Equal([DiagnosticCode.LabelTooLong], Codes(document));
    }

    private static string Large(int count) {
        var builder = new StringBuilder("classDiagram\n");
        for (int i = 0; i < count; i++) {
            builder.Append('C').Append(i).Append(" \"1\" <|-- \"*\" C").Append(i + 1).Append(" : extends\n");
            if (i % 10 == 0) {
                builder.Append("class C").Append(i).Append("~T~ {\n<<entity>>\n+List~T~ items\n+get(int index) T$\n}\n");
                builder.Append("note for C").Append(i).Append(" \"note\"\nC").Append(i).Append(" : -int count\n");
            }
        }

        builder.Append("classDef hot fill:#f00\ncssClass \"C0,C1\" hot\n");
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
        Assert.Equal(100, All<ClassRelation>(document).Count);
        Assert.Equal(30, All<ClassMember>(document).Count);
        Assert.Equal(101, All<ClassNode>(document).Count);
    }

    [Fact]
    public void Enumeration_DoesNotAllocate() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Large(50));
        int Walk() {
            int total = 0;
            foreach (ClassRelation relation in document.Descendants<ClassRelation>())
                total += relation.From.Id.Length + relation.Label.Length + (int)relation.FromEnd;
            foreach (ClassDeclaration declaration in document.Descendants<ClassDeclaration>())
                foreach (SyntaxNode child in declaration.Node.Children())
                    total += (int)child.Kind;
            foreach (ClassMember member in document.Descendants<ClassMember>())
                total += member.Text.Length + (int)member.Visibility;
            return total;
        }

        int expected = Walk();
        int actual = 0;
        Assert.Equal(0, Allocations.Measure(() => actual = Walk()));
        Assert.Equal(expected, actual);
    }
}
