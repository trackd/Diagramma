using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// Gives the configuration readers a diagram type's <see cref="DiagramProfile"/>. Implemented explicitly by the built-in
/// parsers, so <see cref="ThemeReader"/> needs no knowledge of the diagram types themselves.
/// </summary>
internal interface IConfiguredDiagram {
    /// <summary>The profile for this document; one of the type's static profiles, never a new one.</summary>
    DiagramProfile Profile(MermaidDocument document);
}

/// <summary>Diagram types whose configuration the shared readers treat in their own way.</summary>
internal enum DiagramFamily : byte {
    None, Agentflow, Architecture, Cartesian, C4Beta, Class, Entity, EventModeling, Flowchart, Journey, Json, Mindmap, Sankey, Sequence,
    State, TreeView, Venn, ZenUml,
}

/// <summary>Reads the xychart visibility settings from scanned configuration values.</summary>
internal delegate ThemeReader.CartesianVisibilityValues VisibilityReader(MermaidDocument document, ReadOnlySpan<Setting> values);

/// <summary>
/// What the shared configuration readers need to know about one diagram type: the configuration sections it reads, its
/// edge label variables, its markdown switch and the hooks into its own readers. Instances are static, one per type
/// (or variant), so asking for one allocates nothing.
/// </summary>
internal sealed class DiagramProfile {
    /// <summary>The profile of a type with no configuration of its own.</summary>
    internal static readonly DiagramProfile None = new();

    private readonly string? _initSection;

    internal DiagramFamily Family { get; init; }

    /// <summary>The section whose <c>theme</c> overrides the shared one (<c>flowchart</c>, <c>state</c>, …).</summary>
    internal string? ThemeSection { get; init; }

    /// <summary>
    /// The second section of a chained type whose <c>theme</c> counts after the <see cref="ThemeSection"/>'s (<c>swimlane</c>
    /// then <c>flowchart</c>, <c>c4beta</c> then <c>c4</c>; Mermaid 13's <c>resolveAppearance</c> in core/src/config/resolve.ts).
    /// </summary>
    internal string? ThemeChainSection { get; init; }

    /// <summary>The section that holds the type's <c>useMaxWidth</c>.</summary>
    internal string? SvgSection { get; init; }

    /// <summary>The section an init directive's <c>config</c> key moves to; the <see cref="SvgSection"/> unless set.</summary>
    internal string? InitSection { get => _initSection ?? SvgSection; init => _initSection = value; }

    /// <summary>The theme variables for edge label text and background, ahead of the shared ones.</summary>
    internal (string Color, string Background)? EdgeLabels { get; init; }

    /// <summary>The type's own <c>markdownAlwaysOn</c> setting, ahead of the root one.</summary>
    internal ConfigurationNumbers.Key MarkdownScope { get; init; }

    /// <summary>The section whose <c>markdownAlwaysOn</c> counts when <see cref="MarkdownScope"/> names none and it is not <see cref="InitSection"/>.</summary>
    internal string? MarkdownSection { get; init; }

    /// <summary>The type's own <c>useMaxWidth</c> reader, used instead of the <see cref="SvgSection"/> lookup.</summary>
    internal Func<MermaidDocument, bool?>? UseMaxWidth { get; init; }

    /// <summary>A theme variable of the type's own that a <c>null</c> value leaves unset rather than ignored.</summary>
    internal Func<string, bool>? ThemeOption { get; init; }

    /// <summary>The xychart visibility reader the configuration scan caches.</summary>
    internal VisibilityReader? Visibility { get; init; }

    /// <summary>The profile of <paramref name="document"/>'s diagram type.</summary>
    internal static DiagramProfile Of(MermaidDocument document) =>
        document.Parser is IConfiguredDiagram configured ? configured.Profile(document) : None;
}
