using Diagramma.Mermaid.Diagrams.Flowchart;
using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

/// <summary>The last of the audit's grammar gaps: what is read, and that it is drawn.</summary>
[Collection(SerialImaging.Name)]
public sealed class StatementGrammarTests {
    private static MermaidDocument Parse(MermaidParserContext context, string source) {
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return document;
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static PixelSceneBuilder Scene(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, source);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out Vector2 _),
            string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return scene;
    }

    private static List<string> Labels(string source) => [.. Scene(source).Labels.Select(static label => label.Value)];

    private static void Draws(string source) {
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
        Assert.Null(MermaidDiagram.Arrange(source).Cells);
    }

    // ----- everything is drawn

    [Theory]
    [InlineData("timeline LR\n2020 : a")]
    [InlineData("timeline TD\ntitle T\nsection S\n2020 : a : b\n2021\nsection U\n2022 : c")]
    [InlineData("timeline TD\n2020 : a : b\n2021")]
    [InlineData("treemap\ntitle Budget\n'A'\n  \"B\", 1,234\n  'C': 1_000:::xx\n  \"D\" : 5\nclassDef xx fill:#f00")]
    [InlineData("radar-beta:\naxis a, b, c\ncurve x{\n  1,\n  2,\n  3\n}")]
    [InlineData("radar-beta :\naxis a['A'], b, c\ncurve x['X']{ a 1, b: 2, c 3 }, y{3,\n2,1}\nmax 5, min 0, ticks 3")]
    [InlineData("pie\n'a b': 1\n\"it's\": 2")]
    [InlineData("packet\n0-7: 'Source'\n8-15: \"it's\"")]
    [InlineData("quadrantChart\ntitle \"`**A**`\"\nA: [0.1, 0.2]")]
    [InlineData("xychart vertical\nbar [1, 2]")]
    [InlineData("kanban\n  t[Todo]@{ label: \"Later\" }\n    a[A]@{\n      priority: 'Medium'\n      assigned: \"x\"\n    }\n    ::icon(bomb)\n    :::urgent big\n    b[B]")]
    [InlineData("block\na\nclassDef DEFAULTS fill:#f00")]
    [InlineData("block\na(((\"x\"))) b[(\"y\")]")]
    [InlineData("quadrantChart\nx-axis \"`**L**`\" --> R\nquadrant-1 \"`*Q*`\"\nA: [0.1, 0.2]")]
    [InlineData("xychart\ntitle \"`**T**`\"\nx-axis \"`*x*`\" [a, b]\nbar \"`s`\" [1, 2]")]
    [InlineData("kanban\n  t[T]\n    a[A]@{ assigned: \"one\n      two\" }")]
    [InlineData("C4Context\ndirection LR\nPerson(a, \"A\")")]
    [InlineData("block\ncolumns auto\na b c>\"flag\"]\na --- b\nb ==> c\na -.-> c")]
    [InlineData("architecture-beta\ntitle T\nservice a(server)[A]\nservice b \"SQL (x)\"[B]\nservice c 'only'\na:R -[reads]-> L:b\nb:R -- L:c")]
    [InlineData("erDiagram\nA {\n`long type` `a name` PK \"c\"\nint id\n}\nA u--o{ B : has")]
    [InlineData("gantt\naccDescr: words\ndateFormat YYYY-MM-DD\na: a, 2026-01-01, 3d")]
    [InlineData("stateDiagram-v2\nhide empty description\nscale 350 width\nstate f [[fork]]\nstate j [[join]]\nstate c [[choice]]\nnote \"floating\" as N1\nA --> f\nf --> j\nj --> c")]
    [InlineData("classDiagram\nclass `My Class!` {\n+int x\n}\n`My Class!` <|-- `B -- c:d`\n`My Class!` : +go() void\nnote for `My Class!` \"n\"")]
    public void IsDrawn(string source) {
        Assert.NotEmpty(Labels(source));
        Draws(source);
    }

    // ----- block edges

    [Theory]
    [InlineData("-->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("---", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.None)]
    [InlineData("---->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("==>", FlowchartEdgeStroke.Thick, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("===", FlowchartEdgeStroke.Thick, FlowchartArrowHead.None, FlowchartArrowHead.None)]
    [InlineData("-.->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.Arrow)]
    [InlineData("-.-", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, FlowchartArrowHead.None)]
    [InlineData("<-->", FlowchartEdgeStroke.Normal, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow)]
    [InlineData("<==>", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow)]
    [InlineData("<-.->", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Arrow, FlowchartArrowHead.Arrow)]
    [InlineData("--x", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Cross)]
    [InlineData("--o", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None, FlowchartArrowHead.Circle)]
    public void BlockEdges(string mark, FlowchartEdgeStroke line, FlowchartArrowHead from, FlowchartArrowHead to) {
        using var context = new MermaidParserContext();
        string source = $"block\na space b\na {mark} b";
        MermaidDocument document = Parse(context, source);
        BlockEdge edge = Assert.Single(All<BlockEdge>(document));
        Assert.Equal((line, from, to), (edge.Line, edge.FromEnd, edge.ToEnd));
        Assert.Equal(["a", "b"], All<BlockNode>(document).Select(static node => node.Id.ToString()));
        Draws(source);
    }

    [Theory]
    [InlineData("a -- \"text\" --> b", FlowchartEdgeStroke.Normal, FlowchartArrowHead.Arrow)]
    [InlineData("a -- \"text\" --- b", FlowchartEdgeStroke.Normal, FlowchartArrowHead.None)]
    [InlineData("a == \"text\" ==> b", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Arrow)]
    [InlineData("a -. \"text\" .-> b", FlowchartEdgeStroke.Dotted, FlowchartArrowHead.Arrow)]
    // Mermaid 13 reads the closing link alone: a thick close makes the edge thick.
    [InlineData("a -- \"text\" ==> b", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Arrow)]
    [InlineData("a == \"`**text**`\" ==> b", FlowchartEdgeStroke.Thick, FlowchartArrowHead.Arrow)]
    public void BlockEdgeLabels(string line, FlowchartEdgeStroke style, FlowchartArrowHead to) {
        using var context = new MermaidParserContext();
        BlockEdge edge = Assert.Single(All<BlockEdge>(Parse(context, "block\na space b\n" + line)));
        Assert.Equal((style, to), (edge.Line, edge.ToEnd));
        Assert.Contains("text", Labels("block\na space b\n" + line));
    }

    [Theory]
    // Mermaid 13's block id rule comes before its edge rules: `~~~`, `|text|` and an `x` or `o` in front are ids.
    [InlineData("a ~~~ b", "a,~~~,b", "")]
    [InlineData("a x--x b", "a,x,b", "x>b")]
    [InlineData("a o--o b", "a,o,b", "o>b")]
    [InlineData("a -->|text| b", "a,|text|,b", "a>|text|")]
    public void BlockIds_FollowMermaid13sLexer(string line, string nodes, string edges) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "block\n" + line);
        Assert.Equal(nodes.Split(','), All<BlockNode>(document).Select(static node => node.Id.ToString()));
        Assert.Equal(edges, string.Join(",", All<BlockEdge>(document).Select(static edge => $"{edge.From}>{edge.To}")));
        Draws("block\n" + line);
    }

    [Fact]
    public void BlockNodesNamedLikeEnds() {
        using var context = new MermaidParserContext();
        BlockEdge edge = Assert.Single(All<BlockEdge>(Parse(context, "block\nx o --> x")));
        Assert.Equal(("o", "x", FlowchartArrowHead.None), (edge.From.ToString(), edge.To.ToString(), edge.FromEnd));
    }

    [Theory]
    [InlineData("a -- b")]
    [InlineData("a-- text -->b")]
    [InlineData("a ==> ")]
    public void BrokenBlockEdges(string line) {
        using var context = new MermaidParserContext();
        Assert.True(context.Parse("block\na space b\n" + line).HasErrors);
    }

    // ----- sequence

    [Theory]
    [InlineData("-|\\", SequenceArrowHead.FilledTop, false, SequenceLineStyle.Solid)]
    [InlineData("-|/", SequenceArrowHead.FilledBottom, false, SequenceLineStyle.Solid)]
    [InlineData("-\\\\", SequenceArrowHead.StickTop, false, SequenceLineStyle.Solid)]
    [InlineData("-//", SequenceArrowHead.StickBottom, false, SequenceLineStyle.Solid)]
    [InlineData("--|\\", SequenceArrowHead.FilledTop, false, SequenceLineStyle.Dotted)]
    [InlineData("--//", SequenceArrowHead.StickBottom, false, SequenceLineStyle.Dotted)]
    [InlineData("/|-", SequenceArrowHead.FilledTop, true, SequenceLineStyle.Solid)]
    [InlineData("\\|-", SequenceArrowHead.FilledBottom, true, SequenceLineStyle.Solid)]
    [InlineData("//-", SequenceArrowHead.StickTop, true, SequenceLineStyle.Solid)]
    [InlineData("\\\\-", SequenceArrowHead.StickBottom, true, SequenceLineStyle.Solid)]
    [InlineData("/|--", SequenceArrowHead.FilledTop, true, SequenceLineStyle.Dotted)]
    [InlineData("\\\\--", SequenceArrowHead.StickBottom, true, SequenceLineStyle.Dotted)]
    public void SequenceHalfArrows(string mark, SequenceArrowHead head, bool reverse, SequenceLineStyle line) {
        foreach (string source in new[] { $"sequenceDiagram\nA {mark} B: hi", $"sequenceDiagram\nA{mark}B: hi", $"sequenceDiagram\nA {mark}+ B: hi" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = Parse(context, source);
            SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
            Assert.Equal((head, reverse, line), (message.Head, message.IsReverse, message.Line));
            Assert.Equal(["A", "B"], All<SequenceParticipant>(document).Select(static item => item.Id.ToString()));
            Assert.Null(MermaidDiagram.Arrange(source).Cells);
        }
    }

    [Theory]
    [InlineData("A()->>B: x", true, false)]
    [InlineData("A->>()B: x", false, true)]
    [InlineData("A () -->> () B: x", true, true)]
    [InlineData("A ()-x()A: x", true, true)]
    public void SequenceCentralConnections(string line, bool from, bool to) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "sequenceDiagram\n" + line);
        SequenceMessage message = Assert.Single(All<SequenceMessage>(document));
        Assert.Equal((from, to), (message.IsFromCentral, message.IsToCentral));
        Assert.All(All<SequenceParticipant>(document), static item => Assert.Equal(1, item.Id.Length));
        Assert.Null(MermaidDiagram.Arrange("sequenceDiagram\n" + line).Cells);
    }

    [Theory]
    [InlineData("sequenceDiagram\nA->>B: go to https://a//b", "go to https://a//b")]
    [InlineData("sequenceDiagram\nA-xB: a -// b", "a -// b")]
    public void SlashesOutsideArrows(string source, string text) => Assert.Contains(text, Labels(source));

    // ----- the rest of the tree

    [Theory]
    [InlineData("sequenceDiagram\nA->>B: x\nlink A: Docs @ https://x", "link", "A: Docs @ https://x")]
    [InlineData("stateDiagram-v2\nscale 350 width\nA", "scale", "350 width")]
    [InlineData("stateDiagram-v2\nhide empty description\nA", "hide", "empty description")]
    [InlineData("C4Context\ndirection LR\nPerson(a, \"A\")", "direction", "LR")]
    [InlineData("kanban\n  t[T]\n    a[A]\n    ::icon(mdi bomb)", "icon", "mdi bomb")]
    [InlineData("architecture-beta\nservice a(server)\nservice b(server)\nalign row a b", "align", "row a b")]
    public void Settings(string source, string name, string value) {
        using var context = new MermaidParserContext();
        Setting setting = Assert.Single(All<Setting>(Parse(context, source)));
        Assert.Equal((name, value), (setting.Name.ToString(), setting.Value.ToString()));
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("1,234", 1234)]
    [InlineData("1_000.5", 1)]
    [InlineData("7", 7)]
    public void TreemapNumbers(string number, double value) {
        using var context = new MermaidParserContext();
        Assert.Equal(value, Assert.Single(All<TreemapItem>(Parse(context, "treemap\n\"a\", " + number))).Value);
    }

    [Fact]
    public void RadarCurves_SpanLinesAndDropColons() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "radar-beta\naxis a, b, c\ncurve x{\n  a 1,\n  b: 2,\n  c 3\n}\nmax 5");
        Assert.Equal(["a=1", "b=2", "c=3"], All<RadarValue>(document).Select(value => $"{value.Key}={document.Text(value.ValueSpan)}"));
        Assert.Single(All<RadarOption>(document));

    }

    [Fact]
    public void RadarCurve_NeverClosed_LeavesTheNextStatementAlone() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("radar-beta\naxis a, b, c\ncurve x{1,\n2\ncurve y{1,2,3}");
        Assert.True(document.HasErrors);
        Assert.Equal("y", Assert.Single(All<RadarCurve>(document)).Id.ToString());
    }

    [Fact]
    public void KanbanMetadata_SpansLines() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "kanban\n  t[T]\n    a[A]@{\n      ticket: X-1\n      assigned: 'a, b'\n      priority: High\n    }\n    b[B]");
        Assert.Equal(["ticket=X-1", "assigned=a, b", "priority=High"], All<KanbanMetadata>(document).Select(static item => $"{item.Key}={item.Value}"));
        Assert.Equal(2, All<KanbanCard>(document).Count);
        Assert.Contains(Labels("kanban\n  t[T]\n    a[A]@{ assigned: me, label: Renamed }"), static label => label.Contains("Renamed", StringComparison.Ordinal));
    }

    [Fact]
    public void KanbanMetadata_NeverClosed_TakesTheNextItems() {
        // Mermaid 13: the data runs to the next `}`, so `b` and `c` are YAML text, which is not a mapping.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("kanban\n  t[T]\n    a[A]@{\n    b[B]\n    c[C]@{ ticket: X }");
        Assert.Equal([DiagnosticCode.InvalidYaml], document.Diagnostics.ToArray().Select(static item => item.Code));
        Assert.Equal(["a"], All<KanbanCard>(document).Select(static item => item.Id.ToString()));
    }

    [Fact]
    public void KanbanClasses_BelongToTheItemBefore() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "kanban\n  t[T]\n    a[A]\n    :::urgent big");
        Assert.Equal(["urgent", "big"], All<StyleClassReference>(document).Select(item => document.Text(item.Node.Span).ToString()));
    }

    [Fact]
    public void ClassBacktickNames() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "classDiagram\nclass `My: Class!`\n`My: Class!` <|-- `B -- c`");
        Assert.Equal(["My: Class!", "B -- c"], All<ClassNode>(document).Select(static item => item.Id.ToString()));
    }

    [Fact]
    public void EntityBacktickAttributes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "erDiagram\nA {\n`long type` `a name` PK\n}\nA u--o{ B : has");
        EntityField field = Assert.Single(All<EntityField>(document));
        Assert.Equal(("long type", "a name"), (document.Text(field.TypeSpan).ToString(), document.Text(field.NameSpan).ToString()));
        Assert.Equal(EntityCardinality.Parent, Assert.Single(All<EntityRelationship>(document)).FromCardinality);
    }

    [Fact]
    public void FloatingStateNote_IsKeptAndNotDrawn() {
        const string Source = "stateDiagram-v2\nA --> B\nnote \"floats\" as N1";
        using var context = new MermaidParserContext();
        StateNote note = Assert.Single(All<StateNote>(Parse(context, Source)));
        Assert.True(note.IsFloating);
        Assert.False(note.TryGetTarget(out _));
        Assert.Equal("floats", note.Text.ToString());
        Assert.DoesNotContain("floats", Labels(Source));
    }

    // ----- drawing

    private static Vector2 Place(string source, string label) {
        var found = Scene(source).Labels.Single(item => item.Value == label);
        return new(found.X, found.Y);
    }

    [Fact]
    public void TimelineDown_StacksPeriods() {
        const string Source = "timeline TD\nfirst : one\nsecond : two";
        Assert.True(Place(Source, "second").Y > Place(Source, "first").Y);
        Assert.Equal(Place(Source, "first").X, Place(Source, "second").X, 20f);
    }

    [Fact]
    public void ArchitectureAlign_PutsSiblingsInALine() {
        const string Items = "architecture-beta\nservice a(server)[Ay]\nservice b(server)[Be]\nservice c(server)[Ce]\na:R -- L:b\nb:B -- T:c\n";
        Assert.NotEqual(Place(Items, "Ay").Y, Place(Items, "Ce").Y, 1f);
        Assert.Equal(Place(Items + "align row a b c", "Ay").Y, Place(Items + "align row a b c", "Ce").Y, 1f);
        Assert.True(Place(Items + "align row a b c", "Be").X < Place(Items + "align row a b c", "Ce").X);
        Assert.Equal(Place(Items + "align column a b c", "Ay").X, Place(Items + "align column a b c", "Ce").X, 1f);
    }

    [Fact]
    public void ArchitectureAlign_NamesWhatExists() {
        Assert.False(MermaidDiagram.TryArrange("architecture-beta\nservice a(server)\nalign row a nobody", out _));
        using var context = new MermaidParserContext();
        Assert.True(context.Parse("architecture-beta\nservice a(server)\nalign row a").HasErrors);
    }

    [Fact]
    public void ArchitectureEdgeTitle_IsDrawn() =>
        // Wrapped to the line, as Mermaid 13.0.0 draws it.
        Assert.Contains("reads from", string.Join(' ', Labels("architecture-beta\nservice a(server)\nservice b(database)\na:R <-[reads from]-> L:b")), StringComparison.Ordinal);
}
