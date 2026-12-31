namespace Diagramma.Layout.Themes;

/// <summary>
/// A node padding token of Mermaid 13 (core/src/theme/vocabulary.ts, <c>'padding'</c> kind): <see cref="Pixels"/> plus
/// <see cref="PerPadding"/> times the diagram's <c>padding</c> (flowchart's <c>flowchart.padding</c>). The redux family
/// writes plain pixels (specs/geometry.ts <c>REDUX_PADDING</c>), the classic family multiples of <c>padding</c>
/// (specs/classic-geometry.ts <c>CLASSIC_PADDING</c>).
/// </summary>
internal readonly record struct PaddingToken(float Pixels, float PerPadding) {
    /// <summary>
    /// The token for a diagram whose <c>padding</c> is <paramref name="padding"/>. Its pixels scale with the host's padding
    /// (<paramref name="hostPadding"/>), whose default of 10 draws them at Mermaid's size.
    /// </summary>
    internal float Of(float padding, float hostPadding) => (Pixels / 10 * hostPadding) + (PerPadding * padding);
}

/// <summary>
/// Class's relationship marker tokens (diagram-class theme/table.ts <c>CLASSIC</c> and <c>NEO</c>, read by render/markers.ts):
/// the outline of the hollow markers (extension, aggregation) and of the filled ones (composition, dependency), the
/// extension triangle's length, and how far short of the node outline the extension, composition and dependency tips stop.
/// </summary>
internal readonly record struct ClassMarkerTokens(float HollowWidth, float FilledWidth, float ExtensionLength, float ExtensionGap, float CompositionGap, float DependencyGap);

/// <summary>
/// Sequence's tokens in CSS pixels (diagram-sequence theme/table.ts <c>CLASSIC</c> and <c>NEO</c>): <c>actorRadius</c>,
/// <c>actorGlyphBand</c>, <c>messageEndGap</c>, <c>labelBoxExtraHeight</c> and <c>actorFooterPadding</c>.
/// </summary>
internal readonly record struct SequenceTokens(float ActorRadius, float GlyphBand, float MessageEndGap, float LabelBoxExtraHeight, float ActorFooterPadding);

/// <summary>
/// Event modeling's tokens (diagram-eventmodeling theme/table.ts <c>V12_TOKENS</c> and <c>INDIGO</c>): <c>emBoxRadius</c>,
/// <c>emBoxStrokeWidth</c> and <c>emRelationStrokeWidth</c>, <c>emSwimlaneLabelFontSize</c> (null for the theme's font size),
/// <c>emSwimlaneLabelLetterSpacing</c>, and whether <c>emNameFontWeight</c> is bold.
/// </summary>
internal readonly record struct EventModelingTokens(float BoxRadius, float StrokeWidth, float? LaneFontSize, float LaneLetterSpacing, bool NameBold);

/// <summary>
/// The geometry a Mermaid 13 theme carries as tokens (core/src/theme/vocabulary.ts <c>TOKEN_VARIABLES</c>, read as numbers at
/// render time), and those of the type theme tables that move geometry. Every other size is the diagram type's own, the
/// same in every theme. Pixel values are Mermaid's at its 16 px font; a layout scales them as it scales its other pixels.
/// </summary>
internal sealed record ThemeTokens {
    /// <summary>Which family the tokens are, and with it whether the theme is one of Mermaid 13's modern ones (anything but classic).</summary>
    internal ThemeFamily Family { get; init; }
    /// <summary>The base <c>fontSize</c> in pixels: 16 in the classic family, 14 in redux, neo and their derivatives.</summary>
    internal float FontSize { get; init; } = 16;
    /// <summary>The host's font at the theme's <see cref="FontSize"/>: a host size of 16 draws Mermaid's pixels.</summary>
    internal LabelFont Font(LabelFont host) => FontSize == 16 ? host : host with { Size = MathF.Max(1, host.Size * (FontSize / 16)) };
    /// <summary><c>strokeWidth</c>: a node's outline.</summary>
    internal float StrokeWidth { get; init; } = 1;
    /// <summary><c>radius</c>: a rounded corner.</summary>
    internal float Radius { get; init; } = 5;
    /// <summary><c>diamondRadius</c>: how far each tip of a diamond is rounded off along its sides (D909).</summary>
    internal float DiamondRadius { get; init; }
    /// <summary>State's <c>stateChoiceRadius</c> (diagram-state theme/table.ts): the choice diamond's rounded tips, 2 in the indigo family, sharp elsewhere.</summary>
    internal float StateChoiceRadius { get; init; }
    /// <summary><c>dropShadow</c>: whether boxes cast the theme's shadow; the classic family sets none (specs/redux.ts, neo.ts).</summary>
    internal bool DropShadow { get; init; }
    /// <summary><c>nodePaddingX</c>, <c>nodePaddingY</c>: a rectangle's padding per side.</summary>
    internal PaddingToken NodePaddingX { get; init; } = new(0, 2);
    internal PaddingToken NodePaddingY { get; init; } = new(0, 1);
    /// <summary><c>stadiumPaddingX</c>, <c>stadiumPaddingY</c>: a stadium's padding, as totals.</summary>
    internal PaddingToken StadiumPaddingX { get; init; } = new(0, 1);
    internal PaddingToken StadiumPaddingY { get; init; } = new(0, 1);
    /// <summary><c>hexagonPaddingX</c>, <c>hexagonPaddingY</c>: a hexagon's padding, as totals; <c>hexagonSlant</c> divides the height into the point's depth.</summary>
    internal PaddingToken HexagonPaddingX { get; init; } = new(0, 1);
    internal PaddingToken HexagonPaddingY { get; init; } = new(0, 1);
    internal float HexagonSlant { get; init; } = 4;
    /// <summary><c>subroutinePaddingX</c>, <c>subroutinePaddingY</c>: a subroutine's padding inside its two 8 px frames, as totals.</summary>
    internal PaddingToken SubroutinePaddingX { get; init; } = new(0, 1);
    internal PaddingToken SubroutinePaddingY { get; init; } = new(0, 1);
    /// <summary><c>cylinderPaddingX</c>, <c>cylinderPaddingY</c>: a cylinder's padding, as totals.</summary>
    internal PaddingToken CylinderPaddingX { get; init; } = new(0, 1);
    internal PaddingToken CylinderPaddingY { get; init; } = new(0, 1);
    /// <summary><c>leanPaddingX</c>: a lean's or trapezoid's padding per slanted side.</summary>
    internal PaddingToken LeanPaddingX { get; init; } = new(0, 1);
    /// <summary><c>oddPaddingX</c>, <c>oddPaddingY</c>: the padding of <c>&gt;text]</c>, as totals; its notch is a quarter of its height more.</summary>
    internal PaddingToken OddPaddingX { get; init; } = new(0, 1);
    internal PaddingToken OddPaddingY { get; init; } = new(0, 1);
    /// <summary><c>circlePadding</c>: how much wider a circle is than its label's diagonal; <c>circleMinDiameter</c>: its least diameter.</summary>
    internal PaddingToken CirclePadding { get; init; } = new(0, 1);
    internal float CircleMinDiameter { get; init; }
    /// <summary><c>doubleCirclePadding</c>: from the label's corners to the inner ring; <c>doubleCircleGap</c>: from there to the outer one.</summary>
    internal PaddingToken DoubleCirclePadding { get; init; } = new(0, 1);
    internal float DoubleCircleGap { get; init; } = 5;
    /// <summary>ER's <c>erZeroOrMoreCircleOffset</c> (diagram-er theme/table.ts): the zero circle's centre past the tip, 30 in v12 classic, 28 in neo.</summary>
    internal float ErZeroOrMoreCircleOffset { get; init; } = 30;
    /// <summary>Class's relationship markers: v12 classic's 1 px outlines, 17 px triangle and quarter-pixel gaps.</summary>
    internal ClassMarkerTokens ClassMarkers { get; init; } = new(1, 1, 17, 0.25f, 0.25f, 1);
    /// <summary>The circle and cross ends of flowchart's, agentflow's and block's edges, v12 classic's (core theme/table.ts CLASSIC_ARROWHEADS).</summary>
    internal HeadTokens Heads { get; init; } = new(11, 1.1f, 9, 2, 2);
    /// <summary>
    /// Requirement's <c>requirementBorderSize</c> (diagram-requirement theme/table.ts): v12 classic's 1.3 px box outline. Null in
    /// the redux family, whose boxes keep the outline they are drawn with (its palette slots' 2 px where it has them).
    /// </summary>
    internal float? RequirementBorderSize { get; init; } = 1.3f;
    /// <summary>Requirement's <c>relationArrowScale</c>: the 20 × 20 chevron at 1 in the classic family, at 0.8 in the redux one.</summary>
    internal float RelationArrowScale { get; init; } = 1;
    /// <summary>Requirement's authored <c>relationStrokeWidth</c> in CSS pixels; null draws the family's relation line.</summary>
    internal float? RelationStrokeWidth { get; init; }

    internal SequenceTokens Sequence { get; init; } = new(3, 0, 0, 0, 0);
    internal EventModelingTokens EventModeling { get; init; } = new(3, 1, null, 0, true);
    /// <summary>XY chart's <c>xyChartBarStrokeWidth</c> and <c>xyChartLineWidth</c> (diagram-xychart theme/table.ts): the indigo family outlines its bars and thickens its lines.</summary>
    internal float XyChartBarStrokeWidth { get; init; }
    internal float XyChartLineWidth { get; init; } = 2;

    /// <summary>The classic family's (classic, classic-dark, forest, neutral, base): specs/classic.ts and classic-geometry.ts.</summary>
    internal static ThemeTokens Classic { get; } = new();

    /// <summary>The redux family's (redux, redux-color and their dark ones): specs/redux.ts and geometry.ts.</summary>
    internal static ThemeTokens Redux { get; } = new() {
        Family = ThemeFamily.Redux,
        FontSize = 14,
        StrokeWidth = 2,
        Radius = 12,
        DropShadow = true,
        NodePaddingX = new(16, 0),
        NodePaddingY = new(12, 0),
        StadiumPaddingX = new(40, 0),
        StadiumPaddingY = new(24, 0),
        HexagonPaddingX = new(70, 0),
        HexagonPaddingY = new(32, 0),
        HexagonSlant = 3.5f,
        SubroutinePaddingX = new(28, 0),
        SubroutinePaddingY = new(12, 0),
        CylinderPaddingX = new(24, 0),
        CylinderPaddingY = new(24, 0),
        LeanPaddingX = new(0, 2),
        OddPaddingX = new(42, 0),
        OddPaddingY = new(24, 0),
        CirclePadding = new(16, 0),
        CircleMinDiameter = 44,
        DoubleCirclePadding = new(16, 0),
        DoubleCircleGap = 12,
        ErZeroOrMoreCircleOffset = 28,
        ClassMarkers = new(2, 0, 8, 8.25f, 2.75f, 4),
        Heads = new(14, 3.15f, 10.4f, 2.96f, 2),
        RequirementBorderSize = null,
        RelationArrowScale = 0.8f,
        Sequence = new(6, 44, 3, 15, 30),
    };

    /// <summary>Mermaid 13's <c>default</c> and <c>dark</c> (the indigo family): redux's, with diamond tips rounded by 4 (specs/default.ts, dark.ts).</summary>
    internal static ThemeTokens Indigo { get; } = Redux with {
        Family = ThemeFamily.Indigo,
        DiamondRadius = 4,
        StateChoiceRadius = 2,
        EventModeling = new(8, 1.5f, 12, 0.4f, false),
        XyChartBarStrokeWidth = 1,
        XyChartLineWidth = 2.5f,
    };

    /// <summary><c>neo</c> and <c>neo-dark</c>: redux's geometry with a 3 px radius (specs/neo.ts).</summary>
    internal static ThemeTokens Neo { get; } = Redux with { Family = ThemeFamily.Neo, Radius = 3 };
}

/// <summary>Mermaid 13's theme families (core/src/theme/specs): the classic one, and the modern redux, indigo and neo.</summary>
internal enum ThemeFamily : byte {
    /// <summary>classic, classic-dark, forest, neutral and base.</summary>
    Classic,
    /// <summary>redux, redux-color and their dark ones.</summary>
    Redux,
    /// <summary>Mermaid 13's default and dark.</summary>
    Indigo,
    /// <summary>neo and neo-dark.</summary>
    Neo,
}

/// <summary>
/// Mermaid 13's <c>circleArrowheadSize</c>, <c>circleArrowheadGap</c>, <c>crossArrowheadSize</c>, <c>crossArrowheadGap</c> and
/// <c>crossArrowheadStrokeWidth</c>, in CSS pixels; a gap is from the outline to the head (shared/src/svg/arrowheads.ts).
/// </summary>
internal readonly record struct HeadTokens(float CircleSize, float CircleGap, float CrossSize, float CrossGap, float CrossStroke);
