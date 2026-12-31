using System.Linq;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// The theme a source asks for, in front matter (<c>config: theme: dark</c>) or an <c>%%{init: {…}}%%</c> directive, which
/// wins. Also reads selected diagram configuration. The configuration is lenient JSON (single quotes, bare
/// words, trailing commas) or indented YAML; what cannot be read is skipped.
/// </summary>
internal static partial class ThemeReader {
    internal const int MaxVariables = 256, MaxDepth = 16;

    private static string ThemeName(ReadOnlySpan<char> value) => value switch {
        "default" => "default",
        "dark" => "dark",
        "forest" => "forest",
        "neutral" => "neutral",
        "base" => "base",
        "redux" => "redux",
        "redux-color" => "redux-color",
        "redux-dark" => "redux-dark",
        "redux-dark-color" => "redux-dark-color",
        "neo" => "neo",
        "neo-dark" => "neo-dark",
        "classic" => "classic",
        "classic-dark" => "classic-dark",
        // Mermaid 13 draws `auto` as its default theme, and as `dark` under a dark colour scheme: Read keeps it as default with
        // Found.Auto, and Apply draws it dark on a dark host theme.
        "auto" => "auto",
        _ => value.ToString()
    };

    /// <summary>Whether Mermaid 13 ships a theme of this name (core/src/theme/registry.ts THEME_NAMES).</summary>
    private static bool HasTheme(string name) => name is "default" or "dark" or "forest" or "neutral" or "base" or "classic" or "classic-dark"
        or "redux" or "redux-color" or "redux-dark" or "redux-dark-color" or "neo" or "neo-dark";

    /// <summary>The names of all themes, <c>auto</c> too.</summary>
    internal static string[] ThemeNames => ConfigKeySchema.Rule(ConfigKeySchema.Find(ConfigKeySchema.Root, "theme")).Choices;

    /// <summary>The theme that a source names in other large and small letters than Mermaid; null when there is none.</summary>
    private static string? Miscased(string name) => Array.Find(ThemeNames, known => known.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>What to say of a theme that there is none of: the name as it is written, what is drawn, which was probably meant, and all there are.</summary>
    private static string NoTheme(string name, string drawn) {
        string[] known = ThemeNames;
        string meant = NearWords.Nearest(name, known) is { } near ? $" Did you mean \"{near}\"?" : "";
        // Mermaid 13 too says no more than 40 letters of it.
        return $"Theme \"{name.AsSpan(0, Math.Min(name.Length, 40))}\" is not available; using {drawn}.{meant} There are: {string.Join(", ", known)}.";
    }

    private static string? ThemeSection(MermaidDocument document) => DiagramProfile.Of(document).ThemeSection;

    /// <summary>Explicit responsive SVG sizing for families without their own settings reader.</summary>
    internal static bool? SvgUseMaxWidth(MermaidDocument document) {
        var profile = DiagramProfile.Of(document);
        if (profile.UseMaxWidth is { } useMaxWidth)
            return useMaxWidth(document);
        string? section = profile.SvgSection;
        if (section is null)
            return null;
        Found found = Read(document);
        // These three take any falsy value for false (diagram-treemap config.ts, `useMaxWidth(…, 'truthy')`).
        return found.SvgWidths.TryGetValue(section, out (string Value, SourceSpan Span, bool IsString) setting)
            ? Responsive(document, setting.Value, setting.Span, setting.IsString)
                && !((section is "treemap" or "treeView" or "wardley-beta") && (setting.IsString ? setting.Value.Length == 0 : setting.Value == "0")) : null;
    }

    /// <summary>A written <c>useMaxWidth</c>: every type of Mermaid 13 takes all but <c>false</c> as its default, <c>true</c>; a value of the wrong kind warns.</summary>
    internal static bool Responsive(MermaidDocument document, string value, SourceSpan span, bool isString) =>
        Boolean(document, value, span, isString).Value ?? true;

    /// <summary>
    /// The configuration section an init directive's <c>config</c> key moves to (Mermaid 13's <c>applyInitConfig</c>, v12's
    /// <c>detectInit</c>): the detected diagram's own section.
    /// </summary>
    private static string? InitSection(MermaidDocument document) => DiagramProfile.Of(document).InitSection;

    /// <summary>The <c>swimlane</c> section: its <c>useMaxWidth</c>, and what it changes about the lanes engine.</summary>
    internal static bool? Swimlanes(MermaidDocument document, out LaneTuning tuning) {
        tuning = LaneTuning.None;
        if (!HasConfiguration(document))
            return null;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        if (Boolean(document, values[(int)Key.SwimlaneIgnoreCrossLaneEdges]) == false)
            tuning |= LaneTuning.CrossLaneRanks;
        if (Boolean(document, values[(int)Key.SwimlaneAutomaticLaneOrdering]) == true)
            tuning |= LaneTuning.AutomaticOrder;
        return values[(int)Key.SwimlaneUseMaxWidth].Kind == Kind.Missing ? null : Boolean(document, values[(int)Key.SwimlaneUseMaxWidth]) ?? true;
    }

    /// <summary>The options with the source's theme, unless they say to leave it.</summary>
    internal static LayoutSettings Apply(MermaidDocument document, in LayoutSettings options) {
        LayoutSettings themed = ApplyTheme(document, options);
        return SourceFamily(document, themed) ?? ThemeFont(themed);
    }

    /// <summary>
    /// A document's <c>fontFamily</c>, from <c>themeVariables</c> or the configuration's root, for every type: Mermaid 13
    /// writes it as the root's <c>--_ff</c>, which every label inherits (core/src/svg/style.ts), and measures it with the
    /// first table in the list, else the default one (<see cref="ConfigurationFontFamily.TryResolve"/>). It takes the place
    /// of the theme's own family, so a redux theme's Recursive does not apply. Null when the document names none (or, for JSON, reads
    /// it with its theme).
    /// </summary>
    private static LayoutSettings? SourceFamily(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || !HasConfiguration(document))
            return null;
        Found found = Read(document);
        // JSON reads its family with its theme (JsonAppearance), before this runs.
        if (found.Profile.Family == DiagramFamily.Json)
            return null;
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        string? family = variables.GetValueOrDefault("fontFamily") ?? (options.ThemeValueResolver is null ? found.FontFamily : options.ResolvedFontFamily);
        if (family is null)
            return null;
        if (ConfigurationFontFamily.TryResolve(family, options.Font, options.FontResolver, out LabelFont font))
            return options with { Font = font, SourceFamilyApplied = true };
        SequenceWarning(document, found.VariableSpans.TryGetValue("fontFamily", out SourceSpan span) ? span : found.FontFamilySpan);
        // Warned once here: a type that reads the family itself takes it as read.
        return ThemeFont(options) with { SourceFamilyApplied = true };
    }

    /// <summary>
    /// The redux family's font (core/src/theme/specs/redux.ts): Mermaid 13's redux, redux-color and their dark ones draw
    /// with Recursive before the default stack, and measure with its table where they have it; the other themes keep the
    /// default stack. Only the embedded sans face moves: a host face or another source family stays. Then the host's
    /// resolver may have a face for it.
    /// </summary>
    internal static LayoutSettings ThemeFont(in LayoutSettings options) {
        LabelFont font = options.Font;
        if (font.Face is not null)
            return options;
        if (options.Theme?.Tokens.Family == ThemeFamily.Redux && font.Kind == LabelFontKind.Sans)
            font = font with { Kind = LabelFontKind.Recursive };
        // The host's resolver is asked for the default font too: most diagrams name none.
        if (options.FontResolver is { } resolver) {
            font = font with { Face = resolver.Resolve(font.Family, font.Kind) };
            font.Validate();
        }
        return font == options.Font ? options : options with { Font = font };
    }

    private static LayoutSettings ApplyTheme(MermaidDocument document, in LayoutSettings options) {
        if (!options.ReadsSourceTheme || t_ignoreConfiguration)
            return options;
        // A resolver rewrites the variables it resolves, so it gets a read of its own.
        Found found = options.ThemeValueResolver is null ? Read(document) : ReadSource(document);
        DiagramFamily kind = found.Profile.Family;
        LayoutSettings resolvedOptions = options;
        if (found.InvalidTheme is { } invalid)
            SequenceWarning(document, invalid);
        if (found.MiscasedTheme is { } miscased)
            SequenceWarning(document, found.Span, $"This is drawn with the theme \"{miscased}\". Mermaid 13 tells large and small letters apart here, so other Mermaid tools will draw their default theme.", DiagnosticCode.NotInMermaid);
        if (found.UnavailableTheme is { } unavailable)
            SequenceWarning(document, found.Span, NoTheme(unavailable, found.Theme!));
        if (options.ThemeValueResolver is { } resolver) {
            foreach (string key in found.Variables.Keys.ToArray()) {
                if (resolver.TryResolve(key, found.Variables[key], found.VariableSpans[key], out string? resolved))
                    found.Variables[key] = resolved ?? throw new InvalidOperationException("The theme value resolver returned a null value.");
            }
            if (!found.Variables.ContainsKey("fontFamily") && found.FontFamily is { } family &&
                resolver.TryResolve("fontFamily", family, found.FontFamilySpan, out string? resolvedFamily)) {
                found.FontFamily = resolvedFamily ?? throw new InvalidOperationException("The theme value resolver returned a null value.");
            }

            found.DropRefusedVariables();
            resolvedOptions = options with { ResolvedThemeVariables = found.Variables, ResolvedFontFamily = found.FontFamily };
        }
        if (found.RefusedVariables is { } refused) {
            foreach ((SourceSpan span, string message) in refused) {
                if (!Dropped(document, span))
                    document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.ThemeVariableDropped, message, default);
            }
        }

        if (kind == DiagramFamily.Journey) {
            foreach ((string key, string value) in found.Variables) {
                if (JourneyThemeColors.IsOption(key) && !ThemeVariables.TryColor(value, (options.Theme?.Background ?? 0xffffff).Rgb, out _))
                    SequenceWarning(document, found.VariableSpans[key]);
            }
        }

        if (kind == DiagramFamily.Agentflow)
            return Outlines(document, found, EdgeLabels(document, found, ModernTheme(document, found, resolvedOptions)));
        if (kind == DiagramFamily.Json && options.Theme is not { Tokens.Family: not ThemeFamily.Classic } && found.Theme is "redux" or "redux-color" or "redux-dark" or "redux-dark-color" or "neo" or "neo-dark")
            return JsonConfigured(document, found, ModernTheme(document, found, resolvedOptions));
        if (found.Theme is null && found.Variables.Count == 0)
            return JsonConfigured(document, found, resolvedOptions);
        // `auto` follows the host, as Mermaid's follows prefers-color-scheme: dark on a dark host theme, else default.
        string name = found.Auto && options.Theme?.DarkPage == true ? "dark" : found.Theme ?? "default";
        bool mermaid13 = options.Theme is { Tokens.Family: not ThemeFamily.Classic };
        if (mermaid13 && (name == "dark" || (found.Theme is null && options.Theme?.IsDark == true)))
            return Outlines(document, found, EdgeLabels(document, found, JsonConfigured(document, found, resolvedOptions with { Theme = EntityRows(document, found, ThemeVariables.FollowGantt(ThemeVariables.ModernDark(found.Variables), found.Variables)) })));
        IReadOnlyDictionary<string, string> themeVariables = found.Variables;
        if (kind == DiagramFamily.EventModeling && found.Variables.TryGetValue("background", out string? background)) {
            if (!CssColor.TryRead(background, out RgbaColor ink)) {
                document.Report(DiagnosticSeverity.Warning, found.VariableSpans["background"], DiagnosticCode.NotRendered);
            }
            else if (!ThemeVariables.TryColorComponents(background, out _, out _)) {
                // Keep the effective host values and raw syntax intact; normalize only the theme calculation input.
                themeVariables = new Dictionary<string, string>(found.Variables, StringComparer.Ordinal) {
                    ["background"] = $"#{ink.Rgb:x6}{ink.Alpha:x2}",
                };
            }
        }
        bool deriveJourney = !mermaid13 || found.Theme is "default" or "dark" or "classic" or "classic-dark" or "forest" or "neutral" or "base";
        // Mermaid 13 draws an unnamed theme and a named default alike, on its modern default rather than the classic one.
        // Under the Mermaid 13 host the redux and neo themes are drawn as 13.0.0 draws them (core/src/theme/registry.ts).
        DiagramTheme? theme = mermaid13 && found.Theme is null or "default"
            ? ThemeVariables.ModernLight(themeVariables)
            : (mermaid13 ? ThemeVariables.Named(name, themeVariables) : null) ?? ThemeVariables.Calculate(name, themeVariables, mermaid13, deriveJourney);
        if (theme is null) {
            // Under a classic host the newer themes are drawn as the nearest older one.
            SequenceWarning(document, found.Span);
            theme = ThemeVariables.Calculate(name.Contains("dark", StringComparison.Ordinal) ? "dark" : "default", themeVariables, mermaid13, deriveJourney)!;
            // A redux or neo theme takes its family's type-table tokens (specs/redux.ts, neo.ts and the type theme tables): sharp
            // diamond and choice tips, the NEO class markers, requirement's 0.8 chevron, subroutine padding and plain ER rows, not
            // the classic or indigo ones. Under the Mermaid 13 host neo also takes its own 3 px radius (specs/neo.ts), which rounds
            // the frames of embedded diagrams; under a classic host the other tokens stay classic.
            if (name.StartsWith("redux", StringComparison.Ordinal) || name.StartsWith("neo", StringComparison.Ordinal)) {
                ThemeTokens redux = ThemeTokens.Redux;
                theme = theme with {
                    Tokens = mermaid13 ? name.StartsWith("neo", StringComparison.Ordinal) ? ThemeTokens.Neo : redux : theme.Tokens with {
                        ClassMarkers = redux.ClassMarkers,
                        RequirementBorderSize = redux.RequirementBorderSize,
                        RelationArrowScale = redux.RelationArrowScale,
                        SubroutinePaddingX = redux.SubroutinePaddingX,
                        SubroutinePaddingY = redux.SubroutinePaddingY,
                    },
                    EntityRows = null,
                };
            }
        }
        if (mermaid13 && found.Theme is null or "default") {
            theme = ThemeVariables.ReduxGanttDefaults(theme, found.Variables);
        }
        else if (mermaid13 && (found.Variables.ContainsKey("primaryColor") || found.Variables.ContainsKey("primaryBorderColor"))
            && (name.StartsWith("neo", StringComparison.Ordinal) || name.StartsWith("redux", StringComparison.Ordinal))) {
            theme = ThemeVariables.FollowGantt(theme, found.Variables);
        }

        if (mermaid13 && (kind is DiagramFamily.Flowchart or DiagramFamily.State || (kind == DiagramFamily.Entity && !theme.ReduxColorSlots) || found.ThemeSection == "block")
            && found.Variables.ContainsKey("mainBkg") && !found.Variables.ContainsKey("nodeTextColor")) {
            theme = NodeInk(theme, name);
        }

        return Outlines(document, found, EdgeLabels(document, found, JsonConfigured(document, found, resolvedOptions with { Theme = EntityRows(document, found, theme) })), mermaid13);
    }

    /// <summary>
    /// The ink on an author's <c>mainBkg</c>: nodeTextColor is contrast(mainBkg, textColor, background) in every light theme (core/src/theme/spec.ts
    /// LIGHT_RULES), so a dark fill has light text; the dark themes write their own. Only for the types whose boxes that fill paints: a class, a use
    /// case or an entity in the item palette's colours keeps its ink.
    /// </summary>
    private static DiagramTheme NodeInk(DiagramTheme theme, string name) =>
        name is "dark" or "base" || name.EndsWith("-dark", StringComparison.Ordinal)
            || name.EndsWith("-dark-color", StringComparison.Ordinal)
            ? theme : theme with { NodeText = Contrast(theme.NodeFill.Rgb, theme.NodeText.Rgb, Contrast(theme.NodeFill.Rgb, 0x000000, 0xffffff)) };

    /// <summary>
    /// ER's classic row fills and their ink as the author set them (diagram-er theme/table.ts rowOdd, rowEven, erRowOddTextColor,
    /// erRowEvenTextColor). The redux and neo families fill no rows (EntityRows null), as Mermaid 13 draws them. An authored
    /// erZeroOrMoreCircleOffset moves the zero circle in every family (render/edges.ts).
    /// </summary>
    private static DiagramTheme EntityRows(MermaidDocument document, Found found, DiagramTheme theme) {
        if (found.Profile.Family != DiagramFamily.Entity || found.Variables.Count == 0)
            return theme;
        if (found.Variables.TryGetValue("erZeroOrMoreCircleOffset", out string? text)) {
            ReadOnlySpan<char> value = text.AsSpan().Trim();
            if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                value = value[..^2];
            if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float offset) && offset <= 1000)
                theme = theme with { Tokens = theme.Tokens with { ErZeroOrMoreCircleOffset = offset } };
            else
                VariableWarning(document, found, "erZeroOrMoreCircleOffset");
        }
        // A theme without row fills shows the entity's in its rows until an author sets one; the light palettes fill the whole entity.
        if (theme.EntityRows is null && theme is { ReduxColorSlots: true, IsDark: not true })
            return theme;
        (int Odd, int Even) rows = theme.EntityRows ?? (theme.NodeFill.Rgb, theme.NodeFill.Rgb);
        int? odd = Color("rowOdd"), even = Color("rowEven"), oddInk = Color("erRowOddTextColor"), evenInk = Color("erRowEvenTextColor");
        if (theme.EntityRows is null && odd is null && even is null)
            return theme;
        return odd.HasValue || even.HasValue || oddInk.HasValue || evenInk.HasValue
            ? theme with { EntityRows = (odd ?? rows.Odd, even ?? rows.Even), EntityRowInks = (oddInk, evenInk) } : theme;

        int? Color(string key) {
            if (!found.Variables.TryGetValue(key, out string? value))
                return null;
            if (ThemeVariables.TryColor(value, theme.Background.Rgb, out int color))
                return color;
            VariableWarning(document, found, key);
            return null;
        }
    }

    /// <summary>
    /// How the theme outlines its boxes: with the drop shadow (<see cref="Shadow"/>), and with Mermaid 13's gradient where
    /// <c>useGradient</c> is on, as it is in the neo themes only (core/src/theme/specs). <c>gradientStart</c> and
    /// <c>gradientStop</c> are the blue and red of the modern themes, and the primary and secondary border color of the classic
    /// family (core/src/theme/spec.ts). A classic host draws no gradient, as Mermaid 12 did not.
    /// </summary>
    private static readonly string[] s_paddings = ["nodePaddingX", "nodePaddingY", "stadiumPaddingX", "stadiumPaddingY", "hexagonPaddingX", "hexagonPaddingY",
        "subroutinePaddingX", "subroutinePaddingY", "cylinderPaddingX", "cylinderPaddingY", "leanPaddingX", "oddPaddingX", "oddPaddingY", "circlePadding", "doubleCirclePadding"];
    private const float MaxShapePadding = 1000;

    /// <summary>A flowchart's or mindmap's shape paddings as the author set them, over the theme's (Mermaid 13's core/src/theme/theme.ts <c>padding</c>).</summary>
    private static LayoutSettings Paddings(MermaidDocument document, Found found, LayoutSettings options) {
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        if (found.Profile.Family is not (DiagramFamily.Flowchart or DiagramFamily.Mindmap) || variables.Count == 0 || options.Theme is not { } theme)
            return options;
        ThemeTokens tokens = theme.Tokens;
        foreach (string name in s_paddings) {
            if (!variables.TryGetValue(name, out string? text))
                continue;
            if (Padding(text) is not { } set) {
                VariableWarning(document, found, name);
                continue;
            }
            // A token counts at the host's padding, 10 by default; a flowchart's own `padding` is 15 (`FlowPadding`).
            PaddingToken token = set.Scaled ? new(0, set.Value) : new(found.Profile.Family == DiagramFamily.Mindmap ? set.Value : set.Value * 10 / MathF.Max(options.Padding, 1), 0);
            tokens = name switch {
                "nodePaddingX" => tokens with { NodePaddingX = token },
                "nodePaddingY" => tokens with { NodePaddingY = token },
                "stadiumPaddingX" => tokens with { StadiumPaddingX = token },
                "stadiumPaddingY" => tokens with { StadiumPaddingY = token },
                "hexagonPaddingX" => tokens with { HexagonPaddingX = token },
                "hexagonPaddingY" => tokens with { HexagonPaddingY = token },
                "subroutinePaddingX" => tokens with { SubroutinePaddingX = token },
                "subroutinePaddingY" => tokens with { SubroutinePaddingY = token },
                "cylinderPaddingX" => tokens with { CylinderPaddingX = token },
                "cylinderPaddingY" => tokens with { CylinderPaddingY = token },
                "leanPaddingX" => tokens with { LeanPaddingX = token },
                "oddPaddingX" => tokens with { OddPaddingX = token },
                "oddPaddingY" => tokens with { OddPaddingY = token },
                "circlePadding" => tokens with { CirclePadding = token },
                _ => tokens with { DoubleCirclePadding = token },
            };
        }
        return ReferenceEquals(tokens, theme.Tokens) ? options : options with { Theme = theme with { Tokens = tokens } };
    }

    /// <summary>Pixels (<c>20</c>, <c>20px</c>) or the diagram's own <c>padding</c>. Mermaid takes <c>2 * padding</c> from a site's theme only: diagram text may not hold the <c>*</c>.</summary>
    private static (float Value, bool Scaled)? Padding(ReadOnlySpan<char> text) {
        text = text.Trim();
        if (text is "padding")
            return (1, true);
        if (text.EndsWith("px", StringComparison.Ordinal))
            text = text[..^2];
        return !text.IsEmpty && char.IsAsciiDigit(text[^1]) && float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float value) && value <= MaxShapePadding
            ? (value, false) : null;
    }

    private static LayoutSettings Outlines(MermaidDocument document, Found found, LayoutSettings options, bool mermaid13 = true) {
        options = Paddings(document, found, TextSize(document, found, Shadow(found, options)));
        // Agentflow reads the gradient itself (AgentflowConfiguration).
        if (!mermaid13 || options.Theme is not { } theme || found.Profile.Family == DiagramFamily.Agentflow)
            return options;
        DiagramTheme outlined = ThemeVariables.WithGradient(theme, options.ResolvedThemeVariables ?? found.Variables, out (bool Use, bool Start, bool Stop) refused);
        if (refused.Use)
            VariableWarning(document, found, "useGradient");
        if (refused.Start)
            VariableWarning(document, found, "gradientStart");
        if (refused.Stop)
            VariableWarning(document, found, "gradientStop");
        return ReferenceEquals(outlined, theme) ? options : options with { Theme = outlined };
    }

    /// <summary>
    /// A document's <c>fontSize</c> as the theme's own (<see cref="ThemeTokens.FontSize"/>), which every type reads whose text
    /// follows it in Mermaid 13.0.0; the others' sizes are their configuration's. The size is the document's whatever the host's font, so the token is the size a host font of 16 would
    /// draw. Sequence, ZenUML, JSON, agentflow and event modeling read it with their own settings.
    /// </summary>
    private static LayoutSettings TextSize(MermaidDocument document, Found found, in LayoutSettings options) {
        if (options.Theme is not { } theme || !(options.ResolvedThemeVariables ?? found.Variables).TryGetValue("fontSize", out string? size)
            || found.Profile.Family is DiagramFamily.Sequence or DiagramFamily.ZenUml or DiagramFamily.Json or DiagramFamily.Agentflow or DiagramFamily.EventModeling) {
            return options;
        }

        if (TryFontSize(size, options.Font.Size, out float pixels))
            return options with { Theme = theme with { Tokens = theme.Tokens with { FontSize = pixels * (16 / options.Font.Size) } } };
        SequenceWarning(document, found.VariableSpans["fontSize"]);
        return options;
    }

    /// <summary>
    /// A document's <c>dropShadow: none</c> takes the theme's shadow away, from every type that casts one, as Mermaid 13's
    /// renderers read the theme value (<c>theme.value('dropShadow') === 'none'</c>; core/src/theme/vocabulary.ts,
    /// svg/style.ts checkFilter). Mermaid 13.0.0 keeps its theme's shadow for any other value a document sets: only the site
    /// configuration's value reaches the drawing, so a document's own <c>drop-shadow(…)</c> changes nothing here either.
    /// </summary>
    private static LayoutSettings Shadow(Found found, in LayoutSettings options) =>
        options.Theme is { } theme && (options.ResolvedThemeVariables ?? found.Variables).TryGetValue("dropShadow", out string? shadow)
            && shadow.AsSpan().Trim().Equals("none", StringComparison.OrdinalIgnoreCase)
            ? options with { Theme = theme with { NoDropShadow = true } } : options;

    private static LayoutSettings EdgeLabels(MermaidDocument document, Found found, in LayoutSettings options) {
        if (found.Profile.EdgeLabels is not ( { } ink, { } background) || options.Theme is not { } theme)
            return options;
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        int? text = ReadColor(ink, "edgeLabelColor"), fill = ReadColor(background, "edgeLabelBackground");
        // The ink is contrast(<tag>, textColor, contrast(<tag>, #000000, #ffffff)) in every type's theme table, so an
        // authored tag alone re-inks its text.
        if (!text.HasValue && fill is { } tag)
            text = LabelInk(theme, tag);
        // A tag nobody wrote is the page's colour (edgeLabelBackground: background), so an author's page re-inks it alike.
        else if (!text.HasValue && theme.EdgeLabelBackground is null && variables.ContainsKey("background") && LabelInk(theme, theme.Background.Rgb) is var ink13 && ink13 != theme.Text)
            text = ink13;
        return text.HasValue || fill.HasValue ? options with {
            Theme = theme with {
                EdgeLabelText = text ?? theme.EdgeLabelText,
                EdgeLabelBackground = fill ?? theme.EdgeLabelBackground,
            }
        } : options;

        int? ReadColor(string name, string fallback) {
            string key = variables.ContainsKey(name) ? name : fallback;
            if (!variables.TryGetValue(key, out string? value))
                return null;
            if (ThemeVariables.TryColor(value, theme.Background.Rgb, out int color))
                return color;
            VariableWarning(document, found, key);
            return null;
        }
    }

    /// <summary>An edge-label tag's ink: contrast(tag, textColor, contrast(tag, #000000, #ffffff)), every type's theme table rule.</summary>
    internal static int LabelInk(DiagramTheme theme, int tag) => Contrast(tag, theme.Text.Rgb, Contrast(tag, 0x000000, 0xffffff));

    // Mermaid's contrast(bg, a, b) (core/src/theme/dsl.ts): a, unless it misses AA on bg and b reads better.
    private static int Contrast(int ground, int color, int other) {
        double first = PixelChart.ContrastRatio(color, ground);
        return first >= 4.5 || PixelChart.ContrastRatio(other, ground) <= first ? color : other;
    }

    private static LayoutSettings JsonConfigured(MermaidDocument document, Found found, in LayoutSettings options) {
        if (found.Profile.Family != DiagramFamily.Json)
            return options;
        LayoutSettings result = options with { JsonThemeResolved = true };
        if (found.Variables.Count == 0 && found.FontFamily is null)
            return result;
        return Shadow(found, result with {
            JsonAppearance = new(document, result, options.ResolvedThemeVariables ?? found.Variables,
            found.VariableSpans, options.ThemeValueResolver is null ? found.FontFamily : options.ResolvedFontFamily, found.FontFamilySpan)
        });
    }

    private static LayoutSettings ModernTheme(MermaidDocument document, Found found, in LayoutSettings options) {
        string? name = found.Auto && options.Theme?.DarkPage == true ? "dark" : found.Theme;
        if (name is null && found.Variables.Count == 0)
            return options;
        // Mermaid 13 draws an unnamed theme, a named default and dark on its modern palettes, with role-coloured slots.
        if (options.Theme is { Tokens.Family: not ThemeFamily.Classic, ReduxColorSlots: true } && name is null or "default" or "dark")
            return options with { Theme = name == "dark" ? ThemeVariables.ModernDark(found.Variables) : ThemeVariables.ModernLight(found.Variables) };
        name ??= options.Theme is { Tokens.Family: not ThemeFamily.Classic } ? options.Theme.ReduxColorSlots ? "redux-color" : "redux" : "default";
        bool neo = name is "neo" or "neo-dark";
        bool redux = name is "redux" or "redux-color" or "redux-dark" or "redux-dark-color";
        bool dark = name is "redux-dark" or "redux-dark-color" or "neo-dark";
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        if (redux) {
            variables["background"] = dark ? "#333333" : "#ffffff";
            variables["mainBkg"] = dark ? "#111113" : "#ffffff";
            variables["nodeBorder"] = dark ? "#ffffff" : "#28253d";
            variables["nodeTextColor"] = dark ? "#e0dfdf" : "#28253d";
            variables["textColor"] = dark ? "#cccccc" : "#28253d";
            variables["titleColor"] = dark ? "#dfe0e0" : "#28253d";
            variables["lineColor"] = dark ? "#cccccc" : "#000000";
            variables["clusterBkg"] = dark ? "#1e1a2e" : "#f9f9fb";
            variables["clusterBorder"] = "#bdbccc";
        }
        if (neo) {
            variables["background"] = dark ? "#333333" : "#ffffff";
            variables["mainBkg"] = dark ? "#2a2020" : "#ffffff";
            variables["nodeBorder"] = dark ? "#cccccc" : "#000000";
            variables["nodeTextColor"] = dark ? "#e0dfdf" : "#333333";
            variables["textColor"] = dark ? "#cccccc" : "#333333";
            variables["titleColor"] = dark ? "#dfe0e0" : "#000000";
            variables["lineColor"] = dark ? "#cccccc" : "#000000";
            variables["clusterBkg"] = dark ? "#201f1f" : "#ffffff";
            variables["clusterBorder"] = dark ? "#cccccc" : "#000000";
        }
        foreach (KeyValuePair<string, string> variable in found.Variables)
            variables[variable.Key] = variable.Value;
        if (name == "base") {
            int primary = 0xfff4dd;
            if (variables.TryGetValue("primaryColor", out string? color) &&
                CssColor.TryRead(color, out RgbaColor ink)) {
                primary = ink.Rgb;
            }

            bool darkMode = variables.TryGetValue("darkMode", out string? mode) && mode == "true";
            variables.TryAdd("primaryBorderColor", $"#{ThemeVariables.Mix(darkMode ? 0xffffff : 0, primary, darkMode ? 0.2 : 0.15):x6}");
            variables.TryAdd("primaryTextColor", PixelChart.Contrast(primary) == 0xffffff ? "#f4f4f4" : "#333333");
        }
        DiagramTheme theme = ThemeVariables.Calculate(redux || neo ? "default" : name, variables, redux || neo || options.Theme is { Tokens.Family: not ThemeFamily.Classic }, deriveJourney: !redux && !neo)!;
        if (redux || neo) {
            theme = theme with {
                PrimaryBorder = variables.ContainsKey("primaryBorderColor") ? theme.PrimaryBorder : dark ? 0xcccccc : neo ? 0xb3b3b3 : 0x28253d,
                PrimaryText = variables.ContainsKey("primaryTextColor") ? theme.PrimaryText : theme.NodeText.Rgb,
            };
        }

        return options with {
            Theme = theme with {
                ReduxColorSlots = name is "redux-color" or "redux-dark-color",
                IsDark = dark || theme.IsDark == true,
                Tokens = neo ? ThemeTokens.Neo : redux ? ThemeTokens.Redux : theme.Tokens
            }
        };
    }

    internal enum CurveKind : byte {
        Absent,
        Unsupported,
        Null,
        Basis,
        Linear,
        Step,
        Rounded,
        /// <summary><c>stepBefore</c>: a step that turns near its start where a type draws the three steps apart (event modeling).</summary>
        StepBefore,
        /// <summary><c>stepAfter</c>: a step that turns near its end.</summary>
        StepAfter,
    }

    // Keep source presence and invalid values distinct without materializing curve-name strings.
    internal readonly record struct CurveSetting(CurveKind Kind, SourceSpan Span) {
        internal bool Present => Kind != CurveKind.Absent;
        internal EdgeCurve? Curve => Kind switch {
            CurveKind.Basis => EdgeCurve.Basis,
            CurveKind.Linear => EdgeCurve.Linear,
            CurveKind.Step => EdgeCurve.Step,
            CurveKind.StepBefore => EdgeCurve.StepBefore,
            CurveKind.StepAfter => EdgeCurve.StepAfter,
            CurveKind.Rounded => EdgeCurve.RoundedStep,
            _ => null,
        };
    }

    internal static EdgeCurve? ParseCurve(ReadOnlySpan<char> name) => new CurveSetting(CurveName(name), default).Curve;

    /// <summary>The names that <see cref="ParseCurve"/> knows.</summary>
    internal static string[] CurveNames => ["linear", "basis", "rounded", "step", "stepBefore", "stepAfter", "natural", "cardinal", "catmullRom", "monotoneX", "monotoneY", "bumpX", "bumpY"];

    // Mermaid 13's curve names (shared/src/svg/route.ts `curveKind`): the d3 curves without a step are drawn as S-curves,
    // which basis stands for, and `stepBefore` and `stepAfter` as steps.
    private static CurveKind CurveName(ReadOnlySpan<char> name) => name switch {
        "basis" or "bumpX" or "bumpY" or "cardinal" or "catmullRom" or "monotoneX" or "monotoneY" or "natural" => CurveKind.Basis,
        "linear" => CurveKind.Linear,
        "step" => CurveKind.Step,
        "stepBefore" => CurveKind.StepBefore,
        "stepAfter" => CurveKind.StepAfter,
        "rounded" => CurveKind.Rounded,
        _ => CurveKind.Unsupported,
    };


    internal static string? LineHops(MermaidDocument document) {
        if (!HasConfiguration(document))
            return null;
        Found found = Read(document);
        return found.LineHops is { } setting ? HopStyle(document, setting) : null;
    }

    /// <summary>
    /// A layered graph type's hops (Mermaid 13's <c>hopStyle</c>): the swimlane engine's rule when the author lays the diagram out
    /// with <c>layout: swimlane</c>, whose own key defaults to arcs, else the shared key, off by default.
    /// </summary>
    internal static string? GraphLineHops(MermaidDocument document) =>
        HasConfiguration(document) && Read(document).Layout == "swimlane" ? SwimlaneLineHops(document) : LineHops(document);

    /// <summary>
    /// The swimlane layout's hops (Mermaid 13's <c>hopStyle</c>, core/src/layout/hops/style.ts): off when the author sets the
    /// shared key false; else the author's <c>swimlane.lineHops</c>, then the author's shared key, then swimlane's default arc.
    /// </summary>
    internal static string? SwimlaneLineHops(MermaidDocument document) {
        Found found = Read(document);
        if (found.LineHops is { IsString: false, Value: "false" })
            return null;
        if (found.SwimlaneLineHops is { } own)
            return HopStyle(document, own);
        return found.LineHops is { } shared ? HopStyle(document, shared) : "arc";
    }

    private static string? HopStyle(MermaidDocument document, (string Value, SourceSpan Span, bool IsString) setting) {
        if (!setting.IsString && setting.Value == "false")
            return null;
        if ((!setting.IsString && setting.Value == "true") || (setting.IsString && setting.Value == "arc"))
            return "arc";
        if (setting.IsString && setting.Value == "gap")
            return "gap";
        document.Report(DiagnosticSeverity.Warning, setting.Span, DiagnosticCode.NotRendered);
        return null;
    }

    /// <summary><c>gantt.axisFormat</c> (diagram-gantt layout/env.ts), or null.</summary>
    internal static string? GanttAxisFormat(MermaidDocument document) =>
        HasConfiguration(document) ? Read(document).GanttAxisFormat : null;

    /// <summary><c>treeView.defaultIconPack</c> (diagram-treeview config.ts), or null for none.</summary>
    internal static string? TreeViewDefaultIconPack(MermaidDocument document) =>
        HasConfiguration(document) ? Read(document).TreeViewDefaultIconPack : null;

    /// <summary>
    /// The columns for a text drawing: the host's, or <c>ascii.maxWidth</c> where that is less, but never under the least a host may ask for.
    /// </summary>
    internal static int TextWidth(MermaidDocument document, int width) =>
        HasConfiguration(document) && Read(document).AsciiMaxWidth is > 0 and int most ? Math.Min(width, Math.Max(most, 8)) : width;

    /// <summary>
    /// <c>ascii.charset</c>, as Mermaid 13 reads it (<c>packages/core/src/ascii/options.ts</c>): <c>ascii</c> selects the ASCII
    /// glyphs; anything else, or nothing, the Unicode ones.
    /// </summary>
    internal static CellCharset Charset(MermaidDocument document) =>
        HasConfiguration(document) && Read(document).AsciiCharset == "ascii" ? CellCharset.Ascii : CellCharset.Unicode;

    /// <summary><c>ascii.padding</c>: whether the text drawing has blank room in its boxes and wider gaps (<c>roomy</c>). Mermaid 13 draws states without.</summary>
    internal static bool Roomy(MermaidDocument document) => HasConfiguration(document) && Read(document).AsciiRoomy && document.Parser is not StateParser;

    internal static LayoutSettings DiagramTypography(MermaidDocument document, in LayoutSettings options) {
        LabelFont font = options.Font;
        bool sourceFamily = false;
        if (options.ReadsSourceTheme && HasConfiguration(document)) {
            Found found = Read(document);
            IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
            // A class diagram's is its theme's (TextSize); ZenUML's is read here.
            if (found.Profile.Family != DiagramFamily.Class && variables.TryGetValue("fontSize", out string? size)) {
                if (TryFontSize(size, font.Size, out float parsed))
                    font = font with { Size = parsed };
                else
                    SequenceWarning(document, found.VariableSpans["fontSize"]);
            }
            string familyKey = "fontFamily";
            if (found.Profile.Family == DiagramFamily.ZenUml && variables.TryGetValue("zenumlFontFamily", out string? roleFamily)) {
                if (ConfigurationFontFamily.Valid(roleFamily.AsSpan()))
                    familyKey = "zenumlFontFamily";
                else
                    SequenceWarning(document, found.VariableSpans["zenumlFontFamily"]);
            }
            string? family = variables.GetValueOrDefault(familyKey)
                ?? (options.ThemeValueResolver is null ? found.FontFamily : options.ResolvedFontFamily);
            // The options already draw the document's fontFamily, or warned of it (SourceFamily); zenumlFontFamily is read here.
            if (family is not null && familyKey == "fontFamily" && options.SourceFamilyApplied) {
                sourceFamily = ConfigurationFontFamily.Valid(family);
            }
            else if (family is not null) {
                SourceSpan span = variables.ContainsKey(familyKey) ? found.VariableSpans[familyKey] : found.FontFamilySpan;
                if (ConfigurationFontFamily.TryResolve(family, font, options.FontResolver, out LabelFont resolved)) {
                    font = resolved;
                    sourceFamily = true;
                }
                else {
                    SequenceWarning(document, span);
                }
            }
        }
        if (!sourceFamily && font.Face is null && options.FontResolver is { } resolver)
            font = font with { Face = resolver.Resolve(font.Family, font.Kind) };
        font.Validate();
        return options with { Font = font };
    }

    internal static bool TryFontSize(string text, float basis, out float size) {
        size = 0;
        if (!ConfigurationFontSize.TryParse(text, out ConfigurationFontSize token))
            return false;
        size = token.Resolve(basis);
        return float.IsFinite(size) && size is >= 1 and <= 256;
    }

    internal readonly record struct StateGeometryValues(float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, CurveSetting Curve);

    internal readonly record struct JsonSettings(float? MaxValueWidth, int? CollapseDepth, bool? UseMaxWidth = null);
    internal static JsonSettings JsonGeometry(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        if (document.Filled<JsonSettings>() is not { } cache) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            cache = document.Table<JsonSettings>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                Found found = Read(document, values);
                cache.Items.Add(JsonGeometry(document, values) with { UseMaxWidth = JsonSvgWidth(document, found) });
                cache.Filled = true;
            }
        }
        return cache.Items[0];
    }

    private static JsonSettings JsonGeometry(MermaidDocument document, ReadOnlySpan<Setting> values) {
        Setting width = values[(int)Key.JsonMaxValueWidth], depth = values[(int)Key.JsonCollapseDepth];
        float? wrap = null;
        int? collapse = null;
        if (width.Kind != Kind.Missing) {
            if (width.Kind == Kind.Number && width.Value is > 0 and <= 1_000_000)
                wrap = width.Value;
            else
                SequenceWarning(document, width.Span);
        }
        if (depth.Kind != Kind.Missing) {
            if (depth.Kind == Kind.Number && depth.Value >= 0 && depth.Value < int.MaxValue && depth.Value == MathF.Truncate(depth.Value))
                collapse = (int)depth.Value;
            else
                SequenceWarning(document, depth.Span);
        }
        return new(wrap, collapse);
    }

    private static bool? JsonSvgWidth(MermaidDocument document, Found found) => found.SvgWidths.TryGetValue("json", out (string Value, SourceSpan Span, bool IsString) setting)
        ? Responsive(document, setting.Value, setting.Span, setting.IsString) : null;

    internal static CurveSetting StateCurve(MermaidDocument document, Found found) {
        CurveSetting curve = found.Curve.Kind is CurveKind.Absent or CurveKind.Null ? found.RootCurve : found.Curve;
        if (curve.Kind == CurveKind.Unsupported)
            SequenceWarning(document, curve.Span);
        return curve;
    }

    /// <summary>
    /// A class, requirement or usecase diagram's curve (Mermaid 13's curveResolver): <c>class.curve</c>,
    /// <c>requirement.curve</c> or <c>usecase.curve</c>, else the top-level <c>curve</c>; absent when neither is set.
    /// </summary>
    internal static CurveSetting TypeCurve(MermaidDocument document) =>
        HasConfiguration(document) ? StateCurve(document, Read(document)) : default;

    /// <summary>
    /// How a class, requirement or usecase diagram draws and routes its edges: the curve its keys name (an unknown name is
    /// Mermaid 13's DEFAULT_CURVE, rounded) and whether that routes at right angles (curveRouting). Unset, class and
    /// requirement take rounded, usecase the S-curves (<paramref name="curvedByDefault"/>).
    /// </summary>
    internal static (EdgeCurve? Curve, EdgeRouting Routing) TypeRouting(MermaidDocument document, bool curvedByDefault) {
        CurveSetting setting = TypeCurve(document);
        EdgeCurve? curve = setting.Kind == CurveKind.Unsupported ? EdgeCurve.RoundedStep : setting.Curve;
        return (curve, curve is { } named ? Routing(named) : curvedByDefault ? EdgeRouting.Curved : EdgeRouting.Stepped);
    }

    internal static EdgeRouting Routing(EdgeCurve curve) => curve switch {
        EdgeCurve.Step or EdgeCurve.StepBefore or EdgeCurve.StepAfter or EdgeCurve.RoundedStep => EdgeRouting.Stepped,
        EdgeCurve.Basis => EdgeRouting.Curved,
        _ => EdgeRouting.Straight,
    };

    private readonly record struct MarkdownSetting(bool Enabled);

    internal readonly record struct GraphGeometry(float? Padding, float? Margin, float? MinimumWidth, float? NodeSpacing, float? RankSpacing, float? WrapWidth, bool? HideEmpty);

    internal static float? PositiveLength(MermaidDocument document, ReadOnlySpan<Setting> values, Key key) {
        float? value = Length(document, values, key);
        if (value is > 0 || !value.HasValue)
            return value;
        SequenceWarning(document, values[(int)key].Span);
        return null;
    }

    /// <summary>Finite source metrics for graph families. Host font and color resolution stays separate.</summary>
    internal static GraphGeometry GraphMetrics(MermaidDocument document) {
        if (!HasConfiguration(document))
            return default;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        DiagramFamily family = DiagramProfile.Of(document).Family;
        if (family == DiagramFamily.Class) {
            return new(Length(document, values, Key.ClassPadding), Length(document, values, Key.ClassDiagramPadding), null,
                Length(document, values, Key.ClassNodeSpacing), Length(document, values, Key.ClassRankSpacing), null,
                Boolean(document, values[(int)Key.ClassHideEmpty]));
        }

        if (family == DiagramFamily.Entity) {
            return new(Length(document, values, Key.EntityPadding), Length(document, values, Key.EntityDiagramPadding), Length(document, values, Key.EntityMinimumWidth),
                Length(document, values, Key.EntityNodeSpacing), Length(document, values, Key.EntityRankSpacing), Length(document, values, Key.EntityWrappingWidth), null);
        }

        if (family == DiagramFamily.Mindmap)
            return new(Length(document, values, Key.MindmapPadding), null, null, null, null, MindmapWidth(document, values[(int)Key.MindmapMaximumWidth]), null);
        return default;
    }

    /// <summary>One length setting: null when unset, or when it is not a number Mermaid takes (warned once at its value).</summary>
    internal static float? ConfigLength(MermaidDocument document, Key key) {
        if (!HasConfiguration(document))
            return null;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return Length(document, values, key);
    }

    /// <summary>One boolean setting: null when unset, or when it is not <c>true</c> or <c>false</c> (warned once at its value).</summary>
    internal static bool? ConfigFlag(MermaidDocument document, Key key) {
        if (!HasConfiguration(document))
            return null;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return Boolean(document, values[(int)key]);
    }

    /// <summary>Mermaid 13's default <c>titleTopMargin</c>: the title's baseline sits this far above the drawing.</summary>
    internal const float DefaultTitleTopMargin = 25;

    /// <summary>
    /// How much further a class, state or ER diagram's title stands above its drawing than at Mermaid 13's default
    /// <c>titleTopMargin</c> of 25 (diagram-class, -state and -er render/render.ts placeTitle): the title moves up and the
    /// drawing grows by the difference. 0 when unset.
    /// </summary>
    internal static float TitleShift(MermaidDocument document) {
        Key key = DiagramProfile.Of(document).Family switch {
            DiagramFamily.Class => Key.ClassTitleTopMargin,
            DiagramFamily.State => Key.StateTitleTopMargin,
            DiagramFamily.Entity => Key.EntityTitleTopMargin,
            _ => Key.None,
        };
        return key != Key.None && ConfigLength(document, key) is { } margin ? margin - DefaultTitleTopMargin : 0;
    }

    /// <summary>The source's <c>markdownAlwaysOn</c>: the diagram section's own, else the one at the top level, else false.</summary>
    internal static bool MarkdownAlwaysOn(MermaidDocument document) {
        if (!HasConfiguration(document))
            return false;
        if (document.Filled<MarkdownSetting>() is not { } cache) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            cache = document.Table<MarkdownSetting>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                ReadNumbers(document, values);
                var profile = DiagramProfile.Of(document);
                cache.Items.Add(new(profile.MarkdownScope == Key.None && (profile.MarkdownSection ?? profile.InitSection) is { } section
                    ? MermaidLabelText.MarkdownAlwaysOn(document, section, byDefault: false)
                    : C4MarkdownFlag(values[(int)profile.MarkdownScope]) ?? C4MarkdownFlag(values[(int)Key.RootMarkdownAlwaysOn]) ?? false));
                cache.Filled = true;
            }
        }
        return cache.Items[0].Enabled;
    }

    /// <summary><c>class.hierarchicalNamespaces</c>: true (Mermaid's default) nests dotted namespace names.</summary>
    internal static bool HierarchicalNamespaces(MermaidDocument document) {
        if (!HasConfiguration(document))
            return true;
        Span<Setting> values = stackalloc Setting[(int)Key.Count];
        values.Clear();
        ReadNumbers(document, values);
        return Boolean(document, values[(int)Key.ClassHierarchicalNamespaces]) != false;
    }

    internal static bool? Boolean(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind is Kind.True or Kind.False)
            return setting.Kind == Kind.True;
        SequenceWarning(document, setting.Span);
        return null;
    }

    internal static bool IsYamlValue(MermaidDocument document, SourceSpan span) =>
        document.Resolve(ref span).TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("config", out FrontMatterEntry config)
        && span.Start >= config.ValueSpan.Start && span.End <= config.ValueSpan.End;

    internal static bool PaletteTokensEqual(MermaidDocument document, SourceSpan first, SourceSpan second) {
        ReadOnlySpan<char> left = document.Text(first), right = document.Text(second);
        if (left.IsEmpty || right.IsEmpty || left[0] is '{' or '[' || right[0] is '{' or '[')
            return false;
        bool leftString = left[0] is '\'' or '"', rightString = right[0] is '\'' or '"';
        bool leftType = leftString || IsString(left), rightType = rightString || IsString(right);
        if (leftType != rightType)
            return false;
        if (leftString) {
            bool yaml = IsYamlValue(document, first);
            if (PlainQuoted(left, yaml))
                left = left[1..^1];
            else if (Quoted(left, yaml, out string decoded))
                left = decoded;
            else
                return false;
        }
        if (rightString) {
            bool yaml = IsYamlValue(document, second);
            if (PlainQuoted(right, yaml))
                right = right[1..^1];
            else if (Quoted(right, yaml, out string decoded))
                right = decoded;
            else
                return false;
        }
        return left.SequenceEqual(right);
    }

    internal struct FamilyCache {
        internal string? Name;
        internal LabelFontKind Kind;
        internal ILabelFontFace? Face;
    }

    internal static LabelFont? Family(MermaidDocument document, Setting setting, LabelFont inherited, ILabelFontResolver? resolver, ref FamilyCache cache) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind != Kind.Family) {
            SequenceWarning(document, setting.Span);
            return null;
        }
        ReadOnlySpan<char> token = document.Text(setting.Span).Trim();
        ReadOnlySpan<char> value = token;
        string? decoded = null;
        if (!token.IsEmpty && token[0] is '\'' or '"') {
            bool yaml = IsYamlValue(document, setting.Span);
            if (PlainQuoted(token, yaml)) {
                value = token[1..^1];
            }
            else if (Quoted(token, yaml, out decoded)) {
                value = decoded;
            }
            else {
                SequenceWarning(document, setting.Span);
                return null;
            }
        }
        value = value.Trim();
        if (value.IsEmpty)
            return null;
        if (!ConfigurationFontFamily.Valid(value)) {
            SequenceWarning(document, setting.Span);
            return null;
        }
        if (resolver is not null) {
            if (cache.Name is null || cache.Kind != inherited.Kind || !value.SequenceEqual(cache.Name)) {
                // The public resolver owns a string boundary; builtin-only resolution below does not.
                string name = decoded is not null && value.SequenceEqual(decoded) ? decoded : value.ToString();
                cache.Name = name;
                cache.Kind = inherited.Kind;
                cache.Face = resolver.Resolve(name, inherited.Kind);
            }
            if (cache.Face is { } face) {
                LabelFont font = inherited with { Face = face, AuthoredFamily = null };
                font.Validate();
                return font;
            }
        }
        if (ConfigurationFontFamily.TrySingle(value, out LabelFontKind kind))
            return inherited with { Kind = kind, Face = null, AuthoredFamily = null };
        // The family as given, ahead of the stack that measures it, as the root's fontFamily (TryResolve).
        return ConfigurationFontFamily.Authored(value.ToString(), inherited);
    }

    internal static float? FontSize(MermaidDocument document, Setting setting, float basis) {
        if (setting.Kind == Kind.Missing)
            return null;
        float size = setting.Font.Resolve(basis);
        if (setting.Kind == Kind.FontSize && size is >= 1 and <= 256 && float.IsFinite(size))
            return size;
        SequenceWarning(document, setting.Span);
        return null;
    }

    internal static RgbaColor? Color(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind == Kind.Color)
            return setting.Color;
        SequenceWarning(document, setting.Span);
        return null;
    }

    internal static float? Length(MermaidDocument document, ReadOnlySpan<Setting> values, Key key, float maximum = 10000) {
        Setting setting = values[(int)key];
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind == Kind.Number && setting.Value >= 0 && setting.Value <= maximum)
            return setting.Value;
        SequenceWarning(document, setting.Span);
        return null;
    }

    /// <summary>Set while arrange runs under a security profile that does not read the source's configuration.</summary>
    [ThreadStatic] internal static bool t_ignoreConfiguration;

    /// <summary>Whether the source configures anything that this draw reads; what a cache of it reported is then reported again.</summary>
    internal static bool HasConfiguration(MermaidDocument document) {
        if (t_ignoreConfiguration || !Configured(document))
            return false;
        document.RepeatConfiguration();
        return true;
    }

    private static bool Configured(MermaidDocument document) {
        if (document.Host is { SharedConfiguration: > 0 })
            return true;
        // Front matter and directives keep their text in the preamble table: with none, no row of a large diagram need be read.
        if (document.TableItems<PreambleData>().IsEmpty)
            return false;
        if (document.TryGetFrontMatter(out FrontMatter matter) && matter.TryGetEntry("config", out _))
            return true;
        foreach (Directive directive in document.Descendants<Directive>()) {
            if (directive.Kind is DirectiveKind.Init or DirectiveKind.Wrap && directive.IsApplied)
                return true;
        }

        return false;
    }

    internal static (bool? Value, SourceSpan Span) Boolean(MermaidDocument document, string? value, SourceSpan span, bool isString = false) {
        if (value is null)
            return (null, default);
        if (!isString && value == "true")
            return (true, span);
        if (!isString && value == "false")
            return (false, span);
        SequenceWarning(document, span);
        return (null, span);
    }

    private readonly record struct NumericSetting(Key Key, Setting Value);

    internal static bool? C4MarkdownFlag(Setting value) => value.Kind switch { Kind.True => true, Kind.False => false, _ => null };

    private static byte C4BetaHiddenKinds(ReadOnlySpan<char> text, bool yaml) {
        byte hidden = 0;
        var items = new ConfigurationColorList(text, yaml);
        while (items.MoveNext(out SourceSpan item, out bool balanced)) {
            ReadOnlySpan<char> value = item.Of(text).Trim();
            if (!balanced || value.IsEmpty)
                continue;
            if (value[0] is '\'' or '"') {
                if (value.Length < 2 || value[^1] != value[0])
                    continue;
                if (PlainQuoted(value, yaml))
                    value = value[1..^1];
                else if (Quoted(value, yaml, out string decoded))
                    value = decoded;
                else
                    continue;
            }
            else if (!yaml || !IsString(value) || value[0] is '{' or '[') {
                continue;
            }

            hidden |= value switch {
                "person" => 1,
                "softwareSystem" => 2,
                "container" => 4,
                "component" => 8,
                "group" => 16,
                "deploymentNode" => 32,
                "infrastructureNode" => 64,
                _ => 0,
            };
        }
        return hidden;
    }

    internal static int? C4Weight(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind == Kind.Number && setting.Value is >= 1 and <= 1000) {
            if (setting.Value is not (400 or 700))
                SequenceWarning(document, setting.Span);
            return (int)setting.Value;
        }
        SequenceWarning(document, setting.Span);
        return null;
    }

    /// <summary>
    /// <c>mindmap.maxNodeWidth</c>, held to 120 to 1200 px with a warning where that changes it; a value that is no number above 0 is
    /// ignored with one (diagram-mindmap layout/prepare.ts <c>wrapWidthOf</c>).
    /// </summary>
    private static float? MindmapWidth(MermaidDocument document, Setting setting) {
        if (setting.Kind == Kind.Missing)
            return null;
        if (setting.Kind != Kind.Number || !(setting.Value > 0)) {
            SequenceWarning(document, setting.Span);
            return null;
        }
        float width = Math.Clamp(setting.Value, 120, 1200);
        if (width != setting.Value)
            SequenceWarning(document, setting.Span);
        return width;
    }

    /// <summary>Whether an earlier draw of the document has said that the variable at <paramref name="span"/> was dropped.</summary>
    private static bool Dropped(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.ThemeVariableDropped && diagnostic.Span == span)
                return true;
        }

        return false;
    }

    internal static void SequenceWarning(MermaidDocument document, SourceSpan span, string? message = null, DiagnosticCode code = DiagnosticCode.NotRendered) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if ((diagnostic.Code == code || diagnostic.Code is DiagnosticCode.NotRendered or DiagnosticCode.ThemeVariableDropped) && diagnostic.Span == span)
                return;
        }

        if (message is null)
            document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        else
            document.Report(DiagnosticSeverity.Warning, span, code, message.AsSpan(), default);
    }

    /// <summary>Warns at the source of theme variable <paramref name="key"/>, whose value does not read; a host's own value has none.</summary>
    internal static void VariableWarning(MermaidDocument document, Found found, string key) {
        if (found.VariableSpans.TryGetValue(key, out SourceSpan span))
            SequenceWarning(document, span);
    }

    /// <summary>A theme variable a diagram reads by role, as the source sets it; a null value marks a source that sets none.</summary>
    internal readonly record struct RoleSetting<TRole>(TRole Role, string? Value, SourceSpan Span) where TRole : struct, Enum;

    /// <summary>
    /// The source's theme variables that <paramref name="parse"/> gives a role (any but the enum's default, its None), read
    /// once and kept on the document. Only source values are kept: host resolution (<see cref="Resolved"/>) stays outside the cache.
    /// </summary>
    internal static ReadOnlySpan<RoleSetting<TRole>> RoleSettings<TRole>(MermaidDocument document, Func<string, TRole> parse) where TRole : struct, Enum {
        if (document.Filled<RoleSetting<TRole>>() is not { } source) {
            using MermaidDocument.ConfigurationCaching caching = document.CacheConfiguration();
            source = document.Table<RoleSetting<TRole>>();
            if (!source.Filled) {
                source.Items.Clear();
                // A host may resolve a value that is no color yet, so what ApplyTheme drops is still in here.
                Found found = ReadSource(document);
                // The last value of a role counts: a flat name wins over the nested key of the same variable, wherever each stands.
                for (int pass = 0; pass < 2; pass++) {
                    foreach ((string name, string value) in found.Variables) {
                        TRole role = name.Contains('.') == (pass == 0) ? parse(name) : default;
                        if (!EqualityComparer<TRole>.Default.Equals(role, default) && !ConfigValues.HidesText(name, value))
                            source.Items.Add(new(role, value, found.VariableSpans[name]));
                    }
                }
                if (source.Items.Count == 0)
                    source.Items.Add(default);
                source.Filled = true;
            }
        }
        return source.Items.Span;
    }

    /// <summary>The host's resolved value of theme variable <paramref name="name"/> where it has one, else <paramref name="value"/>.</summary>
    internal static string Resolved(in LayoutSettings options, string name, string value) =>
        options.ResolvedThemeVariables is { } resolved && resolved.TryGetValue(name, out string? replacement) ? replacement : value;
}
