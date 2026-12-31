namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>The value a config key holds, as far as Mermaid's key checks care.</summary>
internal enum ConfigValueKind : byte {
    /// <summary>A scalar, list or object.</summary>
    Value,
    /// <summary><c>null</c>, or nothing: Mermaid drops the key without a check.</summary>
    Null,
    /// <summary>A YAML key with nothing after its colon: an object if deeper lines follow, else <c>null</c>.</summary>
    Unresolved,
}

/// <summary>
/// Mermaid 13's warnings on the config keys diagram text sets (packages/core/src/config/resolve.ts <c>resolveText</c>):
/// <c>CONFIG_SECURE_KEY</c>, <c>LOOK_REMOVED</c>, <c>CONFIG_UNKNOWN_KEY</c> and <c>CONFIG_REMOVED_KEY</c>, at the key, once per key
/// and source, the front matter's <c>config</c> and then each applied <c>init</c> directive; <c>CONFIG_UNSAFE_VALUE</c> and
/// <c>THEME_VARIABLE_DROPPED</c> at the value; and an architecture diagram's one <c>ARCHITECTURE_SETTINGS_IGNORED</c>
/// (packages/diagram-architecture/src/layout/prepare.ts). The keys are read by the same walkers as the settings, so a key is
/// checked exactly when it is read. A key under a list item is checked against its list's branch, its path counting the item
/// (<c>flowchart.0.bogus</c>).
/// </summary>
internal static partial class ThemeReader {
    /// <summary>In place of Mermaid's hint to register its hand-drawn plugin, which nobody can do here (mermaid-base/src/errors.ts <c>hint</c>).</summary>
    internal const string HandDrawnHint = " Diagramma has no hand-drawn look.";
    /// <summary>The same for its HTML labels plugin.</summary>
    internal const string HtmlLabelsHint = " Labels are always drawn as text; HTML in them is not drawn.";

    /// <summary>Warns on the config keys of <paramref name="document"/> that Mermaid 13 drops from diagram text. Once, at parse.</summary>
    internal static void ReportConfigKeys(MermaidDocument document) {
        if (!HasConfiguration(document))
            return;
        // One reused walker state per thread, so a reparse of known keys allocates nothing.
        KeyCheck check = t_keyCheck ??= new KeyCheck();
        Found found = t_keyFound ??= new Found { Keys = check };
        check.Start(document);
        found.Profile = DiagramProfile.Of(document);
        found.InitSection = null;
        found.InvalidScalars?.Clear();
        found.Grid = null;
        try {
            if (document.TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("config", out FrontMatterEntry config)) {
                found.Span = config.ValueSpan;
                ReadOnlySpan<char> text = document.Text(config.ValueSpan);
                if (text.TrimStart().StartsWith('{'))
                    Json(text, found, true, path: check.Path);
                else
                    Yaml(text, found, levels: check.Levels, path: check.Path);
                check.Flush();
            }
            found.InitSection = found.Profile.InitSection;
            foreach (Directive directive in document.Descendants<Directive>()) {
                if (directive.Kind != DirectiveKind.Init || !directive.IsApplied)
                    continue;
                found.Span = directive.ArgumentsSpan;
                Json(directive.Arguments, found, path: check.Path);
                check.Flush();
            }
            check.FlushArchitecture();
        }
        finally {
            check.Start(null);
        }
    }

    [ThreadStatic] private static KeyCheck? t_keyCheck;
    [ThreadStatic] private static Found? t_keyFound;

    /// <summary>The key checks of one document, a source at a time; reused from document to document.</summary>
    internal sealed class KeyCheck {
        private readonly record struct Warning(DiagnosticCode Code, SourceSpan Span, string Message);

        private MermaidDocument? _document;
        private bool _embedded;
        private HashSet<string>? _seen;
        internal readonly List<string> Path = [];
        internal readonly List<int> Levels = [];

        /// <summary>Starts on <paramref name="document"/>, or lets go of the last one.</summary>
        internal void Start(MermaidDocument? document) {
            _document = document;
            _embedded = document?.Host is not null;
            _lookWarned = false;
            _look = _open = null;
            _pending?.Clear();
            _dropped?.Clear();
            _items.Clear();
            _ignored = 0;
            Path.Clear();
            Levels.Clear();
        }

        private List<Warning>? _pending;
        private Warning? _look;
        private bool _lookWarned;
        // A YAML key with no value yet: warned once a deeper line shows it holds an object.
        private Warning? _open;
        private int _openDepth;

        /// <summary>One key of the source, <paramref name="path"/> leading to it from the top, written at <paramref name="span"/>.</summary>
        internal void Key(List<string> path, SourceSpan span, ConfigValueKind value) {
            if (_open is { } open) {
                if (path.Count > _openDepth)
                    Add(open);
                _open = null;
            }
            int last = path.Count - 1;
            string first = path[0];
            if (last < _items.Count)
                _items[last] = -1;
            if (first != "themeVariables")
                FlushDropped();
            // An embedded diagram's own config keeps its diagram sections only; the rest is EmbeddedConfigurationIgnored.
            if (_embedded && !IsSection(first))
                return;
            if (ConfigKeySchema.IsSecure(first)) {
                if (last == 0)
                    Add(new(DiagnosticCode.ConfigSecureKey, span, $"Config key \"{first}\" can only be set by the integrator, not by diagram text; ignored."));
                return;
            }
            if (path[last] == "look" && (last == 0 || (last == 1 && first != "themeVariables"))) {
                if (!_lookWarned) {
                    _lookWarned = true;
                    _look = new(DiagnosticCode.LookRemoved, span, $"Config key \"{Dotted(path)}\" is ignored: `look` was removed in v13.{HandDrawnHint}");
                }
                return;
            }
            if (last == 1 && first == "architecture" && value == ConfigValueKind.Value) {
                int ignored = s_architectureIgnored.AsSpan().IndexOf(path[1]);
                if (ignored >= 0 && (_ignored & (1 << ignored)) == 0) {
                    _ignored |= 1 << ignored;
                    _ignoredAt[ignored] = span;
                }
            }
            int branch = ConfigKeySchema.Root;
            bool listed = false;
            for (int i = 0; i < last; i++) {
                // A list item's keys are checked against the list's own branch (resolve.ts walkValue).
                if (i > 0 && IsItem(path, i)) {
                    listed = true;
                    continue;
                }
                // Keys under an open object, a leaf or a dropped key are not checked.
                ConfigKeySchema.Entry parent = ConfigKeySchema.Find(branch, path[i]);
                if (parent.Kind != ConfigKeyKind.Branch || path[i].Length == 0)
                    return;
                branch = parent.Index;
            }
            ConfigKeySchema.Entry entry = ConfigKeySchema.Find(branch, path[last]);
            Warning warning;
            if (entry.Kind == ConfigKeyKind.Unknown) {
                warning = new(DiagnosticCode.ConfigUnknownKey, span, $"Unknown config key \"{Dotted(path)}\"; ignored.");
            }
            else if (entry.Kind == ConfigKeyKind.Removed) {
                // Mermaid's notes are kept by path, so a removed key under a list item has none.
                warning = new(DiagnosticCode.ConfigRemovedKey, span, listed
                    ? $"Config key \"{Dotted(path)}\" was removed in v13 and has no effect.{(path[last] == "htmlLabels" ? HtmlLabelsHint : "")}"
                    : Removed(in ConfigKeySchema.Note(in entry)));
            }
            else {
                return;
            }

            if (value == ConfigValueKind.Unresolved) {
                _open = warning;
                _openDepth = path.Count;
            }
            else if (value == ConfigValueKind.Value) {
                Add(warning);
            }
        }

        /// <summary>The list at <paramref name="depth"/> of the path is at its item <paramref name="index"/>.</summary>
        internal void Item(int depth, int index) {
            while (_items.Count <= depth)
                _items.Add(-1);
            _items[depth] = index;
        }

        /// <summary>The block list at <paramref name="depth"/> of the path is at its first item, or at the <paramref name="next"/> one.</summary>
        internal void BlockItem(int depth, bool next) => Item(depth, next && depth < _items.Count ? _items[depth] + 1 : 0);

        private bool IsItem(List<string> path, int at) => path[at].Length == 0 && at < _items.Count && _items[at] >= 0;

        /// <summary>
        /// One string of the source, at <paramref name="path"/>: <c>CONFIG_UNSAFE_VALUE</c> when it holds markup or a data URL, and
        /// <c>THEME_VARIABLE_DROPPED</c> when a theme variable holds a colour function diagram text may not (resolve.ts
        /// <c>walkValue</c>, <c>sanitizeThemeVariables</c>). Mermaid looks only at the values of the keys it keeps.
        /// </summary>
        internal void Value(List<string> path, ReadOnlySpan<char> value, SourceSpan span) {
            if (path.Count == 0)
                return;
            string first = path[0];
            if (first != "themeVariables")
                FlushDropped();
            bool unsafeValue = ConfigValues.IsUnsafe(path, value);
            bool dropped = !unsafeValue && path.Count == 2 && first == "themeVariables" && ConfigValues.IsDroppedThemeVariable(value);
            if ((!unsafeValue && !dropped) || (_embedded && !IsSection(first)) || ConfigKeySchema.IsSecure(first) || !Kept(path))
                return;
            if (unsafeValue) {
                Add(new(DiagnosticCode.ConfigUnsafeValue, span, $"Config value of \"{Dotted(path)}\" contains markup or a data URL; ignored."));
            }
            else {
                ReadOnlySpan<char> shown = value.Length > 60 ? value[..60] : value;
                (_dropped ??= []).Add(new(DiagnosticCode.ThemeVariableDropped, span,
                    $"themeVariables.{path[1]} value {ConfigValues.JsonString(shown)} is not allowed and was dropped."));
            }
        }

        /// <summary>True when Mermaid keeps the key at <paramref name="path"/>: no key on the way is unknown, removed or a <c>look</c>.</summary>
        private bool Kept(List<string> path) {
            if (path[0] == "look" || (path.Count > 1 && path[1] == "look" && path[0] != "themeVariables"))
                return false;
            int branch = ConfigKeySchema.Root;
            for (int i = 0; i < path.Count; i++) {
                if (i > 0 && IsItem(path, i))
                    continue;
                ConfigKeySchema.Entry entry = ConfigKeySchema.Find(branch, path[i]);
                if (entry.Kind is ConfigKeyKind.Unknown or ConfigKeyKind.Removed)
                    return false;
                if (entry.Kind != ConfigKeyKind.Branch)
                    return true;
                branch = entry.Index;
            }
            return true;
        }

        // The theme variables Mermaid drops are warned about once their object is read to its end.
        private void FlushDropped() {
            if (_dropped is not { Count: > 0 })
                return;
            foreach (Warning warning in _dropped)
                Add(warning);
            _dropped.Clear();
        }

        /// <summary>
        /// After the last source: the one <c>ARCHITECTURE_SETTINGS_IGNORED</c> of an architecture diagram, naming every key
        /// of the merged <c>architecture</c> section that Mermaid 13 reads nowhere, at the first of them in Mermaid's order.
        /// </summary>
        internal void FlushArchitecture() {
            if (_ignored == 0)
                return;
            bool architecture = false;
            foreach (ArchitectureDiagram _ in _document!.Descendants<ArchitectureDiagram>()) {
                architecture = true;
                break;
            }
            if (!architecture)
                return;
            var message = new StringBuilder("Ignored ");
            var fcose = new StringBuilder();
            int fcoseCount = 0, at = -1;
            for (int i = 0; i < s_architectureIgnored.Length; i++) {
                if ((_ignored & (1 << i)) == 0)
                    continue;
                if (at < 0)
                    at = i;
                else
                    message.Append(", ");
                message.Append("architecture.").Append(s_architectureIgnored[i]);
                if (i < FcoseKeys) {
                    if (fcoseCount++ > 0)
                        fcose.Append(", ");
                    fcose.Append(s_architectureIgnored[i]);
                }
            }
            message.Append('.');
            if (fcoseCount > 0)
                message.Append(" v13 has no fcose layout, so ").Append(fcose).Append(fcoseCount == 1 ? " does nothing." : " do nothing.");
            if ((_ignored & (1 << FcoseKeys)) != 0)
                message.Append(" For fontSize, use themeVariables.fontSize.");
            if ((_ignored & (1 << (FcoseKeys + 1))) != 0)
                message.Append(" useWidth was never read, in v12 either.");
            Report(new Warning(DiagnosticCode.ArchitectureSettingsIgnored, _ignoredAt[at], message.ToString()));
        }

        // Mermaid's IGNORED_KEYS, in the order a warning names them: the six fcose settings first.
        private static readonly string[] s_architectureIgnored =
            ["randomize", "nodeSeparation", "idealEdgeLengthMultiplier", "edgeElasticity", "numIter", "seed", "fontSize", "useWidth"];
        private const int FcoseKeys = 6;
        private readonly SourceSpan[] _ignoredAt = new SourceSpan[s_architectureIgnored.Length];
        private int _ignored;
        private readonly List<int> _items = [];
        private List<Warning>? _dropped;

        /// <summary>A YAML block list item: the open key before it holds a list.</summary>
        internal void ListItem() {
            if (_open is { } open)
                Add(open);
            _open = null;
        }

        /// <summary>Ends a source: its secure keys first, as Mermaid drops them before any other check, then its one <c>look</c>, then the rest in order.</summary>
        internal void Flush() {
            _open = null;
            FlushDropped();
            if (_pending is not null)
                Report(secure: true);
            if (_look is { } look)
                Report(look);
            _look = null;
            if (_pending is null)
                return;
            Report(secure: false);
            _pending.Clear();
        }

        private void Add(Warning warning) => (_pending ??= []).Add(warning);

        /// <summary>Reports the secure keys or the others, each path once: a repeated key in a source is one key.</summary>
        private void Report(bool secure) {
            _seen?.Clear();
            foreach (Warning warning in _pending!) {
                if (warning.Code == DiagnosticCode.ConfigSecureKey != secure)
                    continue;
                if ((_seen ??= new(StringComparer.Ordinal)).Add(warning.Message))
                    Report(warning);
            }
        }

        private void Report(Warning warning) => _document!.Report(DiagnosticSeverity.Warning, warning.Span, warning.Code, warning.Message, default);

        private string Dotted(List<string> path) {
            if (path.Count == 1)
                return path[0];
            var text = new StringBuilder();
            for (int i = 0; i < path.Count; i++) {
                if (i > 0)
                    text.Append('.');
                if (i > 0 && IsItem(path, i))
                    text.Append(CultureInfo.InvariantCulture, $"{_items[i]}");
                else
                    text.Append(path[i]);
            }
            return text.ToString();
        }

        private static string Removed(in ConfigKeySchema.RemovedNote note) {
            string text = $"Config key \"{note.Path}\" was removed in {note.Since} and has no effect.";
            if (note.Path.EndsWith("htmlLabels", StringComparison.Ordinal))
                return text + HtmlLabelsHint; // the note's reason and replacement speak of the plugin
            if (note.Reason is not null)
                text += " " + note.Reason;
            if (note.Replacement is not null)
                text += $" Replacement: {note.Replacement}.";
            return text;
        }
    }
}
