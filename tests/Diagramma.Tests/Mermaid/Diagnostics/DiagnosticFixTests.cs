using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary><see cref="MermaidDiagram.GetFixes"/>: the likely correction of each kind of mistake, and the rules that every one keeps.</summary>
public sealed class DiagnosticFixTests(ITestOutputHelper output) {
    /// <summary>The message about a header names the one that was probably meant, the same as the first correction.</summary>
    [Theory]
    [InlineData("flowchrt LR\nA --> B", " Did you mean 'flowchart'?")]
    [InlineData("---\ntitle: T\n---\n%% a comment\n  sequence\nA->>B: hi", " Did you mean 'sequenceDiagram'?")]
    [InlineData("%%{init: {}}%%\ngant\nT :2026-01-01, 3d", " Did you mean 'gantt'?")]
    public void AHeader_IsNamedInTheMessage(string source, string meant) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("Expected a diagram header such as 'flowchart TD'." + meant, Assert.Single(document.GetDiagnostics()).Message);
        string word = meant.Split('\'')[1];
        Assert.Equal($"Change to '{word}'", MermaidDiagram.GetFixes(document)[0].Title);
    }

    /// <summary>Every header is read in any case: the drawing is the same, the source stays as written, and one warning has the correction.</summary>
    [Theory, MemberData(nameof(Headers))]
    public void AHeader_IsReadInAnyCase(string header) {
        string upper = header.ToUpperInvariant(), source = "---\ntitle: T\n---\n" + header + "\n", written = "---\ntitle: T\n---\n" + upper + "\n";
        using MermaidParserContext first = new(), second = new();
        MermaidDocument expected = first.ParseReused(source), actual = second.ParseReused(written);
        Assert.Equal((expected.Type, written), (actual.Type, actual.Source));
        Diagnostic[] warnings = actual.GetDiagnostics();
        // Mermaid too reads these two in any case.
        if (expected.Type is not (DiagramType.Requirements or DiagramType.Ishikawa)) {
            Diagnostic warning = Assert.Single(warnings, static found => found.Code == DiagnosticCode.NotInMermaid);
            Assert.Equal((DiagnosticSeverity.Warning, upper), (warning.Severity, warning.Span.Of(written).ToString()));
            Assert.Equal(source, Assert.Single(MermaidDiagram.GetFixes(actual), static fix => fix.Diagnostic.Code == DiagnosticCode.NotInMermaid).Apply(written));
        }
        Assert.Equal(expected.GetDiagnostics().Select(static found => (found.Code, found.Span)),
            warnings.Where(static found => found.Code != DiagnosticCode.NotInMermaid).Select(static found => (found.Code, found.Span)));
    }

    public static TheoryData<string> Headers => [.. MermaidNames.Headers.Where(static header => header.Any(char.IsAsciiLetter))];

    [Theory]
    [InlineData("flowchart LR\nA --> B\nstyle A fill:#f00;\n%% note\nB --> C", "FlowChart LR\nA --> B\nstyle A fill:#f00;\n%% note\nB --> C")]
    [InlineData("sequenceDiagram\nA->>B: hi", "SequenceDiagram\nA->>B: hi")]
    [InlineData("gitGraph\ncommit id: \"a\"", "gitgraph\ncommit id: \"a\"")]
    [InlineData("pie title Pets\n\"a\": 1", "Pie title Pets\n\"a\": 1")]
    [InlineData("C4Context\nPerson(a, \"A\")", "c4context\nPerson(a, \"A\")")]
    [InlineData("%%{init: {\"theme\": \"forest\"}}%%\nerDiagram\nA ||--o{ B : has", "%%{init: {\"theme\": \"Forest\"}}%%\nErDiagram\nA ||--o{ B : has")]
    [InlineData("---\nconfig:\n  theme: redux-dark\n---\nstateDiagram-v2\nA --> B", "---\nconfig:\n  theme: Redux-Dark\n---\nStateDiagram-V2\nA --> B")]
    public void AHeaderAndATheme_AreDrawnInAnyCase(string source, string written) {
        PixelLayoutOptions options = new() { IncludeSource = false, IdPrefix = "x" };
        Assert.Equal(MermaidDiagram.ToSvg(source, layout: options), MermaidDiagram.ToSvg(written, layout: options));
    }

    [Fact]
    public void AnEmbeddedHeader_IsReadInAnyCase() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\n  a --> pets\n  mermaid pets[\"Pets\"] {\n    Pie\n      \"a\": 1\n  }\n");
        Assert.Equal(DiagnosticCode.NotInMermaid, Assert.Single(document.GetDiagnostics()).Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("flow.mmd")]
    [InlineData("```mermaid\nflowchart LR\nA --> B\n```")]
    [InlineData("Dear reader")]
    [InlineData("x")]
    [InlineData("flowchartflowchartflowchartflowchartflowchart")]
    public void AHeaderNearNone_IsNotGuessed(string source) {
        using var context = new MermaidParserContext();
        Assert.Equal("Expected a diagram header such as 'flowchart TD'.", Assert.Single(context.ParseReused(source).GetDiagnostics()).Message);
    }

    [Theory]
    [InlineData("flowchart LR\nsubgraph Shop\nA --> B", "Add 'end'", "flowchart LR\nsubgraph Shop\nA --> B\nend")]
    [InlineData("flowchart LR\n  subgraph Shop\n    A --> B\n  C --> D\n", "Add 'end'", "flowchart LR\n  subgraph Shop\n    A --> B\n  end\n  C --> D\n")]
    [InlineData("flowchart LR\r\nsubgraph Shop\r\nA --> B\r\n", "Add 'end'", "flowchart LR\r\nsubgraph Shop\r\nA --> B\r\nend\r\n")]
    [InlineData("sequenceDiagram\nloop Daily\nA->>B: hi\n", "Add 'end'", "sequenceDiagram\nloop Daily\nA->>B: hi\nend\n")]
    [InlineData("classDiagram\nclass A {\n  int x\n", "Add '}'", "classDiagram\nclass A {\n  int x\n}\n")]
    [InlineData("flowchart LR\nA --> B\nend\n", "Remove this 'end'", "flowchart LR\nA --> B\n")]
    [InlineData("sequenceDiagram\nA->>B: hi\nend", "Remove this 'end'", "sequenceDiagram\nA->>B: hi\n")]
    [InlineData("flowchart LR\nA[Alpha --> B[Beta]", "Add the missing ]", "flowchart LR\nA[Alpha] --> B[Beta]")]
    [InlineData("flowchart LR\nA --> B[Beta", "Add the missing ]", "flowchart LR\nA --> B[Beta]")]
    [InlineData("flowchart LR\nA --> B{{Beta", "Add the missing }}", "flowchart LR\nA --> B{{Beta}}")]
    [InlineData("flowchart LR\nA[\"Alpha] --> B", "Add the missing \"", "flowchart LR\nA[\"Alpha\"] --> B")]
    [InlineData("flowchart LR\nA[Alpha]] --> B", "Remove this ']'", "flowchart LR\nA[Alpha] --> B")]
    [InlineData("flowchart LR\nA[Pay (later)] --> B", "Put the text in quotes", "flowchart LR\nA[\"Pay (later)\"] --> B")]
    [InlineData("flowchart LR\nA -> B", "Change to '-->'", "flowchart LR\nA --> B")]
    [InlineData("flowchart LR\nA => B", "Change to '==>'", "flowchart LR\nA ==> B")]
    [InlineData("flowchart LR\nA -> B -> C", "Correct the arrows", "flowchart LR\nA --> B --> C")]
    [InlineData("sequenceDiagram\nA=>B: x -> y", "Change to '->>'", "sequenceDiagram\nA->>B: x -> y")]
    [InlineData("stateDiagram-v2\nA -> B", "Change to '-->'", "stateDiagram-v2\nA --> B")]
    [InlineData("flowchrt LR\nA --> B", "Change to 'flowchart'", "flowchart LR\nA --> B")]
    [InlineData("sequencediagram\nA->>B: hi", "Change to 'sequenceDiagram'", "sequenceDiagram\nA->>B: hi")]
    [InlineData("flowchart LRR\nA --> B", "Change to 'LR'", "flowchart LR\nA --> B")]
    [InlineData("flowchart LR\nA@{ shape: hexagn }", "Change to 'hexagon'", "flowchart LR\nA@{ shape: hexagon }")]
    [InlineData("sequenceDiagram\nparticpant A\nA->>B: hi", "Change to 'participant'", "sequenceDiagram\nparticipant A\nA->>B: hi")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nsecton One\nTask :a, 2026-01-01, 3d", "Change to 'section'", "gantt\ndateFormat YYYY-MM-DD\nsection One\nTask :a, 2026-01-01, 3d")]
    [InlineData("gitGraph\ncommit\nbrach dev", "Change to 'branch'", "gitGraph\ncommit\nbranch dev")]
    [InlineData("---\nconfig:\n  theme: dark\nflowchart LR\nA --> B", "Add '---'", "---\nconfig:\n  theme: dark\n---\nflowchart LR\nA --> B")]
    [InlineData("---\ntitle: Shop\n--\nflowchart LR\nA --> B", "Change to '---'", "---\ntitle: Shop\n---\nflowchart LR\nA --> B")]
    [InlineData("---\nconfig:\n  flowchart:\n    nodeSpacng: 80\n---\nflowchart LR\nA --> B", "Change to 'nodeSpacing'", "---\nconfig:\n  flowchart:\n    nodeSpacing: 80\n---\nflowchart LR\nA --> B")]
    [InlineData("---\nconfig:\n  themeVariabels:\n    primaryColor: red\n---\nflowchart LR\nA --> B", "Change to 'themeVariables'", "---\nconfig:\n  themeVariables:\n    primaryColor: red\n---\nflowchart LR\nA --> B")]
    [InlineData("%%{init: {\"flowchart\": {\"curv\": \"basis\"}}}%%\nflowchart LR\nA --> B", "Change to 'curve'", "%%{init: {\"flowchart\": {\"curve\": \"basis\"}}}%%\nflowchart LR\nA --> B")]
    [InlineData("---\nconfig:\n  look: classic\n  theme: dark\n---\nflowchart LR\nA --> B", "Remove this setting", "---\nconfig:\n  theme: dark\n---\nflowchart LR\nA --> B")]
    [InlineData("---\nconfig:\n  flowchart:\n    htmlLabels: true\n---\nflowchart LR\nA --> B", "Remove this setting", "---\nconfig:\n  flowchart:\n---\nflowchart LR\nA --> B")]
    [InlineData("requirementDiagram\nrequirment test_req {\nid: 1\n}", "Change to 'requirement'", "requirementDiagram\nrequirement test_req {\nid: 1\n}")]
    [InlineData("requirementDiagram\nelement a {\ntype: x\n}\nelement b {\ntype: y\n}\na -- satisfies --> b", "Correct the arrows", "requirementDiagram\nelement a {\ntype: x\n}\nelement b {\ntype: y\n}\na - satisfies -> b")]
    [InlineData("C4Context\nPerson(a, \"Ann\")\nSytem(b, \"Shop\")\nRel(a, b, \"buys\")", "Change to 'System'", "C4Context\nPerson(a, \"Ann\")\nSystem(b, \"Shop\")\nRel(a, b, \"buys\")")]
    [InlineData("zenuml\nA->>B: hi", "Change to '->'", "zenuml\nA->B: hi")]
    [InlineData("usecase\nactr Ann\nactor Bob", "Change to 'actor'", "usecase\nactor Ann\nactor Bob")]
    [InlineData("wardley\ntitle Tea\ncomponnt Cup [0.5, 0.5]", "Change to 'component'", "wardley\ntitle Tea\ncomponent Cup [0.5, 0.5]")]
    [InlineData("architecture-beta\nservce db(database)[DB]", "Change to 'service'", "architecture-beta\nservice db(database)[DB]")]
    [InlineData("erDiagram\nA --> B : has", "Change to '||--o{', one to many", "erDiagram\nA ||--o{ B : has")]
    [InlineData("sequence\nA->>B: hi", "Change to 'sequenceDiagram'", "sequenceDiagram\nA->>B: hi")]
    [InlineData("radar-beta\naxis a, b, c\ncurv x{1,2,3}", "Change to 'curve'", "radar-beta\naxis a, b, c\ncurve x{1,2,3}")]
    [InlineData("%%{init: {\"theme\": \"dark\"}%%\nflowchart LR\nA --> B", "Add the missing }", "%%{init: {\"theme\": \"dark\"}}%%\nflowchart LR\nA --> B")]
    [InlineData("%%{init: {\"theme\": \"dark\", }}%%\nflowchart LR\nA --> B", "Remove this ','", "%%{init: {\"theme\": \"dark\" }}%%\nflowchart LR\nA --> B")]
    [InlineData("flowchart LR\nA[Say \"hi\" now] --> B", "Put the text in quotes", "flowchart LR\nA[\"Say #quot;hi#quot; now\"] --> B")]
    [InlineData("flowchart LR\nA --> end", "Change to 'End'", "flowchart LR\nA --> End")]
    [InlineData("pie\nCats : 10\n\"Dogs\" : 5", "Put the text in quotes", "pie\n\"Cats\" : 10\n\"Dogs\" : 5")]
    [InlineData("pie\n\"Cats\" 10", "Add ':'", "pie\n\"Cats\" : 10")]
    [InlineData("erDiagram\nA ||--o{ B has", "Add ':'", "erDiagram\nA ||--o{ B : has")]
    [InlineData("sequenceDiagram\nA->>B Hello you", "Add ':'", "sequenceDiagram\nA->>B: Hello you")]
    public void FirstFix(string source, string title, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string wrong = string.Join("; ", document.GetDiagnostics());
        IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
        Assert.True(fixes.Count > 0, $"No fix: {wrong}");
        Assert.Equal((title, expected), (fixes[0].Title, fixes[0].Apply(source)));
    }

    /// <summary>Mistakes that only the drawing says have their fixes once the document was drawn, and a guess that the drawing still refuses is none.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  layout: tidy-tre\n---\nflowchart LR\nA --> B", "Change to 'tidy-tree'")]
    [InlineData("---\nconfig:\n  layout: 'gird'\n---\nflowchart LR\nA --> B", "Change to 'grid'")]
    [InlineData("---\nconfig:\n  layout: grid\n  grid:\n    curve: bass\n---\nflowchart LR\nA --> B", "Change to 'basis'")]
    [InlineData("---\nconfig:\n  layout: swimlan\n---\nclassDiagram\nA --> B", null)]
    [InlineData("---\nconfig:\n  layout: nothing-like-it\n---\nflowchart LR\nA --> B", null)]
    public void AfterTheDrawing(string source, string? title) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(MermaidDiagram.GetFixes(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.NotEmpty(document.GetDiagnostics());
        IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
        Assert.Equal(title, fixes.Count == 0 ? null : fixes[0].Title);
        if (title is not null) {
            document = context.ParseReused(fixes[0].Apply(source));
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Assert.Empty(document.GetDiagnostics());
        }
    }

    /// <summary>What two people may mean differently is a choice.</summary>
    [Theory]
    [InlineData("erDiagram\nA --> B : has", 3)]
    [InlineData("flowchart LR\nA@{ shape: circl }", 1)]
    public void Choices(string source, int count) {
        using var context = new MermaidParserContext();
        IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(context.ParseReused(source));
        Assert.Equal(count, fixes.Count);
        Assert.All(fixes, fix => Assert.Equal(fixes[0].Diagnostic, fix.Diagnostic));
        Assert.Equal(count, fixes.Select(fix => fix.Title).Distinct().Count());
    }

    /// <summary>A mistake that only followed from an earlier one gets no fix of its own, which would be a wrong guess.</summary>
    [Fact]
    public void WhatFollowsFromAMistake_HasNoFix() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("requirementDiagram\nrequirment a {\nid: 1\n}");
        Assert.True(document.GetDiagnostics().Length > 1);
        Assert.Equal("Change to 'requirement'", Assert.Single(MermaidDiagram.GetFixes(document)).Title);
    }

    /// <summary>The words that are offered are those the parsers read: a header is taken by its parser, a keyword stands in the code of its type.</summary>
    [Fact]
    public void Names_AreTheParsersOwn() {
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers) {
            string type = parser.GetType().Name;
            Assert.NotEmpty(parser.Headers);
            foreach (string header in parser.Headers)
                Assert.True(parser.CanParse(header), $"{type} does not read '{header}'");
            string folder = Path.Combine(SourceConventionTests.Root(), "src", "Diagramma", "Mermaid", "Diagrams", parser.GetType().Namespace!.Split('.')[^1]);
            string code = string.Concat(Directory.EnumerateFiles(folder, "*.cs").Append(Path.Combine(folder, "..", "..", "Parsing", "Tokens", "LangiumTokens.cs")).Select(file =>
                string.Concat(File.ReadLines(file).Where(line => !line.Contains("IDiagramParser.Keywords", StringComparison.Ordinal)))));
            foreach (string word in parser.Keywords)
                Assert.True(code.Contains($"\"{word}\"", StringComparison.OrdinalIgnoreCase), $"{type} does not read '{word}'");
        }
        foreach (string name in ThemeReader.CurveNames)
            Assert.NotNull(ThemeReader.ParseCurve(name));
        foreach (string name in LayoutEngines.Names)
            Assert.Equal(DiagnosticCode.None, LayoutEngines.Resolve(name, name == "tree" ? LayoutEngines.Kind.Mindmap : LayoutEngines.Kind.Graph).Warning);
    }

    /// <summary>A long text full of mistakes: the tries have a limit, so the answer comes, and it still mends the first ones.</summary>
    [Theory]
    [InlineData("flowchart LR\n", "A{0} -> B{0}\n")]
    [InlineData("flowchart LR\n", "subgraph s{0}\n")]
    [InlineData("sequenceDiagram\n", "particpant A{0}\n")]
    [InlineData("erDiagram\n", "A{0} --> B{0} : x\n")]
    [InlineData("---\n", "graph\n")]
    public void ALongTextFullOfMistakes_IsAnsweredSoon(string header, string line) {
        var text = new System.Text.StringBuilder(header);
        for (int i = 0; text.Length < 50_000; i++)
            text.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, line, i);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(text.ToString());
        Assert.NotEmpty(document.GetDiagnostics());
        var clock = System.Diagnostics.Stopwatch.StartNew();
        IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
        output.WriteLine($"{header.Trim()} {line.Trim()}: {fixes.Count} fixes, {clock.ElapsedMilliseconds} ms");
        Assert.NotEmpty(fixes);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"{clock.Elapsed}");
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B")]
    [InlineData("nothing like it\nA --> B")]
    [InlineData("")]
    public void None(string source) {
        using var context = new MermaidParserContext();
        Assert.Empty(MermaidDiagram.GetFixes(context.ParseReused(source)));
    }

    [Fact]
    public void AFixIsForOneTextOnly() {
        const string source = "flowchart LR\nA -> B";
        using var context = new MermaidParserContext();
        DiagnosticFix fix = Assert.Single(MermaidDiagram.GetFixes(context.ParseReused(source)));
        string mended = fix.Apply(source);
        Assert.Throws<ArgumentException>(() => fix.Apply(mended));
    }

    /// <summary>Every example of the guide, broken in many ways: whatever is offered takes the mistake away and brings no other.</summary>
    [Fact]
    public void Rules_HoldForBrokenExamples() {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n");
        using MermaidParserContext context = new(), again = new();
        int broken = 0, mended = 0;
        foreach (string part in text.Split("```mermaid\n").Skip(1)) {
            string source = part[..part.IndexOf("\n```", StringComparison.Ordinal)];
            if (source.Length > 3000)
                continue;
            foreach (string wrong in Break(source)) {
                MermaidDocument document = context.ParseReused(wrong);
                Diagnostic[] before = [.. document.GetDiagnostics().Where(d => d.Severity != DiagnosticSeverity.Info)];
                if (before.Length == 0)
                    continue;
                broken++;
                IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
                mended += fixes.Count > 0 ? 1 : 0;
                foreach (DiagnosticFix fix in fixes) {
                    string got = fix.Apply(wrong);
                    int count = again.ParseReused(got).GetDiagnostics().Count(d => d.Severity != DiagnosticSeverity.Info);
                    Assert.True(count < before.Length, $"{fix.Title}\n{fix.Diagnostic}\n{wrong}\n=>\n{got}");
                }
            }
        }
        Assert.True(broken > 60 && mended * 3 > broken, $"{mended} of {broken} mended");
    }

    private static IEnumerable<string> Break(string source) {
        foreach (string piece in (string[])["\nend", "\n}", "]", ")", "\"", "-->", "->>"]) {
            int at = source.LastIndexOf(piece, StringComparison.Ordinal);
            if (at < 0)
                continue;
            yield return source.Remove(at, piece.Length);
            yield return source.Insert(at, piece);
        }
        int word = source.IndexOf('\n') + 3;
        if (word > 3 && word < source.Length - 1)
            yield return source.Remove(word, 1);
    }
}
