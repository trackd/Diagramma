using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary><see cref="MermaidDiagram.GetFixes"/>: the likely correction of each kind of mistake, and the rules that every one keeps.</summary>
public sealed class DiagnosticFixTests {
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
    public void FirstFix(string source, string title, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        string wrong = string.Join("; ", document.GetDiagnostics());
        IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
        Assert.True(fixes.Count > 0, $"No fix: {wrong}");
        Assert.Equal((title, expected), (fixes[0].Title, fixes[0].Apply(source)));
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B")]
    [InlineData("nothing like it\nA --> B")]
    [InlineData("")]
    public void None(string source) {
        using var context = new MermaidParserContext();
        Assert.Empty(MermaidDiagram.GetFixes(context.Parse(source)));
    }

    [Fact]
    public void AFixIsForOneTextOnly() {
        const string source = "flowchart LR\nA -> B";
        using var context = new MermaidParserContext();
        DiagnosticFix fix = Assert.Single(MermaidDiagram.GetFixes(context.Parse(source)));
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
                MermaidDocument document = context.Parse(wrong);
                Diagnostic[] before = [.. document.GetDiagnostics().Where(d => d.Severity != DiagnosticSeverity.Info)];
                if (before.Length == 0)
                    continue;
                broken++;
                IReadOnlyList<DiagnosticFix> fixes = MermaidDiagram.GetFixes(document);
                mended += fixes.Count > 0 ? 1 : 0;
                foreach (DiagnosticFix fix in fixes) {
                    string got = fix.Apply(wrong);
                    int count = again.Parse(got).GetDiagnostics().Count(d => d.Severity != DiagnosticSeverity.Info);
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
