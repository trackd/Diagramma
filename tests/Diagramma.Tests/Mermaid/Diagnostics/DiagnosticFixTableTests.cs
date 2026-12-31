using Diagramma.Mermaid;
using Diagramma.Mermaid.Parsing;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>docs/internal/diagnostic-fixes.md says of every code whether <see cref="MermaidDiagram.GetFixes"/> has a fix, and shows one.</summary>
public sealed class DiagnosticFixTableTests {
    private sealed record Row(DiagnosticCode Code, string Name, string Fix, string What, string Example);

    private static readonly Row[] s_rows = [.. File.ReadLines(Path.Combine(SourceConventionTests.Root(), "docs", "internal", "diagnostic-fixes.md"))
        .Where(line => line.Length > 2 && char.IsAsciiDigit(line[2]))
        .Select(line => line.Replace("\\|", "\u0001", StringComparison.Ordinal).Split('|'))
        .Select(cells => cells.Select(cell => cell.Trim().Replace('\u0001', '|')).ToArray())
        .Select(cells => new Row((DiagnosticCode)ushort.Parse(cells[1], System.Globalization.CultureInfo.InvariantCulture), cells[2], cells[3], cells[4],
            cells[5].Trim('`').Replace("\\n", "\n", StringComparison.Ordinal).Replace("\\u0007", "\u0007", StringComparison.Ordinal)))];

    public static TheoryData<string> Fixed => [.. s_rows.Where(row => row.Fix != "none").Select(row => row.Name)];

    [Fact]
    public void EveryCode_HasItsRow() {
        Assert.Equal(Enum.GetValues<DiagnosticCode>().Where(code => code != DiagnosticCode.None).Order(), s_rows.Select(row => row.Code).Order());
        Assert.All(s_rows, row => {
            Assert.Equal(row.Code.ToString(), row.Name);
            Assert.Contains(row.Fix, (string[])["one", "several", "none"]);
            Assert.NotEmpty(row.What);
            Assert.Equal(row.Fix != "none", FixFinder.Knows(row.Code));
        });
    }

    [Theory, MemberData(nameof(Fixed))]
    public void TheExample_GivesTheFix(string name) {
        Row row = s_rows.Single(row => row.Name == name);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(row.Example);
        if (row.Code is DiagnosticCode.LayoutUnknown or DiagnosticCode.CurveUnknown)
            Assert.NotNull(MermaidDiagram.Arrange(document));
        DiagnosticFix[] fixes = [.. MermaidDiagram.GetFixes(document).Where(fix => fix.Diagnostic.Code == row.Code)];
        Assert.True(fixes.Length > 0, string.Join("; ", document.GetDiagnostics()));
        Assert.Equal(row.What, fixes[0].Title);
        Assert.Equal(row.Fix == "several", fixes.Length > 1);
    }
}
