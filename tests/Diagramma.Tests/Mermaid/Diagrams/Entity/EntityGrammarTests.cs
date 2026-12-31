namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

/// <summary>Mermaid 13's ER lexer and statement grammar: what starts and ends a statement, how it recovers, and where Diagramma differs.</summary>
public sealed class EntityGrammarTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    private static string Names(MermaidDocument document) => string.Join(' ', All<EntityNode>(document).Select(static node => node.Name.ToString()));

    private static string Relationships(MermaidDocument document) => string.Join(", ", All<EntityRelationship>(document).Select(relation =>
        $"{document.Text(relation.FromSpan)} {relation.FromCardinality}{(relation.IsIdentifying ? "--" : "..")}{relation.ToCardinality} {document.Text(relation.ToSpan)}:{relation.Label}"));

    /// <summary>The recovery set of Mermaid's <c>recovery.spec.ts</c>: an error on each of the lines, and the entities that survive.</summary>
    [Theory]
    [InlineData("A ||--o{ B\nC ||--o{ D : x\nE ||-- F : y\nG", "2 4", "C D G")]
    [InlineData("A {\n string\n}\nB\nC { int x\nD", "4 6", "A B C")]
    [InlineData("A ||--o{ B : x\nstyle A\nstyle B fill:red\nclassDef\nC", "3 5", "A B C")]
    [InlineData("subgraph\nA\nend\nB ||..|{ C : y\nend", "2 6", "A B C")]
    [InlineData("subgraph G [Title\nA\nend\nsubgraph H\nB", "2 5", "A B")]
    [InlineData("A ( B\nC & D\nE", "2 3", "A C E")]
    [InlineData("style A fill:1.5px\nclassDef x stroke:(red)\nB", "2 3", "B")]
    [InlineData("A [B\nC[D]\nE[F", "2 4", "C")]
    [InlineData("A }|--|{ B : \"x\"\nA ||--o{ : y\n||--o{ C : z\nD", "3 4", "A B D")]
    [InlineData("A { string? x ? }\nB { int x PK, }\nC", "2 3", "A B C")]
    [InlineData("A:::\nB:::c\nclass A\nD", "2 4", "B D")]
    [InlineData("erDiagram\nA\nsubgraph", "2 4", "A")]
    [InlineData("A ||--o{ B : x C ||- D : y\nE ||--|| F : z\nG }o-o{ H : w", "2 4", "A B E F")]
    [InlineData("A\naccDescr { abc\nB", "3", "A")]
    [InlineData("subgraph G\nA ||--o{ B\nC\nD {\nint\n}\nend\nE", "3 7", "C D E")]
    [InlineData("A ||==o{ B : x\nC\nD[E\nF ||--|| G : y\nstyle F\nH", "2 4 6", "C F G H")]
    public void Errors_KeepTheStatementsAround(string body, string lines, string names) {
        foreach (string ending in (string[])["\n", "\r\n", "\r"]) {
            using MermaidDocument document = SceneParser.Parse("erDiagram" + ending + body.Replace("\n", ending, StringComparison.Ordinal));
            Assert.Equal(lines, string.Join(' ', document.Diagnostics.ToArray().Select(diagnostic => document.GetLineColumn(diagnostic.Span.Start) is var start
                // An unfinished statement is reported from its start here, and where it stops in Mermaid.
                && diagnostic.Code == DiagnosticCode.InvalidAttribute ? document.GetLineColumn(diagnostic.Span.Start).Line : start.Line)));
            Assert.Equal(names, Names(document));
        }
    }

    [Theory]
    [InlineData("A ||--o{ B : x C ||--|| D : y E", "A B C D", "A ExactlyOne--ZeroOrMore B:x, C ExactlyOne--ExactlyOne D:y E")]
    [InlineData("A ||--|| B : x C { int id }", "A B C", "A ExactlyOne--ExactlyOne B:x")]
    [InlineData("A ||--|| B : x C[alias]", "A B C", "A ExactlyOne--ExactlyOne B:x")]
    [InlineData("A||--||B:\"x\"C", "A B C", "A ExactlyOne--ExactlyOne B:\"x\"")]
    [InlineData("A u--|| B : child", "A B", "A Parent--ExactlyOne B:child")]
    [InlineData("A 1--1 B : x", "A B", "A ExactlyOne--ExactlyOne B:x")]
    [InlineData("A 1 -- 1 B : x", "A 1", "")]
    [InlineData("A ||--o{ B : \"over\ntwo lines\"", "A B", "A ExactlyOne--ZeroOrMore B:\"over\ntwo lines\"")]
    [InlineData("A ONE OR MORE TO Zero or Many B : x", "A B", "A OneOrMore--ZeroOrMore B:x")]
    [InlineData("direction ||--o{ B : x", "direction B", "direction ExactlyOne--ZeroOrMore B:x")]
    [InlineData("42 1.5 a.b c* -d é 1", "42 1.5 a.b c* -d é 1", "")]
    [InlineData("direction XX", "direction XX", "")]
    public void Statements_NeedNoSeparator(string body, string names, string relationships) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        if (relationships.Length > 0 || !body.Contains("--", StringComparison.Ordinal)) {
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(names, Names(document));
        }
        else {
            Assert.Single(document.Diagnostics.ToArray());
        }

        Assert.Equal(relationships, Relationships(document));
    }

    [Theory]
    [InlineData("A ||--|oB : x")]
    [InlineData("A }oo--|| B : x")]
    [InlineData("A one  or more to one B : x")]
    [InlineData("A %% no comment")]
    [InlineData("A[two words]")]
    [InlineData("A ||--|| B : end")]
    [InlineData("A { int x PK FK }")]
    [InlineData("A { int x \"c\" \"d\" }")]
    [InlineData("subgraph S T\nend")]
    public void WhatMermaidRejects_IsAnError(string body) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.True(document.HasErrors);
    }

    [Fact]
    public void Attributes_MayStandAnywhereInTheirBlock() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA { int id PK, FK \"key\" string\nname map~a, b~ x_y `my type` `a b` date? pk_ UK }");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["int id Primary, Foreign key", "string name None ", "map~a, b~ x_y None ", "my type a b None ", "date? pk_ Unique "],
            All<EntityField>(document).Select(static field => $"{field.Type} {field.Name} {field.Keys} {field.Comment}"));
    }

    [Theory]
    [InlineData("A on%%{a}%%e or mo%%{wrap}%%re to many(0) B : x")]
    [InlineData("A one or %%{init: {}}%%more opti%%{a}%%onally to o%%{a}%%{ B : x", false)]
    [InlineData("A%%{a}%% |%%{a}%%{-%%{a}%%-o%%{a}%%{ B : x")]
    public void CutDirectives_DoNotSplitWords(string body, bool identifying = true) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        EntityRelationship relation = Assert.Single(All<EntityRelationship>(document));
        Assert.Equal((EntityCardinality.OneOrMore, EntityCardinality.ZeroOrMore, identifying), (relation.FromCardinality, relation.ToCardinality, relation.IsIdentifying));
        Assert.Equal(body.Split("}%%").Length - 1, All<Directive>(document).Count);
    }

    [Fact]
    public void CutDirective_KeepsTheNameWhole() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nCUST%%{wrap}%%OMER { int i%%{a}%%d }\nCUSTOMER");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("CUSTOMER", Names(document));
        Assert.Equal("id", Assert.Single(All<EntityField>(document)).Name.ToString());
    }

    [Theory]
    [InlineData("\"on%%{wrap}%%e to many\" \"one to many\"", "one to many")]
    [InlineData("\"a%%{wrap}%% b\" \"a b\"", "a b")]
    [InlineData("A%%{wrap}%%\"x y\" \"x y\"", "A x y")]
    public void CutDirective_KeepsAQuotedNameWhole(string body, string names) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(names, Names(document));
    }

    [Fact]
    public void CutText_LeavesNoBlanksInLabels() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA[\"x%%{a}%% y\"] one%%{a}%% or more--o{ B : \"p%%{a}%%q\n%% c\nr\"\nA ||--|| B : t%%{a}%%wo wo%%{a}%%rds");
        Assert.Empty(document.Diagnostics.ToArray());
        EntityRelationship[] relations = [.. All<EntityRelationship>(document)];
        Assert.Equal(["\"pq\nr\"", "two words"], relations.Select(static relation => relation.Label.ToString()));
        Assert.Equal("one or more--o{", relations[0].Operator.ToString());
        Assert.Equal("x y", MermaidDiagram.Arrange(document).Parts.First(static part => part.Kind == ScenePartKind.Node).Text);
    }

    [Fact]
    public void DirectiveWithNoName_IsAnErrorAndTakesNothing() {
        // Behind the comment line that is cut, `%%{` and `B` are no directive; as in Mermaid, the `{` opens attributes.
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA%%{\n%% c\nB }\nC");
        Assert.Equal(DiagnosticCode.UnexpectedToken, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal("A C", Names(document));
        Assert.Empty(All<Directive>(document));
    }

    [Theory]
    [InlineData("A ||--|| B : x direction LR", "A ExactlyOne--ExactlyOne B:x", 1)]
    [InlineData("A ||--|| B : \"x\" direction LR", "A ExactlyOne--ExactlyOne B:\"x\"", 1)]
    [InlineData("A ||--|| B : end direction LR", "", 1)]
    [InlineData("A direction TB ||--|| B : x", "", 1)]
    [InlineData("direction TD", "", 1)]
    public void Direction_TakesItsLineButNoLabel(string body, string relationships, int directions) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.All(document.Diagnostics.ToArray(), static diagnostic => Assert.Equal(DiagnosticCode.StatementsOnOneLine, diagnostic.Code));
        Assert.Equal(relationships, Relationships(document));
        Assert.Equal(directions, All<EntityDirection>(document).Count);
    }

    /// <summary>Deliberate difference: in Mermaid a blank at the end of a style's line makes the next line part of the style, and its statement is lost.</summary>
    [Theory]
    [InlineData("style A fill:red \nA ||--|| B : x")]
    [InlineData("classDef c fill:red\t\nA ||--|| B : x")]
    [InlineData("style A \n fill:red\nA ||--|| B : x")]
    public void BlankBehindAStyle_KeepsTheNextStatement(string body) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("A ExactlyOne--ExactlyOne B:x", Relationships(document));
        StyleStatementData style = document.Table<StyleStatementData>().Items[0];
        Assert.Equal("fill:red", document.Text(style.Value).ToString());
    }

    /// <summary>Deliberate difference: words stay one label, where Mermaid reads the first. A statement behind them still runs.</summary>
    [Theory]
    [InlineData("front end", "front end", "A B")]
    [InlineData("two words %% c", "two words", "A B", DiagnosticCode.UnexpectedToken)]
    [InlineData("first class ticket", "first class ticket", "A B")]
    [InlineData("first class travel ticket", "first class travel ticket", "A B")]
    [InlineData("first class travel, hotel ticket", "first class travel, hotel ticket", "A B")]
    [InlineData("my style Q fill:#f00,stroke:red", "my style Q fill:#f00,stroke:red", "A B")]
    [InlineData("x class Q c style Q a:b class Q c", "x class Q c style Q a:b class Q c", "A B")]
    [InlineData("has style in mind", "has style in mind", "A B")]
    [InlineData("economy class to NYC", "economy class to NYC", "A B")]
    [InlineData("in direction TOP", "in direction TOP", "A B")]
    [InlineData("in direction TDx", "in direction TDx", "A B")]
    [InlineData("two words class A,B c1", "two words", "A B")]
    [InlineData("two words style A , B fill:red", "two words", "A B")]
    [InlineData("two words classDef c1 fill:red,stroke:blue", "two words", "A B")]
    [InlineData("two words direction LR", "two words", "A B")]
    [InlineData("two words Direction  TD ", "two words", "A B")]
    [InlineData("x C ||--|| D : two words", "x", "A B C D")]
    public void Label_EndsWhereAStatementStarts(string label, string expected, string names, DiagnosticCode? error = null) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA ||--|| B : " + label);
        DiagnosticCode[] codes = error is { } code ? [code] : expected != label && names == "A B" ? [DiagnosticCode.StatementsOnOneLine] : [];
        Assert.Equal(codes, document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code));
        Assert.Equal(expected, All<EntityRelationship>(document)[0].Label.ToString());
        Assert.Equal(names, Names(document));
        Assert.Equal(expected != label && (label.Contains("class", StringComparison.Ordinal) || label.Contains("fill", StringComparison.Ordinal)) ? 1 : 0, document.Table<StyleStatementData>().Items.Count);
        Assert.Equal(label.Contains("irection LR", StringComparison.Ordinal) || label.EndsWith("TD ", StringComparison.Ordinal) ? 1 : 0, All<EntityDirection>(document).Count);
    }

    [Theory]
    [InlineData("subgraph S\nA ||--|| B : x end\nC", "x")]
    [InlineData("subgraph S\nA ||--|| B : two words END C", "two words")]
    [InlineData("subgraph S\nA ||--|| B : the end-user\nend\nC", "the end-user")]
    public void End_ClosesTheSubgraphBehindALabel(string body, string label) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.False(document.HasErrors);
        Assert.Equal(label == "the end-user" ? 0 : 1, document.Diagnostics.Length);
        Assert.Equal(label, Assert.Single(All<EntityRelationship>(document)).Label.ToString());
        Assert.Equal(["A<True", "B<True", "C<False"], All<EntityNode>(document).Select(static node => $"{node.Name}<{node.Node.Parent.Kind == SyntaxKind.EntitySubgraph}"));
    }

    /// <summary>Mermaid applies <c>class</c> and <c>style</c> to the entities and closed subgraphs before them, and to nothing that comes later.</summary>
    [Theory]
    [InlineData("A ||--|| B : x class A c", "x", "class")]
    [InlineData("A ||--|| B : x class Q,B c", "x", "class")]
    [InlineData("D\nA ||--|| B : two words style D fill:red", "two words", "style")]
    [InlineData("\"A\" ||--|| B : x class A c", "x", "class")]
    [InlineData("subgraph S\nC\nend\nA ||--|| B : x class S c", "x", "class")]
    [InlineData("subgraph S\nA ||--|| B : x class S c\nend", "x class S c", null)]
    [InlineData("A ||--|| B : x class D c\nD", "x class D c", null)]
    [InlineData("A ||--|| B : x style D fill:red;\nD", "x style D fill:red;", null)]
    [InlineData("A ||--|| B : x class Q c C ||--|| D : y", "x", "class")]
    [InlineData("A ||--|| B : x y class Q c C ||--|| D : z", "x", "y")]
    [InlineData("A ||--|| B : x y C ||--|| D : z", "x", "y")]
    [InlineData("A ||--|| B : x C ||--|| D : z", "x", null)]
    [InlineData("A ||--|| B : x classDef c fill:red", "x", "classDef")]
    [InlineData("A ||--|| B : x direction LR", "x", "direction")]
    [InlineData("A ||--|| B : x direction TD", "x", "direction")]
    [InlineData("A ||--|| B : x class Q c direction LR", "x class Q c", "direction")]
    [InlineData("A ||--|| B : x accTitle: y", "x", "accTitle")]
    [InlineData("subgraph S\nA ||--|| B : front end", "front", "end")]
    [InlineData("subgraph S\nA ||--|| B : \"front\" end", "\"front\"", null)]
    [InlineData("A ||--|| B : \"x\" class A c", "\"x\"", null)]
    [InlineData("A ||--|| B : \"x\" direction LR", "\"x\"", null)]
    [InlineData("A ||--|| B : x\nclass A c", "x", null)]
    [InlineData("A%%{a}%% ||--|| B : x cla%%{a}%%ss A c", "x", "class")]
    public void StatementBehindALabel_IsReportedWhenItEndsIt(string body, string label, string? statement) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.False(document.HasErrors);
        Assert.Equal(label, All<EntityRelationship>(document)[0].Label.ToString());
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Assert.Equal(statement is null ? 0 : 1, diagnostics.Length);
        if (statement is null)
            return;
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.StatementsOnOneLine), (diagnostics[0].Severity, diagnostics[0].Code));
        Assert.Equal(statement, document.Text(diagnostics[0].Span).ToString());
        Assert.Contains("in quotes", diagnostics[0].Message);
        Assert.Contains("on its own line", diagnostics[0].Message);
    }

    [Fact]
    public void FrontEndInASubgraph_SaysWhyTheSubgraphEnded() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nsubgraph S\nA ||--o{ B : front end\nend");
        Assert.Equal([DiagnosticCode.StatementsOnOneLine, DiagnosticCode.UnmatchedEnd], document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code));
        Assert.Equal(SourceSpan.FromBounds(40, 43), document.Diagnostics[0].Span);
    }

    /// <summary>A direction is looked for before the entities on its line are known; the label ends at the same place all the same.</summary>
    [Theory]
    [InlineData("A||--||B : x class B direction LR", "x class B", DiagramDirection.LeftToRight)]
    [InlineData("A||--||B : x class Q direction\nC", "x class Q direction", null)]
    [InlineData("A||--||B : x class B direction\nC", "x", null)]
    [InlineData("A||--||B : x style B direction:LR direction BT", "x", DiagramDirection.BottomToTop)]
    [InlineData("A||--||B : x style Q direction:LR direction BT", "x style Q direction:LR", DiagramDirection.BottomToTop)]
    [InlineData("A||--||B : x C||--||D : y class C direction LR", "x|y class C", DiagramDirection.LeftToRight)]
    [InlineData("A||--||B : x C||--||D : y direction LR", "x|y", DiagramDirection.LeftToRight)]
    [InlineData("A||--||B : \"direction LR\" C||--||D : \"direction TB\"", "\"direction LR\"|\"direction TB\"", null)]
    public void DirectionBehindALabel_StartsWhereTheLabelEnds(string body, string labels, DiagramDirection? direction) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.False(document.HasErrors);
        Assert.Equal(labels, string.Join('|', All<EntityRelationship>(document).Select(static relation => relation.Label.ToString())));
        Assert.Equal(direction is { } value ? [value] : [], All<EntityDirection>(document).Select(static item => item.Direction));
    }

    /// <summary>What stands behind a directive keeps its place in the source: editors use these positions.</summary>
    [Theory]
    [InlineData("A%%{init: {}}%%||--||BCD : x", "BCD", 31, 34)]
    [InlineData("%% c\nA%%{a}%%{int%%{b}%% x}\nBCD", "BCD", 38, 41)]
    [InlineData("A%%{a}%%[x] BCD", "BCD", 22, 25)]
    public void SpansBehindADirective_AreThoseOfTheSource(string body, string name, int start, int end) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(SourceSpan.FromBounds(start, end), All<EntityNode>(document).Single(node => node.Name.SequenceEqual(name)).Node.Span);
    }

    [Fact]
    public void ErrorBehindADirective_IsWhereItStands() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA%%{a}%%??");
        Assert.Equal(SourceSpan.FromBounds(18, 20), Assert.Single(document.Diagnostics.ToArray()).Span);
    }

    [Theory]
    [InlineData("int ? x")]
    [InlineData("int%%{a}%% ? x")]
    [InlineData("in%%{a}%%t\n? x")]
    [InlineData("`int` ? x")]
    [InlineData("int? x")]
    public void OptionalType_HasNoBlankInIt(string attribute) {
        using MermaidDocument document = SceneParser.Parse($"erDiagram\nA {{ {attribute} }}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("int?", Assert.Single(All<EntityField>(document)).Type.ToString());
        Assert.Contains("int? x", MermaidDiagram.Arrange(document).Parts.First(static part => part.Kind == ScenePartKind.Node).Text);
    }

    [Fact]
    public void Noncharacters_AreTextBesideACut() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA\uFFFFB%%{a}%%C \uFFFFD\n%% c\nE\uFFFF");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("A\uFFFFBC \uFFFFD E\uFFFF", Names(document));
    }

    [Theory]
    [InlineData("A \u0085\nB\u0085", "A B")]
    [InlineData("A\u0085C ||--|| B : \"x\u0085y\"", "A\u00A0C B")]
    public void NextLineCharacter_IsABlankThatEndsNoName(string body, string names) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(names, Names(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void CommentMarksLeftByADirective_AreAComment() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nA\n%%%{a}%%% a comment\n%%{b}%%%% more\nB");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("A B", Names(document));
        Assert.Equal(2, All<Directive>(document).Count);
    }

    [Fact]
    public void DirectionInAFailedSubgraph_DoesNotReachTheScopeAround() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nsubgraph S T\ndirection LR\nA\nend\ndirection BT");
        Assert.Equal(DiagnosticCode.InvalidSubgraph, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Equal(DiagramDirection.BottomToTop, Assert.Single(All<EntityDirection>(document)).Direction);
    }

    [Theory]
    [InlineData("A ||--|| B : to", "quotes")]
    [InlineData("A ||--|| B : one", "quotes")]
    [InlineData("A ||--|| B : end", "quotes")]
    [InlineData("A ||--|| B : 1", "quotes")]
    [InlineData("A 1 -- 1 B : x", "1--1")]
    [InlineData("A { int x, y }", "'int y'")]
    [InlineData("A { int fk-id }", "backticks")]
    [InlineData("1 B", "quotes")]
    [InlineData("style A fill:red,", "Remove a comma")]
    [InlineData("A:::c:::d", "commas")]
    public void Errors_SayWhatToWrite(string body, string hint) {
        using MermaidDocument document = SceneParser.Parse("erDiagram\n" + body);
        Assert.Contains(hint, document.Diagnostics[0].Message);
    }

    [Fact]
    public void Subgraph_TakesWhatNoOtherSubgraphHas() {
        using MermaidDocument document = SceneParser.Parse("erDiagram\nsubgraph S [\"The\" title]\nA\nsubgraph T\nA B\nend\nend\nsubgraph U\nA C T\nend\nT ||--|| C : x");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["A<T", "B<T", "C<U"], All<EntityNode>(document).Select(static node => $"{node.Name}<{node.Node.Parent.As<EntitySubgraph>().Name}"));
        EntityRelationship relation = Assert.Single(All<EntityRelationship>(document));
        Assert.True(relation.IsFromSubgraph);
        Assert.False(relation.IsToSubgraph);
        Assert.Contains("The title", MermaidDiagram.Arrange(document).Parts.Single(static part => part.Kind == ScenePartKind.Group && part.Text!.StartsWith("The", StringComparison.Ordinal)).Text);
    }

    /// <summary>However a source is cut off, every span stays in it and every text can be read.</summary>
    [Theory]
    [InlineData("erDiagram\nA[\"x y\"]:::c,d {\nint? id PK, FK \"c\"\n`a b` map~c, d~ UK\n}\nA one or more optionally to |{ \"B c\" : \"`md`\"")]
    [InlineData("erDiagram\r\nsubgraph \"S\" [\"a\" b]\r\ndirection LR\r\nA ||--o{ B : two words\r\nend\r\nS 1+ to 0+ A : x")]
    [InlineData("erDiagram\naccTitle: T\naccDescr { a\nb }\nstyle A,B fill:#f00, stroke:red; classDef c fill:red \n x\nclass A,B c")]
    [InlineData("er%%{x}%%Diagram\nA%%{q}%%B ||--%%{a}%%o{ C%%{\n%% c\n: one %%{b}%%or\u2028%%{c d\u2028 A#35;%%{e}%%B")]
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
            foreach (EntityNode node in document.Descendants<EntityNode>())
                _ = node.Name.ToString();
            foreach (EntityDeclaration declaration in document.Descendants<EntityDeclaration>())
                _ = $"{declaration.Name}{declaration.Alias}{declaration.Entity.Name}";
            foreach (EntityField field in document.Descendants<EntityField>())
                _ = $"{field.Type}{field.Name}{document.Text(field.KeysSpan)}{field.Comment}{field.Owner.Name}";
            foreach (EntityRelationship relation in document.Descendants<EntityRelationship>())
                _ = $"{document.Text(relation.FromSpan)}{relation.Operator}{document.Text(relation.ToSpan)}{relation.Label}";
            foreach (EntitySubgraph subgraph in document.Descendants<EntitySubgraph>())
                _ = $"{subgraph.Name}{subgraph.Title}";
            foreach (EntityDirection direction in document.Descendants<EntityDirection>())
                _ = direction.Value.ToString();
            foreach (StyleClassReference reference in document.Descendants<StyleClassReference>())
                _ = reference.Name.ToString();
            OrNull.Arrange(document);
        }
    }

    [Theory]
    [InlineData("erDiagram\nsubgraph S [a b]\nA[x]:::c { int id PK \"k\" }\nA ||--o{ B : two words\nend\nstyle A fill:red \nclass B c\ndirection LR\nS one to many B : y")]
    [InlineData("erDiagram\nA%%{q}%%B one or %%{a}%%more to 1 C : \"x\"\n%% c\naccTitle: t\naccDescr { x }")]
    [InlineData("erDiagram\nA { int%%{a}%% ? x }\nB { int ? y }\nA ||--|| B : two words class A,B c\nA ||--|| B : x class Q c style Q a:b, c:d\nA ||--|| B : x\u0085\n%%%{a}%%% c")]
    [InlineData("erDiagram\nA ||-- B\nC { int }\n} end ???\nsubgraph\nD[")]
    public void Reparse_AllocatesNothing(string source) {
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
    }
}
