namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>
/// The geometry tokens and label colours of a Mermaid 13 git graph that the theme's shared colours do not carry: its family's
/// token set, the author's <c>git*</c> sizes over it, and the commit, tag and branch label colour variables.
/// </summary>
internal struct GitPaint {
    /// <summary>
    /// The theme's family (diagram-gitgraph theme/table.ts): the classic one v12's look; redux v12's redux geometry; indigo
    /// that geometry in the line and text inks, with slot-tinted label boxes; neo the classic geometry in the node colours.
    /// </summary>
    internal ThemeFamily Family;
    internal float CommitLabelFontSize, TagLabelFontSize, CommitRadius, LaneShift;
    internal float BranchLabelPaddingX, BranchLabelPaddingY, BranchLabelRadius, BranchLabelShiftX, BranchLabelOffsetY;
    internal float ArrowWidth, HighlightInnerSize, MergeRadius, ReverseCrossSize, CherryPickDotRadius;
    /// <summary>Whether the first branch, labels and bullet insides take the node colours (<c>gitNodeColors</c>).</summary>
    internal bool NodeColors;
    /// <summary>Whether branch label boxes are filled in the branch colour (<c>gitPaletteColors</c>).</summary>
    internal bool PaletteColors;
    /// <summary>Whether the theme has a border palette (<c>borderColorArray</c>): the first branch alone takes the node colours.</summary>
    internal bool BorderPalette;
    internal int? CommitLabelColor, CommitLabelBackground, TagLabelColor, TagLabelBackground, TagLabelBorder, CommitLineColor;
    /// <summary>The first branch and the tag outline (<c>gitInk</c>), and the branch and commit texts (<c>gitTextInk</c>).</summary>
    internal int? Ink, TextInk;
    /// <summary>Whether the author set <c>git0</c>, which a theme with a border palette does not draw a git graph's first branch in.</summary>
    internal bool AuthoredGit0;
    /// <summary>
    /// The author's <c>primaryColor</c> and <c>secondaryColor</c>, which the paint without the node colours
    /// (<c>gitNodeColors: false</c>) reads on Mermaid 13's default and dark themes: bullet insides, tag and commit label fills.
    /// </summary>
    internal int? PrimaryColor, SecondaryColor;
    /// <summary>Authored <c>gitBranchLabelBkg1</c>… fills, present where the mask bit is set.</summary>
    internal PacketPaint.SlotColors BranchLabelBackground;
    internal ushort BranchLabelBackgroundSet;

    /// <summary>Whether the family draws v12's classic look: plain branch boxes, label backgrounds, 8 px arrows.</summary>
    internal readonly bool ClassicLook => Family is ThemeFamily.Classic or ThemeFamily.Neo;

    /// <summary>The family's own <c>gitCommitRadius</c>: 10 in the classic and neo families, 7 in redux and indigo.</summary>
    internal readonly float ThemeCommitRadius => ClassicLook ? 10 : 7;

    /// <summary>Mermaid 13's token set for a family.</summary>
    internal static GitPaint For(ThemeFamily family) => family is ThemeFamily.Classic or ThemeFamily.Neo
        ? new() {
            Family = family,
            CommitLabelFontSize = 10,
            TagLabelFontSize = 10,
            CommitRadius = 10,
            LaneShift = 0,
            BranchLabelPaddingX = 0,
            BranchLabelPaddingY = 0,
            BranchLabelRadius = 4,
            BranchLabelShiftX = 0,
            BranchLabelOffsetY = 0,
            ArrowWidth = 8,
            HighlightInnerSize = 12,
            MergeRadius = 6,
            ReverseCrossSize = 5,
            CherryPickDotRadius = 2.75f,
            NodeColors = family == ThemeFamily.Neo,
            PaletteColors = true,
        }
        : new() {
            Family = family,
            CommitLabelFontSize = 10,
            TagLabelFontSize = 10,
            CommitRadius = 7,
            LaneShift = 9,
            BranchLabelPaddingX = 16,
            BranchLabelPaddingY = 12,
            BranchLabelRadius = 0,
            BranchLabelShiftX = 11,
            BranchLabelOffsetY = 22,
            ArrowWidth = 2,
            HighlightInnerSize = 8,
            MergeRadius = 5,
            ReverseCrossSize = 4,
            CherryPickDotRadius = 2.5f,
            NodeColors = true,
            PaletteColors = false,
        };

    /// <summary>Mermaid 13's label box slots after the first branch: <c>gitBranchLabelBkg1</c> to <c>gitBranchLabelBkg7</c>.</summary>
    internal const int BranchLabelSlots = 7;

    /// <summary>The authored label box fill of branch slot <paramref name="slot"/> (1-based, as Mermaid numbers them), if any.</summary>
    internal readonly int? BranchLabelFill(int slot) =>
        slot is >= 1 and <= BranchLabelSlots && (BranchLabelBackgroundSet & (1 << (slot - 1))) != 0 ? BranchLabelBackground[slot - 1] : null;
}
