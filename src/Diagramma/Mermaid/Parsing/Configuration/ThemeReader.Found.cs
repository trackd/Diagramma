using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Reads a document's configuration into <see cref="Found"/>, what the source sets.</summary>
internal static partial class ThemeReader {
    /// <summary>Source-only typed settings are retained sparsely in the document's pooled tables.</summary>
    internal static void ReadNumbers(MermaidDocument document, scoped Span<Setting> numbers) {
        if (!HasConfiguration(document))
            return;
        if (document.Filled<NumericSetting>() is not { } cache) {
            Read(document, numbers);
            return;
        }
        foreach (NumericSetting setting in cache.Items.Span)
            numbers[(int)setting.Key] = setting.Value;
    }

    /// <summary>
    /// What the source configures. Without <paramref name="numbers"/>, once the parse is complete, the first read is kept on the
    /// document and shared: callers read it and never change it (<see cref="ReadSource"/> gives a copy of one's own).
    /// </summary>
    internal static Found Read(MermaidDocument document, scoped Span<Setting> numbers = default) {
        if (!numbers.IsEmpty || !document.Parsed)
            return ReadSource(document, numbers);
        if (document.Configuration is not { } found)
            return ReadOnce(document);
        // Another thread's draw may have read it since this one last looked.
        if (!t_ignoreConfiguration)
            document.RepeatConfiguration();
        return found;
    }

    private static Found ReadOnce(MermaidDocument document) {
        using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
        if (document.Configuration is { } found)
            return found;
        found = ReadSource(document);
        found.DropRefusedVariables();
        return document.Configuration = found;
    }

    /// <summary>Reads the source's configuration afresh, into a <see cref="Found"/> the caller owns.</summary>
    internal static Found ReadSource(MermaidDocument document, scoped Span<Setting> numbers = default) {
        var profile = DiagramProfile.Of(document);
        bool configured = HasConfiguration(document);
        // Only the reads that fill the caches wait for each other.
        using MermaidDocument.ConfigurationCaching caching = configured && !(document.Table<NumericSetting>().Filled && (profile.Family != DiagramFamily.TreeView || document.Table<TreeViewIconMapping>().Filled)
            && (!numbers.IsEmpty || ((profile.Family != DiagramFamily.State || document.Table<StateGeometryValues>().Filled)
                && (profile.Family != DiagramFamily.Json || document.Table<JsonSettings>().Filled)
                && (profile.Visibility is null || document.Table<CartesianVisibilityValues>().Filled))))
            ? document.CacheConfiguration() : default;
        SideTable<TreeViewIconMapping>? iconCache = profile.Family == DiagramFamily.TreeView && configured
            ? document.Table<TreeViewIconMapping>() : null;
        bool captureIcons = iconCache is { Filled: false };
        if (captureIcons) {
            iconCache!.Items.Clear();
            iconCache.Items.Add(default);
        }
        SideTable<NumericSetting>? numericCache = configured ? document.Table<NumericSetting>() : null;
        bool captureNumbers = numericCache is { Filled: false };
        // Source-only lengths can be retained in the document's pooled tables. Theme/font
        // resolution stays per render, because it may depend on the host's current context.
        SideTable<StateGeometryValues>? stateCache = numbers.IsEmpty && profile.Family == DiagramFamily.State && configured
            ? document.Table<StateGeometryValues>() : null;
        SideTable<JsonSettings>? jsonCache = numbers.IsEmpty && profile.Family == DiagramFamily.Json && configured
            ? document.Table<JsonSettings>() : null;
        SideTable<CartesianVisibilityValues>? cartesianCache = numbers.IsEmpty && profile.Visibility is not null && configured
            ? document.Table<CartesianVisibilityValues>() : null;
        bool captureState = stateCache is { Filled: false };
        bool captureJson = jsonCache is { Filled: false };
        bool captureCartesian = cartesianCache is { Filled: false };
        // The scratch table is this thread's, taken while in use (a nested read makes its own), not a stackalloc: this method
        // loops, and a stackalloc would have it compiled fully optimised on its first call, a cold start's largest single cost.
        Setting[]? scratch = null;
        if ((captureNumbers || captureState || captureJson || captureCartesian) && numbers.IsEmpty) {
            scratch = t_settingScratch ?? new Setting[(int)Key.Count];
            t_settingScratch = null;
            Array.Clear(scratch);
            numbers = scratch;
        }
        var found = new Found {
            Profile = profile,
            LayoutSections = LayoutEngines.Sections(document),
            AgentflowPalettes = profile.Family is DiagramFamily.Agentflow or DiagramFamily.Json,
            C4BetaDiagram = profile.Family == DiagramFamily.C4Beta,
            JsonDiagram = profile.Family == DiagramFamily.Json,
            SequenceText = profile.Family == DiagramFamily.Sequence,
            StateDiagram = profile.Family == DiagramFamily.State,
            ThemeSection = profile.ThemeSection,
            ThemeChainSection = profile.ThemeChainSection,
            TreeViewMaps = captureIcons ? iconCache : null
        };
        if (document.Host is not null)
            Inherit(document, 0, found, numbers);
        if (document.TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("config", out FrontMatterEntry config)) {
            found.Span = config.ValueSpan;
            if (document.Text(config.ValueSpan).TrimStart().StartsWith('{'))
                Json(document.Text(config.ValueSpan), found, true, numbers);
            else
                Yaml(document.Text(config.ValueSpan), found, numbers);
        }
        found.InitSection = profile.InitSection;
        foreach (Directive directive in document.Descendants<Directive>()) {
            // `%%{wrap}%%` is `wrap: true` in its place among the init directives, whatever follows the name
            // (mermaid-base/src/config-snapshot.ts).
            if (directive.Kind == DirectiveKind.Wrap && directive.IsApplied)
                Json("{\"wrap\":true}", found, numbers: numbers);
            if (directive.Kind != DirectiveKind.Init || !directive.IsApplied)
                continue;
            SourceSpan before = found.Span;
            found.Span = directive.ArgumentsSpan;
            if (!Json(directive.Arguments, found, numbers: numbers))
                found.Span = before;
        }
        if (found.InvalidScalars is { } invalidScalars) {
            foreach (SourceSpan span in invalidScalars)
                SequenceWarning(document, span, "Invalid quoted configuration scalar; value ignored.");
        }

        if (found.Dropped is { } dropped)
            DroppedWarning(document, found, dropped);
        // Within the diagram text the diagram's own section beats the top level, the first of a chain (swimlane, flowchart) first.
        if ((found.FirstSectionLayout ?? found.SecondSectionLayout) is { } scopedLayout)
            (found.Layout, found.LayoutSpan) = scopedLayout;
        if ((found.ScopedTheme ?? found.SharedFlowchartTheme) is { } theme && found.ThemeSection is not null) {
            found.Theme = theme.Value;
            found.Span = theme.Span;
        }
        if (profile.Family == DiagramFamily.Sequence && found.SequenceTheme is { } sequenceTheme) {
            found.Theme = sequenceTheme.Value;
            found.Span = sequenceTheme.Span;
        }
        if (profile.Family == DiagramFamily.Cartesian && found.CartesianTheme is { } cartesianTheme) {
            found.Theme = cartesianTheme.Value;
            found.Span = cartesianTheme.Span;
        }
        if (profile.Family == DiagramFamily.Sankey && found.SankeyTheme is { } sankeyTheme) {
            found.Theme = sankeyTheme.Value;
            found.Span = sankeyTheme.Span;
        }
        if (profile.Family == DiagramFamily.Venn && found.VennOptions.TryGetValue("theme", out (string Value, SourceSpan Span, bool IsString) vennTheme)) {
            found.Theme = vennTheme.Value;
            found.Span = vennTheme.Span;
        }
        if (profile.Family == DiagramFamily.Agentflow && found.AgentflowOptions.TryGetValue("theme", out (string Value, SourceSpan Span, bool IsString) agentflowTheme)) {
            found.Theme = agentflowTheme.Value;
            found.Span = agentflowTheme.Span;
        }
        if (found.InheritedTheme is { } inherited) {
            found.Theme = inherited.Value;
            found.Span = inherited.Span;
        }
        if (found.Theme is { Length: > 0 } written && written is not ("auto" or "null") && !HasTheme(written))
            found.Theme = (found.MiscasedTheme = Miscased(written)) ?? written;
        if (found.Theme is "auto" or "") {
            found.Auto = found.Theme == "auto";
            found.Theme = "default";
        }
        else if (found.Theme is { } named && !HasTheme(named)) {
            // Mermaid 13 draws a name it has no theme for with its default, and the name "null" with base, in every type and
            // with a warning (core/src/theme/registry.ts resolveThemeName, THEME_UNAVAILABLE).
            found.Theme = named == "null" ? "base" : "default";
            found.UnavailableTheme = named;
        }
        if (!numbers.IsEmpty)
            ClampRanges(document, numbers);
        if (captureNumbers) {
            // A sentinel also records a configuration that sets no recognized numeric/boolean keys.
            numericCache!.Items.Clear();
            numericCache.Items.Add(new(Key.None, default));
            for (int i = 1; i < (int)Key.Count; i++) {
                if (numbers[i].Kind != Kind.Missing)
                    numericCache.Items.Add(new((Key)i, numbers[i]));
            }

            numericCache.Filled = true;
        }
        if (captureIcons)
            iconCache!.Filled = true;
        if (captureState) {
            stateCache!.Items.Clear();
            stateCache.Items.Add(new(Length(document, numbers, Key.StateWrappingWidth), Length(document, numbers, Key.StateMinNodeWidth),
                Length(document, numbers, Key.StateNodeSpacing), Length(document, numbers, Key.StateRankSpacing), StateCurve(document, found)));
            stateCache.Filled = true;
        }
        if (captureJson) {
            jsonCache!.Items.Clear();
            jsonCache.Items.Add(JsonGeometry(document, numbers) with { UseMaxWidth = JsonSvgWidth(document, found) });
            jsonCache.Filled = true;
        }
        if (captureCartesian) {
            cartesianCache!.Items.Clear();
            cartesianCache.Items.Add(profile.Visibility!(document, numbers));
            cartesianCache.Filled = true;
        }
        if (scratch is not null)
            t_settingScratch = scratch;
        return found;
    }

    [ThreadStatic] private static Setting[]? t_settingScratch;

    internal sealed class Found {
        /// <summary>The theme that the source names in other large and small letters than Mermaid.</summary>
        internal string? MiscasedTheme;
        /// <summary>The name in the source that Mermaid 13 has no theme for; <c>Theme</c> is the one that stands in for it.</summary>
        internal string? UnavailableTheme;

        /// <summary>Where the source sets its theme to something that is no name; the setting changes nothing.</summary>
        internal SourceSpan? InvalidTheme;

        private string? OwnThemeSection => ThemeSection ?? Profile.Family switch {
            DiagramFamily.Sequence => "sequence",
            DiagramFamily.Cartesian => "xyChart",
            DiagramFamily.Sankey => "sankey",
            DiagramFamily.Venn => "venn",
            DiagramFamily.Agentflow => "agentflow",
            _ => null,
        };
        internal SideTable<TreeViewIconMapping>? TreeViewMaps;

        internal static bool IsTreeViewIconMap(List<string> path) => path.Count is 2 or 3 && path[0] == "treeView"
            && path[1] is "filenameIcons" or "extensionIcons";

        internal void TreeViewMapObject(List<string> path) {
            if (TreeViewMaps is null || path.Count != 2 || !IsTreeViewIconMap(path))
                return;
            for (int i = 1; i < TreeViewMaps.Items.Count; i++) {
                ref TreeViewIconMapping previous = ref TreeViewMaps.Items[i];
                if (previous.Extension == (path[1] == "extensionIcons") && previous.Name is null)
                    previous = previous with { Icon = TreeViewIcon.Missing };
            }
        }

        private void TreeViewMap(List<string> path, ReadOnlySpan<char> value, bool isString, SourceSpan span, string? decodedReference) {
            if (TreeViewMaps is null || (!isString && value is "null"))
                return;
            bool extension = path[1] == "extensionIcons";
            string? name = path.Count == 3 ? path[2] : null;
            if (name is null) {
                int retained = 1;
                for (int i = 1; i < TreeViewMaps.Items.Count; i++) {
                    if (TreeViewMaps.Items[i].Extension != extension)
                        TreeViewMaps.Items[retained++] = TreeViewMaps.Items[i];
                }

                while (TreeViewMaps.Items.Count > retained)
                    TreeViewMaps.Items.RemoveLast();
            }
            TreeViewIcon icon = isString && name is not null ? value switch {
                "none" => TreeViewIcon.None,
                "file" or "mermaid-treeview:file" => TreeViewIcon.File,
                "folder" or "mermaid-treeview:folder" => TreeViewIcon.Folder,
                "" => TreeViewIcon.Missing,
                _ => TreeViewIcon.Unsupported,
            } : TreeViewIcon.Invalid;
            // Plain references remain source-backed; only escaped values need an owned decoded string.
            var mapping = new TreeViewIconMapping(extension, name, icon, span,
                icon is TreeViewIcon.Invalid or TreeViewIcon.Missing ? null : decodedReference);
            for (int i = 1; i < TreeViewMaps.Items.Count; i++) {
                ref TreeViewIconMapping previous = ref TreeViewMaps.Items[i];
                if (previous.Extension == extension && previous.Name == name) {
                    previous = mapping;
                    return;
                }
            }
            if (TreeViewMaps.Items.Count <= MaxVariables)
                TreeViewMaps.Items.Add(mapping);
            else
                TreeViewMaps.Items[0] = new(extension, null, TreeViewIcon.Invalid, span);
        }
        internal bool YamlValues;
        /// <summary>The section of the outermost diagram, whose theme its embedded diagrams take, while its configuration is read for one of them.</summary>
        internal string? HostSection;
        /// <summary>Whether the configuration being read is an embedded diagram's, which may set only diagram sections.</summary>
        internal bool Embedded;
        internal (string Value, SourceSpan Span)? InheritedTheme;
        /// <summary>The keys of an embedded diagram's configuration that are not sections.</summary>
        internal List<string>? Dropped;
        internal SourceSpan DroppedSpan;
        internal DiagramProfile Profile = DiagramProfile.None;
        internal bool C4BetaDiagram;
        internal List<SourceSpan>? JourneyActorPalettes;
        internal List<SourceSpan>? JourneySectionPalettes;
        internal bool AgentflowPalettes;
        internal bool JsonDiagram;
        internal bool SequenceText;
        internal bool StateDiagram;
        internal string? ThemeSection;
        internal string? ThemeChainSection;
        /// <summary>While init directives are read: the section a top-level <c>config</c> key stands for.</summary>
        internal string? InitSection;
        /// <summary>Set for the key check pass (<see cref="ReportConfigKeys"/>): the walkers report each key, and nothing is taken.</summary>
        internal KeyCheck? Keys;
        internal string? Theme;
        /// <summary>
        /// The source named <c>auto</c>, which <see cref="Theme"/> holds as <c>default</c>: Mermaid 13 draws it as <c>dark</c> under a
        /// dark <c>prefers-color-scheme</c>, and <see cref="Apply"/> under a dark host theme.
        /// </summary>
        internal bool Auto;
        internal string? FontFamily;
        internal SourceSpan FontFamilySpan;
        internal SourceSpan Span;
        private CurveKind _curveKind;
        private CurveKind _rootCurveKind;
        private CurveKind _swimlaneCurveKind;
        private SourceSpan _curveSpan;
        private SourceSpan _rootCurveSpan;
        private SourceSpan _swimlaneCurveSpan;

        internal CurveSetting Curve {
            get => new(_curveKind, _curveSpan);
            set {
                _curveKind = value.Kind;
                _curveSpan = value.Span;
            }
        }

        internal CurveSetting RootCurve {
            get => new(_rootCurveKind, _rootCurveSpan);
            set {
                _rootCurveKind = value.Kind;
                _rootCurveSpan = value.Span;
            }
        }

        internal CurveSetting SwimlaneCurve {
            get => new(_swimlaneCurveKind, _swimlaneCurveSpan);
            set {
                _swimlaneCurveKind = value.Kind;
                _swimlaneCurveSpan = value.Span;
            }
        }
        internal (string Value, SourceSpan Span)? ScopedTheme;
        internal (string Value, SourceSpan Span)? SharedFlowchartTheme;
        internal (string Value, SourceSpan Span, bool IsString)? FlowchartUseMaxWidth;
        internal (string Value, SourceSpan Span)? SequenceTheme;
        internal (string Value, SourceSpan Span)? CartesianTheme;
        internal (string Value, SourceSpan Span)? SankeyTheme;
        internal (string Value, SourceSpan Span, bool IsString)? SequenceUseMaxWidth;
        internal (string Value, SourceSpan Span, bool IsString)? LineHops;
        // `swimlane.lineHops`, the swimlane engine's own key (Mermaid 13's core/src/layout/hops/style.ts).
        internal (string Value, SourceSpan Span, bool IsString)? SwimlaneLineHops;
        // `layout`, the author's layout engine, and where its value is.
        internal string? Layout;
        internal SourceSpan LayoutSpan;
        // The diagram's config sections whose `layout` counts (LayoutEngines.Sections), and the last string value each set.
        internal (string? First, string? Second) LayoutSections;
        internal (string Value, SourceSpan Span)? FirstSectionLayout, SecondSectionLayout;
        // `tidyTree.orientation`, the tidy-tree engine's own key (Mermaid 13's layout-tidy-tree config fragment).
        internal (string Value, SourceSpan Span, bool IsString)? TidyTreeOrientation;
        // `grid.*`, the grid engine's own keys (Mermaid 13's layout-grid config fragment).
        internal GridConfig? Grid;

        /// <summary>An object or list opens at <paramref name="path"/>; only the <c>grid</c> section's placements care.</summary>
        internal void Opened(List<string> path, bool list) {
            if (GridConfig.Owns(path))
                (Grid ??= new()).Opened(path, list);
        }

        /// <summary>A block list item opens under <c>grid.placements.id</c> (<paramref name="path"/>): the id becomes a list, if it is not one already.</summary>
        internal void ListedGrid(List<string> path) => (Grid ??= new()).Listed(path[2]);
        internal string? Wrap;
        internal bool WrapIsString;
        internal SourceSpan WrapSpan;
        internal string? SequenceWrap;
        internal bool SequenceWrapIsString;
        internal SourceSpan SequenceWrapSpan;
        internal string? MirrorActors;
        internal bool MirrorActorsIsString;
        internal SourceSpan MirrorActorsSpan;
        internal string? ShowNumbers;
        internal bool ShowNumbersIsString;
        internal SourceSpan ShowNumbersSpan;
        internal string? SankeyLinkColor;
        internal SourceSpan SankeySpan;
        internal string? SankeyShowValues;
        internal SourceSpan SankeyShowValuesSpan;
        internal bool SankeyShowValuesIsString;
        internal string? SankeyAlignment;
        internal (string Value, SourceSpan Span, bool IsString)? SankeyLabelStyle;
        internal SourceSpan SankeyAlignmentSpan;
        internal (string Value, SourceSpan Span, bool IsString)? SankeyPrefix;
        internal (string Value, SourceSpan Span, bool IsString)? SankeySuffix;
        internal string? CartesianWidth;
        internal SourceSpan CartesianWidthSpan;
        internal string? CartesianHeight;
        internal SourceSpan CartesianHeightSpan;
        internal string? CartesianOrientation;
        internal SourceSpan CartesianOrientationSpan;
        private Dictionary<string, string>? _sankeyNodeColors;
        internal Dictionary<string, string> SankeyNodeColors => _sankeyNodeColors ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span)>? _sankeySizes;
        internal Dictionary<string, (string Value, SourceSpan Span)> SankeySizes => _sankeySizes ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _sequenceSizes;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> SequenceSizes => _sequenceSizes ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _packetOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> PacketOptions => _packetOptions ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _radarFactors;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> RadarFactors => _radarFactors ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _ishikawaOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> IshikawaOptions => _ishikawaOptions ??= new(StringComparer.Ordinal);
        internal (string Value, SourceSpan Span, bool IsString)? CynefinDescriptions;
        internal (string Value, SourceSpan Span, bool IsString)? GitMainBranchName;
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _cynefinSizes;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> CynefinSizes => _cynefinSizes ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _cynefinBoundaryOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> CynefinBoundaryOptions => _cynefinBoundaryOptions ??= new(StringComparer.Ordinal);
        internal (string Value, SourceSpan Span, bool IsString)? KanbanTicketUrl;
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _kanbanSizes;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> KanbanSizes => _kanbanSizes ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _vennOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> VennOptions => _vennOptions ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _flowchartSizes;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> FlowchartSizes => _flowchartSizes ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _pieOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> PieOptions => _pieOptions ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _eventModelingOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> EventModelingOptions => _eventModelingOptions ??= new(StringComparer.Ordinal);
        /// <summary><c>treeView.defaultIconPack</c>, the pack of a tree view icon named without one, or null.</summary>
        internal string? TreeViewDefaultIconPack;

        /// <summary><c>ascii.charset</c>, the text drawing's glyph set, as written.</summary>
        internal string? AsciiCharset;
        /// <summary><c>ascii.maxWidth</c>, the columns that the text drawing should fit, or 0.</summary>
        internal int AsciiMaxWidth;
        /// <summary><c>ascii.padding: roomy</c>.</summary>
        internal bool AsciiRoomy;
        /// <summary><c>gantt.axisFormat</c>, when it is a string that is not empty.</summary>
        internal string? GanttAxisFormat;
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _agentflowOptions;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> AgentflowOptions => _agentflowOptions ??= new(StringComparer.Ordinal);
        private Dictionary<string, (string Value, SourceSpan Span, bool IsString)>? _svgWidths;
        internal Dictionary<string, (string Value, SourceSpan Span, bool IsString)> SvgWidths => _svgWidths ??= new(StringComparer.Ordinal);
        /// <summary>What <see cref="DropRefusedVariables"/> took out and says so, as Mermaid's theme layer does (<c>THEME_VARIABLE_DROPPED</c>).</summary>
        internal List<(SourceSpan Span, string Message)>? RefusedVariables { get; private set; }

        /// <summary>
        /// Takes out the variables whose value is not of the variable's kind (<see cref="ThemeVariableKinds"/>), so that every reader meets
        /// only values it can use and the theme's own value stays, not one of another theme.
        /// </summary>
        internal void DropRefusedVariables() {
            // An event model and a tree view check their variables where they read them, and say so there; the shared sizes neither reads.
            bool own = Profile.Family is DiagramFamily.EventModeling or DiagramFamily.TreeView;
            // No family's name starts with a digit, so a bare number is refused here for them too.
            if (FontFamily is { Length: > 0 } family && (!own || char.IsAsciiDigit(family[0])) && !ThemeVariableKinds.IsFamily(family)) {
                Refuse("fontFamily", family, FontFamilySpan, "is not allowed");
                FontFamily = null;
            }
            if (_variables is null)
                return;
            foreach ((string name, string value) in _variables) {
                bool silent = false, hides = ConfigValues.HidesText(name, value);
                if (!hides && ((own && !ThemeVariableKinds.IsSharedSize(name)) || !ThemeVariableKinds.IsDropped(Profile, name, value, out silent)))
                    continue;
                if (!silent)
                    Refuse(name, value, VariableSpans[name], hides ? "would hide the text" : "is not allowed");
                _ = _variables.Remove(name);
            }
        }

        private void Refuse(string name, string value, SourceSpan span, string why) => (RefusedVariables ??= []).Add((span,
            $"themeVariables.{name} value {ConfigValues.JsonString(value.AsSpan(0, Math.Min(60, value.Length)))} {why} and was dropped."));

        private Dictionary<string, string>? _variables;
        internal Dictionary<string, string> Variables => _variables ??= new(StringComparer.Ordinal);
        private Dictionary<string, SourceSpan>? _variableSpans;
        internal Dictionary<string, SourceSpan> VariableSpans => _variableSpans ??= new(StringComparer.Ordinal);
        internal List<SourceSpan>? InvalidScalars;

        internal void InvalidScalar(SourceSpan span) {
            InvalidScalars ??= [];
            if (InvalidScalars.Count < MaxVariables)
                InvalidScalars.Add(span);
        }

        internal void JourneyPaletteBlock(Key key, SourceSpan span, Span<Setting> numbers) {
            if (numbers.IsEmpty)
                return;
            numbers[(int)key] = new(0, span, Kind.Palette);
            RecordJourneyPalette(key, numbers);
        }

        private void RecordJourneyPalette(Key key, Span<Setting> numbers) {
            ref List<SourceSpan>? palettes = ref key == Key.JourneyActorColours ? ref JourneyActorPalettes : ref JourneySectionPalettes;
            Setting setting = numbers[(int)key];
            if (setting.Kind != Kind.Palette) {
                palettes?.Clear();
            }
            else {
                palettes ??= [];
                if (palettes.Count < MaxVariables) {
                    palettes.Add(setting.Span);
                }
                else {
                    palettes.Clear();
                    numbers[(int)key] = setting with { Kind = Kind.Invalid };
                }
            }
        }

        /// <summary>
        /// Takes one scalar of the source. A string Mermaid 13 ignores is not taken: one with markup or a data URL
        /// (<c>CONFIG_UNSAFE_VALUE</c>; a valid <c>treemap.valueFormat</c> is kept), and a theme variable that holds a colour function diagram text may not
        /// (<c>THEME_VARIABLE_DROPPED</c>); the key check pass warns of both.
        /// </summary>
        internal bool TakeScalar(List<string> path, ReadOnlySpan<char> value, bool isString = true, SourceSpan? valueSpan = null, Span<Setting> numbers = default, string? decodedReference = null) {
            if (Keys is not null) {
                if (isString)
                    Keys.Value(path, value, valueSpan ?? Span);
                return false;
            }
            if (isString && (ConfigValues.IsUnsafe(path, value) || (path.Count == 2 && path[0] == "themeVariables" && ConfigValues.IsDroppedThemeVariable(value)))) {
                // The last value written counts, here none that can be used: the theme's own is drawn, not an earlier one.
                if (path is ["themeVariables", { } dropped])
                    _ = _variables?.Remove(dropped);
                return false;
            }
            return Take(path, value, isString, valueSpan, numbers, decodedReference);
        }

        /// <summary>Drops the theme an earlier source gave the key at <paramref name="path"/>: the last value written counts, and it names none.</summary>
        private void ForgetTheme(List<string> path) {
            if (path.Count == 1)
                Theme = null;
            else if (path[0] == ThemeSection)
                ScopedTheme = null;
            else if (path[0] == ThemeChainSection)
                SharedFlowchartTheme = null;
            switch (path[0]) {
                case "sequence":
                    SequenceTheme = null;
                    break;
                case "xyChart":
                    CartesianTheme = null;
                    break;
                case "sankey":
                    SankeyTheme = null;
                    break;
                case "venn":
                    _ = VennOptions.Remove("theme");
                    break;
                case "agentflow":
                    _ = AgentflowOptions.Remove("theme");
                    break;
            }
        }

        /// <summary>Takes a value, given the keys that lead to it below the configuration.</summary>
        internal bool Take(List<string> path, ReadOnlySpan<char> value, bool isString = true, SourceSpan? valueSpan = null, Span<Setting> numbers = default, string? decodedReference = null) {
            if (Keys is not null)
                return false;
            if ((Embedded || HostSection is not null) && path.Count == 2 && path[1] == "theme") {
                if (!Embedded && path[0] == HostSection && (isString || value is not "null"))
                    InheritedTheme = (ThemeName(value), valueSpan ?? Span);
                return true;
            }
            // A list or a map comes as its opening bracket.
            if ((!isString || value is ['[' or '{', ..]) && path is ["theme"] or [_, "theme"] && (path.Count == 1 || path[0] == OwnThemeSection)) {
                // Mermaid 13 keeps the theme it has for a value that is no string; null unsets nothing.
                if (isString || value is not "null") {
                    if (!StateDiagram)
                        InvalidTheme = valueSpan ?? Span;
                    ForgetTheme(path);
                }
                return false;
            }
            if (Embedded && path.Count > 0 && !IsSection(path[0])) {
                Dropped ??= [];
                if (Dropped.Count == 0)
                    DroppedSpan = Span;
                if (Dropped.Count < MaxVariables && !Dropped.Contains(path[0]))
                    Dropped.Add(path[0]);
                return true;
            }
            if (IsTreeViewIconMap(path)) {
                TreeViewMap(path, value, isString, valueSpan ?? Span, decodedReference);
                return false;
            }
            if (!numbers.IsEmpty && path.Count == 1 && path[0] == "c4beta" && (isString || value is not "null")) {
                for (int key = (int)Key.C4BetaPadding; key <= (int)Key.C4BetaMarkdownAlwaysOn; key++)
                    numbers[key] = default;
            }
            if (!numbers.IsEmpty && path.Count == 1 && path[0] == "c4" && (isString || value is not "null")) {
                numbers[(int)Key.C4MarkdownAlwaysOn] = default;
                numbers[(int)Key.C4UseMaxWidth] = default;
            }
            Key numeric = !numbers.IsEmpty && path.Count == 1 ? path[0] switch {
                "wrap" => Key.RootWrap,
                "markdownAlwaysOn" => Key.RootMarkdownAlwaysOn,
                "markdownAutoWrap" => Key.RootMarkdownAutoWrap,
                _ => Key.None,
            } : Option(path);
            if (C4BetaDiagram && path.Count == 2 && path[0] == "c4" && path[1] == "useMaxWidth")
                numeric = Key.C4UseMaxWidth;
            if (numeric == Key.C4BetaHideStereotypes) {
                if (numbers.IsEmpty || (!isString && value is "null"))
                    return false;
                SourceSpan span = valueSpan ?? Span;
                bool array = value.Length == span.Length && value.TrimStart().StartsWith('[');
                if (array && (value.Length < 2 || value[^1] != ']'))
                    return false;
                if (array)
                    MergeC4BetaHidden(numbers, value, span, YamlValues);
                else
                    numbers[(int)numeric] = new(0, span, Kind.Invalid);
                return false;
            }
            if (numeric != Key.None) {
                ConfigurationNumbers.Take(numbers, numeric, value, isString, valueSpan ?? Span);
                if (!numbers.IsEmpty && (numeric is Key.JourneyActorColours or Key.JourneySectionColours) && (isString || value is not "null")
                    && (numbers[(int)numeric].Kind != Kind.Palette || (value.Length >= 2 && value[^1] == ']'))) {
                    RecordJourneyPalette(numeric, numbers);
                }
                // Sequence also reads root wrap through its retained string setting.
                if (numeric != Key.RootWrap)
                    return false;
            }
            if (IsSvgWidth(path) && (SvgWidths.Count < MaxVariables || SvgWidths.ContainsKey(path[0])) && (isString || value is not "null")) {
                SvgWidths[path[0]] = (value.ToString(), valueSpan ?? Span, isString);
                // Existing family readers still receive their own setting.
            }
            // For these settings, null preserves an earlier value rather than resetting it.
            if (!isString && value is "null" && (IsFlowchartSize(path) || IsFlowchartUseMaxWidth(path)
                || IsSequenceSize(path) || IsPacketOption(path) || IsRadarFactor(path) || IsIshikawaPadding(path) || IsCynefinDescriptions(path) || IsCynefinSize(path) || IsCynefinBoundaryOption(path) || IsQuadrantOption(path) || IsKanbanSize(path) || IsKanbanTicketUrl(path) || IsVennOption(path) || IsWrap(path) || IsMirrorActors(path) || IsShowNumbers(path) || IsSequenceUseMaxWidth(path)
                || IsCartesianDimension(path) || IsCartesianOrientation(path) || IsSankeySize(path) || IsSankeyLabel(path)
                || (path.Count == 1 && path[0] == "fontFamily") || (path.Count == 2 && path[0] == "themeVariables" && path[1] == "fontFamily")
                || ((SequenceText || ThemeSection is "class" or "zenuml") && path.Count == 2 && path[0] == "themeVariables" && path[1] == "fontSize")
                || (ThemeSection == "zenuml" && path.Count == 2 && path[0] == "themeVariables" && path[1] is "zenumlFontFamily" or "zenumlActorStrokeWidth" or "zenumlActorRadius" or "zenumlGlyphBand")
                || (path.Count == 2 && path[0] is "flowchart" or "sequence" or "xyChart" or "sankey" && path[1] == "theme"))) {
                return false;
            }

            if (IsPacketOption(path)) {
                PacketOptions[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsRadarFactor(path)) {
                RadarFactors[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsIshikawaPadding(path)) {
                IshikawaOptions[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsCynefinDescriptions(path)) {
                CynefinDescriptions = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsGitMainBranchName(path)) {
                // A number or a boolean is no name: the branch stays `main`, as in Mermaid.
                GitMainBranchName = isString || (value is not ("true" or "false") && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    ? (value.ToString(), valueSpan ?? Span, isString) : null;
                return false;
            }
            if (IsCynefinSize(path)) {
                CynefinSizes[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsCynefinBoundaryOption(path)) {
                CynefinBoundaryOptions[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsKanbanSize(path)) {
                KanbanSizes[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsKanbanTicketUrl(path)) {
                KanbanTicketUrl = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsVennOption(path)) {
                VennOptions[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (path.Count == 1 && path[0] == "fontSize") {
                SequenceSizes["$fontSize"] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (path.Count == 2 && path[0] == "xyChart" && path[1] == "theme") {
                CartesianTheme = (value.ToString(), valueSpan ?? Span);
                return true;
            }
            if (path.Count == 2 && path[0] == "sankey" && path[1] == "theme") {
                SankeyTheme = (value.ToString(), valueSpan ?? Span);
                return true;
            }
            if (path.Count == 2 && path[0] == "sequence" && path[1] == "theme") {
                SequenceTheme = (value.ToString(), valueSpan ?? Span);
                return true;
            }
            if (IsSequenceUseMaxWidth(path)) {
                SequenceUseMaxWidth = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            // A section without a `theme` key in Mermaid 13's schema (zenuml) loses it as an unknown key.
            if (path.Count == 2 && path[1] == "theme" &&
                (path[0] == ThemeSection || path[0] == ThemeChainSection) && ConfigKeySchema.Knows(path[0], "theme")) {
                if (!isString && value is "null")
                    return false;
                if (!StateDiagram || (isString && !value.IsEmpty)) {
                    (string, SourceSpan) setting = (ThemeName(value), valueSpan ?? Span);
                    if (path[0] == ThemeSection)
                        ScopedTheme = setting;
                    else
                        SharedFlowchartTheme = setting;
                }
                return true;
            }
            if (IsFlowchartUseMaxWidth(path)) {
                FlowchartUseMaxWidth = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (path.Count == 1 && path[0] == "fontFamily") {
                FontFamily = value.ToString();
                FontFamilySpan = valueSpan ?? Span;
                return true;
            }
            // `layout`: the engine that lays the diagram out, whose own `lineHops` key then applies (Mermaid 13's hopStyle).
            if (path is ["layout"]) {
                Layout = value.ToString();
                LayoutSpan = valueSpan ?? Span;
                return false;
            }
            // `<section>.layout`: Mermaid 13's resolveAppearance (core/src/config/resolve.ts) puts a string one over the top-level key.
            if (path is [{ } section, "layout"] && (section == LayoutSections.First || section == LayoutSections.Second)) {
                if (isString) {
                    if (section == LayoutSections.First)
                        FirstSectionLayout = (value.ToString(), valueSpan ?? Span);
                    else
                        SecondSectionLayout = (value.ToString(), valueSpan ?? Span);
                }
                return false;
            }
            if (GridConfig.Owns(path)) {
                (Grid ??= new()).Take(path, value, valueSpan ?? Span, isString);
                return false;
            }
            if (path is ["tidyTree", "orientation"]) {
                TidyTreeOrientation = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsLineHops(path)) {
                if (path.Count == 1)
                    LineHops = (value.ToString(), Span, isString);
                else
                    SwimlaneLineHops = (value.ToString(), Span, isString);
                return false;
            }
            if (IsCurve(path)) {
                SourceSpan curveSpan = StateDiagram ? valueSpan ?? Span : Span;
                var setting = new CurveSetting(!isString && value is "null" ? CurveKind.Null : CurveName(value), curveSpan);
                if (path.Count == 1) {
                    RootCurve = setting;
                }
                // Each type with its own key reads it over the top-level one, and no other type's (Mermaid 13's curveResolver).
                else if (path[0] is "state" or "class" or "requirement" or "usecase" or "agentflow" or "eventmodeling") {
                    if (path[0] == OwnCurveSection)
                        Curve = setting;
                }
                else if (OwnCurveSection is not null) {
                    return false;
                }
                else if (path[0] == "swimlane") {
                    SwimlaneCurve = setting;
                }
                else {
                    Curve = setting;
                }

                return false;
            }
            if (IsWrap(path)) {
                if (path.Count == 1) {
                    Wrap = value.ToString();
                    WrapIsString = isString;
                    WrapSpan = valueSpan ?? Span;
                }
                else {
                    SequenceWrap = value.ToString();
                    SequenceWrapIsString = isString;
                    SequenceWrapSpan = valueSpan ?? Span;
                }
                return false;
            }
            if (IsMirrorActors(path)) {
                MirrorActors = value.ToString();
                MirrorActorsIsString = isString;
                MirrorActorsSpan = valueSpan ?? Span;
                return false;
            }
            if (IsShowNumbers(path)) {
                ShowNumbers = value.ToString();
                ShowNumbersIsString = isString;
                ShowNumbersSpan = valueSpan ?? Span;
                return false;
            }
            if (IsSequenceSize(path)) {
                SequenceSizes[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (path is ["flowchart", "subGraphTitleMargin"] && !value.IsEmpty && (isString || value is not "null")) {
                // The last value written counts: one that is no object leaves no side of an earlier one.
                _ = FlowchartSizes.Remove(SubGraphTitleMarginTop);
                _ = FlowchartSizes.Remove(SubGraphTitleMarginBottom);
            }
            if (IsFlowchartSize(path)) {
                // `groupTitlePosition` at the top level and `flowchart.subGraphTitleMargin`'s sides keep their whole path.
                string key = path switch {
                    ["groupTitlePosition"] => RootGroupTitlePosition,
                    ["class", _] => ClassGroupTitlePosition,
                    ["er", _] => ErGroupTitlePosition,
                    ["state", _] => StateGroupTitlePosition,
                    [_, _, "top"] => SubGraphTitleMarginTop,
                    [_, _, _] => SubGraphTitleMarginBottom,
                    _ => path[1],
                };
                FlowchartSizes[key] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (path is ["sankey", "nodeColors"] && (isString || value is not "null")) {
                SankeySizes["nodeColors"] = (value.ToString(), valueSpan ?? Span);
                return false;
            }
            if (IsSankeyLinkColor(path)) {
                SankeyLinkColor = value.ToString();
                SankeySpan = Span;
                return false;
            }
            if (IsSankeySize(path)) {
                SankeySizes[path[1]] = (value.ToString(), valueSpan ?? Span);
                return false;
            }
            if (IsSankeyLabel(path)) {
                switch (path[1]) {
                    case "showValues":
                        SankeyShowValues = value.ToString();
                        SankeyShowValuesSpan = valueSpan ?? Span;
                        SankeyShowValuesIsString = isString;
                        break;
                    case "prefix":
                        SankeyPrefix = (value.ToString(), valueSpan ?? Span, isString);
                        break;
                    case "suffix":
                        SankeySuffix = (value.ToString(), valueSpan ?? Span, isString);
                        break;
                    case "nodeAlignment":
                        SankeyAlignment = value.ToString();
                        SankeyAlignmentSpan = valueSpan ?? Span;
                        break;
                    case "labelStyle":
                        SankeyLabelStyle = (value.ToString(), valueSpan ?? Span, isString);
                        break;
                }
                return false;
            }
            if (IsPieOption(path)) {
                PieOptions[path[1]] = (value.ToString(), Span, isString);
                return false;
            }
            if (path.Count == 2 && path[0] == "eventmodeling" && path[1] is "padding" or "useMaxWidth") {
                EventModelingOptions[path[1]] = (value.ToString(), Span, isString);
                return false;
            }
            if (path.Count == 2 && path[0] == "gantt" && path[1] == "axisFormat") {
                // Mermaid 13 takes a string that is not empty (diagram-gantt layout/env.ts `textOf`).
                GanttAxisFormat = isString && !value.IsEmpty ? value.ToString() : null;
                return false;
            }
            if (path.Count == 2 && path[0] == "treeView" && path[1] == "defaultIconPack") {
                // Mermaid 13 takes a string and keeps its default, no pack, for anything else (diagram-treeview config.ts).
                TreeViewDefaultIconPack = isString && !value.IsEmpty ? value.ToString() : null;
                return false;
            }
            if (path.Count == 2 && path[0] == "ascii" && path[1] == "charset") {
                AsciiCharset = isString || value is not "null" ? value.ToString() : null;
                return false;
            }
            if (path.Count == 2 && path[0] == "ascii" && path[1] == "padding") {
                AsciiRoomy = value is "roomy";
                return false;
            }
            if (path.Count == 2 && path[0] == "ascii" && path[1] == "maxWidth") {
                // Mermaid 13 takes a number of at least one, rounded down (core ascii/options.ts).
                AsciiMaxWidth = !isString && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double columns) && columns >= 1
                    ? (int)Math.Min(columns, int.MaxValue) : 0;
                return false;
            }
            if (path.Count == 2 && path[0] == "agentflow") {
                AgentflowOptions[path[1]] = (value.ToString(), valueSpan ?? Span, isString);
                return false;
            }
            if (IsCartesianDimension(path)) {
                if (path[1] == "width") {
                    CartesianWidth = value.ToString();
                    CartesianWidthSpan = valueSpan ?? Span;
                }
                else {
                    CartesianHeight = value.ToString();
                    CartesianHeightSpan = valueSpan ?? Span;
                }
                return false;
            }
            if (IsCartesianOrientation(path)) {
                CartesianOrientation = value.ToString();
                CartesianOrientationSpan = valueSpan ?? Span;
                return false;
            }
            if (path.Count == 3 && path[0] == "sankey" && path[1] == "nodeColors" && SankeyNodeColors.Count < MaxVariables) {
                SankeyNodeColors[path[2]] = value.ToString();
                SankeySpan = Span;
                return false;
            }
            if (path.Count == 1 && path[0] == "theme" && (isString || value is not "null")) {
                // An empty name leaves the host's theme, or the default one.
                Theme = value.IsEmpty ? null : ThemeName(value);
                return !value.IsEmpty;
            }
            if (path.Count == 2 && path[0] == "themeVariables" && Variables.Count < MaxVariables) {
                // Mermaid takes a null for a variable that is not set.
                if (!isString && value is "null")
                    return false;
                Variables[path[1]] = value.ToString();
                VariableSpans[path[1]] = valueSpan ?? Span;
                return true;
            }
            if (path.Count == 3 && path[0] == "themeVariables" && path[2].Length > 0 && Variables.Count < MaxVariables) {
                string key = string.Concat(path[1], ".", path[2]);
                Variables[key] = value.ToString();
                VariableSpans[key] = valueSpan ?? Span;
                return true;
            }
            return false;
        }

        internal static void MergeC4BetaHidden(Span<Setting> numbers, ReadOnlySpan<char> value, SourceSpan span, bool yaml) {
            if (numbers.IsEmpty)
                return;
            ref Setting current = ref numbers[(int)Key.C4BetaHideStereotypes];
            byte before = current.Kind == Kind.Palette ? (byte)current.Value : (byte)0;
            current = new(before | C4BetaHiddenKinds(value, yaml), span, Kind.Palette);
        }

        /// <summary>Whether a key that reads one value, a number, a flag, a colour or a name, holds a list or an object: that value is kept to be named in a warning.</summary>
        internal static bool IsScalarOption(List<string> path) => IsPacketOption(path) || IsRadarFactor(path) || IsIshikawaPadding(path) || IsCynefinDescriptions(path)
            || IsCynefinSize(path) || IsCynefinBoundaryOption(path) || IsQuadrantOption(path) || IsKanbanSize(path) || IsVennOption(path) || Option(path) != Key.None;
        internal static bool IsLineHops(List<string> path) => path is ["lineHops"] or ["swimlane", "lineHops"];
        internal static bool IsSvgWidth(List<string> path) => path.Count == 2 && path[1] == "useMaxWidth";
        internal static bool IsCurve(List<string> path) => (path.Count == 1 && path[0] == "curve")
            || (path.Count == 2 && path[0] is "flowchart" or "swimlane" or "state" or "class" or "requirement" or "usecase" or "agentflow" or "eventmodeling" && path[1] == "curve");

        /// <summary>The section of a type's own curve key (<c>state.curve</c>, <c>class.curve</c>, …), or null for flowchart's.</summary>
        private string? OwnCurveSection => StateDiagram ? "state" : Profile.Family switch {
            DiagramFamily.Agentflow => "agentflow",
            DiagramFamily.EventModeling => "eventmodeling",
            _ => Profile.SvgSection is "class" or "requirement" or "usecase" ? Profile.SvgSection : null,
        };
        internal static bool IsFlowchartSize(List<string> path) => (path.Count == 2 && path[0] == "flowchart" && path[1] is "wrappingWidth" or "minNodeWidth" or "padding" or "stepNumbers"
            or "nodeSpacing" or "rankSpacing" or "diagramPadding" or "titleTopMargin" or "inheritDir" or "groupTitlePosition")
            || path is ["groupTitlePosition"] or ["flowchart", "subGraphTitleMargin"] or ["flowchart", "subGraphTitleMargin", "top" or "bottom"] or ["class" or "er" or "state", "groupTitlePosition"];
        /// <summary>The keys <see cref="FlowchartSizes"/> holds the top-level <c>groupTitlePosition</c>, the class, ER and state ones and <c>flowchart.subGraphTitleMargin</c>'s sides under.</summary>
        internal const string RootGroupTitlePosition = "$groupTitlePosition", ClassGroupTitlePosition = "class.groupTitlePosition",
            ErGroupTitlePosition = "er.groupTitlePosition", StateGroupTitlePosition = "state.groupTitlePosition", SubGraphTitleMarginTop = "subGraphTitleMargin.top", SubGraphTitleMarginBottom = "subGraphTitleMargin.bottom";
        internal static bool IsFlowchartUseMaxWidth(List<string> path) => path.Count == 2 && path[0] == "flowchart" && path[1] == "useMaxWidth";
        internal static bool IsWrap(List<string> path) => (path.Count == 1 && path[0] == "wrap")
            || (path.Count == 2 && path[0] == "sequence" && path[1] == "wrap");
        internal static bool IsMirrorActors(List<string> path) => path.Count == 2 && path[0] == "sequence" && path[1] == "mirrorActors";
        internal static bool IsShowNumbers(List<string> path) => path.Count == 2 && path[0] == "sequence" && path[1] == "showSequenceNumbers";
        internal static bool IsSequenceSize(List<string> path) => (path.Count == 1 && path[0] == "fontSize")
            || (path.Count == 2 && path[0] == "sequence" && path[1] is "width" or "height" or "actorMargin" or "wrapPadding"
            or "diagramMarginX" or "diagramMarginY" or "bottomMarginAdj" or "activationWidth" or "noteMargin" or "boxMargin"
            or "boxTextMargin" or "labelBoxWidth" or "labelBoxHeight" or "rightAngles" or "hideUnusedParticipants" or "messageAlign" or "noteAlign"
            or "actorFontSize" or "messageFontSize" or "noteFontSize" or "actorFontFamily" or "messageFontFamily" or "noteFontFamily"
            or "actorFontWeight" or "messageFontWeight" or "noteFontWeight");
        internal static bool IsSequenceUseMaxWidth(List<string> path) => path.Count == 2 && path[0] == "sequence" && path[1] == "useMaxWidth";
        internal static bool IsPacketOption(List<string> path) => path.Count == 2 && path[0] == "packet" && path[1] is
            "rowHeight" or "bitWidth" or "bitsPerRow" or "paddingX" or "paddingY" or "showBits" or "bitOrder";
        internal static bool IsRadarFactor(List<string> path) => path.Count == 2 && path[0] == "radar" && path[1] is
            "axisScaleFactor" or "axisLabelFactor" or "curveTension" or "width" or "height"
            or "marginTop" or "marginRight" or "marginBottom" or "marginLeft";
        internal static bool IsIshikawaPadding(List<string> path) => path.Count == 2 && path[0] == "ishikawa" && path[1] == "diagramPadding";
        internal static bool IsGitMainBranchName(List<string> path) => path.Count == 2 && path[0] == "gitGraph" && path[1] == "mainBranchName";
        internal static bool IsCynefinDescriptions(List<string> path) => path.Count == 2 && path[0] == "cynefin" && path[1] == "showDomainDescriptions";
        internal static bool IsCynefinSize(List<string> path) => path.Count == 2 && path[0] == "cynefin" && path[1] is "width" or "height" or "padding";
        internal static bool IsCynefinBoundaryOption(List<string> path) => path.Count == 2 && path[0] == "cynefin" && path[1] is "boundaryAmplitude" or "seed";
        internal static bool IsQuadrantOption(List<string> path) => path.Count == 2 && path[0] == "quadrantChart" && path[1] is
            "chartWidth" or "chartHeight" or "titleFontSize" or "titlePadding" or "quadrantPadding" or "xAxisLabelPadding" or "yAxisLabelPadding"
            or "xAxisLabelFontSize" or "yAxisLabelFontSize" or "quadrantLabelFontSize" or "quadrantTextTopPadding" or "pointTextPadding"
            or "pointLabelFontSize" or "pointRadius" or "quadrantInternalBorderStrokeWidth" or "quadrantExternalBorderStrokeWidth" or "xAxisPosition" or "yAxisPosition";
        internal static bool IsKanbanSize(List<string> path) => path.Count == 2 && path[0] == "kanban" && path[1] is "padding" or "sectionWidth";
        internal static bool IsJourneyOption(List<string> path) => path.Count == 2 && path[0] == "journey" && Option(path) != Key.None;
        internal static bool IsC4Option(List<string> path) => path.Count == 2 && path[0] == "c4" && Option(path) != Key.None;
        internal static bool IsC4BetaOption(List<string> path) => path.Count == 2 && path[0] == "c4beta" && Option(path) != Key.None;
        internal static bool IsStateOption(List<string> path) => path.Count == 2 && path[0] == "state" && Option(path) != Key.None;
        internal static bool IsJsonOption(List<string> path) => path.Count == 2 && path[0] == "json" && Option(path) != Key.None;
        internal static bool IsCartesianVisibility(List<string> path) => path.Count is 2 or 3 && path[0] == "xyChart" && Option(path) != Key.None;
        internal static bool IsKanbanTicketUrl(List<string> path) => path.Count == 2 && path[0] == "kanban" && path[1] == "ticketBaseUrl";
        internal static bool IsVennOption(List<string> path) => path.Count == 2 && path[0] == "venn" && path[1] is "width" or "height" or "padding" or "theme" or "useDebugLayout";
        internal static bool IsSankeyLinkColor(List<string> path) => path.Count == 2 && path[0] == "sankey" && path[1] == "linkColor";
        internal static bool IsSankeySize(List<string> path) => path.Count == 2 && path[0] == "sankey" && path[1] is "width" or "height" or "nodeWidth" or "nodePadding";
        internal static bool IsSankeyLabel(List<string> path) => path.Count == 2 && path[0] == "sankey" && path[1] is "showValues" or "prefix" or "suffix" or "nodeAlignment" or "labelStyle";
        internal static bool IsPieOption(List<string> path) => path.Count == 2 && path[0] == "pie" && path[1] is "donutHole" or "textPosition" or "legendPosition" or "highlightSlice";
        internal static bool IsCartesianDimension(List<string> path) => path.Count == 2 && path[0] == "xyChart" && path[1] is "width" or "height";
        internal static bool IsCartesianOrientation(List<string> path) => path.Count == 2 && path[0] == "xyChart" && path[1] == "chartOrientation";
        internal static bool IsXYPalette(List<string> path) => (path.Count == 2 && path[0] == "themeVariables" && path[1] is "xyChartPlotColorPalette" or "plotColorArray")
            || (path.Count == 3 && path[0] == "themeVariables" && path[1] == "xyChart" && path[2] == "plotColorPalette");
    }
}
