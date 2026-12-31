namespace Diagramma.Layout.Themes;

internal sealed partial class ThemeVariables {
    /// <summary>
    /// One of Mermaid 13's modern themes as <see cref="DeriveModern"/> derives it: the values it resolves to (core/src/theme
    /// specs and the diagram theme tables, resolved), the palettes it writes and its family's tokens. <see cref="Light"/> and
    /// <see cref="Dark"/> are the default and dark themes, whose roles the author leaves unset follow the host; a named redux or
    /// neo theme pins the roles it writes itself (<see cref="Pins"/>).
    /// </summary>
    private sealed class NamedTheme {
        /// <summary>The roles a named theme writes as literals, which count as set where the default theme leaves them to the host.</summary>
        private static readonly string[] s_pinned = [
            "actorLineColor", "signalColor", "signalTextColor", "labelBoxBorderColor", "labelBoxBkgColor", "labelTextColor", "loopTextColor",
            "pieTitleTextColor", "pieLegendTextColor", "pieSectionTextColor", "pieOuterStrokeColor",
        ];

        internal required string Name { get; init; }
        internal required bool IsDark { get; init; }
        internal required (string Key, string Value)[] Seeds { get; init; }
        internal required int PrimaryBorder { get; init; }
        internal bool ColorSlots { get; init; } = true;
        /// <summary>The family's tokens; null keeps the indigo ones of the default and dark themes.</summary>
        internal ThemeTokens? Tokens { get; init; }
        internal IReadOnlyList<RgbaColor>? Pie { get; init; }
        internal IReadOnlyList<RgbaColor>? Scale { get; init; }
        internal IReadOnlyList<RgbaColor>? RadarScale { get; init; }
        internal IReadOnlyList<RgbaColor>? Plot { get; init; }
        /// <summary>The git palette <c>git0</c>–<c>git7</c>; null keeps the default theme's, its first slot the line ink.</summary>
        internal IReadOnlyList<RgbaColor>? Git { get; init; }

        /// <summary>Whether an author's <c>primaryBorderColor</c> is the <c>nodeBorder</c> too, where none is written.</summary>
        internal bool BorderFollows => Name is "redux" or "redux-color" or "neo-dark" || (Name.Length == 0 && !IsDark);

        internal bool Pins(string key) => Name.Length > 0 && Array.IndexOf(s_pinned, key) >= 0;

        internal static NamedTheme Light { get; } = new() { Name = string.Empty, IsDark = false, Seeds = ModernLightValues, PrimaryBorder = 0x6a6fdc };

        internal static NamedTheme Dark { get; } = new() { Name = string.Empty, IsDark = true, Seeds = ModernDarkValues, PrimaryBorder = 0x8a8ff5 };

        internal static NamedTheme? Find(string name) => name switch {
            "redux" => ReduxTheme.Value,
            "redux-color" => ReduxColorTheme.Value,
            "redux-dark" => ReduxDarkTheme.Value,
            "redux-dark-color" => ReduxDarkColorTheme.Value,
            "neo" => NeoTheme.Value,
            "neo-dark" => NeoDarkTheme.Value,
            _ => null,
        };

        // Each is built on first use, so a render that names none of them does not.
        private static class ReduxTheme { internal static readonly NamedTheme Value = Redux("redux", color: false); }
        private static class ReduxColorTheme { internal static readonly NamedTheme Value = Redux("redux-color", color: true); }
        private static class ReduxDarkTheme { internal static readonly NamedTheme Value = ReduxDark("redux-dark", color: false); }
        private static class ReduxDarkColorTheme { internal static readonly NamedTheme Value = ReduxDark("redux-dark-color", color: true); }
        private static class NeoTheme { internal static readonly NamedTheme Value = Neo(); }
        private static class NeoDarkTheme { internal static readonly NamedTheme Value = NeoDark(); }

        /// <summary>The journey section fills of the themes without an item palette: their series tints (specs/redux.ts REDUX_SERIES 12–19).</summary>
        private static readonly (string, string)[] s_lightTints = [("fillType0", "#ececfe"), ("fillType1", "#e9e9f1"), ("fillType2", "#feecfd"), ("fillType3", "#f1e9f0"),
            ("fillType4", "#ecfefd"), ("fillType5", "#e9f1f0"), ("fillType6", "#feeeec"), ("fillType7", "#f1eae9")];

        /// <summary>The dark ones (specs/redux-dark-values.ts REDUX_DARK_SERIES 12–19).</summary>
        private static readonly (string, string)[] s_darkTints = [("fillType0", "#1f2020"), ("fillType1", "#474949"), ("fillType2", "#1f1f20"), ("fillType3", "#474749"),
            ("fillType4", "#1f201f"), ("fillType5", "#474947"), ("fillType6", "#201f20"), ("fillType7", "#494749")];

        /// <summary>
        /// The git palette of <c>redux</c> and <c>neo</c> (specs/redux.ts NEO_GIT): v12's hue steps of #ececfe and #e9e9f1 darkened 25.
        /// The colour themes take their border palette instead.
        /// </summary>
        private static readonly IReadOnlyList<RgbaColor> s_neoGit = [0x7373f8, 0x9b9bbf, 0xf9f986, 0x73b5f8, 0x73f8f8, 0x73f8b5, 0xf873f8, 0xf87373];

        /// <summary><c>redux-dark</c>'s (specs/redux-dark-values.ts REDUX_DARK_GIT, as 13.0.0 resolves it).</summary>
        private static readonly IReadOnlyList<RgbaColor> s_reduxDarkGit = [0x000000, 0x080909, 0x000000, 0x000000, 0x000000, 0x000000, 0x000000, 0x000000];

        /// <summary><c>neo-dark</c>'s (specs/neo-dark.ts NEO_DARK_GIT: v12's fixed colours lightened 25, as 13.0.0 resolves them).</summary>
        private static readonly IReadOnlyList<RgbaColor> s_neoDarkGit = [0x8b0000, 0xb72682, 0x78959e, 0xae683b, 0xe31515, 0xa300c7, 0xfea01c, 0x38bd10];

        /// <summary>v12 theme-base's chart colours, which the redux themes and neo keep as <c>plotColorArray</c> (specs/palettes.ts BASE_PLOT).</summary>
        private static readonly IReadOnlyList<RgbaColor> s_basePlot = [0xfff4dd, 0xffd8b1, 0xffa07a, 0xeceff1, 0xd6dbdf, 0xc3e0a8, 0xffb6a4, 0xffd74d, 0x738fa7, 0xfffff0];

        /// <summary>The Tailwind-300 <c>cScale</c> of the colour themes (specs/palettes.ts TAILWIND_300), which their slices read.</summary>
        private static readonly IReadOnlyList<RgbaColor> s_tailwind300 =
            [0xf4a8ff, 0x46ecd5, 0xffb86a, 0xdab2ff, 0x7bf1a8, 0xc4b4ff, 0xffa2a2, 0xffdf20, 0xa3b3ff, 0xbbf451, 0x74d4ff, 0xffa1ad];

        /// <summary><c>redux</c>'s and <c>neo</c>'s series slots 0–11, their slices (specs/redux.ts REDUX_SERIES).</summary>
        private static readonly IReadOnlyList<RgbaColor> s_reduxSeries =
            [0xececfe, 0xe9e9f1, 0xffffff, 0xbcbcfb, 0xcacadd, 0xfcfccf, 0xfbbcfb, 0xbcfbfb, 0xfeecec, 0xf98bf9, 0x8bf9f9, 0xfbbcbc];

        /// <summary><c>redux-dark</c>'s and <c>neo-dark</c>'s series slots 0–11 (specs/redux-dark-values.ts REDUX_DARK_SERIES, resolved).</summary>
        private static readonly IReadOnlyList<RgbaColor> s_reduxDarkSeries =
            [0x1f2020, 0x474949, 0x201f1f, 0x060606, 0x2e2f2f, 0x060606, 0x060606, 0x060606, 0x201f20, 0x000000, 0x000000, 0x060606];

        /// <summary>The dark hue steps darkened by 25 (specs/scales.ts darkenedScale of DARK_HUE_SOURCES), resolved.</summary>
        private static readonly IReadOnlyList<RgbaColor> s_darkScale =
            [0x000000, 0x080909, 0x000000, 0x000000, 0x000000, 0x000000, 0x000000, 0x000000, 0xc0bfbe, 0x000000, 0x000000, 0x000000];

        /// <summary>
        /// The light redux pair (specs/redux.ts, redux-color.ts): white boxes in the #28253d ink with black lines. <c>redux</c>'s
        /// scale is its white box darkened 25 in every slot, with no item palette; <c>redux-color</c> has the Tailwind palettes.
        /// </summary>
        private static NamedTheme Redux(string name, bool color) => new() {
            Name = name,
            IsDark = false,
            PrimaryBorder = 0x28253d,
            ColorSlots = color,
            Tokens = ThemeTokens.Redux,
            Plot = s_basePlot,
            Git = color ? null : s_neoGit,
            Pie = color ? s_tailwind300 : s_reduxSeries,
            Scale = color ? s_tailwind300 : [0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf, 0xbfbfbf],
            Seeds = [
                ("background", "#ffffff"), ("mainBkg", "#ffffff"), ("nodeBorder", "#28253d"), ("primaryBorderColor", "#28253d"),
                ("primaryTextColor", "#28253d"), ("nodeTextColor", "#28253d"), ("textColor", "#28253d"), ("titleColor", "#28253d"),
                ("lineColor", "#000000"), ("clusterBkg", "#f9f9fb"), ("clusterBorder", "#bdbccc"),
                ("activationBkgColor", "#cccccc"), ("activationBorderColor", "#b3b3b3"),
                ("actorBkg", "#ffffff"), ("actorBorder", "#28253d"), ("actorTextColor", "#28253d"), ("actorLineColor", "#28253d"),
                ("signalColor", "#28253d"), ("signalTextColor", "#28253d"), ("labelBoxBkgColor", "#ffffff"), ("labelBoxBorderColor", "#28253d"),
                ("labelTextColor", "#28253d"), ("loopTextColor", "#28253d"),
                ("noteBkgColor", "#fff5ad"), ("noteBorderColor", "#facc15"), ("noteTextColor", "#28253d"),
                ("sectionBkgColor", color ? "#f4a8ff" : "#bfbfbf"), ("sectionBkgColor2", color ? "#f4a8ff" : "#bfbfbf"),
                ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#28253d"),
                ("taskBkgColor", "#cccccc"), ("taskBorderColor", "#28253d"), ("doneTaskBkgColor", "#d3d3d3"), ("doneTaskBorderColor", "#808080"),
                ("activeTaskBkgColor", "#ffffff"), ("activeTaskBorderColor", "#cccccc"),
                ("xyChartBarStrokeWidth", "0"), ("xyChartLineWidth", "2"),
                ("pieTitleTextColor", "#28253d"), ("pieLegendTextColor", "#28253d"), ("pieSectionTextColor", "#28253d"), ("pieOuterStrokeColor", "#000000"), .. color ? [] : s_lightTints,
            ],
        };

        /// <summary>
        /// The dark redux pair (specs/redux-dark-values.ts, redux-dark.ts, redux-dark-color.ts): near-black boxes with white
        /// borders on a #333333 page. <c>redux-dark</c>'s scale is the dark hue steps darkened 25; <c>redux-dark-color</c> has
        /// the Tailwind-300 scale and border palette.
        /// </summary>
        private static NamedTheme ReduxDark(string name, bool color) => new() {
            Name = name,
            IsDark = true,
            PrimaryBorder = 0xcccccc,
            ColorSlots = color,
            Tokens = ThemeTokens.Redux,
            Plot = s_basePlot,
            Git = color ? null : s_reduxDarkGit,
            Pie = color ? s_tailwind300 : s_reduxDarkSeries,
            Scale = color ? s_tailwind300 : s_darkScale,
            RadarScale = color ? s_tailwind300 : s_darkScale,
            Seeds = [
                ("background", "#333333"), ("mainBkg", "#111113"), ("nodeBorder", "#ffffff"), ("primaryBorderColor", "#cccccc"),
                ("primaryTextColor", "#e0dfdf"), ("nodeTextColor", "#e0dfdf"), ("textColor", "#cccccc"), ("titleColor", "#dfe0e0"),
                ("lineColor", "#cccccc"), ("clusterBkg", "#1e1a2e"), ("clusterBorder", "#bdbccc"),
                ("actorBkg", "#111113"), ("actorBorder", "#ffffff"), ("actorTextColor", "#e0dfdf"), ("actorLineColor", "#ffffff"),
                ("signalColor", "#ffffff"), ("signalTextColor", "#cccccc"), ("labelBoxBkgColor", "#111113"), ("labelBoxBorderColor", "#bdbccc"),
                ("labelTextColor", "#e0dfdf"), ("loopTextColor", "#e0dfdf"), ("activationBkgColor", "#474949"), ("activationBorderColor", "#3e4040"),
                ("noteBkgColor", "#fef9c3"), ("noteBorderColor", "#facc15"), ("noteTextColor", "#28253d"),
                ("sectionBkgColor", color ? "#f4a8ff" : "#000000"), ("sectionBkgColor2", color ? "#f4a8ff" : "#000000"),
                ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#cccccc"),
                ("taskBkgColor", "#1f2020"), ("critBkgColor", "#ff0000"), ("taskBorderColor", "#cccccc"), ("taskTextColor", "#cccccc"), ("taskTextDarkColor", "#cccccc"),
                ("taskTextOutsideColor", "#cccccc"), ("doneTaskBkgColor", "#38383e"), ("activeTaskBkgColor", "#595c5c"), ("activeTaskBorderColor", "#1f2020"),
                ("xyChartBarStrokeWidth", "0"), ("xyChartLineWidth", "2"),
                ("pieTitleTextColor", "#cccccc"), ("pieLegendTextColor", "#cccccc"), ("pieSectionTextColor", color ? "#28253d" : "#cccccc"),
                ("pieOuterStrokeColor", "#000000"), .. color ? ModernDarkJourney : s_darkTints,
            ],
        };

        /// <summary>
        /// <c>neo</c> (specs/neo.ts): white boxes with black borders, #333333 text, the #b3b3b3 primary border, a 3 px corner and
        /// no item palette; its scale is v12's hue steps of #ececfe darkened 25.
        /// </summary>
        private static NamedTheme Neo() => new() {
            Name = "neo",
            IsDark = false,
            PrimaryBorder = 0xb3b3b3,
            ColorSlots = false,
            Tokens = ThemeTokens.Neo,
            Plot = s_basePlot,
            Git = s_neoGit,
            Pie = s_reduxSeries,
            Scale = [0x7373f8, 0x9b9bbf, 0xf9f986, 0xb573f8, 0xf873f8, 0xf873b5, 0xf87373, 0xf8b573, 0xbff986, 0x73f8b5, 0x73f8f8, 0x73b5f8],
            Seeds = [
                ("background", "#ffffff"), ("mainBkg", "#ffffff"), ("nodeBorder", "#000000"), ("primaryBorderColor", "#b3b3b3"),
                ("primaryTextColor", "#333333"), ("nodeTextColor", "#333333"), ("textColor", "#333333"), ("titleColor", "#000000"),
                ("lineColor", "#000000"), ("clusterBkg", "#ffffff"), ("clusterBorder", "#e6e6e6"),
                ("activationBkgColor", "#cccccc"), ("activationBorderColor", "#b3b3b3"),
                ("actorBkg", "#ffffff"), ("actorBorder", "#b3b3b3"), ("actorTextColor", "#333333"), ("actorLineColor", "#b3b3b3"),
                ("signalColor", "#333333"), ("signalTextColor", "#333333"), ("labelBoxBkgColor", "#ffffff"), ("labelBoxBorderColor", "#b3b3b3"),
                ("labelTextColor", "#333333"), ("loopTextColor", "#333333"),
                ("noteBkgColor", "#fff5ad"), ("noteBorderColor", "#e4db95"), ("noteTextColor", "#333333"),
                ("sectionBkgColor", "#8b8bf9"), ("sectionBkgColor2", "#8b8bf9"), ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#b3b3b3"),
                ("taskBkgColor", "#cccccc"), ("taskBorderColor", "#b3b3b3"), ("doneTaskBkgColor", "#d3d3d3"), ("doneTaskBorderColor", "#808080"),
                ("activeTaskBkgColor", "#ffffff"), ("activeTaskBorderColor", "#cccccc"),
                ("xyChartBarStrokeWidth", "0"), ("xyChartLineWidth", "2"),
                ("pieTitleTextColor", "#333333"), ("pieLegendTextColor", "#333333"), ("pieSectionTextColor", "#333333"), ("pieOuterStrokeColor", "#000000"), .. s_lightTints,
            ],
        };

        /// <summary><c>neo-dark</c> (specs/neo-dark.ts): #2a2020 boxes with #cccccc borders on a #333333 page, neo's tokens.</summary>
        private static NamedTheme NeoDark() => new() {
            Name = "neo-dark",
            IsDark = true,
            PrimaryBorder = 0xcccccc,
            ColorSlots = false,
            Tokens = ThemeTokens.Neo,
            Plot = s_basePlot,
            Git = s_neoDarkGit,
            Pie = s_reduxDarkSeries,
            Scale = s_darkScale,
            RadarScale = s_darkScale,
            Seeds = [
                ("background", "#333333"), ("mainBkg", "#2a2020"), ("nodeBorder", "#cccccc"), ("primaryBorderColor", "#cccccc"),
                ("primaryTextColor", "#e0dfdf"), ("nodeTextColor", "#e0dfdf"), ("textColor", "#cccccc"), ("titleColor", "#dfe0e0"),
                ("lineColor", "#cccccc"), ("clusterBkg", "#201f1f"), ("clusterBorder", "#4d4c4c"),
                ("actorBkg", "#2a2020"), ("actorBorder", "#cccccc"), ("actorTextColor", "#e0dfdf"), ("actorLineColor", "#cccccc"),
                ("signalColor", "#cccccc"), ("signalTextColor", "#cccccc"), ("labelBoxBkgColor", "#2a2020"), ("labelBoxBorderColor", "#cccccc"),
                ("labelTextColor", "#e0dfdf"), ("loopTextColor", "#e0dfdf"), ("activationBkgColor", "#474949"), ("activationBorderColor", "#2e3030"),
                ("noteBkgColor", "#fff5ad"), ("noteBorderColor", "#fff8c6"), ("noteTextColor", "#333333"),
                ("sectionBkgColor", "#000000"), ("sectionBkgColor2", "#000000"), ("altSectionBkgColor", "#ffffff"), ("vertLineColor", "#cccccc"),
                ("taskBkgColor", "#1f2020"), ("critBkgColor", "#ff0000"), ("taskBorderColor", "#cccccc"), ("taskTextColor", "#cccccc"), ("taskTextDarkColor", "#cccccc"),
                ("taskTextOutsideColor", "#cccccc"), ("doneTaskBkgColor", "#584343"), ("activeTaskBkgColor", "#595c5c"), ("activeTaskBorderColor", "#1f2020"),
                ("xyChartBarStrokeWidth", "0"), ("xyChartLineWidth", "2"),
                ("pieTitleTextColor", "#cccccc"), ("pieLegendTextColor", "#cccccc"), ("pieSectionTextColor", "#cccccc"), ("pieOuterStrokeColor", "#000000"), .. s_darkTints,
            ],
        };
    }
}
