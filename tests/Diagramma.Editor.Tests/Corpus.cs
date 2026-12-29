using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Tests;

/// <summary>The sources tests run over: the showcase, the comparison fixtures and the page's templates.</summary>
internal static class Corpus {
    public static readonly (string Name, string Type, string Source)[] All = Read();

    public static MermaidDocument Parse(string source) {
        // The document lives in the memory of its reader, so nothing disposes of that one.
#pragma warning disable CA2000
        return new MermaidParserContext().Parse(source);
#pragma warning restore CA2000
    }

    public static IEnumerable<(string Name, string Source)> Of(string type) {
        foreach ((string name, string its, string source) in All) {
            if (its == type)
                yield return (name, source);
        }
    }

    private static (string, string, string)[] Read() {
        string root = AppContext.BaseDirectory;
        var found = new List<(string, string, string)>();
        string[] showcase = File.ReadAllText(Path.Combine(root, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n").Split("```mermaid\n");
        for (int i = 1; i < showcase.Length; i++)
            Add("mermaid.md#" + i, showcase[i][..showcase[i].IndexOf("```", StringComparison.Ordinal)]);
        foreach (string folder in (string[])["Fixtures", "Templates"]) {
            string[] files = Directory.GetFiles(Path.Combine(root, folder), "*.mmd", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files)
                Add(Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText(file).ReplaceLineEndings("\n"));
        }
        return [.. found];

        void Add(string name, string source) => found.Add((name, DiagramTypes.Name(DiagramTypes.Diagram(Parse(source))), source));
    }
}
