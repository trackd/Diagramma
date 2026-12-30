using System.Reflection;
using System.Text.RegularExpressions;
using Diagramma.Mermaid;
using Diagramma.Tools;

namespace Diagramma.Tests.Guide;

/// <summary>
/// The API reference that tools/reference makes for the website: every entry point is in it, every link leads to a heading, and nothing of the XML is left.
/// The test project of each package runs it for the library and its package.
/// </summary>
public sealed partial class ReferencePageTests {
    private static readonly Assembly[] Assemblies =
        [.. XmlDocExampleTests.Packages().Cast<object[]>().Select(static row => (string)row[0]).Append("Diagramma").Distinct().Select(Assembly.Load)];

    private static readonly ApiReference Reference = new(Assemblies);

    [GeneratedRegex(@"^```\w*\n.*?^```\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Fence();

    [GeneratedRegex(@"(?<!\\)(?<ticks>`+)(?!`).*?(?<!`)\k<ticks>(?!`)")]
    private static partial Regex Code();

    [GeneratedRegex(@"^#{1,6} (?<text>.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"(?<!\\)\]\((?<page>[^)#\s]*)(?:#(?<heading>[^)]*))?\)")]
    private static partial Regex Link();

    /// <summary>A tag, an entity or a name with the letter that the compiler puts before it. A &gt; that begins a line is a quote.</summary>
    [GeneratedRegex(@"(?<!\\)<|(?<!\\|^)>|^>(?! )|\bcref\b|&(?:lt|gt|amp|quot);|\b[TMPFE!]:\w", RegexOptions.Multiline)]
    private static partial Regex Xml();

    /// <summary>The ids of a page's headings: one that comes again gets a number.</summary>
    private static HashSet<string> Headings(string page) {
        var found = new HashSet<string>();
        foreach (Match heading in Heading().Matches(Fence().Replace(page, ""))) {
            string anchor = ApiReference.Anchor(heading.Groups["text"].Value.TrimEnd('\r'));
            for (int number = 1; !found.Add(number == 1 ? anchor : $"{anchor}-{number - 1}"); number++) { }
        }
        return found;
    }

    [Fact]
    public void EveryEntryPoint_HasAPage() {
        var problems = new List<string>();
        foreach (string start in Assemblies.SelectMany(static assembly => XmlDocExampleTests.Starts(assembly.GetName().Name!))) {
            string[] parts = start[2..].Split('(')[0].Split('.');
            string type = start[0] == 'T' ? parts[^1] : parts[^2];
            if (!Reference.Pages.TryGetValue(type.ToLowerInvariant() + ".md", out string? page) || !page.StartsWith($"# {type}\n", StringComparison.Ordinal))
                problems.Add($"{start}: no page");
            else if (start[0] == 'M' && !page.Contains($"\n### {parts[^1]}\n", StringComparison.Ordinal))
                problems.Add($"{start}: not on its page");
            else if (!Reference.Pages["index.md"].Contains($"]({type.ToLowerInvariant()}.md)", StringComparison.Ordinal))
                problems.Add($"{start}: not in the index");
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void EveryLink_LeadsToAHeading() {
        var headings = Reference.Pages.ToDictionary(static page => page.Key, static page => Headings(page.Value));
        var problems = new List<string>();
        foreach ((string name, string text) in Reference.Pages) {
            // The text of a link is code, and code can look like a link.
            foreach (Match link in Link().Matches(Code().Replace(Fence().Replace(text, ""), "code"))) {
                string page = link.Groups["page"].Value, heading = link.Groups["heading"].Value;
                if (page.StartsWith("https://", StringComparison.Ordinal))
                    continue;
                if (page.StartsWith("../", StringComparison.Ordinal)) {
                    // The guide's pages are a folder up.
                    if (!File.Exists(Path.Combine(GuidePageTests.Folder, page[3..])))
                        problems.Add($"{name}: {link.Value}");
                    continue;
                }
                if (!headings.TryGetValue(page.Length == 0 ? name : page, out HashSet<string>? there) || (heading.Length > 0 && !there.Contains(heading)))
                    problems.Add($"{name}: {link.Value}");
            }
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void EveryPage_IsMarkdownAlone() {
        var problems = new List<string>(Reference.Problems);
        foreach ((string name, string text) in Reference.Pages) {
            foreach (Match xml in Xml().Matches(Code().Replace(Fence().Replace(text, ""), "")))
                problems.Add($"{name}: {xml.Value}");
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void TheSameAssemblies_GiveTheSamePages() => Assert.Equal(Reference.Pages, new ApiReference(Assemblies.Reverse()).Pages);

    /// <summary>Signatures as C# writes them.</summary>
    [Theory]
    [InlineData("pixellayoutoptions.md", "public sealed record PixelLayoutOptions\n")]
    [InlineData("pixellayoutoptions.md", "public IDiagramIconResolver? IconResolver { get; init; }\n")]
    [InlineData("rgbacolor.md", "public RgbaColor(int Rgb, byte Alpha = 255)\n")]
    [InlineData("rgbacolor.md", "public static implicit operator RgbaColor(int")]
    [InlineData("mermaidbuilderextensions.md", "    where TBuilder : MermaidBuilder\n")]
    [InlineData("flowchartbuilder.md", "public sealed class FlowchartBuilder : MermaidBuilder\n")]
    [InlineData("flowchartbuilder.md", "Extension methods of [`MermaidBuilderExtensions`](mermaidbuilderextensions.md): ")]
    [InlineData("syntaxchildren-t-enumerator.md", "# SyntaxChildren\\<T\\>.Enumerator\n")]
    [InlineData("mermaidexception.md", "public sealed class MermaidException : Exception\n")]
    public void Page_Shows(string page, string text) => Assert.Contains(text, Reference.Pages[page]);

    /// <summary>What the compiler makes for a record is not in the docs.</summary>
    [Fact]
    public void Pages_LeaveOutWhatTheCompilerMakes() {
        Assert.DoesNotContain(Reference.Pages.Values, static page => page.Contains("### GetHashCode\n", StringComparison.Ordinal) || page.Contains("### Deconstruct\n", StringComparison.Ordinal)
            || page.Contains("Clone>$", StringComparison.Ordinal) || page.Contains("### Equals\n", StringComparison.Ordinal));
    }

    /// <summary>What is not published has no reference, and what is published has one. The command line is a program, without an API.</summary>
    [Fact]
    public void TheReference_IsOfThePublishedPackages() {
        string root = Path.Combine(GuidePageTests.Folder, "..", "..");
        string[] packed = [.. Packed().Matches(File.ReadAllText(Path.Combine(root, ".github", "workflows", "nuget.yml"))).Select(static match => match.Groups[1].Value)
            .Where(name => File.ReadAllText(Path.Combine(root, "src", name, name + ".csproj")).Contains("<GenerateDocumentationFile>true", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        string[] described = [.. Described().Matches(File.ReadAllText(Path.Combine(root, "tools", "reference", "MakeReference.cs"))).Select(static match => match.Groups[1].Value).Order(StringComparer.Ordinal)];
        Assert.Contains("Diagramma", packed);
        Assert.Equal(packed, described);
    }

    [GeneratedRegex(@"dotnet pack src/([\w.]+)")]
    private static partial Regex Packed();

    [GeneratedRegex(@"^#:project ../../src/([\w.]+)/", RegexOptions.Multiline)]
    private static partial Regex Described();

    /// <summary>The syntax trees too, in a group of their own and marked as experimental.</summary>
    [Fact]
    public void EveryPublicType_HasAPage() {
        Assert.Equal(Assemblies.Sum(static assembly => assembly.GetExportedTypes().Length) + 1, Reference.Pages.Count);
        string index = Reference.Pages["index.md"];
        int trees = index.IndexOf("\n## Syntax trees\n", StringComparison.Ordinal);
        foreach ((string name, string text) in Reference.Pages.Where(static page => page.Key != "index.md"))
            Assert.Equal(text.Contains("\n> Experimental (`DIAGRAMMA001`)", StringComparison.Ordinal), index.IndexOf($"]({name})", StringComparison.Ordinal) > trees);
    }
}
