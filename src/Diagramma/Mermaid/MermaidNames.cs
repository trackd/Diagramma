using Diagramma.Layout;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid;

/// <summary>
/// The names that Mermaid sources are written with, for an editor to offer: the same ones that the parsers read and that
/// <see cref="MermaidDiagram.GetFixes"/> corrects to.
/// </summary>
public static class MermaidNames {
    private static class Built {
        internal static readonly IReadOnlyList<string> Headers = Array.AsReadOnly(AllHeaders()), Icons = Array.AsReadOnly(Parsing.Icons.Names);
    }

    /// <summary>The words that start a diagram, of every type: <c>flowchart</c>, <c>sequenceDiagram</c>, …</summary>
    public static IReadOnlyList<string> Headers => Built.Headers;

    /// <summary>The icons that a drawing has a sign for without an icon font: <c>fa-book</c>, …</summary>
    public static IReadOnlyList<string> Icons => Built.Icons;

    /// <summary>The words that a line of a type may start with. <c>accTitle</c> and <c>accDescr</c>, which all have, are left out.</summary>
    /// <param name="type">The type.</param>
    public static IReadOnlyList<string> GetKeywords(DiagramType type) => Parser(type)?.Keywords ?? [];

    /// <summary>What <c>@{ … }</c> behind an element of a type may set: <c>shape</c>, <c>icon</c>, … None for a type without it.</summary>
    /// <param name="type">The type.</param>
    public static IReadOnlyList<string> GetProperties(DiagramType type) => Parser(type)?.Properties ?? [];

    /// <summary>
    /// The words that may follow a header, a keyword or a property, where they are a fixed few: the directions for <c>direction</c>, the shapes
    /// for <c>shape</c>. None where anything may follow.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="word">The header, keyword or property.</param>
    public static IReadOnlyList<string> GetValues(DiagramType type, string word) {
        ArgumentNullException.ThrowIfNull(word);
        if (Parser(type) is { } parser) {
            foreach ((string known, string[] values) in parser.Values) {
                if (word.Equals(known, StringComparison.OrdinalIgnoreCase))
                    return values;
            }
        }
        return [];
    }

    /// <summary>
    /// The settings that a diagram of a type can have in its own <c>config:</c>: those of every type first, and then its own. Settings that Mermaid 13
    /// ignores, and those that only a host sets, are left out. The <c>themeVariables</c> have the names of <see cref="DiagramTheme.VariableNames"/>.
    /// </summary>
    /// <param name="type">The type; null for the settings of all.</param>
    public static IReadOnlyList<MermaidSetting> GetSettings(DiagramType? type) {
        var settings = new List<MermaidSetting>();
        foreach (ConfigKeySchema.Entry entry in ConfigKeySchema.Branch(ConfigKeySchema.Root)) {
            if (entry.Kind != ConfigKeyKind.Branch && !ConfigKeySchema.IsSecure(entry.Key))
                Add(entry, entry.Key);
        }
        foreach (ConfigKeySchema.Entry entry in ConfigKeySchema.Branch(ConfigKeySchema.Root)) {
            if (entry.Kind == ConfigKeyKind.Branch && (type is not { } own || Has(own, entry.Key)))
                Add(entry, entry.Key);
        }
        return settings;

        void Add(in ConfigKeySchema.Entry entry, string path) {
            if (entry.Kind == ConfigKeyKind.Branch) {
                foreach (ConfigKeySchema.Entry inner in ConfigKeySchema.Branch(entry.Index))
                    Add(inner, $"{path}.{inner.Key}");
            }
            else if (entry.Kind == ConfigKeyKind.Open)
                settings.Add(new(path, MermaidSettingType.List, [], double.NegativeInfinity, double.PositiveInfinity, null));
            else if (entry.Kind == ConfigKeyKind.Leaf && ConfigKeySchema.Rule(entry) is { IsRead: true } rule) {
                string[] values = rule.Choices.Length > 0 ? rule.Choices : entry.Key switch {
                    "layout" => type is null or DiagramType.Mindmap ? LayoutEngines.Names : Array.FindAll(LayoutEngines.Names, static name => name != "tree"),
                    "curve" => ThemeReader.CurveNames,
                    _ => [],
                };
                settings.Add(new(path, rule.Type, values, rule.Min, rule.Max, entry.Default));
            }
        }
    }

    /// <summary>Whether a type reads a section of the settings: its own, and those of the text drawing and the layouts for all.</summary>
    private static bool Has(DiagramType type, string section) => section is "ascii" or "grid" or "tidyTree" || type switch {
        DiagramType.Entity => section is "er",
        DiagramType.Git => section is "gitGraph",
        DiagramType.Quadrant => section is "quadrantChart",
        DiagramType.Wardley => section is "wardley-beta",
        DiagramType.C4 => section is "c4" or "c4beta",
        DiagramType.Swimlane => section is "swimlane" or "flowchart",
        _ => section.Equals(type.ToString(), StringComparison.OrdinalIgnoreCase),
    };

    private static IDiagramParser? Parser(DiagramType type) {
        type = type == DiagramType.Swimlane ? DiagramType.Flowchart : type;
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers) {
            if (parser.Type == type)
                return parser;
        }
        return null;
    }

    private static string[] AllHeaders() {
        var words = new List<string>();
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers)
            words.AddRange(parser.Headers);
        return [.. words];
    }
}
