using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>
/// Mermaid 13's config warnings from diagram text: <c>CONFIG_UNKNOWN_KEY</c>, <c>CONFIG_REMOVED_KEY</c>, <c>CONFIG_SECURE_KEY</c>,
/// <c>LOOK_REMOVED</c>, <c>CONFIG_UNSAFE_VALUE</c>, <c>THEME_VARIABLE_DROPPED</c> and architecture's
/// <c>ARCHITECTURE_SETTINGS_IGNORED</c>, in front matter and in <c>init</c> directives, compared with what Mermaid 13 gives
/// (Fixtures/Conformance/mermaid13-config-key-warnings.json, recorded by tools/mermaid-comparison/config-key-warnings.mjs).
/// </summary>
public sealed class ConfigKeyWarningTests {
    private static readonly DiagnosticCode[] s_codes = [DiagnosticCode.ConfigUnknownKey, DiagnosticCode.ConfigRemovedKey, DiagnosticCode.ConfigSecureKey, DiagnosticCode.LookRemoved,
        DiagnosticCode.ConfigUnsafeValue, DiagnosticCode.ThemeVariableDropped, DiagnosticCode.ArchitectureSettingsIgnored];

    private static Diagnostic[] Warnings(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        return [.. document.Diagnostics.ToArray().Where(item => s_codes.Contains(item.Code))];
    }

    private static string Code(DiagnosticCode code) => code switch {
        DiagnosticCode.ConfigUnknownKey => "CONFIG_UNKNOWN_KEY",
        DiagnosticCode.ConfigRemovedKey => "CONFIG_REMOVED_KEY",
        DiagnosticCode.ConfigSecureKey => "CONFIG_SECURE_KEY",
        DiagnosticCode.ConfigUnsafeValue => "CONFIG_UNSAFE_VALUE",
        DiagnosticCode.ThemeVariableDropped => "THEME_VARIABLE_DROPPED",
        DiagnosticCode.ArchitectureSettingsIgnored => "ARCHITECTURE_SETTINGS_IGNORED",
        _ => "LOOK_REMOVED",
    };

    public static TheoryData<string> Cases() {
        var data = new TheoryData<string>();
        using JsonDocument fixture = Fixture();
        foreach (JsonElement item in fixture.RootElement.GetProperty("cases").EnumerateArray())
            data.Add(item.GetProperty("id").GetString()!);
        return data;
    }

    private static JsonDocument Fixture() => JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-config-key-warnings.json")));

    /// <summary>
    /// The same codes and messages, in the same order, as Mermaid 13 gives: the probes, and every case of the two conformance corpora that
    /// sets config, so the docs warn only where Mermaid warns too. The grid and tidy-tree engines are built in as if registered, so their
    /// <c>grid</c> and <c>tidyTree</c> sections are known, where Mermaid's bare bundle calls them unknown (deliberate-differences.json).
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Warnings_MatchMermaid13(string id) {
        using JsonDocument fixture = Fixture();
        JsonElement item = fixture.RootElement.GetProperty("cases").EnumerateArray().First(entry => entry.GetProperty("id").GetString() == id);
        string source = item.GetProperty("source").GetString()!;
        string[] expected = [.. item.GetProperty("warnings").EnumerateArray()
            .Where(warning => warning.GetProperty("path").GetString() is not ("grid" or "tidyTree"))
            .Select(warning => $"{warning.GetProperty("code").GetString()}: {NoPlugin(warning.GetProperty("message").GetString()!)}")];
        string[] actual = [.. Warnings(source).Select(warning => $"{Code(warning.Code)}: {warning.Message}")];
        Assert.Equal(expected, actual);
    }

    /// <summary>Mermaid's message without the plugin it says to register, which nobody can do here (deliberate-differences.json).</summary>
    private static string NoPlugin(string message) {
        const string HtmlLabels = "htmlLabels\" was removed in 13.0.0 and has no effect.";
        int html = message.IndexOf(HtmlLabels, StringComparison.Ordinal);
        return html >= 0 ? message[..(html + HtmlLabels.Length)] + " Labels are always drawn as text; HTML in them is not drawn."
            : message.Replace("For handDrawn, register @mermaid-js/plugin-hand-drawn.", "Diagramma has no hand-drawn look.")
                .Replace("For HTML labels, register @mermaid-js/plugin-html-labels.", "Labels are always drawn as text; HTML in them is not drawn.");
    }

    /// <summary>No message sends the reader to a package or plugin of Mermaid's, which has no use here.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  htmlLabels: true\n---\nflowchart LR\n  a --> b", DiagnosticCode.ConfigRemovedKey)]
    [InlineData("---\nconfig:\n  look: handDrawn\n---\nflowchart LR\n  a --> b", DiagnosticCode.LookRemoved)]
    [InlineData("---\nconfig:\n  layout: elk\n---\nflowchart LR\n  a --> b", DiagnosticCode.ElkNotInstalled)]
    [InlineData("flowchart LR\n  a --> b\n  click a call f()", DiagnosticCode.CallbackIgnored)]
    [InlineData("classDiagram\n  class A\n  callback A \"f\"", DiagnosticCode.CallbackIgnored)]
    public void Warning_NamesNoPlugin(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        using MermaidDocument document = context.ParseReused(source);
        OrNull.Arrange(document);
        Assert.Contains(document.Diagnostics.ToArray(), warning => warning.Code == code);
        foreach (DiagnosticCode any in Enum.GetValues<DiagnosticCode>())
            AssertPlain(new Diagnostic(DiagnosticSeverity.Warning, default, any).Message);
        foreach (Diagnostic warning in document.Diagnostics)
            AssertPlain(warning.Message);
        static void AssertPlain(string message) => Assert.DoesNotMatch("(?i)plugin|npm|@mermaid|extension", message);
    }

    [Theory]
    [InlineData("---\nconfig:\n  foo: 1\n---\nflowchart LR\n  a --> b", "foo", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("---\nconfig:\n  flowchart:\n    \"bogus\": 2\n---\nflowchart LR\n  a --> b", "bogus", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("---\nconfig:\n  xyChart:\n    xAxis: { bad: 1 }\n---\nflowchart LR\n  a --> b", "bad", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("%%{init: {'themeCSS': '.a {}'}}%%\nflowchart LR\n  a --> b", "themeCSS", DiagnosticCode.ConfigRemovedKey)]
    [InlineData("%%{init: {\"securityLevel\": \"loose\"}}%%\nflowchart LR\n  a --> b", "securityLevel", DiagnosticCode.ConfigSecureKey)]
    [InlineData("%%{initialize: {\"config\": {\"look\": \"neo\"}}}%%\nflowchart LR\n  a --> b", "look", DiagnosticCode.LookRemoved)]
    [InlineData("%%{init: {\"config\": {\"y\": 2}}}%%\nflowchart LR\n  a --> b", "y", DiagnosticCode.ConfigUnknownKey)]
    // The grid engine is built in as if registered: its section is known, so its own keys are checked.
    [InlineData("---\nconfig:\n  grid:\n    columns: 2\n    zz: 1\n---\nflowchart LR\n  a --> b", "zz", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("---\nconfig:\n  look: handDrawn\n---\nflowchart LR\n  a --> b", "look", DiagnosticCode.LookRemoved)]
    public void Warning_IsAtTheKey(string source, string key, DiagnosticCode code) {
        Diagnostic warning = Assert.Single(Warnings(source));
        Assert.Equal(code, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(key, source.Substring(warning.Span.Start, warning.Span.Length));
    }

    [Fact]
    public void LookHandDrawn_SaysThereIsNone() {
        Diagnostic warning = Assert.Single(Warnings("---\nconfig:\n  look: handDrawn\n---\nflowchart LR\n  a --> b"));
        Assert.Equal("Config key \"look\" is ignored: `look` was removed in v13. Diagramma has no hand-drawn look.", warning.Message);
    }

    [Theory]
    [InlineData("---\nconfig:\n  theme: forest\n  themeVariables:\n    primaryColor: '#ffcc00'\n    anyNameAtAll: red\n  flowchart:\n    curve: basis\n---\nflowchart LR\n  a --> b")]
    [InlineData("%%{init: {\"themeVariables\": {\"madeUp\": {\"nested\": 1}}, \"grid\": {\"columns\": 2}, \"tidyTree\": {\"orientation\": \"vertical\"}}}%%\nflowchart LR\n  a --> b")]
    [InlineData("---\nconfig:\n  foo: null\n  bar:\n---\nflowchart LR\n  a --> b")]
    public void KnownKeysAndThemeVariables_DoNotWarn(string source) => Assert.Empty(Warnings(source));

    [Fact]
    public void Warnings_AreGivenOnceAtParse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  foo: 1\n  look: neo\n---\nflowchart LR\n  a --> b");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal([DiagnosticCode.LookRemoved, DiagnosticCode.ConfigUnknownKey], document.Diagnostics.ToArray().Select(item => item.Code));
    }

    /// <summary>Each new warning points at what it names: the unsafe or dropped value, a list item's key, the first ignored architecture key.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  fontFamily: \"<b>\"\n---\nflowchart LR\n  a --> b", "\"<b>\"", DiagnosticCode.ConfigUnsafeValue)]
    [InlineData("%%{init: {\"flowchart\": [{\"curve\": \"a<b\"}]}}%%\nflowchart LR\n  a --> b", "\"a<b\"", DiagnosticCode.ConfigUnsafeValue)]
    [InlineData("%%{init: {\"flowchart\": [{\"bogus\": 1}]}}%%\nflowchart LR\n  a --> b", "bogus", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("---\nconfig:\n  themeVariables:\n    primaryColor: light-dark(red, blue)\n---\nflowchart LR\n  a --> b", "light-dark(red, blue)", DiagnosticCode.ThemeVariableDropped)]
    [InlineData("---\nconfig:\n  architecture:\n    seed: 3\n    randomize: true\n---\narchitecture-beta\n  service a(server)[A]", "randomize", DiagnosticCode.ArchitectureSettingsIgnored)]
    public void NewWarnings_PointAtTheirKeyOrValue(string source, string at, DiagnosticCode code) {
        Diagnostic warning = Assert.Single(Warnings(source));
        Assert.Equal(code, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(at, source.Substring(warning.Span.Start, warning.Span.Length));
    }

    /// <summary>
    /// A value Mermaid 13 ignores draws nothing: a curve with markup is no curve (not even an unknown one), and a theme variable
    /// that holds a colour function keeps the theme's colour.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n  a --> b", "---\nconfig:\n  theme: \"<dark>\"\n  flowchart:\n    curve: \"<basis>\"\n---\n")]
    [InlineData("flowchart LR\n  a --> b", "---\nconfig:\n  themeVariables:\n    primaryColor: \"rgb(255 0 0 / 50%)\"\n    lineColor: \"color-mix(in srgb, red, blue)\"\n---\n")]
    [InlineData("flowchart LR\n  a --> b", "---\nconfig:\n  flowchart:\n    - nodeSpacing: 5\n      curve: linear\n      padding: 40\n---\n")]
    public void IgnoredValues_DrawAsUnset(string body, string config) {
        using var context = new MermaidParserContext();
        string plain = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(context.ParseReused(body)), new RasterOptions());
        MermaidDocument document = context.ParseReused(config + body);
        Assert.Equal(plain, SvgEncoder.EncodeToString(MermaidDiagram.Arrange(document), new RasterOptions()));
        Assert.All(document.Diagnostics.ToArray(), item => Assert.Contains(item.Code, s_codes));
    }

    [Fact]
    public void Schema_HasMermaidsTables() {
        (int branches, int keys, int secure, int removed) = ConfigKeySchema.Size;
        Assert.Equal((42, 802, 13, 7), (branches, keys, secure, removed));
        Assert.True(ConfigKeySchema.IsSecure("securityLevel"));
        Assert.Equal(ConfigKeyKind.Open, ConfigKeySchema.Find(ConfigKeySchema.Root, "themeVariables").Kind);
        Assert.Equal(ConfigKeyKind.Unknown, ConfigKeySchema.Find(ConfigKeySchema.Root, "handDrawn").Kind);
    }

    /// <summary>What the reader takes from a path, by its key predicates and the paths <c>Found.Take</c> matches itself.</summary>
    private static bool Honoured(List<string> path) =>
        ConfigurationNumbers.Option(path) != ConfigurationNumbers.Key.None
        || ThemeReader.Found.IsTreeViewIconMap(path) || ThemeReader.Found.IsLineHops(path) || ThemeReader.Found.IsSvgWidth(path)
        || ThemeReader.Found.IsCurve(path) || ThemeReader.Found.IsFlowchartSize(path) || ThemeReader.Found.IsFlowchartUseMaxWidth(path)
        || ThemeReader.Found.IsWrap(path) || ThemeReader.Found.IsMirrorActors(path) || ThemeReader.Found.IsShowNumbers(path)
        || ThemeReader.Found.IsSequenceSize(path) || ThemeReader.Found.IsSequenceUseMaxWidth(path) || ThemeReader.Found.IsPacketOption(path)
        || ThemeReader.Found.IsRadarFactor(path) || ThemeReader.Found.IsIshikawaPadding(path) || ThemeReader.Found.IsGitMainBranchName(path)
        || ThemeReader.Found.IsCynefinDescriptions(path) || ThemeReader.Found.IsCynefinSize(path) || ThemeReader.Found.IsCynefinBoundaryOption(path)
        || ThemeReader.Found.IsQuadrantOption(path) || ThemeReader.Found.IsKanbanSize(path) || ThemeReader.Found.IsJourneyOption(path)
        || ThemeReader.Found.IsC4Option(path) || ThemeReader.Found.IsC4BetaOption(path) || ThemeReader.Found.IsStateOption(path)
        || ThemeReader.Found.IsJsonOption(path) || ThemeReader.Found.IsCartesianVisibility(path) || ThemeReader.Found.IsKanbanTicketUrl(path)
        || ThemeReader.Found.IsVennOption(path) || ThemeReader.Found.IsSankeyLinkColor(path) || ThemeReader.Found.IsSankeySize(path)
        || ThemeReader.Found.IsSankeyLabel(path) || ThemeReader.Found.IsPieOption(path) || ThemeReader.Found.IsCartesianDimension(path)
        || ThemeReader.Found.IsCartesianOrientation(path) || ThemeReader.Found.IsXYPalette(path)
        || path is ["layout"] or ["theme"] or ["fontSize"] or ["fontFamily"] or ["wrap"] or ["markdownAlwaysOn"] or ["markdownAutoWrap"] or ["tidyTree", "orientation"]
            or ["gantt", "axisFormat"] or ["ascii", "charset"] or ["treeView", "defaultIconPack"] or ["eventmodeling", "padding" or "useMaxWidth"]
        || path is ["agentflow", "nodeSpacing" or "rankSpacing" or "diagramPadding" or "wrappingWidth" or "minNodeWidth" or "titleTopMargin" or "groupTitlePosition" or "useMaxWidth"]
        || (path is [var section, "theme"] && (s_themeSections.Contains(section) || section is "sequence" or "xyChart" or "sankey" or "venn" or "agentflow"));

    /// <summary>The sections whose <c>theme</c> a type's profile reads (DiagramProfile.ThemeSection), zenuml's only where Mermaid has it.</summary>
    private static readonly string[] s_themeSections = ["class", "er", "flowchart", "requirement", "state", "swimlane", "treeView", "usecase"];

    [Fact]
    public void ZenUmlTheme_IsUnknownAndIgnored() {
        const string scoped = "---\nconfig:\n  zenuml:\n    theme: dark\n---\nzenuml\n  A.method()";
        Diagnostic warning = Assert.Single(Warnings(scoped));
        Assert.Equal("Unknown config key \"zenuml.theme\"; ignored.", warning.Message);
        using var context = new MermaidParserContext();
        string plain = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(context.ParseReused("zenuml\n  A.method()")), new RasterOptions());
        Assert.Equal(plain, SvgEncoder.EncodeToString(MermaidDiagram.Arrange(context.ParseReused(scoped)), new RasterOptions()));
    }

    /// <summary>True when Mermaid 13's schema knows <paramref name="path"/> (or an open object holds it).</summary>
    private static bool Known(List<string> path) {
        int branch = ConfigKeySchema.Root;
        for (int i = 0; i < path.Count; i++) {
            ConfigKeySchema.Entry entry = ConfigKeySchema.Find(branch, path[i]);
            if (entry.Kind is ConfigKeyKind.Open)
                return true;
            if (entry.Kind is ConfigKeyKind.Unknown or ConfigKeyKind.Removed || (i == 0 && ConfigKeySchema.IsSecure(path[i])))
                return false;
            if (entry.Kind == ConfigKeyKind.Leaf)
                return i == path.Count - 1;
            branch = entry.Index;
        }
        return true;
    }

    /// <summary>
    /// No key the reader honours is unknown, removed or integrator-only in Mermaid 13, so diagram text that Mermaid drops changes
    /// nothing here either. Every name of the schema is tried at the top level, under every section and under the nested objects.
    /// </summary>
    [Fact]
    public void HonouredKeys_AreKnownToMermaid() {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ConfigKeySchema.BranchCount; i++) {
            foreach (ConfigKeySchema.Entry entry in ConfigKeySchema.Branch(i))
                names.Add(entry.Key);
        }
        List<string[]> parents = [[], ["xyChart", "xAxis"], ["xyChart", "yAxis"], ["flowchart", "subGraphTitleMargin"], ["gitGraph", "nodeLabel"]];
        foreach (ConfigKeySchema.Entry entry in ConfigKeySchema.Branch(ConfigKeySchema.Root))
            parents.Add([entry.Key]);
        foreach (string extra in (string[])["grid", "tidyTree", "elk", "html", "handDrawn", "config", "c4Beta", "xychart", "gitgraph", "classDiagram", "stateDiagram"])
            parents.Add([extra]);
        var wrong = new List<string>();
        foreach (string[] parent in parents) {
            foreach (string name in names) {
                List<string> path = [.. parent, name];
                // `<section>.useMaxWidth` is stored for any name but read for the type's own section only.
                bool sectionOnly = path is [_, "useMaxWidth"] && !ConfigKeySchema.Knows(path[0], "useMaxWidth");
                if (Honoured(path) && !Known(path) && !sectionOnly)
                    wrong.Add(string.Join('.', path));
            }
        }
        Assert.True(wrong.Count == 0, string.Join(", ", wrong));
    }
}

/// <summary>Leaves out the config key warnings, for tests about the rest of a diagram's diagnostics.</summary>
internal static class ConfigKeyDiagnostics {
    /// <summary>The diagnostics but Mermaid 13's config key warnings (DGM351-357), which ConfigKeyWarningTests compares.</summary>
    internal static Diagnostic[] WithoutConfigKeys(this Diagnostic[] diagnostics) =>
        [.. diagnostics.Where(static item => item.Code is not (DiagnosticCode.ConfigUnknownKey or DiagnosticCode.ConfigRemovedKey or DiagnosticCode.ConfigSecureKey or DiagnosticCode.LookRemoved
            or DiagnosticCode.ConfigUnsafeValue or DiagnosticCode.ThemeVariableDropped or DiagnosticCode.ArchitectureSettingsIgnored))];
}
