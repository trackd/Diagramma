namespace Diagramma.Mermaid;

/// <summary>
/// The names that Mermaid sources are written with, for an editor to offer: the same ones that the parsers read and that
/// <see cref="MermaidDiagram.GetFixes"/> corrects to.
/// </summary>
/// <example><code>
/// foreach (string shape in MermaidNames.GetValues(DiagramType.Flowchart, "shape"))
///     Console.WriteLine(shape);
/// foreach (MermaidSetting setting in MermaidNames.GetSettings(DiagramType.PieChart))
///     Console.WriteLine(setting.Key);
/// </code></example>
public static class MermaidNames {
    private static class Built {
        internal static readonly IReadOnlyList<string> Headers = Array.AsReadOnly(AllHeaders()), Icons = Array.AsReadOnly(Parsing.Labels.Icons.Names);
    }

    /// <summary>The words that start a diagram, of every type: <c>flowchart</c>, <c>sequenceDiagram</c>, …</summary>
    public static IReadOnlyList<string> Headers => Built.Headers;

    /// <summary>The icons that a drawing has a sign for without an icon font: <c>fa-book</c>, …</summary>
    public static IReadOnlyList<string> Icons => Built.Icons;

    /// <summary>The words that a line of a type may start with. <c>accTitle</c> and <c>accDescr</c>, which all have, are left out.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The words.</returns>
    public static IReadOnlyList<string> GetKeywords(DiagramType type) => Parser(type)?.Keywords ?? [];

    /// <summary>What <c>@{ … }</c> behind an element of a type may set: <c>shape</c>, <c>icon</c>, … None for a type without it.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The names of the properties.</returns>
    public static IReadOnlyList<string> GetProperties(DiagramType type) => Parser(type)?.Properties ?? [];

    /// <summary>
    /// The words that may follow a header, a keyword or a property, where they are a fixed few: the directions for <c>direction</c>, the shapes
    /// for <c>shape</c>. None where anything may follow.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="word">The header, keyword or property.</param>
    /// <returns>The words; empty where anything may follow.</returns>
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
    /// or Diagramma ignores, and those that only a host sets, are left out. The <c>themeVariables</c> have the names of <see cref="DiagramTheme.VariableNames"/>.
    /// </summary>
    /// <param name="type">The type; null for the settings of all.</param>
    /// <returns>The settings, with their type, values and default.</returns>
    public static IReadOnlyList<MermaidSetting> GetSettings(DiagramType? type) => Settings(type, false);

    /// <summary>The settings of a type; with <paramref name="all"/> those as well that Mermaid reads and Diagramma does not.</summary>
    internal static List<MermaidSetting> Settings(DiagramType? type, bool all) {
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
            else if (entry.Kind == ConfigKeyKind.Open) {
                settings.Add(new(path, MermaidSettingType.List, [], double.NegativeInfinity, double.PositiveInfinity, null));
            }
            else if (entry.Kind == ConfigKeyKind.Leaf && ConfigKeySchema.Rule(entry) is { IsRead: true } rule && (all || IsUsed(type, path))) {
                string[] values = rule.Choices.Length > 0 ? rule.Choices : entry.Key switch {
                    "layout" when type == DiagramType.EventModeling => ["swimlane"],
                    "layout" => type is null or DiagramType.Mindmap ? LayoutEngines.Names : Array.FindAll(LayoutEngines.Names, static name => name != "tree"),
                    "curve" => ThemeReader.CurveNames,
                    "horizontalAlign" => ["left", "center", "right"],
                    "verticalAlign" => ["top", "center", "bottom"],
                    "orientation" => LayoutEngines.TidyTreeOrientations,
                    _ => [],
                };
                settings.Add(new(path, rule.Type == MermaidSettingType.Any && values.Length > 0 ? MermaidSettingType.Choice : rule.Type, values, rule.Min, rule.Max, Usual(entry, path)));
            }
        }

        // A section's own theme and layout are first those of the whole diagram.
        string? Usual(in ConfigKeySchema.Entry entry, string path) {
            return entry.Key is not ("theme" or "layout") ? entry.Default : path.Contains('.') ? null : entry.Key == "theme" ? entry.Default : type switch {
                DiagramType.Mindmap => "tree",
                DiagramType.Architecture => "compass",
                DiagramType.EventModeling => null,
                _ => entry.Default,
            };
        }
    }

    /// <summary>Whether a type reads a section of the settings: its own, and those of the text drawing and the layouts for all.</summary>
    private static bool Has(DiagramType type, string section) => section is "ascii" or "grid" or "tidyTree" || type switch {
        DiagramType.ClassDiagram => section is "class",
        DiagramType.StateDiagram => section is "state",
        DiagramType.EntityDiagram => section is "er",
        DiagramType.PieChart => section is "pie",
        DiagramType.Requirements => section is "requirement",
        DiagramType.GitGraph => section is "gitGraph",
        DiagramType.Quadrant => section is "quadrantChart",
        DiagramType.Wardley => section is "wardley-beta",
        DiagramType.C4 => section is "c4" or "c4beta",
        DiagramType.Swimlane => section is "swimlane" or "flowchart",
        _ => section.Equals(type.ToString(), StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>
    /// Whether a drawing of ours can change with a setting that Mermaid reads. <c>MermaidSettingsTests</c> draws with every setting of
    /// every type, and fails for one that stands here and has an effect as well as for one without that is missing.
    /// </summary>
    private static bool IsUsed(DiagramType? type, ReadOnlySpan<char> path) {
        if (path is "darkMode" or "deterministicIds" or "deterministicIDSeed" or "flowchart.useWidth" or "flowchart.stepDuration" or "er.useWidth"
            or "sequence.useWidth" or "sequence.forceMenus" or "swimlane.useWidth" or "swimlane.markdownAlwaysOn" or "swimlane.optimizeRanksByCrossings"
            or "eventmodeling.layout" or "eventmodeling.markdownAlwaysOn" or "gitGraph.markdownAlwaysOn" or "xyChart.yAxis.labelRotation" or "grid.titleGap") {
            return false;
        }

        if (type is not { } own)
            return true;
        bool isFlowchart = own is DiagramType.Flowchart or DiagramType.Swimlane;
        bool isGraph = isFlowchart || own is DiagramType.Agentflow or DiagramType.ClassDiagram or DiagramType.StateDiagram;
        bool hasLayout = isGraph || own is DiagramType.EntityDiagram or DiagramType.Requirements or DiagramType.UseCase or DiagramType.Architecture or DiagramType.Json or DiagramType.Mindmap;
        return path switch {
            "flowchart.inheritDir" => own != DiagramType.Swimlane,
            "layout" => hasLayout || own == DiagramType.EventModeling,
            "curve" => isGraph || own is DiagramType.Requirements or DiagramType.UseCase or DiagramType.EventModeling,
            "lineHops" => isGraph || own is DiagramType.EntityDiagram or DiagramType.Requirements,
            "groupTitlePosition" => isGraph || own == DiagramType.EntityDiagram,
            "wrap" => own is DiagramType.Sequence or DiagramType.C4,
            "fontSize" => own == DiagramType.Sequence,
            "markdownAutoWrap" => isFlowchart,
            "markdownAlwaysOn" => own is not (DiagramType.EventModeling or DiagramType.GitGraph or DiagramType.Info or DiagramType.Json),
            "ascii.charset" => own != DiagramType.Info,
            "ascii.padding" => (hasLayout && own != DiagramType.StateDiagram) || own is DiagramType.C4 or DiagramType.EventModeling or DiagramType.TreeView,
            "ascii.maxWidth" => own is not (DiagramType.Architecture or DiagramType.EventModeling or DiagramType.GitGraph or DiagramType.Info or DiagramType.Ishikawa
                or DiagramType.Railroad or DiagramType.TreeView or DiagramType.Venn),
            "grid.curve" or "grid.edgeCornerRadius" => hasLayout && own is not (DiagramType.Architecture or DiagramType.Json),
            _ => (!path.StartsWith("grid.") && !path.StartsWith("tidyTree.") && !path.EndsWith(".layout")) || hasLayout,
        };
    }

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
