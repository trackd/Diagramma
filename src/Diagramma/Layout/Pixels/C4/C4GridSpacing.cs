using System.Numerics;

namespace Diagramma.Layout.Pixels.C4;

/// <summary>Optional diagram-specific geometry, independent of source configuration syntax.</summary>
internal readonly record struct C4GridSpacing(float? MarginX = null, float? MarginY = null, float? ShapeMargin = null) {
    internal const float Mermaid13TitleRow = 60;
    internal float? NodeWidth { get; init; }
    internal float? NodePadding { get; init; }
    internal float? NextLinePadding { get; init; }
    internal bool? WrapElements { get; init; }
    internal bool? WrapOthers { get; init; }
    /// <summary>False when the source asks for a title on one line; else the host's width wraps it.</summary>
    internal bool? WrapTitle { get; init; }
    /// <summary>The height of the row above the drawing that holds a one-line title, in plain weight (Mermaid 13's <c>titleRow</c>); zero for none.</summary>
    internal float TitleRow { get; init; }
    /// <summary>The label offsets the source gives, in edge order.</summary>
    internal List<(int Edge, Vector2 Offset)>? LabelOffsets { get; init; }
    /// <summary>Measure implicit beta outlines without the legacy fixed person breadth.</summary>
    internal bool CompactElements { get; init; }
    /// <summary>The layered layout draws relations between a boundary and what is in it.</summary>
    internal bool BoundaryRelations { get; init; }
    /// <summary>The room <c>c4-beta</c> keeps between a box and the nearest track of a gap for an arrowhead.</summary>
    internal const float HeadRoom = 12;
}
