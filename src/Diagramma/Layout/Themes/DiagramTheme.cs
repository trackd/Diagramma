using System.Linq;

namespace Diagramma;

/// <summary>
/// The colors of a pixel layout, as 0xRRGGBB. The built-in themes are Mermaid's, calculated as Mermaid calculates them. A
/// themed drawing paints its own <see cref="Background"/>; with <see cref="Terminal"/>, drawings use the host's colors
/// (<see cref="RasterOptions.Foreground"/>) and fill nothing. Each of the built-in ones is a new object every time it is read. Color lists (<see cref="Pie"/>, <see cref="Scale"/> and the
/// others) are copied into read-only lists when the theme is created, so a shared theme cannot be changed through them.
/// </summary>
/// <example><code>
/// DiagramTheme shop = DiagramTheme.Default with {
///     NodeFill = 0xFFF3E0,
///     NodeStroke = 0xE65100,
///     Line = 0x5D4037,
/// };
/// var layout = new PixelLayoutOptions { Theme = shop };
/// </code></example>
public sealed record DiagramTheme {
    private readonly IReadOnlyList<int> _pie = null!;
    private readonly IReadOnlyList<int> _git = null!;
    private readonly IReadOnlyList<int> _series = null!;
    private readonly IReadOnlyList<int> _scale = null!;
    private readonly IReadOnlyList<int>? _venn;
    private readonly IReadOnlyList<int>? _kanbanColumns;
    private readonly IReadOnlyList<int>? _quadrantFills;
    private readonly IReadOnlyList<int?>? _quadrantTextColors;

    /// <summary>Theme's light or dark trait, or null to infer it from the background for custom themes.</summary>
    public bool? IsDark { get; init; }
    /// <summary>Behind everything.</summary>
    public required int Background { get; init; }
    /// <summary>Text outside boxes: edge labels, axes, legends.</summary>
    public required int Text { get; init; }
    /// <summary>Edge-label text, or null to use each diagram's ordinary text color.</summary>
    public int? EdgeLabelText { get; init; }
    /// <summary>Edge-label background, or null to use the containing diagram surface.</summary>
    public int? EdgeLabelBackground { get; init; }
    /// <summary>Titles of diagrams and clusters.</summary>
    public required int Title {
        get;
        init => (field, Heading) = (value, null);
    }
    /// <summary>Edges, arrows and axes.</summary>
    public required int Line { get; init; }
    /// <summary>Inside a node.</summary>
    public required int NodeFill { get; init; }
    /// <summary>A node's border.</summary>
    public required int NodeStroke { get; init; }
    /// <summary>A node's label.</summary>
    public required int NodeText { get; init; }
    /// <summary>Class diagram text, or null to use the node text color.</summary>
    public int? ClassText { get; init; }
    /// <summary>Entity relationship marker fill, or null to use the node fill.</summary>
    public int? EntityMarkerFill { get; init; }
    /// <summary>
    /// ER attribute row fills, odd and even (diagram-er theme/table.ts <c>rowOdd</c>, <c>rowEven</c>: the classic themes' <c>rowBkg</c>
    /// and <c>rowAltBkg</c>). Null in the redux family, whose rows show the entity's fill.
    /// </summary>
    internal (int Odd, int Even)? EntityRows { get; init; }
    /// <summary>An author's <c>erRowOddTextColor</c> and <c>erRowEvenTextColor</c>, over the rows' contrast ink.</summary>
    internal (int? Odd, int? Even) EntityRowInks { get; init; }
    /// <summary>Git cherry-pick symbol color, or null for white.</summary>
    public int? GitCherryPick { get; init; }
    /// <summary>Git tag label color, or null to use the node text color.</summary>
    public int? GitTagLabel { get; init; }
    /// <summary>The fill the classic theme pins behind a git tag whatever the author's <c>primaryColor</c> (core specs/classic.ts <c>calloutBkg</c>).</summary>
    internal int? GitTagLabelBackground { get; init; }
    /// <summary>Architecture edge color, or null to use the theme line color.</summary>
    public int? ArchitectureEdge { get; init; }
    /// <summary>Architecture arrow color, or null to use the theme line color.</summary>
    public int? ArchitectureArrow { get; init; }
    /// <summary>Architecture group border color, or null for the Mermaid 13 default.</summary>
    public int? ArchitectureGroupBorder { get; init; }
    /// <summary>Mermaid 13 quadrant fills in numerical order, or null for the default colors.</summary>
    public IReadOnlyList<int>? QuadrantFills { get => _quadrantFills; init => _quadrantFills = ThemeList<int>.From(value); }
    /// <summary>Mermaid 13 quadrant point color, or null to use the theme text color.</summary>
    public int? QuadrantPoint { get; init; }
    /// <summary>Mermaid 13 quadrant label colors in numerical order, with null entries using the default quadrant colors.</summary>
    public IReadOnlyList<int?>? QuadrantTexts { get => _quadrantTextColors; init => _quadrantTextColors = ThemeList<int?>.From(value); }
    /// <summary>Mermaid 13 quadrant point label color, or null to use the default text color.</summary>
    public int? QuadrantPointText { get; init; }
    /// <summary>Mermaid 13 quadrant horizontal axis label color, or null to use the default text color.</summary>
    public int? QuadrantXAxisText { get; init; }
    /// <summary>Mermaid 13 quadrant vertical axis label color, or null to use the default text color.</summary>
    public int? QuadrantYAxisText { get; init; }
    /// <summary>Mermaid 13 quadrant title color, or null to use the theme title color.</summary>
    public int? QuadrantTitle { get; init; }
    /// <summary>Mermaid 13 packet field fill, or null for light gray.</summary>
    public int? PacketBlockFill { get; init; }
    /// <summary>Mermaid 13 packet field border, or null for black.</summary>
    public int? PacketBlockStroke { get; init; }
    /// <summary>Mermaid 13 packet field label color, or null for black.</summary>
    public int? PacketLabel { get; init; }
    /// <summary>Mermaid 13 packet first-bit label color, or null for black.</summary>
    public int? PacketStartByte { get; init; }
    /// <summary>Mermaid 13 packet last-bit label color, or null for black.</summary>
    public int? PacketEndByte { get; init; }
    /// <summary>Mermaid 13 packet title color, or null for black.</summary>
    public int? PacketTitle { get; init; }
    /// <summary>Mermaid 13 sequence signal and number badge color, or null to use the default foreground.</summary>
    public int? SequenceSignal { get; init; }
    /// <summary>Mermaid 13 sequence message text color, or null to use the default foreground.</summary>
    public int? SequenceSignalText { get; init; }
    /// <summary>Mermaid 13 sequence number text color, or null to choose a contrasting color.</summary>
    public int? SequenceNumber { get; init; }
    // Mermaid 13 rectBkgColor: the fill of a sequence `rect` written without a colour, or with one it refuses (diagram-sequence
    // render/paint.ts `rect`); null draws none.
    internal int? SequenceRectFill { get; init; }
    // Mermaid 13's authored sequence lengths (diagram-sequence layout/metrics.ts, render/paint.ts): actorRadius rounds a
    // participant box, labelBoxExtraHeight is added to a fragment's tab, messageEndGap stops a message short of its target and
    // actorFooterPadding is added below the drawing. Null keeps the family's own.
    internal float? SequenceActorRadius { get; init; }
    internal float? SequenceLabelBoxExtraHeight { get; init; }
    internal float? SequenceMessageEndGap { get; init; }
    internal float? SequenceActorFooterPadding { get; init; }
    // Mermaid 13 actorGlyphBand: the height of the band a symbol stands on (diagram-sequence layout/columns.ts bandStack,
    // layout/layout.ts labels); 0 draws the classic symbols. Null keeps the family's own (44 redux, 0 classic).
    internal float? SequenceGlyphBand { get; init; }
    /// <summary>Mermaid 13 sequence lifeline color, or null to use the actor border.</summary>
    public int? SequenceActorLine { get; init; }
    /// <summary>Mermaid 13 sequence fragment border color, or null to use the actor border.</summary>
    public int? SequenceFragmentBorder { get; init; }
    /// <summary>Mermaid 13 sequence fragment tab fill, or null to use the actor fill.</summary>
    public int? SequenceFragmentFill { get; init; }
    /// <summary>Mermaid 13 sequence fragment tab text color, or null to use actor text.</summary>
    public int? SequenceFragmentLabel { get; init; }
    /// <summary>Mermaid 13 sequence fragment title color, or null to use actor text.</summary>
    public int? SequenceFragmentText { get; init; }
    /// <summary>Mermaid 13 XY chart title color, or null to use the theme text color.</summary>
    public int? XyChartTitle { get; init; }
    /// <summary>XY bar value-label ink, or null for readable contrast inside bars and theme text outside.</summary>
    public int? XyChartDataLabel { get; init; }
    /// <summary>Mermaid 13 XY chart X-axis title color, or null to use the theme text color.</summary>
    public int? XyChartXAxisTitle { get; init; }
    /// <summary>Mermaid 13 XY chart X-axis label color, or null to use the theme text color.</summary>
    public int? XyChartXAxisLabel { get; init; }
    /// <summary>Mermaid 13 XY chart X-axis tick color, or null to use the theme text color.</summary>
    public int? XyChartXAxisTick { get; init; }
    /// <summary>Mermaid 13 XY chart X-axis line color, or null to use the theme text color.</summary>
    public int? XyChartXAxisLine { get; init; }
    /// <summary>Mermaid 13 XY chart Y-axis title color, or null to use the theme text color.</summary>
    public int? XyChartYAxisTitle { get; init; }
    /// <summary>Mermaid 13 XY chart Y-axis label color, or null to use the theme text color.</summary>
    public int? XyChartYAxisLabel { get; init; }
    /// <summary>Mermaid 13 XY chart Y-axis tick color, or null to use the theme text color.</summary>
    public int? XyChartYAxisTick { get; init; }
    /// <summary>Mermaid 13 XY chart Y-axis line color, or null to use the theme text color.</summary>
    public int? XyChartYAxisLine { get; init; }
    /// <summary>Mermaid 13 quadrant outside border color, or null to use the node border.</summary>
    public int? QuadrantExternalBorder { get; init; }
    /// <summary>Mermaid 13 quadrant dividing line color, or null to use the node border.</summary>
    public int? QuadrantInternalBorder { get; init; }
    /// <summary>Inside a subgraph, namespace, boundary or composite state.</summary>
    public required int ClusterFill { get; init; }
    /// <summary>A cluster's border.</summary>
    public required int ClusterStroke { get; init; }
    /// <summary>Inside a note.</summary>
    public required int NoteFill { get; init; }
    /// <summary>A note's border.</summary>
    public required int NoteStroke { get; init; }
    /// <summary>A note's text.</summary>
    public required int NoteText { get; init; }
    /// <summary>Inside a sequence participant and the tag of a frame.</summary>
    public required int ActorFill { get; init; }
    /// <summary>A participant's border.</summary>
    public required int ActorStroke { get; init; }
    /// <summary>A participant's name.</summary>
    public required int ActorText { get; init; }
    /// <summary>Inside an activation bar.</summary>
    public required int ActivationFill { get; init; }
    /// <summary>An activation bar's border.</summary>
    public required int ActivationStroke { get; init; }
    /// <summary>A gantt task.</summary>
    public required int Task { get; init; }
    /// <summary>A gantt task marked <c>done</c>.</summary>
    public required int TaskDone { get; init; }
    /// <summary>A gantt task marked <c>active</c>.</summary>
    public required int TaskActive { get; init; }
    /// <summary>A gantt task marked <c>crit</c>.</summary>
    public required int TaskCritical { get; init; }
    /// <summary>Gantt task outline, or null to use the task fill.</summary>
    public int? GanttTaskBorder { get; init; }
    /// <summary>Gantt completed-task outline, or null to use the task fill.</summary>
    public int? GanttDoneBorder { get; init; }
    /// <summary>Gantt active-task outline, or null to use the task fill.</summary>
    public int? GanttActiveBorder { get; init; }
    /// <summary>Gantt critical-task outline, or null to use the task fill.</summary>
    public int? GanttCriticalBorder { get; init; }
    /// <summary>Gantt excluded-day fill, or null for the translucent foreground fallback.</summary>
    public int? GanttExcluded { get; init; }
    /// <summary>Gantt today-marker color, or null for red.</summary>
    public int? GanttToday { get; init; }
    /// <summary>Gantt <c>vert</c> marker color, its line and its label (Mermaid's <c>vertLineColor</c>), or null for the task outline.</summary>
    public int? GanttVertical { get; init; }
    /// <summary>Gantt section-band color, or null to use the chart scale palette.</summary>
    public int? GanttSection { get; init; }
    /// <summary>Gantt alternating section-band color, or null to use the chart scale palette.</summary>
    public int? GanttAlternateSection { get; init; }
    /// <summary>Gantt third section-band color, or null to use the chart scale palette.</summary>
    public int? GanttSection2 { get; init; }
    /// <summary>Gantt grid color, or null to use the Mermaid 13 default.</summary>
    public int? GanttGrid { get; init; }
    /// <summary>Gantt regular task text, or null for the theme text.</summary>
    public int? GanttTaskText { get; init; }
    /// <summary>Gantt completed and active task text, or null for contrast with the task fill.</summary>
    public int? GanttTaskTextDark { get; init; }
    /// <summary>Gantt critical task text, or null for the theme text.</summary>
    public int? GanttCriticalText { get; init; }
    /// <summary>Gantt text outside a task, or null for the theme text.</summary>
    public int? GanttTaskTextOutside { get; init; }
    /// <summary>Mermaid pie slice outlines, or null for black.</summary>
    public int? PieStroke { get; init; }
    /// <summary>Mermaid pie outer outline, or null for black.</summary>
    public int? PieOuterStroke { get; init; }
    /// <summary>Mermaid pie title text, or null for the theme text.</summary>
    public int? PieTitle { get; init; }
    /// <summary>Mermaid pie legend text, or null for the theme text.</summary>
    public int? PieLegend { get; init; }
    /// <summary>Mermaid pie percentage text, or null for the theme text.</summary>
    public int? PieSectionText { get; init; }
    /// <summary>Pie slices, in order; at least one.</summary>
    public required IReadOnlyList<int> Pie { get => _pie; init => _pie = ThemeList<int>.From(value); }
    /// <summary>Git branches, in order; at least one.</summary>
    public required IReadOnlyList<int> Git { get => _git; init => _git = ThemeList<int>.From(value); }
    /// <summary>
    /// The ink of a branch's name on a box in its <see cref="Git"/> colour, by slot (Mermaid 13's <c>gitBranchLabel</c>); -1 in a
    /// slot, or null for all, where the theme sets none.
    /// </summary>
    internal IReadOnlyList<int>? GitBranchLabels { get; init; }
    /// <summary>A highlighted commit's square, by slot (Mermaid 13's <c>gitInv</c>); -1 in a slot, or null for all, for the inverse of <see cref="Git"/>.</summary>
    internal IReadOnlyList<int>? GitInverse { get; init; }
    /// <summary>A commit id's box and ink in base, its secondary colour and the inverse (Mermaid 13's <c>badgeBkg</c>, <c>badgeTextColor</c>); null for the cluster fill's.</summary>
    internal (int Fill, int Ink)? GitCommitLabel { get; init; }
    /// <summary>Series of an xychart or a radar, in order; at least one.</summary>
    public required IReadOnlyList<int> Series { get => _series; init => _series = ThemeList<int>.From(value); }
    /// <summary>Sections of other charts and the fallback Venn palette, in order; at least one.</summary>
    public required IReadOnlyList<int> Scale { get => _scale; init => _scale = ThemeList<int>.From(value); }
    /// <summary>Venn set colors, in order; null uses <see cref="Scale"/>.</summary>
    public IReadOnlyList<int>? Venn { get => _venn; init => _venn = ThemeList<int>.From(value); }
    /// <summary>Mermaid 13 Kanban column colors; null lightens <see cref="Scale"/> by ten HSL lightness points.</summary>
    public IReadOnlyList<int>? KanbanColumns { get => _kanbanColumns; init => _kanbanColumns = ThemeList<int>.From(value); }
    /// <summary>Mermaid 13 radar axis color, or null for <see cref="Line"/>.</summary>
    public int? RadarAxis { get; init; }
    /// <summary>Mermaid 13 radar graticule color, or null for light gray.</summary>
    public int? RadarGraticule { get; init; }
    /// <summary>Radar curve colors where they differ from <see cref="Scale"/>: Mermaid 13's dark theme keeps the light <c>cScale</c> for curves.</summary>
    internal IReadOnlyList<int>? RadarScale { get; init; }
    /// <summary>An xychart's canvas fill (<c>xyChartBackgroundColor</c>); unset, the theme's background.</summary>
    internal int? XyChartBackground { get; init; }
    /// <summary>An xychart data label drawn beside its bar (<c>xyChartDataLabelOutsideColor</c>).</summary>
    internal int? XyChartDataLabelOutside { get; init; }
    /// <summary>An xychart's legend text (<c>xyChartLegendTextColor</c>).</summary>
    internal int? XyChartLegendText { get; init; }
    /// <summary>An xychart bar's outline (<c>xyChartBarStrokeColor</c>).</summary>
    internal int? XyChartBarStroke { get; init; }
    /// <summary>An xychart bar's outline width in pixels (<c>xyChartBarStrokeWidth</c>); 0 draws none.</summary>
    internal float? XyChartBarStrokeWidth { get; init; }
    /// <summary>An xychart line's width in pixels (<c>xyChartLineWidth</c>).</summary>
    internal float? XyChartLineWidth { get; init; }
    /// <summary>
    /// Mermaid 13's xychart plot palette (<c>plotColorArray</c>) for a theme whose own differs from <see cref="Series"/>; read
    /// only while <see cref="Series"/> is the built-in one, so a host's or author's list still wins.
    /// </summary>
    internal IReadOnlyList<int>? XyChartPlotColors { get; init; }
    /// <summary>
    /// Mermaid 13's arrowhead geometry for flowchart and state (<c>arrowheadGap</c>, <c>arrowheadLength</c>,
    /// <c>arrowheadWidth</c>; core/src/theme/vocabulary.ts): the room between a node's outline and the tip, and the head's
    /// length and width. The classic family's 0, 8 and 8 unless a theme sets its own (the modern ones 4, 10.5 and 12.78).
    /// </summary>
    internal float ArrowheadGap { get; init; }
    internal float ArrowheadLength { get; init; } = 8;
    internal float ArrowheadWidth { get; init; } = 8;
    /// <summary>
    /// Mermaid 13's theme geometry (<see cref="ThemeTokens"/>): font size, stroke width, radius and node padding by family. The
    /// classic family's unless a theme sets its own.
    /// </summary>
    internal ThemeTokens Tokens { get; init; } = ThemeTokens.Classic;
    internal bool ReduxColorSlots { get; init; }
    // Set on a modern theme built from themeVariables, and on the redux-color pair: Mermaid 13's palette slots paint class boxes,
    // entities, flowchart subgraphs, sequence participants and activations over an authored mainBkg, nodeBorder, clusterBkg,
    // actorBkg, … (shared/src/svg/document.ts paletteSlots; diagram-sequence render/symbols.ts `fillOf`, render.ts
    // `drawActivations`), and sequence lifelines take signalColor (theme/table.ts indigo D909). A host's own colours still win.
    internal bool SlotsOverAuthored { get; init; }
    /// <summary>
    /// The gradient Mermaid 13's <c>neo</c> themes, and any theme with <c>useGradient</c>, stroke node and cluster outlines with;
    /// a palette slot and an author's own stroke win over it. Unset, an outline is its border color.
    /// </summary>
    internal OutlineGradient? Gradient { get; init; }
    /// <summary>What a node or cluster of a pixel layout is outlined in: the <see cref="Gradient"/>, else its border color.</summary>
    internal int OutlineInk(int border) => Gradient is null ? border : PixelScene.GradientOutline;
    internal TextColor OutlineColor(int border) => Gradient is null ? TextColor.Of(border) : TextColor.GradientOutline;
    /// <summary>A document's <c>dropShadow: none</c>: no box casts the theme's shadow (see <see cref="CastsShadow"/>).</summary>
    internal bool NoDropShadow { get; init; }
    /// <summary>Whether boxes cast the theme's drop shadow: the theme's <see cref="ThemeTokens.DropShadow"/>, unless the document set <c>none</c>.</summary>
    internal bool CastsShadow => Tokens.DropShadow && !NoDropShadow;
    /// <summary>
    /// Mermaid 13's <c>primaryBorderColor</c> and <c>primaryTextColor</c> (core/src/theme/specs), which a classic theme keeps apart
    /// from its node border and node text: the JSON diagram's table border and text read them (diagram-json theme/table.ts).
    /// </summary>
    internal int? PrimaryBorder { get; init; }
    internal int? PrimaryText { get; init; }
    internal IReadOnlyList<int>? TimelineClassicLabels { get; init; }
    /// <summary>Mermaid 13's <c>scaleLabelColor</c> in the classic family (core/src/theme/specs): the ink on its colour scale. Null is the node text.</summary>
    internal int? ScaleLabelInk { get; init; }
    /// <summary>A modern theme's <c>primaryTextColor</c> where the author wrote it or a <c>textColor</c> that parts the two; null is the node text.</summary>
    internal int? BaseInk { get; init; }
    /// <summary>The ink of a label on a slot of the colour scale.</summary>
    internal int SlotInk => ScaleLabelInk ?? NodeText;
    /// <summary>Mermaid 13's <c>canvasLineColor</c> where a theme writes it, the arrows of an event model; null is the line.</summary>
    internal int? CanvasLine { get; init; }
    /// <summary>The title above a diagram, which Mermaid paints with <c>textColor</c>, where that is not <see cref="Title"/>. Setting <see cref="Title"/> clears it.</summary>
    internal int? Heading { get; init; }
    /// <summary>
    /// Whether Mermaid 13's dark rules apply (core theme.ts <c>dark</c>): in a dark theme, and where the author sets
    /// <c>darkMode: true</c> in any other, which leaves the theme's own dark values alone.
    /// </summary>
    internal bool DarkRules { get => field || IsDark == true; init; }
    internal IReadOnlyList<int>? TimelineClassicRules { get; init; }
    /// <summary>The classic family's <c>gitBranchLabel0</c>, which inks a mindmap's root; null in the others.</summary>
    internal int? GitRootLabel { get; init; }
    /// <summary>
    /// Mermaid 13's <c>timelineSlotFill0</c>-<c>11</c>, <c>timelineSlotBorder0</c>-<c>11</c>, <c>cScale0</c>-<c>11</c> and
    /// <c>cScaleLabel0</c>-<c>11</c>, in that order, where the author writes them: a timeline box's fill, outline, both of them and
    /// text (diagram-timeline render/paint.ts); <see langword="null"/> when none is written.
    /// </summary>
    internal IReadOnlyList<int?>? TimelineSlots { get; init; }
    /// <summary>Mermaid 13's timeline geometry and paint variables where the author writes them (diagram-timeline theme/vocabulary.ts).</summary>
    internal TimelineThemeVariables Timeline { get; init; }
    internal JourneyThemeColors Journey { get; init; }
    /// <summary>
    /// Mermaid 13's <c>tertiaryColor</c> and <c>tertiaryBorderColor</c> (core/src/theme/specs and spec.ts); a railroad special is
    /// drawn in them. Unset on a host-built theme, which then draws a special as a note.
    /// </summary>
    internal int? Tertiary { get; init; }
    internal int? TertiaryBorder { get; init; }
    /// <summary>
    /// Mermaid 13's <c>nestedBkg</c> in the classic family (diagram-state theme/table.ts <c>inline(nestedBkg)</c>): the body of a
    /// composite state nested in an odd number of others. Set only on a calculated classic-family theme, whose composites are then
    /// drawn in the canvas and box colours; unset, a composite keeps the cluster colours.
    /// </summary>
    internal int? StateNestedFill { get; init; }
    /// <summary>
    /// Mermaid 13's <c>secondaryBorderColor</c> and <c>secondaryTextColor</c> in the classic family; a railroad terminal is
    /// outlined and labelled in them. Unset on a host-built theme and in the redux family.
    /// </summary>
    internal int? SecondaryBorder { get; init; }
    internal int? SecondaryText { get; init; }
    internal RailroadThemeColors Railroad { get; init; }
    internal UsecaseThemeColors Usecase { get; init; }
    internal StateThemeColors State { get; init; }
    internal WardleyThemeColors Wardley { get; init; }
    internal CynefinThemeColors Cynefin { get; init; }
    /// <summary>
    /// Mermaid 13's <c>blockCompositeClusterPaint</c> (diagram-block theme/table.ts): on (the classic family's token), a block
    /// composite without a palette slot is painted in the cluster colours, its fill at half and its border at a fifth opacity; off
    /// (the redux family's), in the leaves'. Unset on a host-built theme, which keeps its cluster style.
    /// </summary>
    internal bool? BlockCompositeClusterPaint { get; init; }
    /// <summary>Mermaid 13's <c>vennTitleTextColor</c> where the author writes it: a venn diagram's title (diagram-venn render/paint.ts).</summary>
    internal int? VennTitleText { get; init; }
    /// <summary>Mermaid 13's <c>vennSetTextColor</c> where the author writes it: an overlap's label and a text node, without their own <c>color</c>.</summary>
    internal int? VennSetText { get; init; }
    internal ZenUmlThemeRoles ZenUml { get; init; }
    /// <summary>Mermaid 13's <c>clusterStrokeWidth</c> where the author writes it: how wide a group's frame is drawn.</summary>
    internal float? ClusterWidth { get; init; }
    /// <summary>Mermaid 13's <c>arrowheadColor</c> where the author writes it: a flowchart's, block's or state diagram's head on a line without a stroke of its own.</summary>
    internal int? Arrowhead { get; init; }
    /// <summary>Mermaid 13's <c>flowchartSymbolColor</c> where the author writes it: the solid symbols' ink (diagram-flowchart theme/table.ts).</summary>
    internal int? FlowchartSymbol { get; init; }
    /// <summary>Mermaid 13's <c>flowchartEmbedFrameBkg</c> where the author writes it: the fill of an embedded diagram's frame in any theme (render.ts themeOwn).</summary>
    internal int? FlowchartEmbedFrame { get; init; }
    /// <summary>Mermaid 13's <c>archEdgeWidth</c> where the author writes it (3 unset, diagram-architecture theme/table.ts).</summary>
    internal float? ArchitectureEdgeWidth { get; init; }
    /// <summary>Mermaid 13's <c>archGroupBorderWidth</c> where the author writes it (2 unset).</summary>
    internal float? ArchitectureGroupBorderWidth { get; init; }
    /// <summary>Mermaid 13's <c>classTerminalFontSize</c> where the author writes it: a class relation's multiplicities (11 px unset).</summary>
    internal float? ClassTerminalFontSize { get; init; }

    internal static SceneStyle ReduxNodeStyle(int index) {
        ReadOnlySpan<int> fills = [0xfdf4ff, 0xf0fdfa, 0xfff7ed, 0xecfeff, 0xf0fdf4, 0xf5f3ff, 0xfef2f2, 0xfefce8, 0xeef2ff, 0xf7fee7, 0xf0f9ff, 0xfff1f2];
        ReadOnlySpan<int> strokes = [0xe879f9, 0x2dd4bf, 0xfb923c, 0x22d3ee, 0x4ade80, 0xa78bfa, 0xf87171, 0xfacc15, 0x818cf8, 0xa3e635, 0x38bdf8, 0xfb7185];
        int i = index % fills.Length;
        return new SceneStyle { Stroke = TextColor.Of(strokes[i]), Fill = TextColor.Of(fills[i]), StrokeWidth = 2 };
    }

    /// <summary>
    /// A slot's paint: the item palette, or for a redux or neo theme without one (<c>redux</c>, <c>redux-dark</c>, <c>neo</c>,
    /// <c>neo-dark</c>) the box itself, since every slot those themes write is <c>mainBkg</c> in <c>nodeBorder</c> (the diagram
    /// theme tables' slot rules over an empty <c>bkgColorArray</c> and <c>borderColorArray</c>).
    /// </summary>
    internal SceneStyle SlotStyle(int index) => MonochromeSlots
        ? new SceneStyle { Stroke = TextColor.Of(NodeStroke), Fill = TextColor.Of(NodeFill) }.WithWidth(Tokens.StrokeWidth)
        : PaletteStyle(index).WithWidth(Tokens.StrokeWidth);

    /// <summary>
    /// The item palette's slot. A dark theme's palette has borders and no fills (<c>bkgColorArray</c> is empty), so its slots are
    /// filled as a box, in <c>mainBkg</c>.
    /// </summary>
    internal SceneStyle PaletteStyle(int index) => IsDark == true ? ReduxNodeStyle(index) with { Fill = TextColor.Of(NodeFill) } : ReduxNodeStyle(index);

    /// <summary>
    /// A class or entity box's slot (<see cref="SlotStyle"/>), or nothing where the theme has no item palette. A box colour the
    /// host set wins over the slot's (<see cref="SlotsOverAuthored"/>).
    /// </summary>
    internal SceneStyle NodeSlot(int index) {
        if (!ReduxColorSlots)
            return default;
        SceneStyle slot = SlotStyle(index);
        return SlotsOverAuthored ? slot : slot with {
            Fill = NodeFill == ModernDefaults.NodeFill ? slot.Fill : TextColor.Of(NodeFill),
            Stroke = NodeStroke == ModernDefaults.NodeStroke ? slot.Stroke : TextColor.Of(NodeStroke),
        };
    }

    /// <summary>A flowchart subgraph's or lane's slot over <paramref name="style"/>, as <see cref="NodeSlot"/>; a dark theme's is filled in <c>clusterBkg</c>.</summary>
    internal SceneStyle ClusterSlot(int index, SceneStyle style, out bool outlined) {
        SceneStyle slot = SlotStyle(index);
        outlined = SlotsOverAuthored || ClusterStroke == ModernDefaults.ClusterStroke;
        return style with {
            Fill = IsDark == true ? TextColor.Of(ClusterFill) : SlotsOverAuthored || ClusterFill == ModernDefaults.ClusterFill ? slot.Fill : style.Fill,
            Stroke = outlined ? slot.Stroke : style.Stroke,
        };
    }

    /// <summary>A redux or neo theme without an item palette: its slots are the box (<see cref="SlotStyle"/>).</summary>
    internal bool MonochromeSlots => !ReduxColorSlots && Tokens.Family is ThemeFamily.Redux or ThemeFamily.Neo;
    internal DiagramTheme ModernDefaults => IsDark == true ? SharedDark : SharedDefault;
    /// <summary><see cref="IsDark"/>, or for a custom theme without it whether the background is dark (YIQ brightness under half).</summary>
    internal bool DarkPage => IsDark ?? ((Background >> 16 & 255) * 299 + (Background >> 8 & 255) * 587 + (Background & 255) * 114) < 128000;
    // Every named theme but the two a render starts from (Default, and the modern one over it) is built on first use, in a holder
    // class of its own: deriving them all with this class costs a cold start the JIT of each palette's code.
    internal static IReadOnlyList<int> DarkScale => DarkScaleTable.Value;
    private static class DarkScaleTable {
        internal static readonly IReadOnlyList<int> Value = Array.AsReadOnly(Enumerable.Range(0, 12)
            .Select(static index => ThemeVariables.Mix(ReduxNodeStyle(index).Stroke.Rgb, 0x13141f, 0.16)).ToArray());
    }

    /// <summary>The colors of Mermaid 12's <c>default</c>, as literal values: for what is drawn without a theme.</summary>
    internal static DiagramTheme Mermaid12 { get; } = ThemeTable.Default();

    /// <summary>Mermaid's <c>classic</c>, its look before version 13: light, lavender nodes. <see cref="Default"/> is what draws by default.</summary>
    public static DiagramTheme Classic => ClassicTheme.Value with { };
    private static class ClassicTheme { internal static readonly DiagramTheme Value = BuiltIn("classic")!; }
    /// <summary>Mermaid's <c>classic-dark</c>, its dark look before version 13.</summary>
    public static DiagramTheme ClassicDark => ClassicDarkTheme.Value with { };
    private static class ClassicDarkTheme { internal static readonly DiagramTheme Value = BuiltIn("classic-dark")!; }
    /// <summary>Mermaid's <c>forest</c>: light, green.</summary>
    public static DiagramTheme Forest => ForestTheme.Value with { };
    private static class ForestTheme { internal static readonly DiagramTheme Value = BuiltIn("forest")!; }
    /// <summary>Mermaid's <c>neutral</c>: light, gray.</summary>
    public static DiagramTheme Neutral => NeutralTheme.Value with { };
    private static class NeutralTheme { internal static readonly DiagramTheme Value = BuiltIn("neutral")!; }
    /// <summary>Mermaid's <c>base</c>: the one whose variables follow from <c>primaryColor</c>.</summary>
    public static DiagramTheme Base => BaseTheme.Value with { };
    private static class BaseTheme { internal static readonly DiagramTheme Value = BuiltIn("base")!; }

    private static class NeoTheme { internal static readonly DiagramTheme Value = BuiltIn("neo")!; }
    private static class NeoDarkTheme { internal static readonly DiagramTheme Value = BuiltIn("neo-dark")!; }

    /// <summary>Mermaid's own look, light: what draws where nothing else is asked for.</summary>
    public static DiagramTheme Default => SharedDefault with { };
    // PowerShell can set init properties, so what the library draws with never leaves it: every public getter gives a copy. A copy is one object
    // without its lists, which are read-only, and it equals the original.
    internal static DiagramTheme SharedDefault { get; } = ThemeTable.Modern();

    /// <summary>Mermaid's own look in the dark, with colored accents on dark surfaces.</summary>
    public static DiagramTheme Dark => SharedDark with { };
    internal static DiagramTheme SharedDark => DarkTheme.Value;
    private static class DarkTheme { internal static readonly DiagramTheme Value = ThemeVariables.ModernDark(); }

    /// <summary>
    /// For a picture in a terminal: lines and texts in the host's own color, which is light, and no page. Its own values are those of <see cref="Dark"/>, so that
    /// a copy with a change, as <c>Terminal with { Line = 0xFF0000 }</c>, is <see cref="Dark"/> with that change, page and all.
    /// </summary>
    public static DiagramTheme Terminal => TerminalTheme.Value with { };
    private static class TerminalTheme { internal static readonly DiagramTheme Value = SharedDark with { IsTerminal = true }; }
    private bool IsTerminal { get; init; }

    /// <summary>The theme as the layouts take it, for which <see cref="Terminal"/> is none.</summary>
    internal static DiagramTheme? ForLayout(DiagramTheme? theme) => theme is { IsTerminal: true } && theme == TerminalTheme.Value ? null : theme;

    /// <summary>
    /// A theme by Mermaid 13's name (<c>default</c>, <c>dark</c>, <c>neo</c>, <c>redux-dark-color</c>, …), which draws as a diagram that names it, with variables
    /// (<c>primaryColor</c>, <c>lineColor</c>, …) set as <c>themeVariables</c> sets them. Null for a name that Mermaid does not have. Variables that are not
    /// colors, or are not used, are ignored; <c>none</c> and <c>transparent</c> give the color behind.
    /// </summary>
    public static DiagramTheme? FromMermaid(string name, IReadOnlyDictionary<string, string>? variables = null) {
        ArgumentNullException.ThrowIfNull(name);
        if (variables is { Count: > 0 })
            return BuiltIn(name, variables)?.Painted();
        return name switch {
            "default" => Default, "dark" => Dark, "classic" => Classic, "classic-dark" => ClassicDark, "forest" => Forest, "neutral" => Neutral, "base" => Base,
            "neo" => NeoTheme.Value with { }, "neo-dark" => NeoDarkTheme.Value with { }, _ => BuiltIn(name),
        };
    }

    /// <summary>
    /// The names that Mermaid's <c>themeVariables</c> can have, of every type of diagram, in the order of their letters. A name with <c>#</c> at its end stands
    /// for one with a number there, such as <c>pie1</c>. Those that are not colors (<c>fontSize</c>, …) work in a diagram's own text only. Names are
    /// read with their case; a name that is not here changes nothing.
    /// </summary>
    public static IReadOnlyList<string> VariableNames => AllVariables.Names;
    private static class AllVariables { internal static readonly IReadOnlyList<string> Names = Array.AsReadOnly(ThemeVariables.Names()); }

    /// <summary>One of Mermaid 13's themes, which draws as a diagram that names it; <see cref="MermaidTheme.Auto"/> is the light default.</summary>
    /// <param name="theme">The theme.</param>
    /// <param name="variables">Colors to change in it, by Mermaid's names, as in <see cref="FromMermaid(string, IReadOnlyDictionary{string, string})"/>.</param>
    public static DiagramTheme FromMermaid(MermaidTheme theme, IReadOnlyDictionary<string, string>? variables = null) =>
        FromMermaid(theme == MermaidTheme.Auto ? "default" : SourceSettings.NameOf(theme), variables)!;

    /// <summary>The one way to a theme's values, for a host's name and for a diagram's (<c>ThemeReader</c>).</summary>
    private static DiagramTheme? BuiltIn(string name, IReadOnlyDictionary<string, string>? variables = null) {
        DiagramTheme? theme = name switch {
            "default" => ThemeVariables.ModernLight(variables),
            "dark" => ThemeVariables.ModernDark(variables),
            _ => ThemeVariables.Named(name, variables) ?? ThemeVariables.Calculate(name, variables, mermaid13: true),
        };
        return theme is null ? null : ThemeVariables.WithGradient(theme, variables, out _);
    }

    /// <summary>The theme as a host reads it: a color that paints nothing (<see cref="RgbaColor.Unpainted"/>) is the color behind it.</summary>
    internal DiagramTheme Painted() {
        DiagramTheme painted = this with {
            Background = Paint(Background), Text = Paint(Text), EdgeLabelText = Paint(EdgeLabelText), EdgeLabelBackground = Paint(EdgeLabelBackground),
            Title = Paint(Title), Heading = Paint(Heading), Line = Paint(Line), NodeFill = Paint(NodeFill), NodeStroke = Paint(NodeStroke), NodeText = Paint(NodeText),
            ClassText = Paint(ClassText), EntityMarkerFill = Paint(EntityMarkerFill), GitCherryPick = Paint(GitCherryPick),
            GitTagLabel = Paint(GitTagLabel), ArchitectureEdge = Paint(ArchitectureEdge), ArchitectureArrow = Paint(ArchitectureArrow),
            ArchitectureGroupBorder = Paint(ArchitectureGroupBorder), QuadrantFills = Paint(QuadrantFills), QuadrantPoint = Paint(QuadrantPoint),
            QuadrantTexts = Paint(QuadrantTexts), QuadrantPointText = Paint(QuadrantPointText),
            QuadrantXAxisText = Paint(QuadrantXAxisText), QuadrantYAxisText = Paint(QuadrantYAxisText),
            QuadrantTitle = Paint(QuadrantTitle), PacketBlockFill = Paint(PacketBlockFill), PacketBlockStroke = Paint(PacketBlockStroke),
            PacketLabel = Paint(PacketLabel), PacketStartByte = Paint(PacketStartByte), PacketEndByte = Paint(PacketEndByte),
            PacketTitle = Paint(PacketTitle), SequenceSignal = Paint(SequenceSignal), SequenceSignalText = Paint(SequenceSignalText),
            SequenceNumber = Paint(SequenceNumber), SequenceActorLine = Paint(SequenceActorLine),
            SequenceFragmentBorder = Paint(SequenceFragmentBorder), SequenceFragmentFill = Paint(SequenceFragmentFill),
            SequenceFragmentLabel = Paint(SequenceFragmentLabel), SequenceFragmentText = Paint(SequenceFragmentText),
            XyChartTitle = Paint(XyChartTitle), XyChartDataLabel = Paint(XyChartDataLabel), XyChartXAxisTitle = Paint(XyChartXAxisTitle),
            XyChartXAxisLabel = Paint(XyChartXAxisLabel), XyChartXAxisTick = Paint(XyChartXAxisTick),
            XyChartXAxisLine = Paint(XyChartXAxisLine), XyChartYAxisTitle = Paint(XyChartYAxisTitle),
            XyChartYAxisLabel = Paint(XyChartYAxisLabel), XyChartYAxisTick = Paint(XyChartYAxisTick),
            XyChartYAxisLine = Paint(XyChartYAxisLine), QuadrantExternalBorder = Paint(QuadrantExternalBorder),
            QuadrantInternalBorder = Paint(QuadrantInternalBorder), ClusterFill = Paint(ClusterFill), ClusterStroke = Paint(ClusterStroke),
            NoteFill = Paint(NoteFill), NoteStroke = Paint(NoteStroke), NoteText = Paint(NoteText), ActorFill = Paint(ActorFill), ActorStroke = Paint(ActorStroke),
            ActorText = Paint(ActorText), ActivationFill = Paint(ActivationFill), ActivationStroke = Paint(ActivationStroke), Task = Paint(Task),
            TaskDone = Paint(TaskDone), TaskActive = Paint(TaskActive), TaskCritical = Paint(TaskCritical), GanttTaskBorder = Paint(GanttTaskBorder),
            GanttDoneBorder = Paint(GanttDoneBorder), GanttActiveBorder = Paint(GanttActiveBorder), GanttCriticalBorder = Paint(GanttCriticalBorder),
            GanttExcluded = Paint(GanttExcluded), GanttToday = Paint(GanttToday), GanttVertical = Paint(GanttVertical), GanttSection = Paint(GanttSection),
            GanttAlternateSection = Paint(GanttAlternateSection), GanttSection2 = Paint(GanttSection2), GanttGrid = Paint(GanttGrid),
            GanttTaskText = Paint(GanttTaskText), GanttTaskTextDark = Paint(GanttTaskTextDark), GanttCriticalText = Paint(GanttCriticalText),
            GanttTaskTextOutside = Paint(GanttTaskTextOutside), PieStroke = Paint(PieStroke), PieOuterStroke = Paint(PieOuterStroke), PieTitle = Paint(PieTitle),
            PieLegend = Paint(PieLegend), PieSectionText = Paint(PieSectionText), Pie = Paint(Pie), Git = Paint(Git), Series = Paint(Series), Scale = Paint(Scale),
            Venn = Paint(Venn), KanbanColumns = Paint(KanbanColumns), RadarAxis = Paint(RadarAxis), RadarGraticule = Paint(RadarGraticule), SequenceRectFill = Paint(SequenceRectFill),
        };
        return painted == this ? this : painted;
    }

    private static int Paint(int color) => RgbaColor.Painted(color);

    private static int? Paint(int? color) => color is int rgb ? RgbaColor.Painted(rgb) : null;

    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(colors))]
    private static IReadOnlyList<int>? Paint(IReadOnlyList<int>? colors) {
        for (int i = 0; i < colors?.Count; i++)
            if (RgbaColor.Painted(colors[i]) != colors[i]) {
                int[] painted = [.. colors];
                for (; i < painted.Length; i++)
                    painted[i] = RgbaColor.Painted(painted[i]);
                return painted;
            }
        return colors;
    }

    private static IReadOnlyList<int?>? Paint(IReadOnlyList<int?>? colors) {
        for (int i = 0; i < colors?.Count; i++)
            if (Paint(colors[i]) != colors[i]) {
                int?[] painted = [.. colors];
                for (; i < painted.Length; i++)
                    painted[i] = Paint(painted[i]);
                return painted;
            }
        return colors;
    }

    internal void Validate() {
        // The two themes a render starts from are fixed and valid (ThemeTableTests checks them); reading every color of them would
        // cost a cold start the JIT of each accessor.
        if (ReferenceEquals(this, SharedDefault) || ReferenceEquals(this, Mermaid12))
            return;
        Check();
    }

    internal void Check() {
        if (Pie is not { Count: > 0 } || Git is not { Count: > 0 } || Scale is not { Count: > 0 } || Series is not { Count: > 0 })
            throw new ArgumentException("A theme needs at least one color in each of Pie, Git, Scale and Series.");
        if (Venn is { Count: 0 })
            throw new ArgumentException("A Venn palette must have at least one color.", nameof(DiagramTheme));
        if (KanbanColumns is { Count: 0 })
            throw new ArgumentException("A Kanban palette must have at least one color.", nameof(DiagramTheme));
        if (QuadrantFills is { Count: not 4 })
            throw new ArgumentException("A quadrant palette must have exactly four colors.", nameof(DiagramTheme));
        if (QuadrantTexts is { Count: not 4 })
            throw new ArgumentException("A quadrant text palette must have exactly four colors.", nameof(DiagramTheme));
        foreach (int color in (ReadOnlySpan<int>)[Background, Text, Title, Line, NodeFill, NodeStroke, NodeText, ClusterFill, ClusterStroke, NoteFill, NoteStroke, NoteText,
            ActorFill, ActorStroke, ActorText, ActivationFill, ActivationStroke, Task, TaskDone, TaskActive, TaskCritical])
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)color, 0xffffffu, nameof(DiagramTheme));
        ValidateColors(Pie);
        ValidateColors(Git);
        ValidateColors(Scale);
        ValidateColors(Series);
        ValidateColors(Venn);
        ValidateColors(KanbanColumns);
        ValidateColors(QuadrantFills);
        if (GanttExcluded is { } excluded)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)excluded, 0xffffffu, nameof(DiagramTheme));
        if (GanttToday is { } today)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)today, 0xffffffu, nameof(DiagramTheme));
        if (GanttVertical is { } vertical)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)vertical, 0xffffffu, nameof(DiagramTheme));
        if (GanttSection is { } section)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)section, 0xffffffu, nameof(DiagramTheme));
        if (GanttAlternateSection is { } alternate)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)alternate, 0xffffffu, nameof(DiagramTheme));
        if (GanttSection2 is { } section2)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)section2, 0xffffffu, nameof(DiagramTheme));
        if (GanttGrid is { } grid)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)grid, 0xffffffu, nameof(DiagramTheme));
        foreach (int? border in (ReadOnlySpan<int?>)[ClassText, EntityMarkerFill, GitCherryPick, GitTagLabel, ArchitectureEdge, ArchitectureArrow, ArchitectureGroupBorder, QuadrantPoint, QuadrantExternalBorder, QuadrantInternalBorder, QuadrantPointText, QuadrantXAxisText, QuadrantYAxisText, QuadrantTitle]) {
            if (border is int color)
                ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)color, 0xffffffu, nameof(DiagramTheme));
        }
        ValidateColors(QuadrantTexts);
        foreach (int? border in (ReadOnlySpan<int?>)[PacketBlockFill, PacketBlockStroke, PacketLabel, PacketStartByte, PacketEndByte, PacketTitle, SequenceSignal, SequenceSignalText, SequenceNumber, SequenceRectFill, SequenceActorLine, SequenceFragmentBorder, SequenceFragmentFill, SequenceFragmentLabel, SequenceFragmentText, XyChartTitle, XyChartDataLabel, XyChartXAxisTitle, XyChartXAxisLabel, XyChartXAxisTick, XyChartXAxisLine, XyChartYAxisTitle, XyChartYAxisLabel, XyChartYAxisTick, XyChartYAxisLine, GanttTaskBorder, GanttDoneBorder, GanttActiveBorder, GanttCriticalBorder, GanttTaskText, GanttTaskTextDark, GanttCriticalText, GanttTaskTextOutside, PieStroke, PieOuterStroke, PieTitle, PieLegend, PieSectionText, RadarAxis, RadarGraticule]) {
            if (border is int color)
                ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)color, 0xffffffu, nameof(DiagramTheme));
        }
    }

    private static void ValidateColors(IReadOnlyList<int>? colors) {
        if (colors is null)
            return;
        for (int i = 0; i < colors.Count; i++)
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)colors[i], 0xffffffu, nameof(DiagramTheme));
    }

    private static void ValidateColors(IReadOnlyList<int?>? colors) {
        if (colors is null)
            return;
        for (int i = 0; i < colors.Count; i++)
            if (colors[i] is int color)
                ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)color, 0xffffffu, nameof(DiagramTheme));
    }

    /// <summary>What a node or cluster is drawn with where its own style says nothing. <see cref="Layout.Pixels.Drawing.PixelShapes"/> draws text without a box.</summary>
    internal SceneStyle Style(ShapeKind shape) => shape switch {
        ShapeKind.Cluster when ClusterWidth is float width => new SceneStyle { Stroke = TextColor.Of(ClusterStroke), Fill = TextColor.Of(ClusterFill), Color = TextColor.Of(Title) }.WithWidth(width),
        ShapeKind.Cluster => new() { Stroke = TextColor.Of(ClusterStroke), Fill = TextColor.Of(ClusterFill), Color = TextColor.Of(Title) },
        ShapeKind.Text => new() { Color = TextColor.Of(Text) },
        // A figure's name is below it, on the background.
        >= Layout.Pixels.Drawing.PixelShapes.Actor and <= Layout.Pixels.Drawing.PixelShapes.ActorIcon => new() { Stroke = TextColor.Of(NodeStroke), Fill = TextColor.Of(NodeFill), Color = TextColor.Of(Text) },
        // Solid marks: their inside is their border's color.
        ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or ShapeKind.JoinState => new() { Stroke = TextColor.Of(Line) },
        _ => new() { Stroke = TextColor.Of(NodeStroke), Fill = TextColor.Of(NodeFill), Color = TextColor.Of(NodeText) },
    };

    internal SceneStyle NoteStyle => new() { Stroke = TextColor.Of(NoteStroke), Fill = TextColor.Of(NoteFill), Color = TextColor.Of(NoteText) };
}
