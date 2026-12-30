using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// The configuration of an embedded diagram: its host's, over which its own may set diagram sections only. Theme, font and all else
/// is the host's, as in Mermaid 13.
/// </summary>
internal static partial class ThemeReader {
    /// <summary>One configuration of a document with embedded diagrams: its front matter's or an applied <c>init</c> directive's.</summary>
    private readonly record struct SharedSource(SourceSpan Span, bool FrontMatter);

    /// <summary>The root keys that Mermaid's schema gives the settings of a diagram type.</summary>
    private static readonly HashSet<string> s_sections = new(StringComparer.Ordinal) {
        "flowchart", "swimlane", "agentflow", "sequence", "gantt", "journey", "timeline", "class", "state", "er", "pie", "quadrantChart",
        "xyChart", "requirement", "architecture", "mindmap", "ishikawa", "treemap", "kanban", "gitGraph", "c4", "c4beta", "sankey",
        "packet", "block", "eventmodeling", "treeView", "radar", "usecase", "venn", "wardley-beta", "cynefin", "railroad", "json", "zenuml",
    };

    private static bool IsSection(string key) => s_sections.Contains(key);

    /// <summary>Records what configures <paramref name="document"/>, once, for the diagrams embedded in it.</summary>
    internal static void ShareConfiguration(MermaidDocument document) {
        SideTable<SharedSource> sources = document.Table<SharedSource>();
        int length = document.Host?.SharedConfiguration ?? 0;
        if (document.TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("config", out FrontMatterEntry config)) {
            sources.Items.Add(new(config.ValueSpan, true));
            length += config.ValueSpan.Length + 1;
        }
        foreach (Directive directive in document.Descendants<Directive>()) {
            if (directive.Kind != DirectiveKind.Init || !directive.IsApplied)
                continue;
            sources.Items.Add(new(directive.ArgumentsSpan, false));
            length += directive.ArgumentsSpan.Length + 1;
        }
        document.SharedConfiguration = length;
    }

    /// <summary>
    /// Reads what configures the hosts of <paramref name="document"/>, the outermost first. The spans kept are those of
    /// <see cref="MermaidDocument.HostSpan"/>, <paramref name="shift"/> characters further on.
    /// </summary>
    private static void Inherit(MermaidDocument document, int shift, Found found, Span<Setting> numbers) {
        if (document.Host is not { SharedConfiguration: > 0 } host) {
            found.Embedded = true;
            return;
        }
        shift += document.SourceText.Length + 1;
        if (host.Host is not null)
            Inherit(host, shift, found, numbers);
        else
            found.HostSection = ThemeSection(host) ?? string.Empty;
        foreach (SharedSource source in host.Table<SharedSource>().Items.Span) {
            SourceSpan before = found.Span;
            found.Span = new(source.Span.Start + shift, source.Span.Length);
            found.InitSection = source.FrontMatter ? null : InitSection(host);
            ReadOnlySpan<char> text = host.Text(source.Span);
            if (source.FrontMatter && !text.TrimStart().StartsWith('{'))
                Yaml(text, found, numbers);
            else if (!Json(text, found, source.FrontMatter, numbers) && !source.FrontMatter)
                found.Span = before;
        }
        found.InitSection = null;
        found.HostSection = null;
        found.Embedded = true;
    }

    private static void DroppedWarning(MermaidDocument document, Found found, List<string> dropped) {
        // A host that is embedded itself has reported its own.
        if (found.DroppedSpan.Start > document.SourceText.Length)
            return;
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Code == DiagnosticCode.EmbeddedConfigurationIgnored)
                return;
        document.Report(DiagnosticSeverity.Warning, found.DroppedSpan, DiagnosticCode.EmbeddedConfigurationIgnored,
            $"An embedded diagram can set only diagram sections (such as `sequence`), not `{string.Join("`, `", dropped)}`: the rest, theme and font included, comes from its host.", default);
    }

    /// <summary>
    /// Whether the frame of an embedded diagram takes the panel's color (Mermaid 13's <c>flowchartEmbedFrameBkg</c> and
    /// <c>stateEmbedFrameBkg</c>, set by its <c>default</c> and <c>dark</c> themes); otherwise it has its host node's fill.
    /// </summary>
    internal static bool FillsEmbeddedFrames(MermaidDocument document, in LayoutSettings options) =>
        options.Theme is { Tokens.Family: not ThemeFamily.Classic } && (!options.ReadsSourceTheme || Read(document).Theme is null or "default" or "dark");
}
