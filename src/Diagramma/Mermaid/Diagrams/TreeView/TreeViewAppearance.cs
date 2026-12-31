namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>Explicit TreeView theme roles, resolved for one render without a palette allocation.</summary>
internal struct TreeViewAppearance {
    internal enum Role : byte { None, Label, Line, Icon, Description, HighlightBackground, HighlightStroke, DirectoryLabel, LabelSize }

    [InlineArray(8)]
    private struct Slots {
        private RgbaColor? _first;
    }

    private Slots _colors;
    internal float? FontSize;
    internal RgbaColor? this[Role role] { readonly get => _colors[(int)role]; set => _colors[(int)role] = value; }

    /// <summary>A theme variable's role, by its flat name or, as Mermaid 13 also reads it, nested under <c>themeVariables.treeView</c>.</summary>
    internal static Role Parse(string name) => name switch {
        "treeViewLabelColor" or "treeView.labelColor" => Role.Label,
        "treeViewLineColor" or "treeView.lineColor" => Role.Line,
        "treeViewIconColor" or "treeView.iconColor" => Role.Icon,
        "treeViewDescriptionColor" or "treeView.descriptionColor" => Role.Description,
        "treeViewHighlightBg" or "treeView.highlightBg" => Role.HighlightBackground,
        "treeViewHighlightStroke" or "treeView.highlightStroke" => Role.HighlightStroke,
        "treeViewDirLabelColor" or "treeView.dirLabelColor" => Role.DirectoryLabel,
        "treeViewLabelFontSize" or "treeView.labelFontSize" => Role.LabelSize,
        _ => Role.None,
    };

    internal static string Name(Role role) => role switch {
        Role.Label => "treeViewLabelColor",
        Role.Line => "treeViewLineColor",
        Role.Icon => "treeViewIconColor",
        Role.Description => "treeViewDescriptionColor",
        Role.HighlightBackground => "treeViewHighlightBg",
        Role.HighlightStroke => "treeViewHighlightStroke",
        Role.DirectoryLabel => "treeViewDirLabelColor",
        Role.LabelSize => "treeViewLabelFontSize",
        _ => string.Empty,
    };
}
