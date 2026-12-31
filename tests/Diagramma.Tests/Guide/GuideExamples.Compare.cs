using Diagramma.Mermaid;
using Diagramma.Mermaid.Comparison;

namespace Diagramma.Tests.Guide;

public sealed partial class GuideExamples {
    [Fact]
    public void CompareTwoVersions() {
        // example: CompareTwoVersions
        string before = """
            flowchart LR
            cart[Cart] --> pay[Pay]
            pay --> post[Send by post]
            """;
        string after = """
            flowchart LR
            cart[Cart] --> pay[Pay by card]
            pay --> mail[Send a mail]
            """;

        DiagramComparison changes = MermaidDiagram.Compare(before, after);
        File.WriteAllText("changes.svg", changes.ToSvg());
        foreach (DiagramChange change in changes.Changes)
            Console.WriteLine($"{change.Kind} {change.Part} {change.Name}");
        // end
        OnPage("compare.md");
        Assert.Equal(GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "images", "changes.svg")).TrimEnd(), File.Texts["changes.svg"].TrimEnd());
    }

    [Fact]
    public void CompareMembers() {
        // example: CompareMembers
        string before = "classDiagram\nclass Order {\n+int id\n+int total\n}";
        string after = "classDiagram\nclass Order {\n+int id\n+decimal total\n+pay()\n}";

        foreach (DiagramChange change in MermaidDiagram.Compare(before, after).Changes)
            Console.WriteLine($"{change.Kind} {change.Part} {change.Name}");
        // end
        OnPage("compare.md");
    }

    [Fact]
    public void AskForRemovedParts() {
        // example: AskForRemovedParts
        DiagramComparison changes = MermaidDiagram.Compare("pie\n\"Dogs\" : 3\n\"Fish\" : 1", "pie\n\"Dogs\" : 4");
        File.WriteAllBytes("changes.png", changes.ToPng());
        if (!changes.ShowsRemovedParts) {
            foreach (DiagramChange change in changes.Changes.Where(change => change.Kind == DiagramChangeKind.Removed))
                Console.WriteLine($"Not in the picture: {change.Name}");
        }
        // end
        OnPage("compare.md");
    }

    [Fact]
    public void TheTableOfCompare_IsWhatIsDone() {
        string page = GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "compare.md"));
        string[] rows = [.. page[page.IndexOf("| Types |", StringComparison.Ordinal)..].Split('\n').Skip(2).Take(3).Select(static row => row.Split('|')[1].Replace("C4", "`C4Context`", StringComparison.Ordinal))];
        var seen = new HashSet<DiagramType>();
        using var context = new MermaidParserContext();
        for (int i = 0; i < rows.Length; i++) {
            foreach (string word in rows[i].Split(',', StringSplitOptions.TrimEntries).Select(static word => word.Trim('`'))) {
                DiagramType type = context.ParseReused(word + "-beta\n").Type ?? context.ParseReused(word + "\n").Type ?? throw new InvalidOperationException(word);
                seen.Add(type);
                Assert.True((i < 2, i < 1) == (UnionSource.CanSign(type), UnionSource.CanPutBack(type)), word);
            }
        }
        Assert.Equal([DiagramType.Info], Enum.GetValues<DiagramType>().Where(type => !seen.Contains(type)));
    }
}
