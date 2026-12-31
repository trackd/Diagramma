using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Diagramma.Tests.Guide;

/// <summary>The pages in docs/guide: every C# block is an example that <see cref="GuideExamples"/> runs, and every link leads somewhere.</summary>
public sealed partial class GuidePageTests {
    internal static string Folder { get; } = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "..", "docs", "guide");

    private static string Here([CallerFilePath] string path = "") => path;

    /// <summary>A fenced block with its language, and the text block right after it, if any.</summary>
    [GeneratedRegex(@"^```(?<language>\w*)\n(?<code>.*?)^```\n(?:\n(?:[^`#]+?\n\n)?```text\n(?<output>.*?)^```\n)?", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex(@"^(?<indent> +)// example: (?<name>\w+)\n(?<code>.*?)^ +// end\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Example();

    /// <summary>The <c>using</c> lines at the top of a block; the examples' file has them all.</summary>
    [GeneratedRegex(@"\A(?:using [\w.]+;\n)+\n?")]
    private static partial Regex Usings();

    [GeneratedRegex(@"\]\((?<target>[^)#\s]+)(?:#[^)]*)?\)")]
    private static partial Regex Link();

    /// <summary>A block that a page shows as it is. Links in it are examples.</summary>
    [GeneratedRegex(@"^(?<fence>`{3,})[^\n]*\n.*?^\k<fence>\n", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Sample();

    public static TheoryData<string> Pages() => [.. Directory.GetFiles(Folder, "*.md").Select(static path => Path.GetFileName(path))];

    internal static string Page(string name) => Read(Path.Combine(Folder, name));

    private static string Code(Match block) => Usings().Replace(block.Groups["code"].Value, "");

    internal static string Read(string path) => File.ReadAllText(path).ReplaceLineEndings("\n");

    /// <summary>The examples' code by name, without the indent of the test around it.</summary>
    internal static Dictionary<string, string> Examples() => Directory.GetFiles(Path.GetDirectoryName(Here())!, "GuideExamples*.cs")
        .SelectMany(static path => Example().Matches(Read(path)))
        .ToDictionary(static match => match.Groups["name"].Value, static match => string.Join('\n', match.Groups["code"].Value.Split('\n').Select(line => line.Length == 0 ? line : line[match.Groups["indent"].Length..])));

    /// <summary>The example is on the page, and the output that the page shows after it, if any, is what it wrote.</summary>
    internal static void Matches(string page, string example, string output) {
        string code = Examples()[example];
        Match? block = Block().Matches(Read(Path.Combine(Folder, page))).FirstOrDefault(match => Code(match) == code);
        Assert.True(block is not null, $"{example} is not on {page} as it is in GuideExamples.cs:\n{code}");
        Assert.Equal(Lines(block.Groups["output"].Value), Lines(output));

        // Editors cut the blanks at a line's end, so they don't count.
        static string Lines(string text) {
            return string.Join('\n', text.TrimEnd().Split('\n').Select(static line => line.TrimEnd()));
        }
    }

    /// <summary>The page shows this drawing, without the code for it.</summary>
    internal static void Shows(string page, string drawing) => Assert.Contains("```text\n" + drawing.TrimEnd() + "\n```\n", Read(Path.Combine(Folder, page)));

    [Theory]
    [MemberData(nameof(Pages))]
    public void EveryBlockOfCode_IsRunByATest(string page) {
        Dictionary<string, string> examples = Examples();
        foreach (Match block in Block().Matches(Read(Path.Combine(Folder, page)))) {
            if (block.Groups["language"].Value == "csharp")
                Assert.True(examples.ContainsValue(Code(block)), $"No example of GuideExamples.cs is this block of {page}:\n{Code(block)}");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void EveryLink_LeadsToAFile(string page) {
        foreach (Match link in Link().Matches(Sample().Replace(Read(Path.Combine(Folder, page)), ""))) {
            string target = link.Groups["target"].Value;
            Assert.True(target.StartsWith("https://", StringComparison.Ordinal) || File.Exists(Path.Combine(Folder, target)), $"{page}: {target}");
        }
    }
}
