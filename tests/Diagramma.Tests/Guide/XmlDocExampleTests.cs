using System.Xml.Linq;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Guide;

/// <summary>
/// The examples in the XML docs, which an editor shows beside a call: each is an example that a test runs, and every call that users start from has one.
/// It reads the XML files beside the test's own assembly, so the test project of each package runs it for its package.
/// </summary>
public sealed class XmlDocExampleTests {
    /// <summary>What users start from, by assembly: the beginning of the name in the XML, which fits one member.</summary>
    private static readonly Dictionary<string, string[]> EntryPoints = new() {
        ["Diagramma"] = [
            "T:Diagramma.Mermaid.MermaidDiagram",
            "M:Diagramma.Mermaid.MermaidDiagram.ToSvg(", "M:Diagramma.Mermaid.MermaidDiagram.WriteSvg(",
            "M:Diagramma.Mermaid.MermaidDiagram.ToPng(", "M:Diagramma.Mermaid.MermaidDiagram.WritePng(",
            "M:Diagramma.Mermaid.MermaidDiagram.ToTerminal(", "M:Diagramma.Mermaid.MermaidDiagram.ToText(",
            "M:Diagramma.Mermaid.MermaidDiagram.Arrange(System.String,", "M:Diagramma.Mermaid.MermaidDiagram.Arrange(Diagramma.Mermaid.Syntax.MermaidDocument,",
            "M:Diagramma.Mermaid.MermaidDiagram.TryArrange(System.String,", "M:Diagramma.Mermaid.MermaidDiagram.TryArrange(Diagramma.Mermaid.Syntax.MermaidDocument,",
            "M:Diagramma.Mermaid.MermaidDiagram.ArrangeText(System.String,Diagramma.Layout.TextLayoutOptions,", "M:Diagramma.Mermaid.MermaidDiagram.ArrangeText(Diagramma.Mermaid.Syntax.MermaidDocument,",
            "M:Diagramma.Mermaid.MermaidDiagram.TryArrangeText(System.String,", "M:Diagramma.Mermaid.MermaidDiagram.TryArrangeText(Diagramma.Mermaid.Syntax.MermaidDocument,",
            "M:Diagramma.Mermaid.MermaidDiagram.Compare(", "M:Diagramma.Mermaid.MermaidDiagram.GetFixes(", "M:Diagramma.Mermaid.MermaidDiagram.TryReadSource(",
            "T:Diagramma.Mermaid.MermaidBuilder", "M:Diagramma.Mermaid.GitGraphBuilder.InBranch(",
            "T:Diagramma.Mermaid.MermaidSettings", "T:Diagramma.Mermaid.MermaidException", "T:Diagramma.Mermaid.MermaidNames",
            "T:Diagramma.Mermaid.MermaidParserContext", "T:Diagramma.Mermaid.Syntax.MermaidDocument", "T:Diagramma.Mermaid.Syntax.Diagnostic", "T:Diagramma.Mermaid.Syntax.DiagramType",
            "T:Diagramma.Layout.PixelLayoutOptions", "T:Diagramma.Layout.TextLayoutOptions", "T:Diagramma.Layout.DiagramTheme", "T:Diagramma.Layout.SecurityProfile",
            "T:Diagramma.Imaging.ImageRenderer", "T:Diagramma.Imaging.ImageOptions",
            "T:Diagramma.Charts.ChartModel", "M:Diagramma.Charts.ChartModel.Pie(", "M:Diagramma.Charts.ChartModel.Add(Diagramma.Charts.ChartKind,System.String,System.DateTimeOffset[],",
            "M:Diagramma.Charts.ChartModel.Arrange(Diagramma.Charts.ChartOptions)", "M:Diagramma.Charts.ChartModel.ToSvg(", "M:Diagramma.Charts.ChartModel.ToPng(",
            "M:Diagramma.Charts.ChartModel.ToTerminal(", "T:Diagramma.Charts.TimeSeries",
        ],
        ["Diagramma.Editor"] = [
            "T:Diagramma.Editor.DiagramEditor", "M:Diagramma.Editor.DiagramEditor.Read(", "M:Diagramma.Editor.DiagramEditor.Apply(",
            "M:Diagramma.Editor.DiagramEditor.GetFixes(", "M:Diagramma.Editor.DiagramEditor.Complete(", "M:Diagramma.Editor.DiagramEditor.AddSettings(",
            "M:Diagramma.Editor.DiagramEditor.WriteCSharp(",
        ],
        ["Diagramma.Markdig"] = ["M:Markdig.DiagrammaMarkdigExtensions.UseDiagramma(", "T:Diagramma.Markdig.DiagrammaMarkdownOptions"],
        ["Diagramma.Blazor"] = ["T:Diagramma.Blazor.Diagram"],
        ["Diagramma.AspNetCore"] = [
            "M:Diagramma.AspNetCore.DiagramResultExtensions.Diagram(Microsoft.AspNetCore.Http.IResultExtensions,System.String,",
            "M:Diagramma.AspNetCore.DiagramResultExtensions.Diagram(Microsoft.AspNetCore.Http.IResultExtensions,Diagramma.Mermaid.MermaidBuilder,",
        ],
        ["Diagramma.EntityFrameworkCore"] = [
            "M:Diagramma.EntityFrameworkCore.ModelDiagramExtensions.ToEntityDiagram(", "T:Diagramma.EntityFrameworkCore.ModelDiagramOptions",
        ],
    };

    /// <summary>The package that this test project is for; the library's own tests have the editor too.</summary>
    public static TheoryData<string> Packages() => typeof(XmlDocExampleTests).Assembly.GetName().Name is "Diagramma.Tests"
        ? ["Diagramma", "Diagramma.Editor"] : [typeof(XmlDocExampleTests).Assembly.GetName().Name![..^".Tests".Length]];

    /// <summary>What users start from in a package. Each builder that <see cref="MermaidDiagram"/> starts is an entry point, a new one too.</summary>
    internal static string[] Starts(string package) => package != "Diagramma" ? EntryPoints[package]
        : [.. EntryPoints[package], .. typeof(MermaidDiagram).GetMethods().Select(static method => method.ReturnType)
            .Where(static type => type.IsSubclassOf(typeof(MermaidBuilder))).Distinct().Select(static type => "T:" + type.FullName)];

    /// <summary>The members of a package's XML file, and their example.</summary>
    private static List<(string Name, string? Example)> Members(string package) =>
        [.. XDocument.Load(Path.Combine(AppContext.BaseDirectory, package + ".xml"), LoadOptions.PreserveWhitespace).Descendants("member")
            .Select(static member => (member.Attribute("name")!.Value, member.Element("example") is { } example ? Code(example) : null))];

    /// <summary>The code of an example, without the indent that the compiler puts before each line.</summary>
    private static string Code(XElement example) {
        string[] lines = Assert.Single(example.Elements("code")).Value.ReplaceLineEndings("\n").Trim('\n').TrimEnd().Split('\n');
        int indent = lines.Where(static line => line.Trim().Length > 0).Min(static line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line.Trim().Length == 0 ? "" : line[indent..])) + "\n";
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void EveryEntryPoint_HasAnExample(string package) {
        List<(string Name, string? Example)> members = Members(package);
        var problems = new List<string>();
        var seen = new Dictionary<string, string>();
        foreach (string start in Starts(package)) {
            var found = members.Where(member => start[^1] is '(' or ',' ? member.Name.StartsWith(start, StringComparison.Ordinal) : member.Name == start).ToList();
            if (found is not [(_, { } example)])
                problems.Add($"{start}: {(found.Count == 1 ? "no example" : $"{found.Count} members")}");
            else if (!seen.TryAdd(example, start))
                problems.Add($"{start}: the same example as {seen[example]}");
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void EveryExample_IsRunByATest(string package) {
        Dictionary<string, string> examples = GuidePageTests.Examples();
        // The Razor ones, which Diagramma.Blazor.Tests compiles and draws.
        foreach (string path in Directory.GetFiles(Path.Combine(GuidePageTests.Folder, "..", "..", "tests", "Diagramma.Blazor.Tests", "Examples"), "*.razor"))
            examples.Add(Path.GetFileName(path), GuidePageTests.Read(path));
        foreach ((string name, string? example) in Members(package)) {
            if (example is not null)
                Assert.True(examples.ContainsValue(example), $"No example of GuideExamples*.cs is the one of {name}:\n{example}");
        }
    }
}
