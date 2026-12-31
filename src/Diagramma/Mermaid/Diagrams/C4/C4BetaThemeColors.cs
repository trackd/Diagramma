namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Finite authored paint roles, resolved for one render without a palette allocation.</summary>
internal struct C4BetaThemeColors {
    internal enum Role : byte {
        None, Person, PersonBorder, System, SystemBorder, Container, ContainerBorder, Component, ComponentBorder,
        Infrastructure, InfrastructureBorder, External, ExternalBorder, Boundary, Relation, EdgeLabel, EdgeBackground, Title,
        // Legacy C4's element palette (D909): each group's fill and outline, its own then its external one, and the text.
        PersonBg, PersonBd, ExternalPersonBg, ExternalPersonBd, SystemBg, SystemBd, ExternalSystemBg, ExternalSystemBd,
        ContainerBg, ContainerBd, ExternalContainerBg, ExternalContainerBd, ComponentBg, ComponentBd, ExternalComponentBg, ExternalComponentBd,
        ElementText, ElementAltText,
    }

    [InlineArray(36)]
    private struct Slots {
        private TextColor _first;
    }

    private Slots _colors;

    internal static bool IsDark(DiagramTheme? theme) => theme is not null &&
        ((((theme.Background.Rgb >> 16) & 255) * 299) + (((theme.Background.Rgb >> 8) & 255) * 587) + ((theme.Background.Rgb & 255) * 114)) < 128000;

    internal static C4BetaThemeColors Defaults(DiagramTheme? theme) {
        C4BetaThemeColors colors = default;
        if (theme is null)
            return colors;
        // Mermaid 13's C4 table (diagram-c4 theme/table.ts:139-147): relations take the page's textColor in every theme, and
        // a label's tag is inked with textColor where it reads on the tag, else black or white.
        colors[Role.Relation] = TextColor.Of(theme.Text);
        if (theme.Heading is int title)
            colors[Role.Title] = TextColor.Of(title);
        colors.SetLabelInk(theme, (theme.EdgeLabelBackground ?? theme.Background).Rgb);
        bool dark = IsDark(theme);
        if (theme.Tokens.Family == ThemeFamily.Indigo)
            colors.SetIndigo(theme, dark);
        for (Role role = Role.Person; role <= Role.ExternalBorder; role++) {
            colors[role] = TextColor.Of(dark ? role switch {
                Role.Person => 0x449ff4,
                Role.PersonBorder => 0x0a7fe5,
                Role.System => 0x51a0ec,
                Role.SystemBorder => 0x3d84c7,
                Role.Container => 0x60a0dc,
                Role.ContainerBorder => 0x62a3e0,
                Role.Component => 0x6eaeed,
                Role.ComponentBorder => 0x96c7f7,
                Role.Infrastructure => 0x9e9e9e,
                Role.InfrastructureBorder => 0x8d8d8d,
                Role.External => 0xbfbfbf,
                _ => 0xb0b0b0,
            } : role switch {
                Role.Person => 0x08427b,
                Role.PersonBorder => 0x073b6f,
                Role.System => 0x1168bd,
                Role.SystemBorder => 0x3c7fc0,
                Role.Container => 0x296eb8,
                Role.ContainerBorder => 0x3c7fc0,
                Role.Component => 0x216ec8,
                Role.ComponentBorder => 0x5591ce,
                Role.Infrastructure => 0x6b6b6b,
                Role.InfrastructureBorder => 0x5a5a5a,
                Role.External => 0x6c6c6c,
                _ => 0x8a8a8a,
            });
        }

        if (!dark)
            return colors;
        if (colors[Role.Boundary].IsDefault)
            colors[Role.Boundary] = TextColor.Of(theme!.NodeStroke);
        return colors;
    }

    /// <summary>
    /// The <c>indigo</c> family's legacy C4 (diagram-c4 theme/table.ts <c>INDIGO</c>, <c>INDIGO_DARK</c>; D909): an own element
    /// the theme's box (<c>mainBkg</c> inside <c>nodeBorder</c>), an external one a neutral grey, each group a nuance of that fill
    /// (the person 24 % of the border, the system 12 %, the container none, the component half way to the page); the text the
    /// page's ink, and the page's background on a chosen fill the ink does not read on. Boundaries are a muted ink. The other
    /// families keep v12's palette, which the layout draws when a slot is unset.
    /// </summary>
    private void SetIndigo(DiagramTheme theme, bool dark) {
        (int fill, int border) external = dark ? (0x1d1e2b, 0x7d7f92) : (0xf5f5f7, 0x8b8d9c);
        for (int group = 0; group < 4; group++) {
            Set(ref this, group, false, theme.NodeFill.Rgb, theme.NodeStroke.Rgb, theme.Background.Rgb);
            Set(ref this, group, true, external.fill, external.border, theme.Background.Rgb);
        }
        this[Role.ElementText] = TextColor.Of(theme.Text);
        this[Role.ElementAltText] = TextColor.Of(theme.Background);
        this[Role.Boundary] = TextColor.Of(dark ? 0xb9bbd0 : 0x5b5e78);

        static void Set(ref C4BetaThemeColors colors, int group, bool outside, int fill, int border, int page) {
            colors[Legacy(group, outside, false)] = TextColor.Of(group switch {
                0 => ThemeVariables.Mix(border, fill, 0.24),
                1 => ThemeVariables.Mix(border, fill, 0.12),
                2 => fill,
                _ => ThemeVariables.Mix(page, fill, 0.5),
            });
            colors[Legacy(group, outside, true)] = TextColor.Of(border);
        }
    }

    /// <summary>A legacy C4 group's palette slot: the person (0), system (1), container (2) or component (3), its own or external, fill or outline.</summary>
    internal static Role Legacy(int group, bool external, bool border) => (Role)((int)Role.PersonBg + (group * 4) + (external ? 2 : 0) + (border ? 1 : 0));

    /// <summary>
    /// A legacy C4 element's text with no <c>$fontColor</c> (render/paint.ts <c>elementText</c>): <c>c4ElementTextColor</c>, or on a
    /// fill an author chose (<paramref name="chosen"/>) where that does not reach 4.5:1, whichever of it and
    /// <c>c4ElementAltTextColor</c> reads better. Without the first, and off an author's fill without either, the text that reads best on <paramref name="fill"/>: v12's white
    /// is not readable on its own pale fills (a deliberate difference).
    /// </summary>
    internal readonly int ElementInk(TextColor chosen, int fill) {
        TextColor own = this[Role.ElementText], alt = this[Role.ElementAltText];
        if (own.IsDefault && (alt.IsDefault || chosen.IsDefault))
            return PixelChart.ReadableContrast(chosen.IsDefault ? fill : chosen.Over(0xffffff));
        int below = chosen.IsDefault ? fill : chosen.Over(0xffffff), ownRgb = own.IsDefault ? 0xffffff : own.Over(below), altRgb = alt.IsDefault ? 0xffffff : alt.Over(below);
        if (chosen.IsDefault)
            return ownRgb;
        int ground = chosen.Over(0xffffff);
        double ownContrast = PixelChart.ContrastRatio(ownRgb, ground);
        return ownContrast >= 4.5 || ownContrast >= PixelChart.ContrastRatio(altRgb, ground) ? ownRgb : altRgb;
    }

    /// <summary>
    /// <c>contrast(c4EdgeLabelBackground, textColor, contrast(c4EdgeLabelBackground, #000000, #ffffff))</c>: the page's text
    /// where it reaches AA on <paramref name="tag"/> or reads at least as well as black or white, else the better of those.
    /// </summary>
    internal void SetLabelInk(DiagramTheme theme, int tag) {
        double black = PixelChart.ContrastRatio(0x000000, tag), white = PixelChart.ContrastRatio(0xffffff, tag), text = PixelChart.ContrastRatio(theme.Text.Rgb, tag);
        int fallback = black >= 4.5 || black >= white ? 0x000000 : 0xffffff;
        this[Role.EdgeLabel] = TextColor.Of(text >= 4.5 || text >= Math.Max(black, white) ? theme.Text : fallback);
    }

    internal TextColor this[Role role] { readonly get => _colors[(int)role]; set => _colors[(int)role] = value; }
    internal readonly TextColor Text(C4BetaElementKind kind, bool external) => this[ElementRole(kind, external)];
    internal readonly TextColor Border(C4BetaElementKind kind, bool external) => this[(Role)((int)ElementRole(kind, external) + 1)];

    private static Role ElementRole(C4BetaElementKind kind, bool external) => external ? Role.External : kind switch {
        C4BetaElementKind.Person => Role.Person,
        C4BetaElementKind.SoftwareSystem => Role.System,
        C4BetaElementKind.Component => Role.Component,
        C4BetaElementKind.InfrastructureNode => Role.Infrastructure,
        _ => Role.Container,
    };

    internal static Role Parse(string name) => name switch {
        "c4PersonColor" => Role.Person,
        "c4PersonBorder" => Role.PersonBorder,
        "c4SoftwareSystemColor" => Role.System,
        "c4SoftwareSystemBorder" => Role.SystemBorder,
        "c4ContainerColor" => Role.Container,
        "c4ContainerBorder" => Role.ContainerBorder,
        "c4ComponentColor" => Role.Component,
        "c4ComponentBorder" => Role.ComponentBorder,
        "c4InfrastructureNodeColor" => Role.Infrastructure,
        "c4InfrastructureNodeBorder" => Role.InfrastructureBorder,
        "c4ExternalColor" => Role.External,
        "c4ExternalBorder" => Role.ExternalBorder,
        "c4BoundaryColor" => Role.Boundary,
        "c4RelationColor" => Role.Relation,
        "c4EdgeLabelColor" => Role.EdgeLabel,
        "c4EdgeLabelBackground" => Role.EdgeBackground,
        "c4TitleColor" => Role.Title,
        "c4PersonBgColor" => Role.PersonBg,
        "c4PersonBorderColor" => Role.PersonBd,
        "c4ExternalPersonBgColor" => Role.ExternalPersonBg,
        "c4ExternalPersonBorderColor" => Role.ExternalPersonBd,
        "c4SystemBgColor" => Role.SystemBg,
        "c4SystemBorderColor" => Role.SystemBd,
        "c4ExternalSystemBgColor" => Role.ExternalSystemBg,
        "c4ExternalSystemBorderColor" => Role.ExternalSystemBd,
        "c4ContainerBgColor" => Role.ContainerBg,
        "c4ContainerBorderColor" => Role.ContainerBd,
        "c4ExternalContainerBgColor" => Role.ExternalContainerBg,
        "c4ExternalContainerBorderColor" => Role.ExternalContainerBd,
        "c4ComponentBgColor" => Role.ComponentBg,
        "c4ComponentBorderColor" => Role.ComponentBd,
        "c4ExternalComponentBgColor" => Role.ExternalComponentBg,
        "c4ExternalComponentBorderColor" => Role.ExternalComponentBd,
        "c4ElementTextColor" => Role.ElementText,
        "c4ElementAltTextColor" => Role.ElementAltText,
        _ => Role.None,
    };

    internal static string Name(Role role) => role switch {
        Role.Person => "c4PersonColor",
        Role.PersonBorder => "c4PersonBorder",
        Role.System => "c4SoftwareSystemColor",
        Role.SystemBorder => "c4SoftwareSystemBorder",
        Role.Container => "c4ContainerColor",
        Role.ContainerBorder => "c4ContainerBorder",
        Role.Component => "c4ComponentColor",
        Role.ComponentBorder => "c4ComponentBorder",
        Role.Infrastructure => "c4InfrastructureNodeColor",
        Role.InfrastructureBorder => "c4InfrastructureNodeBorder",
        Role.External => "c4ExternalColor",
        Role.ExternalBorder => "c4ExternalBorder",
        Role.Boundary => "c4BoundaryColor",
        Role.Relation => "c4RelationColor",
        Role.EdgeLabel => "c4EdgeLabelColor",
        Role.EdgeBackground => "c4EdgeLabelBackground",
        Role.Title => "c4TitleColor",
        Role.PersonBg => "c4PersonBgColor",
        Role.PersonBd => "c4PersonBorderColor",
        Role.ExternalPersonBg => "c4ExternalPersonBgColor",
        Role.ExternalPersonBd => "c4ExternalPersonBorderColor",
        Role.SystemBg => "c4SystemBgColor",
        Role.SystemBd => "c4SystemBorderColor",
        Role.ExternalSystemBg => "c4ExternalSystemBgColor",
        Role.ExternalSystemBd => "c4ExternalSystemBorderColor",
        Role.ContainerBg => "c4ContainerBgColor",
        Role.ContainerBd => "c4ContainerBorderColor",
        Role.ExternalContainerBg => "c4ExternalContainerBgColor",
        Role.ExternalContainerBd => "c4ExternalContainerBorderColor",
        Role.ComponentBg => "c4ComponentBgColor",
        Role.ComponentBd => "c4ComponentBorderColor",
        Role.ExternalComponentBg => "c4ExternalComponentBgColor",
        Role.ExternalComponentBd => "c4ExternalComponentBorderColor",
        Role.ElementText => "c4ElementTextColor",
        Role.ElementAltText => "c4ElementAltTextColor",
        _ => string.Empty,
    };
}
