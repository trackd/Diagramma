using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Journey;
using Diagramma.Mermaid.Diagrams.Quadrant;
namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>Front matter, directives and accessibility statements on the tree path and the scene path, for every type.</summary>
public sealed class PreambleTests {
    /// <summary>The bodies that take accessibility statements: Mermaid 13 reads <c>accTitle: …</c> in a sankey body as a field.</summary>
    public static TheoryData<string> AccessibleBodies => new(s_bodies.Where(static body => !body.StartsWith("sankey", StringComparison.Ordinal)));

    public static TheoryData<string> Bodies => new(s_bodies);

    private static readonly string[] s_bodies = [
        "flowchart TD\nA --> B",
        "sequenceDiagram\nA->>B: hello",
        "stateDiagram-v2\nA --> B",
        "classDiagram\nA --> B",
        "erDiagram\nA ||--o{ B : has",
        "journey\nsection Day\nWake: 5: Me",
        "timeline\n2020 : Launch",
        "packet-beta\n0-15: \"Source\"",
        "pie\n\"A\" : 1\n\"B\" : 2",
        "quadrantChart\nPoint: [0.5, 0.5]",
        "sankey-beta\nA,B,10",
        "treemap-beta\n\"Root\"\n    \"Leaf\": 10",
        "radar-beta\naxis A, B, C\ncurve a{1, 2, 3}",
        "gantt\nTask: 2026-11-20, 1d",
        "xychart-beta\nx-axis [a, b]\nbar [1, 2]",
        "requirementDiagram\nrequirement r {\nid: 1\n}",
        "mindmap\nroot\n  child",
        "kanban\nTodo\n  task1",
        "architecture-beta\nservice db(database)[DB]",
        "C4Context\nPerson(a, \"A\")",
        "gitGraph\ncommit",
    ];

    private const string FrontMatter = "---\ntitle: Front title\nconfig:\n  theme: dark\n  flowchart:\n    curve: linear\nunknownKey: 'kept'\n---\n";
    private const string Directive = "%%{init: { \"theme\": \"forest\" }}%%\n";
    private const string Accessibility = "\naccTitle: Acc title\naccDescr: one line\naccDescr {\n  Line one\n  Line two\n}";

    private static string Full(string body) => FrontMatter + Directive + body + Accessibility;

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T node in document.Descendants<T>())
            list.Add(node);
        return list;
    }

    [Theory]
    [MemberData(nameof(Bodies))]
    public void EveryBody_RendersWithoutPreamble(string body) => Assert.NotNull(MermaidDiagram.ArrangeText(body, new TextLayoutOptions { Width = 120 }));

    /// <summary>Mermaid 13 cuts directives before it detects the type, so one inside the header word leaves the word whole.</summary>
    [Theory]
    [MemberData(nameof(Bodies))]
    public void DirectiveInsideTheHeaderWord_IsCut(string body) {
        string source = body[..3] + Directive.TrimEnd('\n') + body[3..];
        using var context = new MermaidParserContext();
        MermaidDocument plain = context.ParseReused(body);
        IDiagramParser? expected = plain.Parser;
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Same(expected, document.Parser);
        Assert.Equal(source, document.Source);
    }

    /// <summary>A directive in or beside the header word is the same row, with the same effect, as one on its own line.</summary>
    [Theory]
    [MemberData(nameof(Bodies))]
    public void DirectiveAtTheHeaderWord_ConfiguresAsOneOnItsOwnLine(string body) {
        const string dark = "%%{init: { \"theme\":\n \"dark\" }}%%";
        int word = body.AsSpan().IndexOfAny(' ', '\n');
        using var context = new MermaidParserContext();
        Assert.Equal(DiagramTheme.ClassicDark.Background, MermaidDiagram.Arrange(context.ParseReused(dark + "\n" + body), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme!.Background);
        foreach (string source in (string[])[body[..3] + dark + body[3..], body[..1] + dark + body[1..2] + "%%{wrap}%%" + body[2..],
            body[..word] + dark + body[word..], dark + body, dark + " " + body, "%% note\n" + body[..2] + dark + body[2..]]) {
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors, source + ": " + string.Join("; ", document.Diagnostics.ToArray()));
            Directive directive = All<Directive>(document)[0];
            Assert.Equal((dark, "init", "{ \"theme\":\n \"dark\" }"), (directive.Node.Text.ToString(), directive.Name.ToString(), directive.Arguments.ToString()));
            Assert.Equal(source.IndexOf("%%{", StringComparison.Ordinal), directive.Node.Span.Start);
            Assert.Equal(source.Contains("wrap") ? 2 : 1, All<Directive>(document).Count);
            Assert.Equal(DiagramTheme.ClassicDark.Background, MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme!.Background);
        }
    }

    [Fact]
    public void DirectiveInsideTheHeaderWord_SetsTheTypesOwnOptions() {
        using var context = new MermaidParserContext();
        Assert.Equal(220, JourneyConfiguration.JourneyGeometry(context.ParseReused("jou%%{init: {\"journey\":{\"width\":220}}}%%rney\nTask: 5")).Width);
        Assert.Equal(700, QuadrantConfiguration.QuadrantGeometry(context.ParseReused("quad%%{init: {\"quadrantChart\":{\"chartWidth\":700}}}%%rantChart\nTask: [0.5, 0.5]"))!.Value.Width);
        Assert.Equal(90, FlowchartConfiguration.FlowchartGeometry(context.ParseReused("flow%%{init: {\"flowchart\":{\"nodeSpacing\":90}}}%%chart TD\nA")).NodeSpacing);
    }

    [Fact]
    public void InvalidDirectiveInsideTheHeaderWord_IsReportedWhereItIsWritten() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("jou%%{init: {bad}}%%rney\nTask: 5");
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.InvalidDirective, "{bad}"), (warning.Code, Text(document, warning.Span)));
    }

    [Theory]
    [MemberData(nameof(AccessibleBodies))]
    public void TreePath_KeepsThePreambleInTheDocument(string body) {
        string source = Full(body);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));

        Assert.True(document.TryGetFrontMatter(out FrontMatter frontMatter));
        Assert.Equal(SyntaxKind.FrontMatter, document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.Kind : default);
        Assert.Equal(FrontMatter.TrimEnd('\n'), frontMatter.Node.Text.ToString());
        Assert.Equal("Front title", frontMatter.Title.ToString());
        Assert.Equal("  theme: dark\n  flowchart:\n    curve: linear", Text(document, frontMatter.ConfigSpan));
        Assert.True(frontMatter.TryGetEntry("unknownKey", out FrontMatterEntry unknown));
        Assert.Equal("kept", unknown.Value.ToString());
        Assert.Equal(TextForm.SingleQuoted, unknown.ValueForm);
        Assert.Equal("'kept'", Text(document, unknown.RawValueSpan));
        Assert.Equal(3, All<FrontMatterEntry>(document).Count);

        Directive directive = Assert.Single(All<Directive>(document));
        Assert.Equal(DirectiveKind.Init, directive.Kind);
        Assert.Equal("{ \"theme\": \"forest\" }", directive.Arguments.ToString());
        Assert.Equal(SyntaxKind.Document, directive.Node.Parent.Kind);

        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("Acc title", title.Text.ToString());
        SyntaxNode diagram = title.Node.Parent;
        Assert.EndsWith("Diagram", diagram.Kind.ToString(), StringComparison.Ordinal);
        Assert.True(diagram.Span.Start == source.IndexOf(body, StringComparison.Ordinal));

        List<AccessibleDescription> descriptions = All<AccessibleDescription>(document);
        Assert.Equal(2, descriptions.Count);
        Assert.Equal("one line", descriptions[0].Text.ToString());
        Assert.False(descriptions[0].IsMultiline);
        Assert.Equal("Line one\n  Line two", descriptions[1].Text.ToString());
        Assert.True(descriptions[1].IsMultiline);
        Assert.Equal(diagram, descriptions[1].Node.Parent);
        Assert.True(document.TryGetTitle(out SourceSpan documentTitle));
        Assert.False(documentTitle.IsEmpty);
    }

    [Theory]
    [MemberData(nameof(AccessibleBodies))]
    public void ScenePath_ReadsThePreambleFromTheTree(string body) {
        string source = Full(body);
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 })!;
        Assert.NotNull(scene);
        Assert.Same(source, scene.Source);
        Assert.Equal("Acc title", scene.AccessibleTitle);
        Assert.Equal("Line one\nLine two", scene.AccessibleDescription);
        // Mermaid 13's architecture text draws no title, the front matter's included.
        if (!body.StartsWith("architecture", StringComparison.Ordinal))
            Assert.Contains("Front title", scene.ToText());
        Assert.DoesNotContain("accTitle", scene.ToText());
        Assert.DoesNotContain("Line one", scene.ToText());
        Assert.DoesNotContain("forest", scene.ToText());
    }

    [Theory]
    [MemberData(nameof(AccessibleBodies))]
    public void ScenePath_SingleLineDescriptionAndBodyDirective(string body) {
        TextScene scene = MermaidDiagram.ArrangeText(body + "\n%%{wrap}%%\naccDescr: only line", new TextLayoutOptions { Width = 120 })!;
        Assert.NotNull(scene);
        Assert.Equal("only line", scene.AccessibleDescription);
        Assert.Null(scene.AccessibleTitle);
        Assert.Equal(MermaidDiagram.ArrangeText(body, new TextLayoutOptions { Width = 120 })!.ToText(), scene.ToText());
    }

    [Fact]
    public void Pipeline_SkipsThePreambleToFindTheHeader() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("\n---\ntitle: x\n---\n%% comment\n%%{init: {}}%%\n\n  pie\n\"A\" : 1");
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Single(All<PieDiagram>(document));
        Assert.Equal(document.Source.IndexOf("pie", StringComparison.Ordinal), All<PieDiagram>(document)[0].Node.Span.Start);
    }

    [Fact]
    public void Pipeline_FindsNoHeaderAfterAccessibilityStatements() {
        // Mermaid 13 skips front matter, directives, comments and blank lines to find the keyword, and nothing else.
        using var context = new MermaidParserContext();
        const string source = "---\ntitle: x\n---\n%%{init: {}}%%\naccTitle: t\npie\n\"A\" : 1";
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Empty(All<PieDiagram>(document));
        Assert.Equal(source.IndexOf("accTitle", StringComparison.Ordinal), document.Diagnostics[0].Span.Start);
    }

    [Fact]
    public void Spans_PointAtTheWrittenText() {
        const string source = "---\ntitle: \"Quoted # not a comment\"\ndisplayMode: compact # comment\nblock: |\n  line\n---\n%%{ wrap }%%\nflowchart TD\n  accTitle :  Spaced  \n  accDescr{ inline }\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.True(document.TryGetFrontMatter(out FrontMatter frontMatter));
        Assert.Equal("Quoted # not a comment", frontMatter.Title.ToString());
        Assert.Equal("compact", Text(document, frontMatter.DisplayModeSpan));
        Assert.True(frontMatter.HasDisplayMode);
        Assert.False(frontMatter.HasConfig);
        Assert.True(frontMatter.ConfigSpan.IsEmpty);
        Assert.True(frontMatter.TryGetEntry("block", out FrontMatterEntry block));
        Assert.True(block.IsBlock);
        Assert.Equal("|\n  line", block.Value.ToString());
        Assert.Equal("title", Text(document, new FrontMatterEntry(GetFirst(frontMatter.Entries)).KeySpan));

        Directive directive = Assert.Single(All<Directive>(document));
        Assert.Equal(DirectiveKind.Wrap, directive.Kind);
        Assert.Equal("wrap", directive.Name.ToString());
        Assert.False(directive.HasArguments);
        Assert.Equal("%%{ wrap }%%", directive.Node.Text.ToString());

        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("Spaced", title.Text.ToString());
        Assert.Equal("accTitle :  Spaced", title.Node.Text.ToString());
        Assert.Equal((9, 3), document.GetLineColumn(title.Node.Span.Start));
        AccessibleDescription description = Assert.Single(All<AccessibleDescription>(document));
        Assert.Equal("inline", description.Text.ToString());
        Assert.Equal("accDescr{ inline }", description.Node.Text.ToString());
        Assert.Equal(2, All<FlowchartNode>(document).Count);
    }

    private static SyntaxNode GetFirst(SyntaxChildren children) {
        SyntaxChildren.Enumerator e = children.GetEnumerator();
        Assert.True(e.MoveNext());
        return e.Current;
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B\n%%{init: {}\nC --> D", "A,B")]
    [InlineData("flowchart TD\nA --> B\n%%{ never closed\nC --> D", "A,B,C,D")]
    public void UnclosedDirectives_TakeTheTextAfterThemWithAWarning(string source, string nodes) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidDirective && diagnostic.Severity == DiagnosticSeverity.Warning);
        Assert.Equal(nodes, string.Join(',', MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts.Where(p => p.Kind == ScenePartKind.Node).Select(p => p.Id)));
    }

    /// <summary>Mermaid 13's YAML reader (core/preprocess/yaml-scalar.ts) decodes a quoted front-matter scalar's escapes.</summary>
    [Theory]
    [InlineData("\"esc \\u00e9 \\t \\\"q\\\"\"", "esc \u00e9 \t \"q\"")]
    [InlineData("\"back \\\\ slash \\/ \\x41\\U0001F600\\_\\N\"", "back \\ slash / A\U0001F600\u00a0\u0085")]
    [InlineData("\"two\\nlines\" # comment", "two\nlines")]
    [InlineData("'it''s ''quoted'''", "it's 'quoted'")]
    [InlineData("'no \\n escape'", "no \\n escape")]
    [InlineData("\"as written\"", "as written")]
    [InlineData("plain \\n", "plain \\n")]
    public void FrontMatterScalars_DecodeYamlEscapes(string written, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: " + written + "\ndisplayMode: " + written + "\n---\npie\n\"A\" : 1");
        Assert.False(document.HasErrors);
        Assert.True(document.TryGetFrontMatter(out FrontMatter frontMatter));
        Assert.Equal(expected, frontMatter.DecodedTitle.ToString());
        Assert.True(frontMatter.TryGetEntry("displayMode", out FrontMatterEntry mode));
        Assert.Equal(expected, mode.DecodedValue.ToString());
    }

    [Fact]
    public void FrontMatterTitle_IsDrawnDecoded() {
        TextScene scene = MermaidDiagram.ArrangeText("---\ntitle: \"Caf\\u00e9 \\\"menu\\\" 'n' \\\\ more\"\n---\npie\n\"A\" : 1", new TextLayoutOptions { Width = 120 })!;
        Assert.Contains("Caf\u00e9 \"menu\" 'n' \\ more", scene.ToText());
        scene = MermaidDiagram.ArrangeText("---\ntitle: 'Joe''s'\n---\npie\n\"A\" : 1", new TextLayoutOptions { Width = 120 })!;
        Assert.Contains("Joe's", scene.ToText());
    }

    [Theory]
    [InlineData("\"a \\q b\"")]
    [InlineData("\"a \\u00g9\"")]
    [InlineData("\"a \\x4\"")]
    [InlineData("\"a \\U00110000\"")]
    public void FrontMatterScalars_UnknownEscapeIsAYamlError(string written) =>
        MalformedPreamble_IsReported("---\ntitle: " + written + "\n---\npie\n\"A\" : 1", DiagnosticCode.InvalidFrontMatter);

    [Theory]
    [InlineData("\"for\\x65st\"", "forest")]
    [InlineData("\"tab\\there\"", "tab\there")]
    [InlineData("\"bad \\q\"", null)]
    public void ConfigYamlQuoted_UsesYamlEscapes(string token, string? expected) {
        Assert.Equal(expected is not null, ThemeReader.Quoted(token, yaml: true, out string value));
        if (expected is not null)
            Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("---\ntitle: x\nflowchart TD\nA --> B", DiagnosticCode.UnclosedFrontMatter)]
    [InlineData("---\nnot yaml\n---\nflowchart TD\nA --> B", DiagnosticCode.InvalidFrontMatter)]
    [InlineData("---\n  indented: first\n outside: bad\n---\nflowchart TD\nA --> B", DiagnosticCode.InvalidFrontMatter)]
    [InlineData("---\ntitle: a\ntitle: b\n---\nflowchart TD\nA --> B", DiagnosticCode.InvalidFrontMatter)]
    [InlineData("---\n: no key\n---\nflowchart TD\nA --> B", DiagnosticCode.InvalidFrontMatter)]
    [InlineData("%%{init: {}\nflowchart TD\nA --> B", DiagnosticCode.ExpectedHeader)]
    [InlineData("%%{ : {} }%%\nflowchart TD\nA --> B", DiagnosticCode.InvalidDirective)]
    [InlineData("%%{wrap}%% flowchart TD\nflowchart TD\nA --> B", DiagnosticCode.InvalidEdge)]
    [InlineData("flowchart TD\nA --> B\naccDescr {\nnever closed", DiagnosticCode.UnclosedDescription)]
    [InlineData("sequenceDiagram\naccDescr { a } trailing\nA->>B: x", DiagnosticCode.InvalidMessage)]
    public void MalformedPreamble_IsReported(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("accTitle: \u001b[2J")]
    [InlineData("accDescr: \u0007")]
    public void SceneLimits_AreLoweringDiagnosticsNotParseErrors(string metadata) {
        string source = "flowchart TD\n" + metadata + "\nA --> B";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source).HasErrors);
        Assert.False(SceneParser.TryCreateScene(source, 80, null, null, null, out _));
    }

    [Fact]
    public void SceneLimits_LongFrontMatterAndDescriptionsFailOnlyOnTheScenePath() {
        string longFrontMatter = "---\n" + string.Concat(Enumerable.Range(0, 64).Select(i => $"k{i}: v\n")) + "---\nflowchart TD\nA --> B";
        string longDescription = "flowchart TD\naccDescr: " + new string('x', 4097) + "\nA --> B";
        using var context = new MermaidParserContext();
        foreach (string source in new[] { longFrontMatter, longDescription }) {
            Assert.False(context.ParseReused(source).HasErrors);
            Assert.False(MermaidDiagram.TryArrangeText(source, out _));
        }

        Assert.NotNull(MermaidDiagram.ArrangeText("---\n" + string.Concat(Enumerable.Range(0, 63).Select(i => $"k{i}: v\n")) + "---\nflowchart TD\nA --> B"));
    }

    [Theory]
    [InlineData("sequenceDiagram\n# comment\nA->>B: x")]
    [InlineData("stateDiagram-v2\n  # comment\nA --> B")]
    [InlineData("requirementDiagram\n# comment\nrequirement r {\n# inside\nid: 1\n}")]
    [InlineData("journey\n# comment\nsection Day\nWake: 5: Me")]
    [InlineData("timeline\n# comment\n2020 : Launch")]
    public void HashComments_AreSkippedForTheTypesThatAllowThem(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("sequenceDiagram\ntitle Greeting\nA->>B: hello", SyntaxKind.SequenceDiagram)]
    [InlineData("sequenceDiagram\ntitle: Greeting\nA->>B: hello", SyntaxKind.SequenceDiagram)]
    public void SharedTitle_Sequence(string source, SyntaxKind diagram) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Title title = Assert.Single(All<Title>(document));
        Assert.Equal(SyntaxKind.Title, title.Node.Kind);
        Assert.Equal(diagram, title.Node.Parent.Kind);
        Assert.Equal("Greeting", title.Text.ToString());
        Assert.True(document.TryGetTitle(out SourceSpan span));
        Assert.Equal("Greeting", document.Text(span).ToString());
        Assert.Contains("Greeting", MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 })!.ToText());
    }

    [Fact]
    public void SharedTitle_MatchesEveryTypesTitleAndPrefersTheBody() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\ntitle: Front\n---\npie title Body\n\"A\" : 1");
        Assert.Equal(SyntaxKind.Title, Assert.Single(All<Title>(document)).Node.Kind);
        Assert.True(document.TryGetTitle(out SourceSpan span));
        Assert.Equal("Body", document.Text(span).ToString());
        document = context.ParseReused("---\ntitle: Front\n---\nflowchart TD\nA --> B");
        Assert.Empty(All<Title>(document));
        Assert.True(document.TryGetTitle(out span));
        Assert.Equal("Front", document.Text(span).ToString());
        document = context.ParseReused("flowchart TD\nA --> B");
        Assert.False(document.TryGetTitle(out _));
        Assert.False(document.TryGetFrontMatter(out _));
    }

    [Fact]
    public void ClassAndEntityBodies_KeepAccessibilityWordsAsMembers() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A {\n  accTitle: string\n}");
        Assert.Empty(All<AccessibleTitle>(document));
        Assert.Single(All<ClassMember>(document));
    }

    [Fact]
    public void ReusedContext_ParsesAPreambleWithoutAllocating() {
        string source = Full("flowchart TD\nA --> B\nB --> C") + "\n%%{wrap}%%";
        string sequence = Full("sequenceDiagram\nA->>B: hello\ntitle Hi");
        string pie = Full("pie\n\"A\" : 1");
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++) {
            Assert.False(context.ParseReused(source).HasErrors);
            Assert.False(context.ParseReused(sequence).HasErrors);
            Assert.False(context.ParseReused(pie).HasErrors);
        }

        Assert.Equal(0, Allocations.Measure(() => {
            context.ParseReused(source);
            context.ParseReused(sequence);
            context.ParseReused(pie);
        }));
        MermaidDocument document = context.ParseReused(pie);
        Assert.True(document.TryGetFrontMatter(out _));
    }
}
