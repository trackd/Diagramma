namespace Diagramma.Layout.Themes;

/// <summary>
/// Mermaid 13's wardley variables (diagram-wardley theme/table.ts), resolved: each the author's flat <c>wardley*</c> variable, else
/// its nested <c>wardley.*</c> key, else the theme's rule over the canvas colours (canvasBkg, canvasLineColor, canvasTextColor,
/// which the classic family pins; core/src/theme/specs). Unset (<see cref="IsSet"/> false) on a host-built theme, which then
/// draws a map in its own colours.
/// </summary>
internal readonly record struct WardleyThemeColors {
    internal bool IsSet { get; init; }
    /// <summary><c>wardleyBackgroundColor</c>: the map's background.</summary>
    internal int Background { get; init; }
    /// <summary><c>wardleyAxisColor</c>: the axes, the stage dividers and the pipeline boxes.</summary>
    internal int Axis { get; init; }
    /// <summary><c>wardleyAxisTextColor</c>: the title, axis and stage labels, link labels, notes, (de)accelerator labels and anchors.</summary>
    internal int AxisText { get; init; }
    /// <summary><c>wardleyGridColor</c>: the grid quarters under <c>showGrid</c>.</summary>
    internal int Grid { get; init; }
    /// <summary><c>wardleyComponentFill</c>: a component's circle and a pipeline's square.</summary>
    internal int ComponentFill { get; init; }
    /// <summary><c>wardleyComponentStroke</c>: glyphs, overlays, market marks, inertia bars and (de)accelerator outlines.</summary>
    internal int ComponentStroke { get; init; }
    /// <summary><c>wardleyComponentLabelColor</c>: a component's label.</summary>
    internal int ComponentLabel { get; init; }
    /// <summary><c>wardleyLinkStroke</c>: links, their heads and the pipeline joins.</summary>
    internal int Link { get; init; }
    /// <summary><c>wardleyEvolutionStroke</c> (over <c>wardleyEvolutionColor</c>): trends and their heads.</summary>
    internal int Evolution { get; init; }
    /// <summary><c>wardleyAnnotationStroke</c>: annotation markers and the annotation box.</summary>
    internal int AnnotationStroke { get; init; }
    /// <summary><c>wardleyAnnotationTextColor</c>: annotation numbers and the box's lines.</summary>
    internal int AnnotationText { get; init; }
    /// <summary><c>wardleyAnnotationFill</c>: annotation markers and the annotation box.</summary>
    internal int AnnotationFill { get; init; }

    /// <summary>The table's rules over the canvas colours, before any author variable: the fills canvasBkg (mainBkg in a dark theme).</summary>
    internal static WardleyThemeColors FromCanvas(int background, int line, int text, int mainFill, bool dark) => new() {
        IsSet = true,
        Background = background,
        Axis = line,
        AxisText = text,
        Grid = 0xd3d3d3,
        ComponentFill = dark ? mainFill : background,
        ComponentStroke = line,
        ComponentLabel = text,
        Link = line,
        Evolution = dark ? 0xff6b6b : 0xdc3545,
        AnnotationStroke = line,
        AnnotationText = text,
        AnnotationFill = dark ? mainFill : background,
    };
}
