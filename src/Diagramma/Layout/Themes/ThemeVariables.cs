using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid's theme files as calculations: a variable set by the source wins, others follow from those before them. Only what
/// is drawn is calculated.
/// </summary>
internal sealed partial class ThemeVariables {
    private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");
    private readonly IReadOnlyDictionary<string, string>? _set;
    private readonly bool _mermaid13;
    private bool _darkPie;
    /// <summary>Mermaid 13's canvasTextColor: the theme's primaryTextColor, but for classic's own.</summary>
    private int? _canvasText;
    private bool _darkKanban;
    private int _backdrop = 0xffffff;
    private int _quadrantBase;
    private int? _baseTertiary, _baseTertiaryBorder;
    private int? _baseSecondary;
    /// <summary>base's <c>primaryBorderColor</c>, which it derives from <c>primaryColor</c>.</summary>
    private int _primaryBorder, _primaryText;
    /// <summary>The classic default theme writes its darker scale slots 0 and 3 in white (v12 theme-default cScaleLabel0, 3).</summary>
    private bool _defaultTimeline;
    /// <summary>Neutral labels slots 0 and 2 in its <c>cScale1</c> (v12 theme-neutral.js).</summary>
    private bool _neutralTimeline;
    private bool _forest;
    /// <summary>The theme's <c>scaleLabelColor</c>: forest's black, neutral's #333333, base's <c>primaryTextColor</c>.</summary>
    private int _scaleLabel;
    private int[]? _gitInverse;

    private ThemeVariables(IReadOnlyDictionary<string, string>? set, bool mermaid13) {
        (_set, _mermaid13) = (set, mermaid13);
        _darkKanban = DarkMode;
    }

    /// <summary>A variable's color: the one set, else the calculated one. An <c>rgba()</c> is mixed with the background.</summary>
    private int V(string name, int otherwise) =>
        _set is not null && _set.TryGetValue(name, out string? text) && TryColor(text, _backdrop, out int color) ? color : otherwise;

    private bool HasColor(string name) =>
        _set is not null && _set.TryGetValue(name, out string? text) && TryColor(text, _backdrop, out _);

    private int? OptionalColor(string name) =>
        _set is not null && _set.TryGetValue(name, out string? text) && TryColor(text, _backdrop, out int color) ? color : null;

    /// <summary>A flag variable written <c>true</c> or <c>false</c>; <see langword="null"/> when unset or anything else.</summary>
    private bool? Flag(string name) =>
        _set is not null && _set.TryGetValue(name, out string? text) ? text.Trim() switch { "true" => true, "false" => false, _ => null } : null;

    /// <summary>A length variable in pixels, written bare or with <c>px</c>; <see langword="null"/> when unset or unreadable.</summary>
    private float? Length(string name) {
        if (_set is null || !_set.TryGetValue(name, out string? text))
            return null;
        ReadOnlySpan<char> value = text.AsSpan().Trim();
        if (value.EndsWith("px", StringComparison.Ordinal))
            value = value[..^2];
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number) && number is >= 0 and <= 256 ? number : null;
    }

    /// <summary>
    /// Mermaid 13's class marker variables over the family's (diagram-class render/markers.ts markers): the hollow and filled
    /// outlines up to 4, the extension's length up to 24, and the gaps. With them its <c>strokeWidth</c>, which every type but
    /// classic requirement outlines its boxes and draws its lines in (diagram-requirement theme/table.ts pins that one's).
    /// </summary>
    private ThemeTokens AuthoredTokens(ThemeTokens tokens) {
        if (Length("strokeWidth") is >= 0 and var stroke)
            tokens = tokens with { StrokeWidth = stroke, RelationStrokeWidth = tokens.Family == ThemeFamily.Classic ? 1 : null };
        if (Length("diamondRadius") is >= 0 and var tip)
            tokens = tokens with { DiamondRadius = tip };
        if (Length("radius") is { } radius)
            tokens = tokens with { Radius = radius };
        HeadTokens h = tokens.Heads;
        var heads = new HeadTokens(Length("circleArrowheadSize") ?? h.CircleSize, Length("circleArrowheadGap") ?? h.CircleGap,
            Length("crossArrowheadSize") ?? h.CrossSize, Length("crossArrowheadGap") ?? h.CrossGap, Length("crossArrowheadStrokeWidth") ?? h.CrossStroke);
        if (heads != h)
            tokens = tokens with { Heads = heads };
        float? hollow = Length("classMarkerStrokeWidth"), filled = Length("classFilledMarkerStrokeWidth"), length = Length("extensionMarkerLength"),
            extension = Length("extensionMarkerGap"), composition = Length("compositionMarkerGap"), dependency = Length("dependencyMarkerGap");
        if (hollow is null && filled is null && length is null && extension is null && composition is null && dependency is null)
            return tokens;
        ClassMarkerTokens m = tokens.ClassMarkers;
        return tokens with {
            ClassMarkers = new(MathF.Min(4, hollow ?? m.HollowWidth), MathF.Min(4, filled ?? m.FilledWidth), MathF.Min(24, length ?? m.ExtensionLength),
            extension ?? m.ExtensionGap, composition ?? m.CompositionGap, dependency ?? m.DependencyGap)
        };
    }

    /// <summary>Whether the author sets <c>darkMode: true</c>.</summary>
    private bool DarkMode => _set is not null && _set.TryGetValue("darkMode", out string? mode) && mode is "true";

    /// <summary>
    /// Mermaid 13's <c>cScaleLabel&lt;n&gt;</c> of a theme: the classic family's and an author's, else the primary text on a light
    /// scale; on a dark theme's pale scale the slot's own colour 75 % darker, and on its dark one the primary text where it reads
    /// (core theme/specs redux-dark-color.ts, redux-dark.ts; 13.0.0 leaves neo-dark's one pale slot, 1.3 to 1, to the text colour).
    /// </summary>
    internal static int ScaleLabel(DiagramTheme theme, int index, int fill) =>
        theme.Tokens.Family != ThemeFamily.Neo && theme.TimelineClassicLabels is { } labels ? labels[index % labels.Count].Rgb
            : theme.TimelineSlots?[36 + (index % 12)] is int authored ? authored
            : theme.IsDark != true ? theme.SlotInk
            : theme.ReduxColorSlots ? Adjust(fill, 0, 0, -75) : PixelChart.ReadableOn(theme.SlotInk, fill, theme.ScaleLabelInk is null ? 4.5 : 3);

    /// <summary>
    /// Mermaid 13's <c>cScaleLabel</c> (core/src/theme/specs): classic pins white in slots 0 and 3 and black elsewhere; neutral
    /// takes <c>cScale1</c> in slots 0 and 2; the others the label ink <c>scaleLabelColor</c>: forest black, neutral #333333, base
    /// its <c>primaryTextColor</c>, classic-dark #d3d3d3.
    /// </summary>
    private static System.Collections.ObjectModel.ReadOnlyCollection<RgbaColor> Colors(int[] colors) => Array.AsReadOnly(Array.ConvertAll(colors, static color => (RgbaColor)color));

    private int[] TimelineLabels(int[] scale) {
        int[] colors = new int[12];
        bool darkMode = DarkMode;
        for (int i = 0; i < colors.Length; i++) {
            colors[i] = V($"cScaleLabel{i}", _darkPie ? V("scaleLabelColor", darkMode ? 0x000000 : 0xd3d3d3) : _defaultTimeline ? i is 0 or 3 ? 0xffffff : 0x000000
                : _neutralTimeline && i is 0 or 2 ? scale[1] : V("scaleLabelColor", darkMode && _neutralTimeline ? 0x000000 : _scaleLabel));
        }

        return colors;
    }

    /// <summary>
    /// Mermaid 13's <c>gitBranchLabel0</c> (core/src/theme/specs): classic white, neutral #333333, classic-dark #d3d3d3 inverted,
    /// forest its <c>scaleLabelColor</c> inverted and base that ink itself, black under <c>darkMode</c>.
    /// </summary>
    private int GitRootLabel() => _darkPie ? 0x2c2c2c : _defaultTimeline ? 0xffffff : _neutralTimeline ? 0x333333
        : _forest ? Invert(V("scaleLabelColor", _scaleLabel)) : V("scaleLabelColor", DarkMode ? 0x000000 : _scaleLabel);

    /// <summary>Mermaid 13's <c>cScaleInv</c>: classic's own list, forest's scale turned half round, the others' inverted (core/src/theme/specs).</summary>
    private int[] TimelineRules(int[] scale) {
        int[] defaults = [0xffffb9, 0xababff, 0xd0b9ff, 0xdcffb9, 0xb9ffb9, 0xb9ffdc,
            0xb9ffff, 0xb9dcff, 0xdcb9ff, 0xffb9dc, 0xffb9b9, 0xffdcb9];
        int[] colors = new int[12];
        // Base and forest darken an author's slot as they do their own before they take its inverse (specs/base-scales.ts `darkenedScale`).
        int step = _darkPie || _neutralTimeline ? 0 : _forest ? -10 : DarkMode ? -75 : -25;
        for (int i = 0; i < colors.Length; i++) {
            int slot = step != 0 && !_defaultTimeline && HasColor($"cScale{i}") ? Adjust(scale[i], 0, 0, step) : scale[i];
            colors[i] = V($"cScaleInv{i}", _defaultTimeline && !_darkPie ? defaults[i] : _forest ? Adjust(slot, 180) : Invert(slot));
        }
        return colors;
    }

    private int[] Quadrants() => QuadrantSteps(V("canvasItemBkg", _quadrantBase));

    /// <summary>The four fills, each a step lighter than <paramref name="from"/> and not than the author's first (diagram-quadrant theme/table.ts <c>fills</c>).</summary>
    private int[] QuadrantSteps(int from) {
        return [V("quadrant1Fill", from), V("quadrant2Fill", Lighter(from, 5)), V("quadrant3Fill", Lighter(from, 10)), V("quadrant4Fill", Lighter(from, 15))];

        static int Lighter(int color, int amount) {
            return (Math.Min(255, ((color >> 16) & 255) + amount) << 16) |
            (Math.Min(255, ((color >> 8) & 255) + amount) << 8) |
            Math.Min(255, (color & 255) + amount);
        }
    }

    private int? QuadrantText(string name, int adjustment = 0) {
        int? canvas = HasColor("canvasTextColor") ? V("canvasTextColor", 0) : _canvasText;
        if (canvas is int color) {
            int amount = adjustment;
            canvas = (Math.Max(0, ((color >> 16) & 255) - amount) << 16) |
                (Math.Max(0, ((color >> 8) & 255) - amount) << 8) |
                Math.Max(0, (color & 255) - amount);
        }
        return HasColor(name) ? V(name, 0) : canvas;
    }

    private int PacketColor(string name, string qualified, int otherwise) =>
        V(name, V(qualified, otherwise));

    private int? XYColor(string name, string qualified, bool canvasText = true) {
        int? canvas = !canvasText ? null : HasColor("canvasTextColor") ? V("canvasTextColor", 0) : _canvasText;
        if (HasColor(qualified))
            canvas = V(qualified, 0);
        return HasColor(name) ? V(name, 0) : canvas;
    }

    /// <summary>
    /// The theme with the gradient that Mermaid 13 strokes outlines with: always in the neo themes, unless <c>useGradient</c> is false, and in any other
    /// where it is true. <paramref name="refused"/> says which variables are not what they should be.
    /// </summary>
    internal static DiagramTheme WithGradient(DiagramTheme theme, IReadOnlyDictionary<string, string>? variables, out (bool Use, bool Start, bool Stop) refused) {
        refused = default;
        bool on = theme.Tokens.Family == ThemeFamily.Neo;
        if (variables is not null && variables.TryGetValue("useGradient", out string? flag)) {
            ReadOnlySpan<char> value = flag.AsSpan().Trim();
            if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
                on = true;
            else if (value.Equals("false", StringComparison.OrdinalIgnoreCase))
                on = false;
            else
                refused.Use = true;
        }
        if (!on)
            return theme.Gradient is null ? theme : theme with { Gradient = null };
        bool classic = theme.Tokens.Family == ThemeFamily.Classic;
        return theme with {
            Gradient = new(
            Stop("gradientStart", (classic ? theme.PrimaryBorder ?? theme.NodeStroke : 0x0042eb).Rgb, out refused.Start),
            Stop("gradientStop", (classic ? theme.SecondaryBorder ?? theme.ClusterStroke : 0xeb0042).Rgb, out refused.Stop), theme.NodeStroke.Rgb)
        };

        RgbaColor Stop(string key, int own, out bool isRefused) {
            isRefused = false;
            if (variables is null || !variables.TryGetValue(key, out string? value))
                return new(own);
            if (CssColor.TryRead(value, out RgbaColor ink))
                return ink;
            isRefused = true;
            return new(own);
        }
    }

    internal static DiagramTheme? Calculate(string name, IReadOnlyDictionary<string, string>? set = null, bool mermaid13 = false, bool deriveJourney = true) {
        // Mermaid's default without variables is precomputed (ThemeTable), so a render does not derive it.
        if (set is null && !mermaid13 && deriveJourney && name == "default")
            return DiagramTheme.Mermaid12;
        int kind = Derived.Calculated | (mermaid13 ? Derived.Mermaid13 : 0) | (deriveJourney ? Derived.Journey : 0);
        if (Derived.TryGet(kind, name, null, set, out DiagramTheme? known))
            return known;
        DiagramTheme? theme = Derive(name, set, mermaid13, deriveJourney);
        Derived.Add(kind, name, null, set, theme);
        return theme;
    }

    /// <summary>What <see cref="Derive"/> asks for with any theme, and the variables that are read elsewhere, sorted.</summary>
    internal static string[] Names() {
        var asked = new Asked();
        foreach (string name in (ReadOnlySpan<string>)["default", "dark", "base", "forest", "neutral"])
            _ = Derive(name, asked, mermaid13: true, deriveJourney: true);
        asked.Names.UnionWith(ThemeVariableKinds.Names());
        return [.. asked.Names.Select(name => char.IsAsciiDigit(name[^1]) ? name.TrimEnd([.. "0123456789"]) + "#" : name).Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>Has nothing, and remembers what it was asked for.</summary>
    private sealed class Asked : IReadOnlyDictionary<string, string> {
        internal HashSet<string> Names { get; } = new(StringComparer.Ordinal);

        public string this[string key] => throw new KeyNotFoundException();
        public IEnumerable<string> Keys => [];
        public IEnumerable<string> Values => [];
        public int Count => 0;
        public bool ContainsKey(string key) => !Names.Add(key) && false;
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value) {
            Names.Add(key);
            value = null;
            return false;
        }
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => Enumerable.Empty<KeyValuePair<string, string>>().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal static DiagramTheme? Derive(string name, IReadOnlyDictionary<string, string>? set, bool mermaid13, bool deriveJourney) {
        var variables = new ThemeVariables(set, mermaid13);
        // Mermaid 13's `classic` and `classic-dark` are v12's `default` and `dark`.
        string palette = name switch { "classic" => "default", "classic-dark" => "dark", _ => name };
        // Mermaid 13's canvasTextColor follows primaryTextColor (core/src/theme/spec.ts); only classic pins it (specs/classic.ts).
        if (mermaid13)
            variables._canvasText = name switch { "classic" => 0x131300, "default" => variables.V("primaryTextColor", 0x1f2240), _ => null };
        DiagramTheme? theme = palette switch {
            "default" => variables.Default(),
            "dark" => variables.Dark(),
            "forest" => variables.Forest(),
            "neutral" => variables.Neutral(),
            "base" => variables.Base(),
            _ => null,
        };
        bool modern = mermaid13 && name is "default" or "dark";
        (int tertiary, int tertiaryBorder) = variables.TertiaryColors(palette, modern);
        if (theme is null)
            return null;
        int primaryText = palette == "base" ? mermaid13 ? variables._primaryText : theme.NodeText.Rgb : variables.V("primaryTextColor", palette switch {
            "forest" => 0x321b67,
            "neutral" => 0x111111,
            "dark" => 0xe0dfdf,
            _ => 0x131300
        });
        (int? secondaryBorder, int? secondaryText) = modern ? palette == "dark" ? (null, 0xb9b7b7) : (0xadadad, null) : variables.SecondaryColors(palette, primaryText);
        theme = theme with {
            IsDark = palette == "dark",
            DarkRules = variables.DarkMode,
            Journey = deriveJourney ? variables.DerivedJourney(palette, theme.Journey) : theme.Journey,
            // Mermaid 13 borders an architecture group in `inline(calloutBorder, primaryBorderColor)` (diagram-architecture
            // theme/table.ts): the author's primaryBorderColor, else the classic theme's callout border (core/src/theme/specs
            // classic.ts, and scales.ts `gitLabelRules` in forest.ts, neutral.ts and classic-dark.ts); base's is its border.
            ArchitectureGroupBorder = theme.ArchitectureGroupBorder ?? (modern || (palette is "base" && !variables.HasColor("primaryBorderColor")) ? null
                : variables.V("primaryBorderColor", palette switch { "forest" => 0xabb594, "neutral" => 0xd4d4d4, "dark" => 0xcccccc, _ => 0xc7c7f1 })),
            // Mermaid 13's primaryBorderColor and primaryTextColor (specs/classic.ts, forest.ts, neutral.ts, classic-dark.ts, base.ts).
            PrimaryBorder = palette == "base" ? variables._primaryBorder
                : variables.V("primaryBorderColor", palette switch { "forest" => 0xabb594, "neutral" => 0xd4d4d4, "dark" => 0xcccccc, _ => 0xc7c7f1 }),
            PrimaryText = primaryText,
            // A git tag's text and ground are the theme's callout (core specs/classic.ts calloutTextColor, calloutBkg): the primary
            // text on the primary colour, pinned in classic.
            GitTagLabel = modern || !mermaid13 || variables.HasColor("gitTagLabelColor") ? theme.GitTagLabel : palette == "default" ? 0x131300 : primaryText,
            GitTagLabelBackground = modern ? null : palette switch {
                "default" => 0xececff,
                "forest" => variables.V("primaryColor", 0xcde498),
                "neutral" => variables.V("primaryColor", 0xeeeeee),
                "dark" => variables.V("primaryColor", 0x1f2020),
                _ => variables.V("primaryColor", 0xfff4dd)
            },
            // Mermaid 13 fills a colourless sequence `rect` in rectBkgColor (diagram-sequence theme/table.ts): canvasItemBkg3, which
            // classic pins at #f9ffec (specs/classic.ts) and the other classic themes and dark take from tertiaryColor; the light
            // redux family darkens the background 4.
            SequenceActorRadius = variables.Length("actorRadius") is >= 0 and var actorRadius ? actorRadius : null,
            SequenceLabelBoxExtraHeight = variables.Length("labelBoxExtraHeight") is >= 0 and var extraHeight ? extraHeight : null,
            SequenceMessageEndGap = variables.Length("messageEndGap") is >= 0 and var endGap ? endGap : null,
            SequenceActorFooterPadding = variables.Length("actorFooterPadding") is >= 0 and var footerPadding ? footerPadding : null,
            SequenceGlyphBand = variables.Length("actorGlyphBand"),
            SequenceRectFill = variables.HasColor("rectBkgColor") ? variables.V("rectBkgColor", tertiary)
                : modern && palette != "dark" ? Adjust(theme.Background.Rgb, 0, 0, -4) : palette == "default" && !modern ? 0xf9ffec : tertiary,
            // Mermaid 13's classText is primaryTextColor in the classic family (diagram-class theme/table.ts): classic #131300.
            ClassText = theme.ClassText ?? (modern ? null : primaryText),
            // Mermaid 13's default and dark themes take the modern arrowheads (specs/geometry.ts); the classic family its own.
            ArrowheadGap = variables.Length("arrowheadGap") ?? (modern ? ModernArrowheadGap : 0),
            ArrowheadLength = variables.Length("arrowheadLength") ?? (modern ? ModernArrowheadLength : 8),
            ArrowheadWidth = variables.Length("arrowheadWidth") ?? (modern ? ModernArrowheadWidth : 8),
            // and the indigo family's tokens (specs/default.ts, dark.ts); the classic family its own (specs/classic-geometry.ts).
            Tokens = variables.AuthoredTokens(modern ? ThemeTokens.Indigo : ThemeTokens.Classic),
            EntityRows = modern ? null : variables.EntityRows(palette, theme.NodeFill.Rgb),
            GitBranchLabels = mermaid13 && !modern ? Colors(variables.GitLabels(palette, theme.Git)) : null,
            GitInverse = mermaid13 && !modern && variables._gitInverse is { } inverses ? Colors(inverses) : null,
            GitCommitLabel = variables._baseSecondary is { } badge && !modern ? (badge, variables.V("secondaryTextColor", Invert(badge))) : null,
            Tertiary = tertiary,
            TertiaryBorder = tertiaryBorder,
            // v12 theme-*.js nestedBkg: classic and forest #f0f0f0, neutral #f4f4f4, base tertiaryColor, classic-dark #555555.
            StateNestedFill = modern ? null : variables.V("nestedBkg", palette switch {
                "neutral" => 0xf4f4f4,
                "base" => tertiary,
                "dark" => 0x555555,
                _ => 0xf0f0f0
            }),
            SecondaryBorder = secondaryBorder,
            SecondaryText = secondaryText,
            Railroad = variables.RailroadColors(!mermaid13 || modern ? null : palette switch {
                "forest" => 0xcdffb2,
                "neutral" => 0xfcfcfc,
                "dark" => Adjust(theme.NodeFill.Rgb, 0, 0, 16),
                _ => 0xffffde
            }),
            Usecase = variables.UsecaseColors(),
            State = variables.StateColors(),
            Wardley = variables.WardleyColors(palette, modern, theme, primaryText),
            Cynefin = variables.CynefinColors(palette, modern, theme, primaryText),
            BlockCompositeClusterPaint = variables.Flag("blockCompositeClusterPaint") ?? !modern,
            // `titleColor || tertiaryTextColor`, else `tertiaryColor` inverted (diagram-venn theme/table.ts); only `base` writes no title colour here.
            VennTitleText = variables.OptionalColor("vennTitleTextColor") ?? (mermaid13 && palette == "base" && !variables.HasColor("titleColor")
                ? variables.V("tertiaryTextColor", Invert(tertiary)) : null),
            VennSetText = variables.OptionalColor("vennSetTextColor"),
            ZenUml = variables.ZenUmlColors(palette, modern, theme),
            TimelineSlots = variables.TimelineSlotColors(),
            Timeline = variables.TimelineVariables(),
            ClusterWidth = variables.Length("clusterStrokeWidth") is >= 0 and var frame ? frame : null,
            Arrowhead = variables.OptionalColor("arrowheadColor"),
            FlowchartSymbol = variables.OptionalColor("flowchartSymbolColor"),
            FlowchartEmbedFrame = variables.OptionalColor("flowchartEmbedFrameBkg"),
            ArchitectureEdgeWidth = variables.Length("archEdgeWidth") is >= 0 and var archEdge ? archEdge : null,
            ArchitectureGroupBorderWidth = variables.Length("archGroupBorderWidth") is >= 0 and var archGroup ? archGroup : null,
            ClassTerminalFontSize = variables.Length("classTerminalFontSize") is > 0 and var terminal ? terminal : null,
        };
        return mermaid13 && !modern ? variables.ClassicRoles(theme, palette, primaryText) : theme;
    }

    /// <summary>
    /// What Mermaid 13's gantt, sequence, use case and pie themes derive in the classic family (each diagram's theme/table.ts): gantt
    /// bars in <c>mainBkg</c> outlined in <c>primaryBorderColor</c>, bands that move it from the page, and dark text on a critical bar.
    /// </summary>
    private DiagramTheme ClassicRoles(DiagramTheme theme, string palette, int primaryText) {
        bool dark = palette == "dark" || theme.IsDark == true;
        int main = theme.NodeFill.Rgb, text = theme.Text.Rgb, active = V("activeTaskBkgColor", Adjust(main, 0, 0, 23)), critical = V("critBkgColor", dark ? 0x990000 : 0xff0000);
        int section = V("sectionBkgColor", dark ? Adjust(main, 0, 0, -15) : Mix(0, Adjust(main, 0, 0, -10), 0.18)), task = V("taskTextColor", text);
        int link = V("linkInkColor", palette switch { "dark" => 0xd3d3d3, "base" or "default" => text, _ => 0x333333 });
        // The guide line of a theme is a colour of its own, which `lineColor` leaves alone; base takes the line (core/src/theme/specs).
        int guide = V("guideLineColor", (palette switch { "default" => 0x333333, "dark" => 0xd3d3d3, "forest" => 0x000000, "neutral" => 0x666666, _ => theme.Line }).Rgb);
        return theme with {
            Task = V("taskBkgColor", main),
            // neutral's own #bbbbbb is v12's; Mermaid 13 fills a done bar lightgrey in every classic theme.
            TaskDone = V("doneTaskBkgColor", palette == "neutral" ? 0xd3d3d3 : theme.TaskDone.Rgb),
            TaskActive = active,
            TaskCritical = critical,
            GanttTaskBorder = V("taskBorderColor", (theme.PrimaryBorder ?? theme.NodeStroke).Rgb),
            GanttSection = section,
            GanttSection2 = V("sectionBkgColor2", section),
            // The active outline and the `vert` marker take the classic family's guide line (diagram-gantt theme/table.ts).
            GanttActiveBorder = V("activeTaskBorderColor", guide),
            GanttVertical = V("vertLineColor", guide),
            // An edge's label is in the author's text colour where it reads on its tag, else black or white (each type's <type>EdgeLabelColor).
            EdgeLabelText = theme.EdgeLabelText ?? (HasColor("textColor") ? Pixels.Drawing.PixelChart.ReadableOn(text, (theme.EdgeLabelBackground ?? theme.Background).Rgb) : null),
            // classic and classic-dark pin the line of an event model's arrows, and classic-dark that of an architecture's edges.
            CanvasLine = palette switch { "default" => 0x333333, "dark" => 0xd3d3d3, _ => null },
            ArchitectureEdge = theme.ArchitectureEdge ?? (palette == "dark" ? V("defaultLinkColor", 0xd3d3d3) : OptionalColor("defaultLinkColor")),
            ArchitectureGroupBorder = theme.ArchitectureGroupBorder ?? theme.PrimaryBorder,
            Heading = theme.Text != theme.Title ? theme.Text.Rgb : null,
            // A commit's id stands on the secondary colour, in an ink the theme writes (specs/scales.ts gitLabelRules, classic.ts).
            GitCommitLabel = theme.GitCommitLabel ?? palette switch {
                "forest" => (V("secondaryColor", 0xcdffb2), V("secondaryTextColor", 0x32004d)),
                "neutral" => (V("secondaryColor", 0xfcfcfc), V("secondaryTextColor", 0x030303)),
                "dark" => (V("secondaryColor", Adjust(0x1f2020, 0, 0, 16)), V("secondaryTextColor", Invert(Adjust(0x1f2020, 0, 0, 16)))),
                "default" => (0xffffde, 0x000021),
                _ => null
            },
            GanttTaskText = task,
            GanttTaskTextDark = V("taskTextDarkColor", dark ? PixelChart.ReadableOn(text, active) : text),
            GanttTaskTextOutside = V("taskTextOutsideColor", text),
            GanttCriticalText = V("critTextColor", PixelChart.ReadableOn(task, critical)),
            SequenceSignal = V("signalColor", link),
            SequenceSignalText = V("signalTextColor", link),
            SequenceFragmentBorder = palette == "forest" ? V("labelBoxBorderColor", 0x326932) : theme.SequenceFragmentBorder,
            // An actor takes the participant's colours, softer than a node's border in forest and neutral.
            Usecase = theme.Usecase with { Text = primaryText, ActorFill = (theme.Usecase.ActorFill ?? theme.ActorFill).Rgb, ActorStroke = (theme.Usecase.ActorStroke ?? theme.ActorStroke).Rgb },
            PieTitle = palette == "default" ? V("pieTitleTextColor", 0x000000) : theme.PieTitle,
            PieLegend = palette == "default" ? V("pieLegendTextColor", 0x000000) : theme.PieLegend,
        };
    }

    /// <summary>
    /// Mermaid 13's <c>tertiaryColor</c> and <c>tertiaryBorderColor</c>: each theme's own (specs/classic.ts, forest.ts, neutral.ts,
    /// classic-dark.ts, redux.ts and redux-dark-values.ts; base derives the colour from <c>primaryColor</c>), and a border the theme
    /// does not write, or one for an authored colour, mixed from it as spec.ts <c>LIGHT_RULES</c> and <c>DARK_RULES</c> do.
    /// </summary>
    private (int Fill, int Border) TertiaryColors(string palette, bool modern) {
        bool dark = palette == "dark";
        (int fill, int? border) = modern ? dark ? (0x201f1f, 0x060606) : (0xffffff, null) : palette switch {
            "default" => (0xf9ffec, 0xe3f1c7),
            "forest" => (0xe1efc0, 0xc3cab2),
            "neutral" => (0xeeeeee, 0xd4d4d4),
            "dark" => (0x201f1f, 0x060606),
            _ => (_baseTertiary ?? 0xffffff, (int?)null),
        };
        if (HasColor("tertiaryColor")) {
            fill = V("tertiaryColor", fill);
            // Only base mixes the border from the author's fill; the others write their own (core/src/theme/specs).
            if (palette == "base" || !_mermaid13)
                border = null;
        }
        bool darkRules = dark || (palette == "base" && _darkKanban);
        int derived = darkRules ? Mix(0xffffff, fill, 0.2) : Mix(0, fill, 0.15);
        return (fill, V("tertiaryBorderColor", border ?? derived));
    }

    /// <summary>
    /// Mermaid 13's <c>secondaryBorderColor</c> and <c>secondaryTextColor</c> in the classic family: the values classic.ts,
    /// forest.ts and neutral.ts pin (and classic-dark.ts's border), else spec.ts <c>LIGHT_RULES</c> and <c>DARK_RULES</c>: the
    /// border mixed from <c>secondaryColor</c>, the text <c>contrast(secondaryColor, primaryTextColor, background)</c>.
    /// </summary>
    private (int? Border, int? Text) SecondaryColors(string palette, int primaryText) {
        bool darkRules = palette == "dark" || (palette == "base" && _darkKanban);
        int secondary = palette switch {
            "default" => V("secondaryColor", 0xffffde),
            "forest" => V("secondaryColor", 0xcdffb2),
            "neutral" => V("secondaryColor", 0xfcfcfc),
            "dark" => V("secondaryColor", 0x474949),
            _ => _baseSecondary ?? 0xffffde,
        };
        (int? border, int? text) = palette switch {
            "default" => (0xeeeebc, 0x000021),
            "forest" => (0xb4e599, 0x32004d),
            "neutral" => (0xe3e3e3, 0x030303),
            "dark" => (0x2f2f2f, null),
            _ => ((int?)null, (int?)null),
        };
        int derivedBorder = darkRules ? Mix(0xffffff, secondary, 0.2) : Mix(0, secondary, 0.15);
        return (V("secondaryBorderColor", border ?? derivedBorder), V("secondaryTextColor", text ?? Readable(secondary, primaryText)));
    }

    /// <summary>The rules' <c>contrast(fill, ink, background)</c>: the ink where it reads on the fill or reads better than the background's colour does.</summary>
    private int Readable(int fill, int ink) => Contrast(fill, ink, _backdrop);

    private static int Contrast(int fill, int ink, int other) {
        double ratio = PixelChart.ContrastRatio(ink, fill);
        return ratio >= 4.5 || ratio >= PixelChart.ContrastRatio(other, fill) ? ink : other;
    }

    /// <summary>The state role variables the author wrote (diagram-state theme/generated/variables.ts).</summary>
    private StateThemeColors StateColors() => _set is null ? default : new() {
        StateFill = OptionalColor("stateBkg"),
        StateText = OptionalColor("stateLabelColor"),
        CompositeFill = OptionalColor("compositeBackground") ?? OptionalColor("canvasBkg"),
        CompositeTitleFill = OptionalColor("compositeTitleBackground") ?? OptionalColor("canvasNodeBkg")
            // The classic theme keeps its own lavender there, whatever the author makes of the boxes (theme/specs/classic.ts).
            ?? (_defaultTimeline && HasColor("mainBkg") ? 0xececff : null),
        AltFill = OptionalColor("altBackground"),
        CompositeTitleText = OptionalColor("compositeTitleColor"),
        TransitionLine = OptionalColor("transitionColor"),
        TransitionText = OptionalColor("transitionLabelColor"),
        ChoiceRadius = Length("stateChoiceRadius") is >= 0 and var radius ? radius : null,
        CompositePalette = _set.TryGetValue("stateCompositePalette", out string? palette) ? palette.Trim() switch { "true" => true, "false" => false, _ => null } : null,
        EmbedFrameFill = OptionalColor("stateEmbedFrameBkg"),
        EmbedFrameCurrent = _set.TryGetValue("stateEmbedFrameBkg", out string? frame) && frame.Trim().Equals("currentColor", StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>
    /// Mermaid 13's cynefin variables (diagram-cynefin theme/table.ts) over the canvas colours, as <see cref="WardleyColors"/> reads
    /// them: the boundaries and arrows in canvasLineColor, labels in canvasTextColor, text in textColor; a dark theme (its own trait,
    /// not the author's darkMode) takes v12 dark's backgrounds and cliff. Each variable is the author's flat name, else its nested
    /// <c>cynefin.*</c> key.
    /// </summary>
    private CynefinThemeColors CynefinColors(string palette, bool modern, DiagramTheme theme, int primaryText) {
        bool dark = palette == "dark", classicLight = !modern && palette == "default";
        int line = V("canvasLineColor", (classicLight ? 0x333333 : dark && !modern ? 0xd3d3d3 : theme.Line).Rgb);
        int label = V("canvasTextColor", classicLight ? 0x131300 : primaryText);
        var rules = CynefinThemeColors.FromCanvas(line, theme.Text.Rgb, label, dark);
        IReadOnlyList<int> fills = rules.Backgrounds;
        return rules with {
            Canvas = (theme.Background.Rgb, theme.Line.Rgb, theme.Text.Rgb),
            Backgrounds = [C("cynefinComplexBg", "complexBg", fills[0]), C("cynefinComplicatedBg", "complicatedBg", fills[1]),
                C("cynefinClearBg", "clearBg", fills[2]), C("cynefinChaoticBg", "chaoticBg", fills[3]),
                C("cynefinConfusionBg", "confusionBg", fills[4])],
            Boundary = C("cynefinBoundaryColor", "boundaryColor", rules.Boundary),
            Cliff = C("cynefinCliffColor", "cliffColor", rules.Cliff),
            Arrow = C("cynefinArrowColor", "arrowColor", rules.Arrow),
            Text = C("cynefinTextColor", "textColor", rules.Text),
            Label = C("cynefinLabelColor", "labelColor", rules.Label),
            DomainFontSize = L("cynefinDomainFontSize", "domainFontSize", rules.DomainFontSize, 1),
            ItemFontSize = L("cynefinItemFontSize", "itemFontSize", rules.ItemFontSize, 2),
            BoundaryWidth = L("cynefinBoundaryWidth", "boundaryWidth", rules.BoundaryWidth, 0),
            CliffWidth = L("cynefinCliffWidth", "cliffWidth", rules.CliffWidth, 0),
            ArrowWidth = L("cynefinArrowWidth", "arrowWidth", rules.ArrowWidth, 0),
        };

        int C(string flat, string nested, int otherwise) {
            return V(flat, V("cynefin." + nested, otherwise));
        }

        float L(string flat, string nested, float otherwise, float least) {
            return Length(flat) is { } value && value >= least ? value : Length("cynefin." + nested) is { } inner && inner >= least ? inner : otherwise;
        }
    }

    /// <summary>
    /// Mermaid 13's wardley variables (diagram-wardley theme/table.ts) over the canvas colours: canvasBkg, canvasLineColor and
    /// canvasTextColor follow background, lineColor and primaryTextColor (core/src/theme/spec.ts), except where the classic family
    /// pins them (specs/classic.ts #ffffff, #333333 and #131300; specs/classic-dark.ts a #d3d3d3 line). A dark theme fills from
    /// mainBkg and draws trends #ff6b6b. Each variable is the author's flat name, else its nested <c>wardley.*</c> key.
    /// </summary>
    private WardleyThemeColors WardleyColors(string palette, bool modern, DiagramTheme theme, int primaryText) {
        bool dark = palette == "dark", classicLight = !modern && palette == "default";
        int background = V("canvasBkg", (classicLight ? 0xffffff : theme.Background).Rgb);
        int line = V("canvasLineColor", (classicLight ? 0x333333 : dark && !modern ? 0xd3d3d3 : theme.Line).Rgb);
        int text = V("canvasTextColor", classicLight ? 0x131300 : primaryText);
        var rules = WardleyThemeColors.FromCanvas(background, line, text, theme.NodeFill.Rgb, dark);
        int evolution = V("wardleyEvolutionColor", rules.Evolution);
        return rules with {
            Background = W("wardleyBackgroundColor", "backgroundColor", rules.Background),
            Axis = W("wardleyAxisColor", "axisColor", rules.Axis),
            AxisText = W("wardleyAxisTextColor", "axisTextColor", rules.AxisText),
            Grid = W("wardleyGridColor", "gridColor", rules.Grid),
            ComponentFill = W("wardleyComponentFill", "componentFill", rules.ComponentFill),
            ComponentStroke = W("wardleyComponentStroke", "componentStroke", rules.ComponentStroke),
            ComponentLabel = W("wardleyComponentLabelColor", "componentLabelColor", rules.ComponentLabel),
            Link = W("wardleyLinkStroke", "linkStroke", rules.Link),
            Evolution = W("wardleyEvolutionStroke", "evolutionStroke", evolution),
            AnnotationStroke = W("wardleyAnnotationStroke", "annotationStroke", rules.AnnotationStroke),
            AnnotationText = W("wardleyAnnotationTextColor", "annotationTextColor", rules.AnnotationText),
            AnnotationFill = W("wardleyAnnotationFill", "annotationFill", rules.AnnotationFill),
        };

        int W(string flat, string nested, int otherwise) {
            return V(flat, V("wardley." + nested, otherwise));
        }
    }

    /// <summary>
    /// Mermaid 13's ZenUML rules (diagram-zenuml theme/table.ts) where they differ from the theme's own colour for the role
    /// (<see cref="ZenUmlThemeRoles.Resolve"/>): the classic family inlines the message ink (forest and neutral #333333,
    /// classic-dark #d3d3d3, over their textColor) and the activations (#f4f4f4 and #666666; classic-dark secondaryColor and
    /// #cccccc); default, dark and base draw activations in secondaryColor, outlined 87.5 % of it; forest and dark outline the
    /// frame and fragments in their own frame border (#326932, #bdbccc). A <c>zenuml*</c> variable the theme was given wins.
    /// </summary>
    private ZenUmlThemeRoles ZenUmlColors(string palette, bool modern, DiagramTheme theme) {
        bool dark = palette == "dark";
        int secondary = V("secondaryColor", palette == "base" ? _baseSecondary ?? 0xffffde : dark ? 0x474949 : 0xcccccc);
        (int activation, int activationBorder) = modern || palette == "base" ? (secondary, secondary == 0xcccccc ? 0xb3b3b3 : Mix(0, secondary, 0.125))
            : dark ? (secondary, 0xcccccc) : (0xf4f4f4, 0x666666);
        int ink = modern || palette is "default" or "base" ? theme.Text.Rgb : dark ? 0xd3d3d3 : 0x333333;
        // A host's base keeps Mermaid 12's hue step in theme.ActorStroke and ClusterStroke, where these mix as Mermaid 13 does.
        bool mixed = palette == "base" && !_mermaid13;
        int border = (mixed && !HasColor("actorBorder") && !HasColor("primaryBorderColor") ? _primaryBorder : theme.ActorStroke).Rgb;
        int divider = (mixed && !HasColor("clusterBorder") && !HasColor("border2") && !HasColor("tertiaryBorderColor")
            ? _baseTertiaryBorder ?? theme.ClusterStroke : theme.ClusterStroke).Rgb;
        int frame = palette == "forest" ? 0x326932 : modern && dark ? 0xbdbccc : border;
        return new() {
            FrameFill = Z("zenumlFrameBkg", theme.Background.Rgb),
            FrameBorder = Z("zenumlFrameBorder", frame, theme.ActorStroke.Rgb),
            ActorFill = Z("zenumlActorBkg", theme.ActorFill.Rgb),
            ActorBorder = Z("zenumlActorBorder", border, theme.ActorStroke.Rgb),
            ActorText = Z("zenumlActorTextColor", theme.ActorText.Rgb),
            Lifeline = Z("zenumlLifelineColor", border, theme.ActorStroke.Rgb),
            Starter = Z("zenumlStarterColor", theme.Line.Rgb),
            Message = Z("zenumlMessageColor", ink, theme.Text.Rgb),
            MessageText = Z("zenumlMessageTextColor", ink, theme.Text.Rgb),
            ActivationFill = Z("zenumlActivationBkg", activation, theme.ActivationFill.Rgb),
            ActivationBorder = Z("zenumlActivationBorder", activationBorder, theme.ActivationStroke.Rgb),
            Sequence = Z("zenumlSequenceColor", ink, theme.Text.Rgb),
            FragmentFill = Z("zenumlFragmentBkg", theme.ActorFill.Rgb),
            FragmentBorder = Z("zenumlFragmentBorder", frame, theme.ActorStroke.Rgb),
            FragmentText = OptionalColor("zenumlFragmentTextColor"),
            DividerFill = Z("zenumlDividerBkg", theme.ClusterFill.Rgb),
            DividerBorder = Z("zenumlDividerBorder", divider, theme.ClusterStroke.Rgb),
            DividerText = Z("zenumlDividerTextColor", theme.ActorText.Rgb),
            Comment = Z("zenumlCommentColor", ink, theme.Text.Rgb),
        };

        // The variable, else the rule, where either differs from the theme's own colour for the role.
        int? Z(string name, int rule, int? own = null) {
            return V(name, rule) is var color && color != (own ?? rule) ? color : null;
        }
    }

    /// <summary>Mermaid 13's default theme's ZenUML rules where they differ from <see cref="DiagramTheme.Default"/>'s own colours.</summary>
    internal static ZenUmlThemeRoles ModernZenUml() => new() { ActivationFill = 0xcccccc, ActivationBorder = 0xb3b3b3 };

    /// <summary>
    /// Mermaid 13 beta.6's modern light palette over the classic <paramref name="classic"/> (<see cref="DiagramTheme.Default"/>,
    /// which <see cref="ThemeTable"/> holds precomputed).
    /// </summary>
    internal static DiagramTheme DeriveMermaid13(DiagramTheme classic) => classic with {
        VennTitleText = 0x000000,
        // secondaryColor, #cccccc, mixed with 15 % black.
        SecondaryBorder = 0xadadad,
        SecondaryText = null,
        ArrowheadGap = ModernArrowheadGap,
        ArrowheadLength = ModernArrowheadLength,
        ArrowheadWidth = ModernArrowheadWidth,
        Tokens = ThemeTokens.Indigo,
        // Mermaid 13 redux: tertiaryColor #ffffff, its border mixed 15% toward black (specs/redux.ts, spec.ts LIGHT_RULES).
        Tertiary = 0xffffff,
        TertiaryBorder = 0xd9d9d9,
        // Mermaid 13 redux: a colourless sequence `rect` is the background darkened 4 (diagram-sequence theme/table.ts REDUX_RECT).
        SequenceRectFill = 0xf5f5f5,
        ReduxColorSlots = true,
        // Mermaid 13's light redux family paints the quadrants from #ececfe (QuadrantContent), not the classic default's primaryColor.
        QuadrantFills = null,
        QuadrantTexts = null,
        // The indigo family tints timeline boxes by slot (diagram-timeline theme/table.ts), not the classic cScale fills.
        TimelineClassicLabels = null,
        TimelineClassicRules = null,
        GitRootLabel = null,
        Journey = default,
        Background = 0xffffff,
        Text = 0x1f2240,
        Title = 0x1f2240,
        Line = 0x1f2240,
        NodeFill = 0xf0f1fe,
        NodeStroke = 0x6a6fdc,
        NodeText = 0x1f2240,
        PrimaryBorder = 0x6a6fdc,
        PrimaryText = 0x1f2240,
        ClassText = null,
        ScaleLabelInk = null,
        GitTagLabelBackground = null,
        // Not the classic callout border: the redux family's is #171717 (core/src/theme/specs/redux.ts).
        ArchitectureGroupBorder = null,
        // A zero circle is filled as the boxes are (diagram-er theme/table.ts, the redux family); classic draws it white.
        EntityMarkerFill = null,
        EntityRows = null,
        PacketBlockFill = null,
        PacketBlockStroke = null,
        PacketLabel = 0x1f2240,
        PacketStartByte = 0x1f2240,
        PacketEndByte = 0x1f2240,
        PacketTitle = 0x1f2240,
        ClusterFill = 0xf9f9fb,
        ClusterStroke = 0xbdbccc,
        NoteFill = 0xfff5ad,
        NoteStroke = 0xfacc15,
        NoteText = 0x28253d,
        ActorFill = 0xf0f1fe,
        ActorStroke = 0x6a6fdc,
        ActorText = 0x1f2240,
        // Slot 3 is purple-400: cScale3 is purple where the border palette's slot 3 is cyan, and the slice keeps its hue.
        Pie = [0xe879f9, 0x2dd4bf, 0xfb923c, 0xc084fc, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15, 0x818cf8, 0xa3e635, 0x38bdf8, 0xfb7185],
        PieStroke = null,
        PieOuterStroke = null,
        Scale = [0xf4a8ff, 0x46ecd5, 0xffb86a, 0xdab2ff, 0x7bf1a8, 0xc4b4ff, 0xffa2a2, 0xffdf20, 0xa3b3ff, 0xbbf451, 0x74d4ff, 0xffa1ad],
        KanbanColumns = null,
        Venn = [0xe879f9, 0x2dd4bf, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15],
        // Mermaid 13's indigo band: the box border half over the page, drawn at 0.2 opacity (diagram-gantt theme/table.ts).
        GanttSection = 0xb5b7ee,
        GanttAlternateSection = 0xffffff,
        GanttSection2 = 0xb5b7ee,
        GanttVertical = 0x6a6fdc,
        Task = 0xcccccc,
        TaskDone = 0xd3d3d3,
        TaskActive = 0xffffff,
        GanttTaskBorder = 0x6a6fdc,
        GanttDoneBorder = 0x808080,
        GanttActiveBorder = 0xcccccc,
        GanttCriticalBorder = 0xff8888,
        PieTitle = 0x1f2240,
        PieLegend = 0x1f2240,
        PieSectionText = 0x1f2240,
        Series = [0x6a6fdc, 0xffb86a, 0x46ecd5, 0xf4a8ff, 0x7bf1a8, 0xc4b4ff, 0xffa2a2, 0xffdf20, 0xa3b3ff, 0xbbf451],
        // Mermaid 13's default plotColorArray: an indigo tint, then borderColorArray from its third slot; bars are outlined in
        // the box border (primaryBorderColor).
        XyChartPlotColors = [0xc9cbf5, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15, 0x818cf8, 0xa3e635, 0x38bdf8, 0xfb7185, 0xe879f9],
        XyChartBarStroke = 0x6a6fdc,
        Git = [0x1f2240, 0x2dd4bf, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15],
        // Mermaid 13's redux canvas is its background, lineColor and primaryTextColor (diagram-wardley theme/table.ts).
        Wardley = WardleyThemeColors.FromCanvas(0xffffff, 0x1f2240, 0x1f2240, 0xf0f1fe, dark: false),
        // Mermaid 13's cynefin rules over the same canvas (diagram-cynefin theme/table.ts): lines, text and labels in the redux ink.
        Cynefin = CynefinThemeColors.FromCanvas(0x1f2240, 0x1f2240, 0x1f2240, dark: false),
        BlockCompositeClusterPaint = false,
        // Mermaid 13's ZenUML rules over the redux values (diagram-zenuml theme/table.ts): activations in secondaryColor #cccccc.
        ZenUml = ModernZenUml(),
    };

    /// <summary>The timeline's slot variables the author wrote (diagram-timeline theme/table.ts): 12 fills, then 12 outlines.</summary>
    private int?[]? TimelineSlotColors() {
        int?[]? slots = null;
        // Unset, a slot's label takes an authored scaleLabelColor, which Mermaid 13 derives the labels from in its classic family only.
        if (OptionalColor("scaleLabelColor") is int label)
            (slots = new int?[48]).AsSpan(36).Fill(label);
        for (int i = 0; i < 48; i++) {
            if (OptionalColor(i < 12 ? $"timelineSlotFill{i}" : i < 24 ? $"timelineSlotBorder{i - 12}" : i < 36 ? $"cScale{i - 24}" : $"cScaleLabel{i - 36}") is int color)
                (slots ??= new int?[48])[i] = color;
        }

        return slots;
    }

    /// <summary>
    /// The timeline's geometry and paint variables the author wrote (diagram-timeline theme/vocabulary.ts), read as Mermaid 13's
    /// theme reads them (core theme.ts <c>checkValue</c>): a length is 1 to 6 digits, an optional fraction and an optional
    /// <c>px</c>; the label offset is a length or <c>padding</c>; a flag is <c>true</c> or <c>false</c> in any case. Anything else
    /// keeps the family's value. A <c>k * padding</c> offset never reaches the theme from diagram text: config/resolve.ts
    /// <c>sanitizeThemeVariables</c> blanks a value with <c>*</c>.
    /// </summary>
    private TimelineThemeVariables TimelineVariables() {
        if (_set is null)
            return default;
        float? offset = null;
        bool scaled = false;
        if (_set.TryGetValue("timelineLabelOffset", out string? text)) {
            if (text.AsSpan().Trim().SequenceEqual("padding"))
                (offset, scaled) = (1, true);
            else
                offset = ThemeSize(text);
        }
        return new() {
            Radius = _set.TryGetValue("timelineRadius", out string? radius) ? ThemeSize(radius) : null,
            LabelOffset = offset,
            LabelOffsetScaled = scaled,
            EventLabelShift = _set.TryGetValue("timelineEventLabelShift", out string? shift) ? ThemeSize(shift) : null,
            ScaleColors = ThemeFlag("timelineScaleColors"),
            TintedBoxes = ThemeFlag("timelineTintedBoxes"),
        };

        bool? ThemeFlag(string name) {
            return _set.TryGetValue(name, out string? value) ? value.AsSpan().Trim() switch {
                var flag when flag.Equals("true", StringComparison.OrdinalIgnoreCase) => true,
                var flag when flag.Equals("false", StringComparison.OrdinalIgnoreCase) => false,
                _ => null,
            } : null;
        }
    }

    /// <summary>Mermaid 13's theme length (core theme.ts <c>RE_SIZE</c>): 1 to 6 digits, an optional fraction of 1 to 6, an optional <c>px</c>.</summary>
    private static float? ThemeSize(string text) {
        ReadOnlySpan<char> value = text.AsSpan().Trim();
        if (value.EndsWith("px", StringComparison.Ordinal))
            value = value[..^2];
        int dot = value.IndexOf('.');
        ReadOnlySpan<char> whole = dot < 0 ? value : value[..dot], fraction = dot < 0 ? default : value[(dot + 1)..];
        if (whole.Length is < 1 or > 6 || whole.ContainsAnyExcept(s_digits)
            || (dot >= 0 && (fraction.Length is < 1 or > 6 || fraction.ContainsAnyExcept(s_digits)))) {
            return null;
        }

        return float.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }

    /// <summary>The use case role variables the author wrote (diagram-usecase theme/generated/variables.ts).</summary>
    private UsecaseThemeColors UsecaseColors() => _set is null ? default : new() {
        ActorFill = OptionalColor("usecaseActorBkg"),
        ActorStroke = OptionalColor("usecaseActorBorder"),
        UseCaseFill = OptionalColor("usecaseBkg"),
        UseCaseStroke = OptionalColor("usecaseBorder"),
        BoundaryFill = OptionalColor("usecaseBoundaryBkg"),
        BoundaryStroke = OptionalColor("usecaseBoundaryBorder"),
        IncludeLine = OptionalColor("usecaseIncludeLine"),
        ExtendLine = OptionalColor("usecaseExtendLine"),
    };

    /// <summary>The railroad theme variables the author wrote (diagram-railroad theme/generated/variables.ts).</summary>
    private RailroadThemeColors RailroadColors(int? terminal) => _set is null && terminal is null ? default : new() {
        // `inline(clusterBkg, #ffffde)` reads the classic family's own cluster fill, never the author's.
        TerminalFill = OptionalColor("railroadTerminalFill") ?? terminal,
        TerminalStroke = OptionalColor("railroadTerminalStroke"),
        TerminalText = OptionalColor("railroadTerminalTextColor"),
        NonTerminalFill = OptionalColor("railroadNonTerminalFill"),
        NonTerminalStroke = OptionalColor("railroadNonTerminalStroke"),
        NonTerminalText = OptionalColor("railroadNonTerminalTextColor"),
        Line = OptionalColor("railroadLineColor"),
        MarkerFill = OptionalColor("railroadMarkerFill"),
        SpecialFill = OptionalColor("railroadSpecialFill"),
        SpecialStroke = OptionalColor("railroadSpecialStroke"),
        RuleName = OptionalColor("railroadRuleNameColor"),
    };

    /// <summary>Mermaid 13's <c>NEO_ARROWHEADS</c> (core/src/theme/specs/geometry.ts): gap, length and width.</summary>
    internal const float ModernArrowheadGap = 4, ModernArrowheadLength = 10.5f, ModernArrowheadWidth = 12.78f;

    /// <summary>Mermaid 13's modern light <c>default</c>, the base its <c>themeVariables</c> override when no theme is named.</summary>
    internal static DiagramTheme ModernLight(IReadOnlyDictionary<string, string>? authored = null) =>
        authored is null or { Count: 0 } ? DiagramTheme.SharedDefault : Modern(authored, dark: false);

    /// <summary>Mermaid 13's modern <c>dark</c>, with <paramref name="authored"/> variables over it.</summary>
    internal static DiagramTheme ModernDark(IReadOnlyDictionary<string, string>? authored = null) =>
        // Classic Calculate("dark") stays unchanged. Only unconfigured modern defaults are shared.
        authored is { Count: 0 } ? DiagramTheme.SharedDark : Modern(authored, dark: true);

    private static readonly (string Key, string Value)[] ModernLightValues = [
        ("background", "#ffffff"), ("mainBkg", "#f0f1fe"), ("nodeBorder", "#6a6fdc"),
        ("primaryTextColor", "#1f2240"), ("nodeTextColor", "#1f2240"), ("textColor", "#1f2240"), ("titleColor", "#1f2240"),
        ("lineColor", "#1f2240"), ("clusterBkg", "#f9f9fb"), ("clusterBorder", "#bdbccc"),
        ("actorBkg", "#f0f1fe"), ("actorBorder", "#6a6fdc"), ("actorTextColor", "#1f2240"),
        ("noteBkgColor", "#fff5ad"), ("noteBorderColor", "#facc15"), ("noteTextColor", "#28253d"),
        ("sectionBkgColor", "#b5b7ee"), ("sectionBkgColor2", "#b5b7ee"), ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#6a6fdc"),
        ("pieTitleTextColor", "#1f2240"), ("pieLegendTextColor", "#1f2240"), ("pieSectionTextColor", "#1f2240"),
    ];

    /// <summary>The journey section fills of the dark themes with an item palette (specs/redux-dark-color.ts and specs/dark.ts series 12–19).</summary>
    private static readonly (string Key, string Value)[] ModernDarkJourney = [("fillType0", "#701a75"), ("fillType1", "#134e4a"), ("fillType2", "#7c2d12"), ("fillType3", "#581c87"),
        ("fillType4", "#14532d"), ("fillType5", "#4c1d95"), ("fillType6", "#7f1d1d"), ("fillType7", "#713f12")];

    private static readonly (string Key, string Value)[] ModernDarkValues = [
        .. ModernDarkJourney,
        ("background", "#13141f"), ("mainBkg", "#23254a"), ("nodeBorder", "#8a8ff5"),
        ("primaryTextColor", "#e8e9f7"), ("nodeTextColor", "#e8e9f7"), ("textColor", "#e8e9f7"), ("titleColor", "#e8e9f7"),
        ("lineColor", "#e8e9f7"), ("clusterBkg", "#1e1a2e"), ("clusterBorder", "#bdbccc"),
        ("actorBkg", "#23254a"), ("actorBorder", "#8a8ff5"), ("actorTextColor", "#e8e9f7"),
        ("noteBkgColor", "#fef9c3"), ("noteBorderColor", "#facc15"), ("noteTextColor", "#28253d"),
        ("signalColor", "#ffffff"), ("signalTextColor", "#e8e9f7"), ("actorLineColor", "#ffffff"),
        ("labelBoxBorderColor", "#bdbccc"), ("labelBoxBkgColor", "#23254a"), ("labelTextColor", "#e8e9f7"), ("loopTextColor", "#e8e9f7"),
        ("activationBkgColor", "#474949"), ("activationBorderColor", "#3e4040"),
        ("sectionBkgColor", "#7276ca"), ("sectionBkgColor2", "#7276ca"), ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#8a8ff5"),
        ("taskBkgColor", "#1f2020"), ("taskBorderColor", "#8a8ff5"), ("taskTextColor", "#e8e9f7"),
        ("taskTextDarkColor", "#e8e9f7"), ("taskTextOutsideColor", "#e8e9f7"), ("gridColor", "#d3d3d3"),
        ("doneTaskBkgColor", "#3d4181"), ("activeTaskBkgColor", "#595c5c"), ("activeTaskBorderColor", "#1f2020"), ("critBkgColor", "#ff0000"),
        ("pieTitleTextColor", "#e8e9f7"), ("pieLegendTextColor", "#e8e9f7"), ("pieSectionTextColor", "#e8e9f7"),
    ];

    /// <summary>
    /// A modern theme: its fixed values, the author's variables over them, then the classic calculation, with every role the
    /// author left unset kept at the modern default rather than the classic one.
    /// </summary>
    private static readonly IReadOnlyList<RgbaColor> DarkPlotColors =
        [0x7175cf, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15, 0x818cf8, 0xa3e635, 0x38bdf8, 0xfb7185, 0xe879f9];

    private static DiagramTheme Modern(IReadOnlyDictionary<string, string>? authored, bool dark) =>
        Modern(authored, dark ? NamedTheme.Dark : NamedTheme.Light);

    private static DiagramTheme Modern(IReadOnlyDictionary<string, string>? authored, NamedTheme spec) {
        int kind = spec.IsDark ? Derived.ModernDark : Derived.ModernLight;
        if (Derived.TryGet(kind, spec.Name, null, authored, out DiagramTheme? known))
            return known!;
        DiagramTheme theme = DeriveModern(authored, spec);
        Derived.Add(kind, spec.Name, null, authored, theme);
        return theme;
    }

    /// <summary>
    /// Mermaid 13's redux and neo themes (core/src/theme/registry.ts THEME_NAMES: <c>redux</c>, <c>redux-color</c>,
    /// <c>redux-dark</c>, <c>redux-dark-color</c>, <c>neo</c>, <c>neo-dark</c>), with <paramref name="authored"/> variables over
    /// them; null for any other name. Each is derived as the modern default is, from its own resolved values and palettes.
    /// </summary>
    internal static DiagramTheme? Named(string name, IReadOnlyDictionary<string, string>? authored) =>
        NamedTheme.Find(name) is { } spec ? Modern(authored, spec) : null;

    /// <summary>
    /// The variables Mermaid 13's modern themes derive from one an author may set alone (core/src/theme/spec.ts <c>LIGHT_RULES</c>
    /// and the type tables), in the order they follow each other; <c>Light</c> where the dark themes pin a value of their own.
    /// </summary>
    private static readonly (string Name, string From, bool Light)[] s_follows = [
        ("textColor", "primaryTextColor", true), ("nodeTextColor", "textColor", true), ("titleColor", "textColor", true),
        ("signalColor", "textColor", true), ("signalTextColor", "textColor", false),
        ("actorTextColor", "primaryTextColor", false),
        ("labelBoxBkgColor", "actorBkg", false), ("labelBoxBkgColor", "mainBkg", false),
        ("labelBoxBorderColor", "actorBorder", true), ("labelBoxBorderColor", "nodeBorder", true),
        ("labelTextColor", "actorTextColor", false), ("labelTextColor", "primaryTextColor", false),
        ("loopTextColor", "actorTextColor", false), ("loopTextColor", "primaryTextColor", false),
        ("taskTextColor", "textColor", false), ("critTextColor", "taskTextColor", false), ("taskTextDarkColor", "textColor", false),
        ("taskTextOutsideColor", "textColor", false), ("pieTitleTextColor", "textColor", false), ("pieLegendTextColor", "textColor", false),
        ("pieSectionTextColor", "textColor", false),
    ];

    /// <summary>
    /// What the redux and neo themes draw a participant in where the author wrote only what it comes from: its box is <c>mainBkg</c>,
    /// its border <c>nodeBorder</c> (neo has its own) and its lifeline the border (diagram-sequence theme/table.ts). In the dark theme the box alone.
    /// </summary>
    private static readonly (string Name, string From)[] s_namedFollows = [("actorBkg", "mainBkg"), ("actorBorder", "nodeBorder"), ("actorLineColor", "actorBorder")];

    /// <summary>What the author set with what follows from it; <paramref name="authored"/> itself where nothing does.</summary>
    private static IReadOnlyDictionary<string, string>? WithFollowing(IReadOnlyDictionary<string, string>? authored, NamedTheme spec, out int[]? scale) {
        Dictionary<string, string>? all = null;
        scale = null;
        if (authored is not { Count: > 0 })
            return authored;
        bool dark = spec.IsDark;
        // nodeBorder is primaryBorderColor in LIGHT_RULES and in the themes whose spec gives the two one value; dark, redux-dark and neo pin it.
        if (spec.BorderFollows && !authored.ContainsKey("nodeBorder") && authored.TryGetValue("primaryBorderColor", out string? border))
            all = new Dictionary<string, string>(authored, StringComparer.Ordinal) { ["nodeBorder"] = border };
        foreach ((string name, string from) in s_namedFollows) {
            if ((spec.Tokens is null && name == "actorLineColor") || (from == "nodeBorder" && spec.Name == "neo") || !(all ?? authored).TryGetValue(from, out string? value) || (all ?? authored).ContainsKey(name))
                continue;
            all ??= new Dictionary<string, string>(authored, StringComparer.Ordinal);
            all[name] = value;
        }
        foreach ((string name, string from, bool light) in s_follows) {
            // Neo's title stays black (specs/neo.ts), its messages follow; redux-dark-color writes the ink of its slices.
            if ((light && dark && !(name == "signalColor" && spec.Name == "neo-dark")) || (name == "titleColor" && spec.Name == "neo") || (name == "pieSectionTextColor" && spec.Name == "redux-dark-color") || !(all ?? authored).TryGetValue(from, out string? value) || (all ?? authored).ContainsKey(name))
                continue;
            all ??= new Dictionary<string, string>(authored, StringComparer.Ordinal);
            all[name] = value;
        }
        scale = WorkOutPalettes(authored, spec, ref all);
        return all ?? authored;
    }

    /// <summary>
    /// The palettes and roles that a redux, neo or dark theme works out from the base colours, where the author sets one of those: the scale
    /// (specs/redux.ts <c>mainBkgScale</c>, specs/scales.ts <c>DARK_HUE_SOURCES</c>), the slices, a gantt's bands and finished bars, a group's
    /// box in the neo themes and an activation (each type's theme/table.ts). An author's own value for any of them stays.
    /// </summary>
    private static int[]? WorkOutPalettes(IReadOnlyDictionary<string, string> authored, NamedTheme spec, ref Dictionary<string, string>? all) {
        bool dark = spec.IsDark, named = spec.Tokens is not null, neo = spec.Tokens == ThemeTokens.Neo, darkMode = authored.TryGetValue("darkMode", out string? mode) && mode is "true";
        Dictionary<string, string>? set = all;
        int page = 0;
        int[]? scale = null;
        page = Color("background") ?? (named && dark ? 0x333333 : dark ? 0x13141f : 0xffffff);
        int? main = Color("mainBkg"), primary = Color("primaryColor"), secondary = Color("secondaryColor"), tertiary = Color("tertiaryColor");
        if (named && !spec.ColorSlots) {
            int step = darkMode ? -75 : -25;
            if (spec.Name == "redux" && (main is not null || darkMode)) {
                scale = new int[12];
                scale.AsSpan().Fill(Adjust(main ?? 0xffffff, 0, 0, step));
            }
            else if ((dark && (primary ?? secondary ?? tertiary) is not null) || darkMode) {
                scale = dark ? new ThemeVariables(null, true).Scale(primary ?? 0x1f2020, secondary ?? Adjust(0x1f2020, 0, 0, 16), tertiary ?? Adjust(0x1f2020, -160), 150, step)
                    : new ThemeVariables(null, true).Scale(0xececfe, 0xe9e9f1, Adjust(0xececfe, 180, 0, 5), 150, step);
            }
            // What the author leaves alone keeps the theme's own slots, which 13.0.0 works out before it rounds.
            if (dark && !darkMode && scale is not null) {
                for (int i = 0; i < scale.Length; i++) {
                    if ((i switch { 1 => secondary, 2 => tertiary, _ => primary }) is null)
                        scale[i] = spec.Scale![i].Rgb;
                }
            }

            if (dark) {
                ReadOnlySpan<int?> slices = [primary, secondary, tertiary];
                for (int i = 0; i < slices.Length; i++) {
                    if (slices[i] is int slice) {
                        Put($"pie{i + 1}", slice);
                        Put($"pie{i + 4}", Adjust(slice, 0, 0, -10));
                    }
                }
            }
        }
        if (named && (Color("cScale0") ?? scale?[0]) is int band)
            Put("sectionBkgColor", neo && !dark ? Adjust(band, 0, 0, 5) : band);
        if (named && Color("sectionBkgColor") is int section)
            Put("sectionBkgColor2", section);
        if (dark && main is int box)
            Put("doneTaskBkgColor", Adjust(box, 0, 0, 16));
        if (neo) {
            if (tertiary is int group) {
                Put("clusterBkg", group);
                if (dark)
                    Put("clusterBorder", Mix(0xffffff, group, 0.2));
            }
            if (Color("tertiaryBorderColor") is int frame)
                Put("clusterBorder", frame);
        }
        if (secondary is int muted) {
            Put("activationBkgColor", muted);
            if (spec.Name != "neo-dark")
                Put("activationBorderColor", Mix(0, muted, 0.125));
        }
        all = set;
        return scale;

        int? Color(string name) {
            return (set ?? authored).TryGetValue(name, out string? text) && TryColor(text, page, out int color) ? color : null;
        }

        void Put(string name, int color) {
            if ((set ?? authored).ContainsKey(name))
                return;
            set ??= new Dictionary<string, string>(authored, StringComparer.Ordinal);
            set[name] = $"#{color:x6}";
        }
    }

    private static DiagramTheme DeriveModern(IReadOnlyDictionary<string, string>? authored, NamedTheme spec) {
        bool dark = spec.IsDark, neoDark = spec.Name == "neo-dark", titled = authored?.ContainsKey("titleColor") == true;
        authored = WithFollowing(authored, spec, out int[]? worked);
        IReadOnlyList<RgbaColor>? ownScale = worked is null ? spec.Scale : Colors(worked);
        (string Key, string Value)[] seeds = spec.Seeds;
        var values = new Dictionary<string, string>(seeds.Length + (authored?.Count ?? 0), StringComparer.Ordinal);
        foreach ((string key, string value) in seeds)
            values[key] = value;
        if (authored is not null) {
            foreach (KeyValuePair<string, string> pair in authored)
                values[pair.Key] = pair.Value;
        }

        if (!dark && authored?.TryGetValue("primaryTextColor", out string? primaryText) == true && !authored.ContainsKey("nodeTextColor"))
            values["nodeTextColor"] = primaryText;
        DiagramTheme theme = Derive(dark ? "dark" : "default", values, mermaid13: true, deriveJourney: dark)!;
        var variables = new ThemeVariables(values, mermaid13: true) { _backdrop = theme.Background.Rgb };
        DiagramTheme modern = DiagramTheme.SharedDefault;
        bool Has(string key) {
            return authored?.ContainsKey(key) == true || spec.Pins(key);
        }

        bool HasPrefix(string prefix) {
            if (authored is not null) {
                foreach (string key in authored.Keys) {
                    if (key.StartsWith(prefix, StringComparison.Ordinal))
                        return true;
                }
            }

            return false;
        }
        IReadOnlyList<RgbaColor> Palette(IReadOnlyList<RgbaColor> fallback, string prefix, int first) {
            RgbaColor[]? colors = null;
            for (int i = 0; i < fallback.Count; i++) {
                if (authored?.TryGetValue(string.Concat(prefix, (i + first).ToString(CultureInfo.InvariantCulture)), out string? value) == true && TryColor(value, theme.Background.Rgb, out int color))
                    (colors ??= [.. fallback])[i] = color;
            }

            return colors ?? fallback;
        }
        // A git graph takes a theme's border palette before the git palette (diagram-gitgraph render/paint.ts laneOf): there an
        // author's git1 to git7 change nothing, and git0 only a mindmap's root.
        IReadOnlyList<RgbaColor> GitPalette(IReadOnlyList<RgbaColor> own) {
            IReadOnlyList<RgbaColor> read = Palette(own, "git", 0);
            return spec.ColorSlots && !ReferenceEquals(read, own) ? [read[0], .. own.Skip(1)] : read;
        }
        // A theme with an item palette takes it; a light one without only the slots an author wrote, else every set in
        // primaryColor (diagram-venn render/paint.ts). A dark one keeps the palette: 13.0.0's #1f2020 cannot be read on
        // its #333333 page (deliberate-differences.json, a venn in a dark theme without a palette).
        IReadOnlyList<RgbaColor> VennSlots() {
            IReadOnlyList<RgbaColor> slots = Palette(spec.ColorSlots || dark ? modern.Venn! : [-1, -1, -1, -1, -1, -1, -1, -1], "venn", 1);
            if (spec.ColorSlots || (dark && !Has("primaryColor")) || (dark && HasPrefix("venn")))
                return slots;
            RgbaColor[] written = [.. slots.Where(static color => color.Rgb >= 0)];
            return written.Length > 0 && !dark ? written
                : [authored?.TryGetValue("primaryColor", out string? value) == true && TryColor(value, theme.Background.Rgb, out int primary) ? primary : 0xcccccc];
        }
        // An empty list, or one with an entry that is no colour, leaves the theme's own palette (core/src/theme/theme.ts checkValue).
        bool series = new ThemeVariables(values, mermaid13: true) is var plots && (plots.TrySeries("xyChartPlotColorPalette", out _) || plots.TrySeries("xyChart.plotColorPalette", out _) || plots.TrySeries("plotColorArray", out _));
        theme = theme with {
            ReduxColorSlots = spec.ColorSlots,
            IsDark = dark,
            SlotsOverAuthored = authored is { Count: > 0 } || spec.Tokens is not null,
            PrimaryBorder = Has("primaryBorderColor") ? theme.PrimaryBorder : spec.PrimaryBorder,
            // redux and redux-color draw an architecture group in their callout border.
            ArchitectureGroupBorder = spec is { PrimaryBorder: 0x28253d } && !Has("archGroupBorderColor") && !Has("primaryBorderColor")
                ? 0x171717 : theme.ArchitectureGroupBorder,
            // Mermaid 13's #eeeeee hides the dark theme's light labels that stand over a day left out (deliberate-differences.json).
            GanttExcluded = !dark || Has("excludeBkgColor") ? theme.GanttExcluded : Mix(theme.Text.Rgb, theme.Background.Rgb, 0.16),
            // Unset optional sequence roles inherit host Actor/Line/Text overrides.
            // The dark theme draws messages, and so lifelines, in white and frames in its frame border (diagram-sequence theme/table.ts).
            SequenceSignal = dark || Has("signalColor") ? theme.SequenceSignal : Has("lineColor") ? theme.Text : null,
            SequenceSignalText = Has("signalTextColor") ? theme.SequenceSignalText : null,
            SequenceActorLine = Has("actorLineColor") ? theme.SequenceActorLine : null,
            SequenceFragmentBorder = dark || Has("labelBoxBorderColor") ? theme.SequenceFragmentBorder : null,
            SequenceFragmentFill = Has("labelBoxBkgColor") ? theme.SequenceFragmentFill : null,
            SequenceFragmentLabel = Has("labelTextColor") ? theme.SequenceFragmentLabel : null,
            SequenceFragmentText = Has("loopTextColor") ? theme.SequenceFragmentText : null,
            PieTitle = Has("pieTitleTextColor") ? theme.PieTitle : theme.Title,
            PieLegend = Has("pieLegendTextColor") ? theme.PieLegend : theme.Text,
            PieSectionText = Has("pieSectionTextColor") ? theme.PieSectionText : theme.Text,
            // A class's text is `textColor` in every modern family (diagram-class theme/table.ts), which a named dark theme and an author
            // write apart from the boxes' ink.
            ClassText = Has("classText") ? theme.ClassText : theme.Text != theme.NodeText ? theme.Text : null,
            // The dark redux themes write the body of a composite state themselves (diagram-state theme/table.ts), so the canvas does not reach it.
            // Only the classic themes draw its title strip in `canvasNodeBkg`.
            State = theme.State with {
                CompositeFill = dark && spec.Name != "neo-dark" && !Has("compositeBackground") ? null : theme.State.CompositeFill,
                CompositeTitleFill = Has("compositeTitleBackground") ? theme.State.CompositeTitleFill : null,
            },
            // A label on a slot of the scale is in scaleLabelColor, which is primaryTextColor (core/src/theme/spec.ts); the default and dark themes take the text colour.
            ScaleLabelInk = !Has("scaleLabelColor") && !Has("textColor") && !Has("primaryTextColor") ? null
                : variables.V("scaleLabelColor", (spec.Tokens is null ? theme.Text : theme.PrimaryText ?? theme.NodeText).Rgb),
            BaseInk = Has("textColor") || Has("primaryTextColor") ? theme.PrimaryText : null,
            // Mermaid 13's dark theme leaves actorBkg to mainBkg for ZenUML (diagram-zenuml theme/table.ts), not the sequence actors' #232341.
            ZenUml = dark && !Has("actorBkg") && !Has("zenumlActorBkg") ? theme.ZenUml with {
                ActorFill = theme.NodeFill.Rgb,
                FragmentFill = Has("zenumlFragmentBkg") ? theme.ZenUml.FragmentFill : theme.NodeFill.Rgb
            } : theme.ZenUml,
            EntityMarkerFill = Has("erMarkerFill") ? theme.EntityMarkerFill : null,
            PacketBlockFill = Has("packetBlockFillColor") || Has("packet.blockFillColor") ? theme.PacketBlockFill : null,
            PacketBlockStroke = Has("packetBlockStrokeColor") || Has("packet.blockStrokeColor") ? theme.PacketBlockStroke : null,
            PacketLabel = Has("packetLabelColor") || Has("packet.labelColor") ? theme.PacketLabel : theme.Text,
            PacketStartByte = Has("packetStartByteColor") || Has("packet.startByteColor") ? theme.PacketStartByte : theme.Text,
            PacketEndByte = Has("packetEndByteColor") || Has("packet.endByteColor") ? theme.PacketEndByte : theme.Text,
            PacketTitle = Has("packetTitleColor") || Has("packet.titleColor") ? theme.PacketTitle : theme.Text,
            // The light themes write no `titleColor`, so a venn's title is their white `tertiaryColor` inverted (diagram-venn theme/table.ts).
            VennTitleText = theme.VennTitleText ?? (spec.Name == "neo" ? theme.Title.Rgb : dark || titled ? null
                : new ThemeVariables(values, mermaid13: true) is var written ? written.V("tertiaryTextColor", Invert(written.V("tertiaryColor", 0xffffff))) : null),
            TimelineClassicRules = dark ? null : theme.TimelineClassicRules,
            GitRootLabel = null,
            // `secondaryTextColor` is the primary text on the light secondary fill, and #b9b7b7 in the dark theme (redux-dark-values.ts).
            SecondaryText = Has("secondaryTextColor") ? theme.SecondaryText : dark ? 0xb9b7b7
                : Has("secondaryColor") ? Contrast(variables.V("secondaryColor", 0xcccccc), (theme.PrimaryText ?? theme.NodeText).Rgb, theme.Background.Rgb) : null,
            // A border is mixed from its fill where the theme writes none (core/src/theme/spec.ts LIGHT_RULES, DARK_RULES).
            SecondaryBorder = variables.OptionalColor("secondaryBorderColor") ?? (!Has("secondaryColor") || (dark && !neoDark) || spec.Name == "neo" ? theme.SecondaryBorder
                : Mix(neoDark ? 0xffffff : 0, variables.V("secondaryColor", 0), neoDark ? 0.2 : 0.15)),
            TertiaryBorder = variables.OptionalColor("tertiaryBorderColor") ?? (neoDark ? Mix(0xffffff, theme.Tertiary ?? 0x201f1f, 0.2)
                : dark ? 0x060606 : spec.Name == "neo" ? 0xe6e6e6 : theme.TertiaryBorder),
            Heading = theme.Text != theme.Title ? theme.Text.Rgb : null,
            // The redux, neo and default families step from a colour of their own, the dark ones from primaryColor.
            QuadrantFills = new ThemeVariables(values, mermaid13: true) is var quadrants ? Colors(quadrants.QuadrantSteps(dark ? quadrants.V("primaryColor", 0x1f2020) : 0xececfe)) : null,
            // An edge's label takes the author's text colour where it reads on its tag, else black or white (each type's <type>EdgeLabelColor).
            EdgeLabelText = theme.EdgeLabelText ?? (Has("textColor") ? Pixels.Drawing.PixelChart.ReadableOn(theme.Text.Rgb, (theme.EdgeLabelBackground ?? theme.Background).Rgb) : null),
            Usecase = spec.Tokens is null ? theme.Usecase : theme.Usecase with {
                Text = theme.PrimaryText,
                ActorStroke = theme.Usecase.ActorStroke ?? (spec.ColorSlots ? null : theme.ActorStroke.Rgb)
            },
            Pie = Palette(spec.Pie ?? modern.Pie, "pie", 1),
            PieStroke = Has("pieStrokeColor") ? theme.PieStroke : null,
            PieOuterStroke = Has("pieOuterStrokeColor") ? theme.PieOuterStroke : null,
            Series = series ? theme.Series : modern.Series,
            // Mermaid 13's dark plotColorArray starts at a deeper indigo; its bars are outlined in the dark box border.
            XyChartPlotColors = series ? null : spec.Plot ?? (dark ? DarkPlotColors : modern.XyChartPlotColors),
            XyChartBarStroke = theme.XyChartBarStroke ?? (Has("primaryBorderColor") ? theme.PrimaryBorder : spec.PrimaryBorder),
            // The first branch takes the line ink (gitInk = lineColor), light or dark; the others keep their palette slots. The
            // redux and neo themes have a git palette of their own.
            Git = GitPalette(spec.Git ?? [theme.Line, .. modern.Git.Skip(1)]),
            GitInverse = HasPrefix("gitInv") ? Palette([-1, -1, -1, -1, -1, -1, -1, -1], "gitInv", 0) : null,
            GitBranchLabels = HasPrefix("gitBranchLabel") ? Palette([-1, -1, -1, -1, -1, -1, -1, -1], "gitBranchLabel", 0) : null,
        };
        // An actor is filled with the palette's slot 5 where the theme has fills for its items, else with the author's `actorBkg` (diagram-usecase theme/table.ts).
        if (authored?.ContainsKey("actorBkg") == true && (dark || !spec.ColorSlots))
            theme = theme with { Usecase = theme.Usecase with { ActorFill = (theme.Usecase.ActorFill ?? theme.ActorFill).Rgb } };
        // The neo themes write no note ink, and neo-dark no note border: they follow the note's fill (core/src/theme/spec.ts).
        if (spec.Tokens == ThemeTokens.Neo) {
            if (!Has("noteTextColor"))
                theme = theme with { NoteText = Contrast(theme.NoteFill.Rgb, theme.Text.Rgb, theme.Background.Rgb) };
            if (dark && !Has("noteBorderColor") && Has("noteBkgColor"))
                theme = theme with { NoteStroke = Mix(0xffffff, theme.NoteFill.Rgb, 0.3) };
        }
        // neo-dark has no frame border of its own (specs/neo-dark.ts), so ZenUML's follows actorBorder; its muted border is #2e3030.
        if (dark && spec.Name is "neo-dark") {
            theme = theme with {
                ZenUml = theme.ZenUml with {
                    FrameBorder = Has("zenumlFrameBorder") ? theme.ZenUml.FrameBorder : null,
                    FragmentBorder = Has("zenumlFragmentBorder") ? theme.ZenUml.FragmentBorder : null,
                    ActivationBorder = Has("zenumlActivationBorder") ? theme.ZenUml.ActivationBorder : 0x2e3030
                }
            };
        }

        if (spec.Tokens is { } tokens) {
            // The redux and neo themes draw packet as v12 does: #efefef fields in black, or the page in the primary text colour
            // in a dark one (diagram-packet theme/table.ts).
            int packetInk = (dark ? theme.PrimaryText ?? theme.NodeText : 0).Rgb;
            theme = theme with {
                Tokens = new ThemeVariables(values, mermaid13: true).AuthoredTokens(tokens),
                PacketBlockFill = theme.PacketBlockFill ?? (dark ? theme.Background : 0xefefef),
                PacketBlockStroke = theme.PacketBlockStroke ?? packetInk,
                PacketLabel = Has("packetLabelColor") || Has("packet.labelColor") ? theme.PacketLabel : packetInk,
                PacketStartByte = Has("packetStartByteColor") || Has("packet.startByteColor") ? theme.PacketStartByte : packetInk,
                PacketEndByte = Has("packetEndByteColor") || Has("packet.endByteColor") ? theme.PacketEndByte : packetInk,
                PacketTitle = Has("packetTitleColor") || Has("packet.titleColor") ? theme.PacketTitle : packetInk,
            };
        }
        return dark ? theme with {
            TimelineClassicLabels = Has("scaleLabelColor") || HasPrefix("cScaleLabel") ? theme.TimelineClassicLabels : null,
            Scale = authored is null ? ownScale ?? DiagramTheme.DarkScale : Palette(ownScale ?? DiagramTheme.DarkScale, "cScale", 0),
            // Mermaid 13's dark radar draws its curves in the light Tailwind-300 cScale, not the darkened scale.
            RadarScale = Palette((spec.RadarScale is null ? null : ownScale) ?? modern.Scale, "cScale", 0),
            // Mermaid 13's dark venn keeps the light theme's set colours (13.0.0 draws #e879f9, #2dd4bf, ... on dark too).
            Venn = VennSlots(),
            // The redux and neo families darken a column's slot by 10 in a dark theme (diagram-kanban theme/table.ts).
            KanbanColumns = spec.Tokens is null ? theme.KanbanColumns
                : Palette([.. Palette(ownScale ?? DiagramTheme.DarkScale, "cScale", 0).Select(static color => (RgbaColor)Adjust(color.Rgb, 0, 0, -10))], "kanbanColumn", 0),
        } : theme with {
            // The seeded ink is not an authored journey label colour: unset, labels contrast with their card.
            Journey = Has("textColor") ? theme.Journey : theme.Journey with { Text = null },
            // A tinted timeline box is labelled in the text colour, an authored cScaleLabel<n> over it (diagram-timeline
            // render/paint.ts); the classic family's white labels of slots 0 and 3 are not the modern theme's.
            TimelineClassicLabels = Has("scaleLabelColor") || HasPrefix("cScaleLabel") ? theme.TimelineClassicLabels : null,
            Scale = Palette(ownScale ?? modern.Scale, "cScale", 0),
            Venn = VennSlots(),
            KanbanColumns = HasPrefix("kanbanColumn") ? theme.KanbanColumns : null,
        };
    }

    /// <summary>
    /// The classic themes' ER row fills (diagram-er theme/table.ts <c>rowOdd</c> = <c>rowBkg</c>, <c>rowEven</c> = <c>rowAltBkg</c>),
    /// as each theme spec writes them: default from <c>primaryColor</c> (specs/classic.ts), forest and base from
    /// <c>mainBkg</c> (specs/forest.ts, spec.ts <c>LIGHT_RULES</c>), neutral and dark as literals (specs/neutral.ts, classic-dark.ts).
    /// </summary>
    private (int Odd, int Even) EntityRows(string palette, int main) {
        (int odd, int even) = palette switch {
            "default" => (Adjust(V("primaryColor", 0xececff), 0, 0, 75), Adjust(V("primaryColor", 0xececff), 0, 0, 1)),
            "forest" => (Adjust(main, 0, 0, 75), Adjust(main, 0, 0, 20)),
            "neutral" => (0xffffff, 0xf4f4f4),
            "dark" => (0x2c2d2d, 0x060606),
            _ => (Adjust(main, 0, 0, 75), Adjust(main, 0, 0, 5)),
        };
        return (V("rowBkg", odd), V("rowAltBkg", even));
    }

    private JourneyThemeColors DerivedJourney(string name, JourneyThemeColors colors) {
        int primary = V("primaryColor", name switch {
            "dark" => 0x1f2020,
            "forest" => 0xcde498,
            "neutral" => 0xeeeeee,
            "base" => 0xfff4dd,
            _ => 0xececff
        });
        int secondary = V("secondaryColor", name switch {
            "dark" => 0x474949,
            "forest" => 0xcdffb2,
            "neutral" => 0xfcfcfc,
            "base" => Adjust(primary, -120),
            _ => 0xffffde
        });
        return colors with {
            Fill0 = colors.Fill0 ?? primary,
            Fill1 = colors.Fill1 ?? secondary,
            Fill2 = colors.Fill2 ?? Adjust(primary, 64),
            Fill3 = colors.Fill3 ?? Adjust(secondary, 64),
            Fill4 = colors.Fill4 ?? Adjust(primary, -64),
            Fill5 = colors.Fill5 ?? Adjust(secondary, -64),
            Fill6 = colors.Fill6 ?? Adjust(primary, 128),
            Fill7 = colors.Fill7 ?? Adjust(secondary, 128)
        };
    }

    internal static DiagramTheme ReduxGanttDefaults(DiagramTheme theme, IReadOnlyDictionary<string, string> set) {
        if (Derived.TryGet(Derived.Gantt, string.Empty, theme, set, out DiagramTheme? known))
            return known!;
        DiagramTheme gantt = DeriveGantt(theme, set);
        Derived.Add(Derived.Gantt, string.Empty, theme, set, gantt);
        return gantt;
    }

    /// <summary>
    /// What a chart's bars and lines take from an author's <c>primaryColor</c> and <c>primaryBorderColor</c> in the dark, neo and redux themes
    /// (diagram-gantt theme/table.ts <c>rules</c>), whose own values stand for the rest.
    /// </summary>
    internal static DiagramTheme FollowGantt(DiagramTheme theme, IReadOnlyDictionary<string, string> set) {
        var variables = new ThemeVariables(set, true) { _backdrop = theme.Background.Rgb };
        if (variables.HasColor("primaryColor")) {
            int primary = variables.V("primaryColor", 0xcccccc);
            theme = theme with {
                Task = variables.V("taskBkgColor", primary),
                TaskActive = variables.V("activeTaskBkgColor", Adjust(primary, 0, 0, 23)),
                GanttActiveBorder = variables.V("activeTaskBorderColor", primary),
            };
        }
        if (variables.HasColor("primaryBorderColor")) {
            int border = variables.V("primaryBorderColor", 0x28253d);
            theme = theme with { GanttTaskBorder = variables.V("taskBorderColor", border), GanttVertical = variables.V("vertLineColor", border) };
            if (theme.Tokens.Family == ThemeFamily.Indigo && !variables.HasColor("sectionBkgColor")) {
                int band = Mix(border, theme.Background.Rgb, theme.IsDark == true ? 0.8 : 0.5);
                theme = theme with { GanttSection = band, GanttSection2 = variables.V("sectionBkgColor2", band) };
            }
        }
        return theme;
    }

    private static DiagramTheme DeriveGantt(DiagramTheme theme, IReadOnlyDictionary<string, string> set) {
        var variables = new ThemeVariables(set, true) { _backdrop = theme.Background.Rgb };
        int primary = variables.V("primaryColor", 0xcccccc);
        // The theme's own primaryBorderColor (Mermaid 13's default: #6a6fdc), so a named `default` draws as no theme does.
        int border = variables.V("primaryBorderColor", theme.PrimaryBorder ?? 0x28253d);
        int? band = theme.Tokens.Family == ThemeFamily.Indigo && variables.HasColor("primaryBorderColor") && !variables.HasColor("sectionBkgColor")
            ? Mix(border, theme.Background.Rgb, theme.IsDark == true ? 0.8 : 0.5) : null;
        return theme with {
            Task = variables.V("taskBkgColor", primary),
            TaskDone = variables.V("doneTaskBkgColor", 0xd3d3d3),
            TaskActive = variables.V("activeTaskBkgColor", Adjust(primary, 0, 0, 23)),
            GanttTaskBorder = variables.V("taskBorderColor", border),
            GanttDoneBorder = variables.V("doneTaskBorderColor", 0x808080),
            GanttActiveBorder = variables.V("activeTaskBorderColor", primary),
            GanttVertical = variables.V("vertLineColor", border),
            // The default and dark themes tint their first and third bands with the box border: `mix(background, primaryBorderColor, 50%)`, 80% in the dark one.
            GanttSection = band ?? theme.GanttSection,
            GanttSection2 = band is { } tint ? variables.V("sectionBkgColor2", tint) : theme.GanttSection2,
        };
    }

    private DiagramTheme Default() {
        _defaultTimeline = true;
        int background = _backdrop = V("background", 0xffffff), primary = V("primaryColor", 0xececff), secondary = V("secondaryColor", 0xffffde);
        int tertiary = V("tertiaryColor", Adjust(0xececff, -160));
        int main = V("mainBkg", 0xececff), second = V("secondBkg", 0xffffde), border1 = V("border1", 0x9370db), border2 = V("border2", 0xaaaa33), text = V("textColor", 0x333333);
        _quadrantBase = 0xececff;
        // The default theme initializes these palettes before applying overrides, then darkens them a second time.
        const int palettePrimary = 0xececff, paletteSecondary = 0xffffde;
        int[] scale = ScaleSet([Adjust(palettePrimary, 0, 0, -20), Adjust(paletteSecondary, 0, 0, -20), Adjust(palettePrimary, -160, 0, -20),
            Adjust(palettePrimary, 30, 0, -20), Adjust(palettePrimary, 60, 0, -20), Adjust(palettePrimary, 90, 0, -20), Adjust(palettePrimary, 120, 0, -20),
            Adjust(palettePrimary, 150, 0, -20), Adjust(palettePrimary, 210, 0, -20), Adjust(palettePrimary, 270, 0, -20), Adjust(palettePrimary, 300, 0, -20), Adjust(palettePrimary, 330, 0, -20)]);
        int[] git = GitSet([Adjust(palettePrimary, 0, 0, -50), Adjust(paletteSecondary, 0, 0, -50), Adjust(palettePrimary, -160, 0, -50),
            Adjust(palettePrimary, -30, 0, -50), Adjust(palettePrimary, -60, 0, -50), Adjust(palettePrimary, -90, 0, -50), Adjust(palettePrimary, 60, 0, -50), Adjust(palettePrimary, 120, 0, -50)]);
        // classic's gitInv, which no author's base colour moves (specs/classic.ts).
        ReadOnlySpan<int> inverses = [0x131300, 0x0000a1, 0x310093, 0x934900, 0x930000, 0x930049, 0x009300, 0x009393];
        for (int i = 0; i < inverses.Length; i++)
            _gitInverse![i] = V($"gitInv{i}", inverses[i]);
        // Mermaid 13 keeps its slices whatever the base colours are (specs/classic.ts seriesColorArray).
        int[] pie = Pie(_mermaid13 ? [0xececff, 0xffffde, 0xb9ff20, 0xb9b9ff, 0xffff45, 0xd9ff86, 0xff86ff, 0x20ffff, 0xff2020, 0xff20ff, 0x20ff8f, 0xff5353]
            : [primary, secondary, Adjust(tertiary, 0, 0, -40), Adjust(primary, 0, 0, -10), Adjust(secondary, 0, 0, -30), Adjust(tertiary, 0, 0, -20),
            Adjust(primary, 60, 0, -20), Adjust(primary, -60, 0, -40), Adjust(primary, 120, 0, -40), Adjust(primary, 60, 0, -40), Adjust(primary, -90, 0, -40), Adjust(primary, 120, 0, -30)]);
        // Mermaid 13's classic theme writes its title in a colour of its own, whatever `textColor` is (specs/classic.ts).
        return Finish(background, text, V("lineColor", 0x333333), V("titleColor", _mermaid13 ? 0x333333 : text), V("nodeTextColor", text), main, border1, second, border2,
            0xfff5ad, border2, 0x000000, border1, 0x000000, 0xf4f4f4, 0x666666, 0x8a90dd, 0xd3d3d3, 0xbfc7ff, 0xff0000, pie, git, scale, Series([0xececff, 0x8493a6, 0xffc3a0, 0xdcdde1, 0xb8e994, 0xd1a36f, 0xc3cde6, 0xffb6c1, 0x496078, 0xf8f3e3]),
            venn: Venn(palettePrimary, paletteSecondary, tertiary, -40, tertiaryDerived: (palettePrimary, -160, 0)));
    }

    private DiagramTheme Dark() {
        _darkPie = true;
        // The classic family lightens a kanban column in dark too, whatever darkMode says (diagram-kanban theme/table.ts).
        _darkKanban = !_mermaid13 && (_set is null || !_set.TryGetValue("darkMode", out string? mode) || mode is "true");
        _canvasText = _mermaid13 ? V("primaryTextColor", 0xe0dfdf) : null;
        int background = _backdrop = V("background", 0x333333), primary = V("primaryColor", 0x1f2020), secondary = V("secondaryColor", Adjust(0x1f2020, 0, 0, 16));
        int main = V("mainBkg", 0x1f2020), second = V("secondBkg", Adjust(main, 0, 0, 16)), border1 = V("border1", 0xcccccc), text = V("textColor", 0xcccccc);
        _quadrantBase = primary;
        int border2 = V("border2", Mix(0xffffff, background, 0.25)), contrast = V("mainContrastColor", 0xd3d3d3);
        int[] scale = [primary, 0x0b0000, 0x4d1037, 0x3f5258, 0x4f2f1b, 0x6e0a0a, 0x3b0048, 0x995a01, 0x154706, 0x161722, 0x00296f, 0x01629c];
        for (int i = 0; i < scale.Length; i++)
            scale[i] = V($"cScale{i}", scale[i]);
        int[] pie = Pie(scale[1..]);
        int[] git = [Adjust(secondary, 0, 0, 20), Adjust(pie[1], 0, 0, 20), Adjust(pie[2], 0, 0, 20), Adjust(pie[3], 0, 0, 20), Adjust(pie[4], 0, 0, 20),
            Adjust(pie[5], 0, 0, 10), Adjust(pie[6], 0, 0, 10), Adjust(pie[7], 0, 0, 20)];
        return Finish(background, text, V("lineColor", contrast), V("titleColor", 0xf9fffe), V("nodeTextColor", text), main, border1, second, border2,
            second, _mermaid13 ? 0x2f2f2f : MakeBorder(secondary, false), _mermaid13 ? Readable(V("noteBkgColor", second), text) : Invert(secondary), border1, contrast, second, border1,
            _mermaid13 ? main : Adjust(main, 0, 0, 23), _mermaid13 ? second : contrast, _mermaid13 ? Adjust(main, 0, 0, 23) : 0x81b1db, _mermaid13 ? 0x990000 : 0xe83737,
            pie, GitSet(git, null, [(secondary, 0, 0, 20), .. pie[1..8].Select(static (color, i) => (color, 0, 0, i is 4 or 5 ? 10 : 20))]), scale, Series([0x3498db, 0x2ecc71, 0xe74c3c, 0xf1c40f, 0xbdc3c7, 0xffffff, 0x34495e, 0x9b59b6, 0x1abc9c, 0xe67e22]), Adjust(Adjust(0xeae8d9, 0, 0, -30), 0, 0, -10), 0xdb5757,
            VennSet([.. scale.Take(8).Select(static color => Adjust(color, 0, 0, 30))]));
    }

    private DiagramTheme Forest() {
        _forest = true;
        int background = _backdrop = V("background", 0xffffff), primary = V("primaryColor", 0xcde498), secondary = V("secondaryColor", 0xcdffb2);
        int tertiary = V("tertiaryColor", Adjust(0xcde498, 0, 0, 10));
        int main = V("mainBkg", 0xcde498), second = V("secondBkg", 0xcdffb2), border1 = V("border1", 0x13540c), border2 = V("border2", 0x6eaa49), text = V("textColor", 0x000000);
        _quadrantBase = primary;
        _canvasText = _mermaid13 ? V("primaryTextColor", 0x321b67) : null;
        int[] pie = Pie([primary, secondary, tertiary, Adjust(primary, 0, 0, -30), Adjust(secondary, 0, 0, -30), Adjust(tertiary, 40, 0, -40),
            Adjust(primary, 60, 0, -10), Adjust(primary, -60, 0, -10), Adjust(primary, 120), Adjust(primary, 60, 0, -50), Adjust(primary, -60, 0, -50), Adjust(primary, 120, 0, -50)]);
        // A participant's border is a colour of its own in this theme and in neutral (specs/forest.ts, neutral.ts), whatever the boxes have.
        _ownActorBorder = true;
        return Finish(background, text, V("lineColor", 0x000000), V("titleColor", 0x333333), V("nodeTextColor", text), main, border1, second, border2,
            0xfff5ad, border2, 0x000000, Adjust(_mermaid13 ? 0xcde498 : main, 0, 0, -20), 0x000000, 0xf4f4f4, 0x666666, 0x487e3a, 0xd3d3d3, main, 0xff0000, pie, Git(primary, secondary, tertiary),
            Scale(primary, secondary, tertiary, 0, -10), Series([0xcde498, 0xff6b6b, 0xa0d2db, 0xd7bde2, 0xf0f0f0, 0xffc3a0, 0x7fd8be, 0xff9a8b, 0xfaf3e0, 0xfff176]),
            venn: Venn(primary, secondary, tertiary, -30, tertiaryDerived: HasColor("tertiaryColor") ? null : (0xcde498, 0, 10)))
            with {
            ClassText = _mermaid13 ? V("classText", V("primaryTextColor", 0x321b67)) : HasColor("classText") ? V("classText", text) : null,
            GitTagLabel = _mermaid13 ? V("gitTagLabelColor", V("primaryTextColor", 0x321b67)) : HasColor("gitTagLabelColor") ? V("gitTagLabelColor", text) : null,
        };
    }

    private DiagramTheme Neutral() {
        (_neutralTimeline, _scaleLabel) = (true, 0x333333);
        int contrast = V("contrast", 0x707070), background = _backdrop = V("background", 0xffffff), critical = V("critical", 0xdd4422), done = V("done", 0xbbbbbb);
        int main = V("mainBkg", 0xeeeeee), second = V("secondBkg", Adjust(contrast, 0, 0, 55)), border1 = V("border1", 0x999999), border2 = V("border2", contrast), text = V("text", 0x333333);
        _quadrantBase = V("primaryColor", 0xeeeeee);
        _canvasText = _mermaid13 ? V("primaryTextColor", 0x111111) : null;
        int plain = V("textColor", 0x000000);
        int[] scale = [0x555555, 0xf4f4f4, 0x555555, 0xbbbbbb, 0x777777, 0x999999, 0xdddddd, 0xffffff, 0xdddddd, 0xbbbbbb, 0x999999, 0x777777];
        for (int i = 0; i < scale.Length; i++)
            scale[i] = V($"cScale{i}", scale[i]);
        int[] pie = Pie([.. scale[1..], scale[0]]);
        int[] git = [Adjust(pie[0], 0, 0, -25), .. pie[1..8]];
        _ownActorBorder = true;
        return Finish(background, plain, V("lineColor", 0x666666), V("titleColor", text), V("nodeTextColor", plain), main, border1, second, border2,
            0x666666, 0x999999, 0xffffff, Adjust(border1, 0, 0, 23), text, 0xf4f4f4, 0x666666, contrast, done, main, critical, pie, GitSet(git), scale, Series([0xeeeeee, 0x6bb8e4, 0x8acb88, 0xc7acd6, 0xe8dcc2, 0xffb2a8, 0xfff380, 0x7e8d91, 0xffd8b1, 0xfaf3e0]), today: critical,
            venn: _mermaid13 ? Venn(V("primaryColor", 0xeeeeee), V("secondaryColor", 0xfcfcfc), V("tertiaryColor", 0xeeeeee), -40) : VennSet(scale[..8]))
            // The pie's title and legend take the heading ink (v12's taskTextDarkColor), the neutral text rather than black.
            with { PieTitle = V("pieTitleTextColor", text), PieLegend = V("pieLegendTextColor", text) };
    }

    private static int TertiaryBorder(int primary, int toward, double part) {
        (double h, double s, double l) = Hsl(primary);
        return Rgb((h + 180) % 360, s, Math.Clamp(l + 5, 0, 100), toward, part);
    }

    private DiagramTheme Base() {
        bool dark = DarkMode;
        _darkKanban = dark;
        int background = _backdrop = V("background", 0xf4f4f4), primary = V("primaryColor", 0xfff4dd), primaryText = _primaryText = V("primaryTextColor", dark && !_mermaid13 ? 0xeeeeee : 0x333333);
        _quadrantBase = primary;
        _canvasText = _mermaid13 ? primaryText : null;
        _scaleLabel = primaryText;
        int secondary = V("secondaryColor", Adjust(primary, -120)), tertiary = V("tertiaryColor", Adjust(primary, 180, 0, 5));
        _baseTertiary = tertiary;
        _baseSecondary = secondary;
        // Mermaid 13 mixes a border from its fill, 15 % toward black, or 20 % toward white under darkMode (core/src/theme/spec.ts
        // LIGHT_RULES, DARK_RULES); a note's takes 30 %, and an activation's 12.5 % toward black in both (mutedBorder).
        int toward = dark ? 0xffffff : 0;
        double part = dark ? 0.2 : 0.15;
        _primaryBorder = V("primaryBorderColor", Mix(toward, primary, part));
        int primaryBorder = _mermaid13 ? _primaryBorder : V("primaryBorderColor", MakeBorder(primary, dark));
        // A derived tertiary colour is mixed as it is made, before it is rounded.
        _baseTertiaryBorder = HasColor("tertiaryColor") ? Mix(toward, tertiary, part) : TertiaryBorder(primary, toward & 255, part);
        int tertiaryBorder = V("tertiaryBorderColor", _mermaid13 ? _baseTertiaryBorder.Value : MakeBorder(tertiary, dark));
        int noteFill = V("noteBkgColor", 0xfff5ad), text = V("textColor", primaryText), main = V("mainBkg", primary);
        int[] pie = Pie([primary, secondary, tertiary, Adjust(primary, 0, 0, -10), Adjust(secondary, 0, 0, -10), Adjust(tertiary, 0, 0, -10), Adjust(primary, 60, 0, -10),
            Adjust(primary, -60, 0, -10), Adjust(primary, 120), Adjust(primary, 60, 0, -20), Adjust(primary, -60, 0, -20), Adjust(primary, 120, 0, -10)]);
        int[] git = [primary, secondary, tertiary, Adjust(primary, -30), Adjust(primary, -60), Adjust(primary, -90), Adjust(primary, 60), Adjust(primary, 120)];
        for (int i = 0; i < git.Length; i++)
            git[i] = Adjust(git[i], 0, 0, dark ? 25 : -25);
        // Mermaid's tertiaryColor reaches the palette unrounded.
        if (_mermaid13 && !HasColor("tertiaryColor"))
            git[2] = VennAdjust(primary, 180, 5, dark ? 25 : -25);
        (int Color, int Hue, int First, int Then)[] steps = GitSteps(primary, secondary, tertiary, dark ? 25 : -25);
        if (!HasColor("secondaryColor"))
            steps[1] = (primary, -120, 0, dark ? 25 : -25);
        if (!HasColor("tertiaryColor"))
            steps[2] = (primary, 180, 5, dark ? 25 : -25);
        int[] scale = Scale(primary, secondary, tertiary, 150, dark ? -75 : -25);
        if (_mermaid13) {
            if (!HasColor("secondaryColor") && !HasColor("cScale1"))
                scale[1] = VennAdjust(primary, -120, 0, dark ? -75 : -25);
            if (!HasColor("tertiaryColor") && !HasColor("cScale2"))
                scale[2] = VennAdjust(primary, 180, 5, dark ? -75 : -25);
        }
        int bar = _mermaid13 ? main : primary;
        DiagramTheme theme = Finish(background, text, V("lineColor", Invert(background)), V("titleColor", _mermaid13 ? Readable(V("clusterBkg", tertiary), text) : V("tertiaryTextColor", Invert(tertiary))),
            V("nodeTextColor", _mermaid13 ? Readable(main, text) : primaryText), main, primaryBorder,
            tertiary, V("border2", tertiaryBorder), noteFill, _mermaid13 ? Mix(toward, noteFill, 0.3) : MakeBorder(noteFill, dark), 0x333333, primaryBorder, primaryText, secondary,
            _mermaid13 ? Mix(0, secondary, 0.125) : Adjust(secondary, 0, 0, -10), bar, 0xd3d3d3, Adjust(bar, 0, 0, 23), 0xff0000, pie, GitSet(git, dark ? 25 : -25, steps), scale, Series([0xfff4dd, 0xffd8b1, 0xffa07a, 0xeceff1, 0xd6dbdf, 0xc3e0a8, 0xffb6a4, 0xffd74d, 0x738fa7, 0xfffff0]),
            venn: Venn(primary, secondary, tertiary, _mermaid13 ? -40 : -30,
                secondaryDerived: HasColor("secondaryColor") ? null : (primary, -120),
                tertiaryDerived: HasColor("tertiaryColor") ? null : (primary, 180, 5)));
        if (!_mermaid13)
            return theme;
        // diagram-gantt theme/table.ts.
        int number = V("lineTextColor", Invert(V("lineColor", Invert(background))));
        int section = V("sectionBkgColor", dark ? Adjust(main, 0, 0, -15) : Mix(0, Adjust(main, 0, 0, -10), 0.18));
        return theme with {
            // diagram-sequence theme/table.ts: messages in `inline(linkInkColor)`, which is textColor.
            SequenceSignal = V("signalColor", V("linkInkColor", text)),
            SequenceSignalText = V("signalTextColor", V("linkInkColor", text)),
            GanttSection = section,
            GanttSection2 = V("sectionBkgColor2", section),
            // A message's number is in lineTextColor, the inverse of lineColor, where that reads on its disc.
            SequenceNumber = V("sequenceNumberColor", PixelChart.ContrastRatio(number, V("signalColor", V("linkInkColor", text))) >= 3 ? number
                : PixelChart.Contrast(V("signalColor", V("linkInkColor", text)))),
        };
    }

    private bool _ownActorBorder;

    private DiagramTheme Finish(int background, int text, int line, int title, int nodeText, int main, int nodeStroke, int cluster, int clusterStroke, int note, int noteStroke, int noteText,
        int actorStroke, int actorText, int activation, int activationStroke, int task, int done, int active, int critical, int[] pie, int[] git, int[] scale, int[] series, int excluded = 0xeeeeee, int today = 0xff0000, int[]? venn = null) => new() {
            Background = background,
            Journey = new() {
                Fill0 = OptionalColor("fillType0"),
                Fill1 = OptionalColor("fillType1"),
                Fill2 = OptionalColor("fillType2"),
                Fill3 = OptionalColor("fillType3"),
                Fill4 = OptionalColor("fillType4"),
                Fill5 = OptionalColor("fillType5"),
                Fill6 = OptionalColor("fillType6"),
                Fill7 = OptionalColor("fillType7"),
                Actor0 = OptionalColor("actor0"),
                Actor1 = OptionalColor("actor1"),
                Actor2 = OptionalColor("actor2"),
                Actor3 = OptionalColor("actor3"),
                Actor4 = OptionalColor("actor4"),
                Actor5 = OptionalColor("actor5"),
                Face = OptionalColor("faceColor"),
                Text = OptionalColor("textColor")
            },
            Text = text,
            Line = line,
            Title = title,
            NodeFill = V("nodeBkg", main),
            NodeStroke = V("nodeBorder", nodeStroke),
            NodeText = nodeText,
            ClassText = HasColor("classText") ? V("classText", nodeText) : _mermaid13 && HasColor("primaryTextColor") ? V("primaryTextColor", nodeText) : null,
            EntityMarkerFill = HasColor("erMarkerFill") ? V("erMarkerFill", main) : _mermaid13 ? 0xffffff : HasColor("mainBkg") || HasColor("nodeBkg") ? main : null,
            GitCherryPick = HasColor("gitCherryPickInk") ? V("gitCherryPickInk", 0xffffff) : null,
            GitTagLabel = HasColor("gitTagLabelColor") ? V("gitTagLabelColor", nodeText) : _mermaid13 && HasColor("primaryTextColor") ? V("primaryTextColor", nodeText) : null,
            ArchitectureEdge = HasColor("archEdgeColor") ? V("archEdgeColor", line) : null,
            ArchitectureArrow = HasColor("archEdgeArrowColor") ? V("archEdgeArrowColor", line) : null,
            ArchitectureGroupBorder = HasColor("archGroupBorderColor") ? V("archGroupBorderColor", nodeStroke) : _mermaid13 && HasColor("primaryBorderColor") ? V("primaryBorderColor", nodeStroke) : null,
            QuadrantFills = Colors(Quadrants()),
            QuadrantPoint = HasColor("quadrantPointFill") ? V("quadrantPointFill", text) : null,
            QuadrantTexts = [QuadrantText("quadrant1TextFill"), QuadrantText("quadrant2TextFill", 5),
                QuadrantText("quadrant3TextFill", 10), QuadrantText("quadrant4TextFill", 15)],
            QuadrantPointText = QuadrantText("quadrantPointTextFill"),
            QuadrantXAxisText = QuadrantText("quadrantXAxisTextFill"),
            QuadrantYAxisText = QuadrantText("quadrantYAxisTextFill"),
            QuadrantTitle = QuadrantText("quadrantTitleFill"),
            PacketBlockFill = PacketColor("packetBlockFillColor", "packet.blockFillColor", _darkPie ? background : 0xefefef),
            PacketBlockStroke = PacketColor("packetBlockStrokeColor", "packet.blockStrokeColor", _darkPie ? V("primaryTextColor", 0xe0dfdf) : 0),
            PacketLabel = PacketColor("packetLabelColor", "packet.labelColor", _darkPie ? V("primaryTextColor", 0xe0dfdf) : 0),
            PacketStartByte = PacketColor("packetStartByteColor", "packet.startByteColor", _darkPie ? V("primaryTextColor", 0xe0dfdf) : 0),
            PacketEndByte = PacketColor("packetEndByteColor", "packet.endByteColor", _darkPie ? V("primaryTextColor", 0xe0dfdf) : 0),
            PacketTitle = PacketColor("packetTitleColor", "packet.titleColor", _darkPie ? V("primaryTextColor", 0xe0dfdf) : 0),
            SequenceSignal = HasColor("signalColor") || (_mermaid13 && _darkPie) ? V("signalColor", 0xd3d3d3) : null,
            TimelineClassicLabels = Colors(TimelineLabels(scale)),
            ScaleLabelInk = _darkPie ? V("scaleLabelColor", 0xd3d3d3) : _defaultTimeline ? V("scaleLabelColor", 0x000000) : V("scaleLabelColor", _scaleLabel),
            TimelineClassicRules = Colors(TimelineRules(scale)),
            GitRootLabel = GitRootLabel(),
            // Mermaid 13 reads the sequence colours in every family (diagram-sequence theme/table.ts): an authored one wins.
            SequenceSignalText = HasColor("signalTextColor") || (_mermaid13 && _darkPie) ? V("signalTextColor", 0xd3d3d3) : null,
            SequenceNumber = HasColor("sequenceNumberColor") ? V("sequenceNumberColor", text) : null,
            SequenceActorLine = HasColor("actorLineColor") ? V("actorLineColor", actorStroke) : null,
            SequenceFragmentBorder = HasColor("labelBoxBorderColor") ? V("labelBoxBorderColor", actorStroke) : null,
            SequenceFragmentFill = HasColor("labelBoxBkgColor") ? V("labelBoxBkgColor", main) : null,
            SequenceFragmentLabel = HasColor("labelTextColor") ? V("labelTextColor", actorText) : null,
            SequenceFragmentText = HasColor("loopTextColor") ? V("loopTextColor", actorText) : null,
            XyChartTitle = _mermaid13 ? XYColor("xyChartTitleColor", "xyChart.titleColor") : null,
            XyChartDataLabel = XYColor("xyChartDataLabelColor", "xyChart.dataLabelColor", canvasText: false),
            XyChartXAxisTitle = _mermaid13 ? XYColor("xyChartXAxisTitleColor", "xyChart.xAxisTitleColor") : null,
            XyChartXAxisLabel = _mermaid13 ? XYColor("xyChartXAxisLabelColor", "xyChart.xAxisLabelColor") : null,
            XyChartXAxisTick = _mermaid13 ? XYColor("xyChartXAxisTickColor", "xyChart.xAxisTickColor") : null,
            XyChartXAxisLine = _mermaid13 ? XYColor("xyChartXAxisLineColor", "xyChart.xAxisLineColor") : null,
            XyChartYAxisTitle = _mermaid13 ? XYColor("xyChartYAxisTitleColor", "xyChart.yAxisTitleColor") : null,
            XyChartYAxisLabel = _mermaid13 ? XYColor("xyChartYAxisLabelColor", "xyChart.yAxisLabelColor") : null,
            XyChartYAxisTick = _mermaid13 ? XYColor("xyChartYAxisTickColor", "xyChart.yAxisTickColor") : null,
            XyChartYAxisLine = _mermaid13 ? XYColor("xyChartYAxisLineColor", "xyChart.yAxisLineColor") : null,
            XyChartBackground = _mermaid13 ? XYColor("xyChartBackgroundColor", "xyChart.backgroundColor", canvasText: false) ?? OptionalColor("canvasBkg") : null,
            XyChartDataLabelOutside = _mermaid13 ? XYColor("xyChartDataLabelOutsideColor", "xyChart.dataLabelOutsideColor", canvasText: false) : null,
            XyChartLegendText = _mermaid13 ? XYColor("xyChartLegendTextColor", "xyChart.legendTextColor") : null,
            XyChartBarStroke = _mermaid13 ? OptionalColor("xyChartBarStrokeColor") : null,
            XyChartBarStrokeWidth = _mermaid13 ? Length("xyChartBarStrokeWidth") : null,
            XyChartLineWidth = _mermaid13 ? Length("xyChartLineWidth") : null,
            QuadrantExternalBorder = HasColor("quadrantExternalBorderStrokeFill") ? V("quadrantExternalBorderStrokeFill", nodeStroke) : null,
            QuadrantInternalBorder = HasColor("quadrantInternalBorderStrokeFill") ? V("quadrantInternalBorderStrokeFill", nodeStroke) : null,
            ClusterFill = V("clusterBkg", cluster),
            ClusterStroke = V("clusterBorder", clusterStroke),
            NoteFill = V("noteBkgColor", note),
            NoteStroke = V("noteBorderColor", noteStroke),
            NoteText = V("noteTextColor", noteText),
            ActorFill = V("actorBkg", main),
            ActorStroke = V("actorBorder", _mermaid13 && !_ownActorBorder && HasColor("nodeBorder") ? V("nodeBorder", actorStroke) : actorStroke),
            ActorText = V("actorTextColor", actorText),
            ActivationFill = V("activationBkgColor", activation),
            ActivationStroke = V("activationBorderColor", activationStroke),
            Task = V("taskBkgColor", task),
            TaskDone = V("doneTaskBkgColor", done),
            TaskActive = V("activeTaskBkgColor", active),
            TaskCritical = V("critBkgColor", critical),
            GanttTaskBorder = V("taskBorderColor", nodeStroke),
            GanttDoneBorder = V("doneTaskBorderColor", 0x808080),
            GanttActiveBorder = V("activeTaskBorderColor", line),
            GanttCriticalBorder = V("critBorderColor", 0xff8888),
            GanttExcluded = V("excludeBkgColor", excluded),
            GanttToday = V("todayLineColor", today),
            GanttVertical = V("vertLineColor", line),
            GanttSection = V("sectionBkgColor", Adjust(main, -160)),
            GanttAlternateSection = V("altSectionBkgColor", 0xffffff),
            GanttSection2 = V("sectionBkgColor2", main),
            GanttGrid = V("gridColor", 0xd3d3d3),
            GanttTaskText = HasColor("taskTextColor") ? V("taskTextColor", text) : null,
            GanttTaskTextDark = HasColor("taskTextDarkColor") ? V("taskTextDarkColor", text) : null,
            GanttCriticalText = HasColor("critTextColor") ? V("critTextColor", text) : null,
            GanttTaskTextOutside = HasColor("taskTextOutsideColor") ? V("taskTextOutsideColor", text) : null,
            PieStroke = V("pieStrokeColor", 0x000000),
            PieOuterStroke = V("pieOuterStrokeColor", 0x000000),
            PieTitle = V("pieTitleTextColor", _darkPie ? 0xd3d3d3 : text),
            PieLegend = V("pieLegendTextColor", _darkPie ? 0xd3d3d3 : text),
            PieSectionText = V("pieSectionTextColor", text),
            Pie = Colors(pie),
            Git = Colors(git),
            Scale = Colors(scale),
            KanbanColumns = Colors(scale.Select((color, i) => V($"kanbanColumn{i}", Adjust(color, 0, 0, _darkKanban ? -10 : 10))).ToArray()),
            RadarAxis = HasColor("radarAxisColor") ? V("radarAxisColor", line) : HasColor("radar.axisColor") ? V("radar.axisColor", line) : null,
            RadarGraticule = HasColor("radarGraticuleColor") ? V("radarGraticuleColor", 0xdedede)
                : HasColor("radar.graticuleColor") ? V("radar.graticuleColor", 0xdedede) : null,
            Series = Colors(series),
            Venn = venn is null ? null : Colors(venn),
        };

    private int[] Venn(int primary, int secondary, int tertiary, int tertiaryLightness,
        (int Color, int Hue)? secondaryDerived = null, (int Color, int Hue, int Lightness)? tertiaryDerived = null) {
        int[] colors = [
            VennAdjust(primary, 0, 0, -30), VennAdjust(secondary, 0, 0, -30), VennAdjust(tertiary, 0, 0, tertiaryLightness),
            VennAdjust(primary, 60, 0, -30), VennAdjust(primary, -60, 0, -30), VennAdjust(secondary, 60, 0, -30),
            VennAdjust(primary, 120, 0, -30), VennAdjust(secondary, 120, 0, -30)];
        // Mermaid retains intermediate HSL precision rather than rounding derived colors to RGB.
        if (secondaryDerived is { } second) {
            colors[1] = VennAdjust(second.Color, second.Hue, 0, -30);
            colors[5] = VennAdjust(second.Color, second.Hue + 60, 0, -30);
            colors[7] = VennAdjust(second.Color, second.Hue + 120, 0, -30);
        }
        if (tertiaryDerived is { } third)
            colors[2] = VennAdjust(third.Color, third.Hue, third.Lightness, tertiaryLightness);
        return VennSet(colors);
    }

    /// <summary>The inverse of <see cref="VennAdjust"/>'s colour before it is rounded, which can differ by 1 from the inverse of the rounded one.</summary>
    private static int InverseOf((int Color, int Hue, int First, int Then) made) {
        (double h, double s, double l) = Hsl(made.Color);
        l = Math.Clamp(Math.Clamp(l + made.First, 0, 100) + made.Then, 0, 100);
        (double r, double g, double b) = CssColor.HslComponents((((h + made.Hue) % 360) + 360) % 360, s, l);
        return (Channel(r) << 16) | (Channel(g) << 8) | Channel(b);

        // To ten decimals first, as khroma writes a channel, so that one on .5 rounds as Mermaid's does.
        static int Channel(double part) {
            return (int)Math.Round(255 - Math.Round(part * 255, 10), MidpointRounding.AwayFromZero);
        }
    }

    private static int VennAdjust(int color, int hue, int firstLightness, int lightness) {
        (double h, double s, double l) = Hsl(color);
        l = Math.Clamp(Math.Clamp(l + firstLightness, 0, 100) + lightness, 0, 100);
        return Rgb((((h + hue) % 360) + 360) % 360, s, l);
    }

    private int[] VennSet(int[] colors) {
        for (int i = 0; i < colors.Length; i++)
            colors[i] = V($"venn{i + 1}", colors[i]);
        return colors;
    }

    /// <summary>The XY plot palette, when every entry is a supported color.</summary>
    private int[] Series(int[] colors) {
        if (TrySeries("xyChartPlotColorPalette", out int[]? flat))
            return flat;
        if (TrySeries("xyChart.plotColorPalette", out int[]? nested))
            return nested;
        return TrySeries("plotColorArray", out int[]? shared) ? shared : colors;
    }

    private bool TrySeries(string name, out int[] colors) {
        colors = [];
        return _set is not null && _set.TryGetValue(name, out string? text) && TryColors(text, _backdrop, out colors);
    }

    /// <summary>A list of colours, one between commas, in brackets or not; false when it has none, or an entry that is no colour.</summary>
    internal static bool TryColors(ReadOnlySpan<char> text, int backdrop, out int[] colors) {
        colors = [];
        ReadOnlySpan<char> entries = text.Trim();
        if (entries.Length >= 2 && entries[0] == '[' && entries[^1] == ']')
            entries = entries[1..^1];
        var set = new List<int>();
        int depth = 0, start = 0;
        char quote = '\0';
        for (int i = 0; i <= entries.Length; i++) {
            if (i < entries.Length && quote != '\0' && entries[i] == '\\' && i + 1 < entries.Length) {
                i++;
                continue;
            }
            if (i < entries.Length && entries[i] is '\'' or '"')
                quote = quote == entries[i] ? '\0' : quote == '\0' ? entries[i] : quote;
            if (i < entries.Length && quote == '\0' && entries[i] is '(' or ')')
                depth += entries[i] == '(' ? 1 : -1;
            if (i < entries.Length && (entries[i] != ',' || depth > 0 || quote != '\0'))
                continue;
            ReadOnlySpan<char> value = entries[start..i].Trim();
            if (value.Length >= 2 && value[0] is '\'' or '"' && value[^1] == value[0]) {
                if (value[0] == '"' && value.Contains('\\')) {
                    if (!ThemeReader.Quoted(value, false, out string decoded))
                        return false;
                    value = decoded;
                }
                else {
                    value = value[1..^1];
                }
            }
            if (set.Count == 64 || !TryColor(value, backdrop, out int color))
                return false;
            set.Add(color);
            start = i + 1;
        }
        colors = [.. set];
        return colors.Length > 0;
    }

    private int[] Pie(int[] colors) {
        for (int i = 0; i < colors.Length; i++)
            colors[i] = V($"pie{i + 1}", colors[i]);
        return colors;
    }

    private int[] Scale(int primary, int secondary, int tertiary, int lift, int darken) {
        int[] colors = [primary, secondary, tertiary, Adjust(primary, 30), Adjust(primary, 60), Adjust(primary, 90), Adjust(primary, 120), Adjust(primary, 150),
            Adjust(primary, 210, 0, lift), Adjust(primary, 270), Adjust(primary, 300), Adjust(primary, 330)];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = Adjust(colors[i], 0, 0, darken);
        return ScaleSet(colors);
    }

    private int[] ScaleSet(int[] colors) {
        for (int i = 0; i < colors.Length; i++)
            colors[i] = V($"cScale{i}", colors[i]);
        return colors;
    }

    private int[] Git(int primary, int secondary, int tertiary) {
        int[] git = [primary, secondary, tertiary, Adjust(primary, -30), Adjust(primary, -60), Adjust(primary, -90), Adjust(primary, 60), Adjust(primary, 120)];
        for (int i = 0; i < git.Length; i++)
            git[i] = Adjust(git[i], 0, 0, -25);
        (int Color, int Hue, int First, int Then)[] steps = GitSteps(primary, secondary, tertiary, -25);
        if (!HasColor("tertiaryColor"))
            steps[2] = (0xcde498, 0, 10, -25);
        return GitSet(git, -25, steps);
    }

    /// <summary>The steps from the base colours to a git palette (core specs/base-scales.ts <c>gitSources</c>), for <see cref="GitSet"/>.</summary>
    private static (int Color, int Hue, int First, int Then)[] GitSteps(int primary, int secondary, int tertiary, int step) =>
        [(primary, 0, 0, step), (secondary, 0, 0, step), (tertiary, 0, 0, step), (primary, -30, 0, step), (primary, -60, 0, step), (primary, -90, 0, step),
        (primary, 60, 0, step), (primary, 120, 0, step)];

    /// <summary>
    /// Mermaid 13's <c>gitBranchLabel</c> in the classic family (core/src/theme/specs: classic pins white in slots 0 and 3 and black
    /// elsewhere; classic-dark #d3d3d3 and forest its label ink, inverted in slots 0 and 3; neutral white in 1 and 3, else #333333;
    /// base its label ink, black under <c>darkMode</c>), each where it has 3 to 1 on the slot's box, else black or white. An author's
    /// <c>gitBranchLabel&lt;n&gt;</c> is drawn as given.
    /// </summary>
    private int[] GitLabels(string palette, IReadOnlyList<RgbaColor> git) {
        bool darkMode = DarkMode;
        int label = palette switch { "dark" => 0xd3d3d3, "neutral" => 0x333333, "default" => 0x000000, "base" when darkMode => 0x000000, _ => V("scaleLabelColor", _scaleLabel) };
        int[] labels = new int[git.Count];
        for (int i = 0; i < labels.Length; i++) {
            int ink = palette switch {
                "neutral" => i is 1 or 3 ? 0xffffff : label,
                "base" => label,
                _ => i is 0 or 3 ? Invert(label) : label,
            };
            labels[i] = V($"gitBranchLabel{i}", PixelChart.ReadableOn(ink, git[i].Rgb, 3));
        }
        return labels;
    }

    /// <summary>
    /// The author's <c>git&lt;n&gt;</c> over a git palette, and <c>gitInv&lt;n&gt;</c> over its inverse: of the theme's own colours, or
    /// with <paramref name="step"/>, how far base and forest move their sources' lightness, of the author's moved as far (core
    /// specs/base-scales.ts <c>gitPalettes</c>, scales.ts <c>fixedGit</c>). Mermaid inverts before it rounds to bytes:
    /// <paramref name="from"/> says how each of the theme's colours was made.
    /// </summary>
    private int[] GitSet(int[] colors, int? step = null, (int Color, int Hue, int First, int Then)[]? from = null) {
        _gitInverse = new int[colors.Length];
        for (int i = 0; i < colors.Length; i++) {
            string name = $"git{i}";
            int own = colors[i];
            colors[i] = V(name, own);
            _gitInverse[i] = V($"gitInv{i}", step is { } by && HasColor(name) ? InverseOf((colors[i], 0, 0, by)) : from is null ? Invert(own) : InverseOf(from[i]));
        }
        return colors;
    }

    // ----- color arithmetic, as khroma does it

    /// <summary>Adds to a color's hue (degrees), saturation and lightness (percent).</summary>
    internal static int Adjust(int rgb, double hue, double saturation = 0, double lightness = 0) {
        (double h, double s, double l) = Hsl(rgb);
        return Rgb((((h + hue) % 360) + 360) % 360, Math.Clamp(s + saturation, 0, 100), Math.Clamp(l + lightness, 0, 100));
    }

    /// <summary>A color part of the way (<paramref name="amount"/>, -1 to 1) to black or white in lightness, in its own hue.</summary>
    internal static int Shade(int rgb, double amount) {
        (double h, double s, double l) = Hsl(rgb);
        return Rgb(h, s, amount < 0 ? l * (1 + amount) : l + ((100 - l) * amount));
    }

    internal static int Invert(int rgb) => 0xffffff - RgbaColor.Painted(rgb);

    private static int MakeBorder(int rgb, bool dark) => Adjust(rgb, 0, -40, dark ? 10 : -10);

    internal static int Mix(int over, int under, double alpha) {
        int result = 0;
        for (int shift = 16; shift >= 0; shift -= 8)
            result |= (int)Math.Round((((over >> shift) & 255) * alpha) + (((under >> shift) & 255) * (1 - alpha))) << shift;
        return result;
    }

    private static (double H, double S, double L) Hsl(int rgb) {
        double r = ((rgb >> 16) & 255) / 255.0, g = ((rgb >> 8) & 255) / 255.0, b = (rgb & 255) / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d == 0)
            return (0, 0, l * 100);
        double s = d / (1 - Math.Abs((2 * l) - 1));
        double h = max == r ? ((g - b) / d) + (g < b ? 6 : 0) : max == g ? ((b - r) / d) + 2 : ((r - g) / d) + 4;
        return (h * 60, s * 100, l * 100);
    }

    /// <summary>
    /// The colour of a derived HSL step as Mermaid 13 makes it (core theme/color.ts <c>shiftHsl</c>, <c>hslToRgb</c>): each channel to
    /// ten decimals first, and its order of operations, which decide where a channel on .5 rounds.
    /// </summary>
    private static int Rgb(double h, double s, double l) => Rgb(h, s, l, 0, 0);

    /// <summary>The colour of an HSL step with <paramref name="part"/> of a grey <paramref name="over"/> mixed in before it is rounded.</summary>
    private static int Rgb(double h, double s, double l, int over, double part) {
        (double hue, double saturation, double light) = (Math.Round(h, 10) / 30, Math.Round(s, 10) / 100, Math.Round(l, 10) / 100);
        double reach = saturation * Math.Min(light, 1 - light);
        return (Channel(0) << 16) | (Channel(8) << 8) | Channel(4);

        int Channel(int offset) {
            double turn = (offset + hue) % 12;
            double value = (light - (reach * Math.Max(-1, Math.Min(Math.Min(turn - 3, 9 - turn), 1)))) * 255;
            return (int)Math.Floor((over * part) + (value * (1 - part)) + 0.5);
        }
    }

    /// <summary>A theme variable's color (see <see cref="CssColor.TryReadComponents"/>), its alpha mixed over <paramref name="under"/>.</summary>
    internal static bool TryColor(ReadOnlySpan<char> text, int under, out int rgb) {
        if (!TryColorComponents(text, out int color, out double alpha)) {
            rgb = 0;
            return false;
        }
        rgb = alpha == 0 ? RgbaColor.Painted(under) | RgbaColor.Unpainted : Mix(color, under, alpha);
        return true;
    }

    /// <summary>A CSS color as a theme variable takes it, or <c>none</c>, which paints nothing; see <see cref="CssColor.TryReadComponents"/>.</summary>
    internal static bool TryColorComponents(ReadOnlySpan<char> text, out int rgb, out double alpha) {
        if (text.Trim().Equals("none", StringComparison.OrdinalIgnoreCase)) {
            rgb = 0;
            alpha = 0;
            return true;
        }
        return CssColor.TryReadComponents(text, out rgb, out alpha, out _);
    }

    /// <summary>
    /// The themes derived last, by what they were derived from: the derivation, the theme name, the theme a gantt derivation
    /// starts from and the authored variables in their order. A host that renders the same configuration again (every diagram
    /// without one, or a page of diagrams sharing one) takes the theme instead of deriving it. Themes are immutable; entries
    /// are too, and a slot is replaced whole, so a reader on another thread sees one entry or the next, never a mix.
    /// </summary>
    private static class Derived {
        internal const int Calculated = 1, Mermaid13 = 2, Journey = 4, ModernLight = 8, ModernDark = 16, Gantt = 32;
        /// <summary>More variables than this are not kept: they are rare, and comparing them would cost what deriving does.</summary>
        private const int MaxVariables = 64;
        private static readonly Entry?[] s_entries = new Entry?[16];
        private static int s_next;

        private sealed class Entry(int kind, string name, DiagramTheme? basis, KeyValuePair<string, string>[]? set, DiagramTheme? theme) {
            internal readonly int Kind = kind;
            internal readonly string Name = name;
            internal readonly DiagramTheme? Basis = basis;
            internal readonly KeyValuePair<string, string>[]? Set = set;
            internal readonly DiagramTheme? Theme = theme;
        }

        internal static bool TryGet(int kind, string name, DiagramTheme? basis, IReadOnlyDictionary<string, string>? set, out DiagramTheme? theme) {
            for (int i = 0; i < s_entries.Length; i++) {
                Entry? entry = Volatile.Read(ref s_entries[i]);
                if (entry is not null && entry.Kind == kind && ReferenceEquals(entry.Basis, basis) &&
                    string.Equals(entry.Name, name, StringComparison.Ordinal) && Same(entry.Set, set)) {
                    theme = entry.Theme;
                    return true;
                }
            }
            theme = null;
            return false;
        }

        internal static void Add(int kind, string name, DiagramTheme? basis, IReadOnlyDictionary<string, string>? set, DiagramTheme? theme) {
            KeyValuePair<string, string>[]? pairs = null;
            if (set is not null) {
                if (set.Count > MaxVariables)
                    return;
                pairs = new KeyValuePair<string, string>[set.Count];
                int at = 0;
                foreach (KeyValuePair<string, string> pair in set)
                    pairs[at++] = pair;
            }
            int slot = (int)((uint)Interlocked.Increment(ref s_next) % (uint)s_entries.Length);
            Volatile.Write(ref s_entries[slot], new Entry(kind, name, basis, pairs, theme));
        }

        /// <summary>The same variables in the same order: a derivation may depend on the order it reads them in.</summary>
        private static bool Same(KeyValuePair<string, string>[]? kept, IReadOnlyDictionary<string, string>? set) {
            if (kept is null || set is null)
                return kept is null && set is null;
            if (kept.Length != set.Count)
                return false;
            if (set is Dictionary<string, string> dictionary) {
                int at = 0;
                foreach (KeyValuePair<string, string> pair in dictionary) {
                    if (!Equal(kept[at++], pair))
                        return false;
                }
                return true;
            }
            int index = 0;
            foreach (KeyValuePair<string, string> pair in set) {
                if (!Equal(kept[index++], pair))
                    return false;
            }
            return true;
        }

        private static bool Equal(KeyValuePair<string, string> kept, KeyValuePair<string, string> pair) =>
            string.Equals(kept.Key, pair.Key, StringComparison.Ordinal) && string.Equals(kept.Value, pair.Value, StringComparison.Ordinal);
    }
}
