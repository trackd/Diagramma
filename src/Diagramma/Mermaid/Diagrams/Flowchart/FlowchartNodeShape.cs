namespace Diagramma.Mermaid;

/// <summary>Node shapes as written in source (bracket forms and <c>@{ shape: … }</c> names).</summary>
public enum FlowchartNodeShape : ushort {
    /// <summary>Rectangle.</summary>
    Rectangle,
    /// <summary>Rounded.</summary>
    Rounded,
    /// <summary>Stadium.</summary>
    Stadium,
    /// <summary>Subroutine.</summary>
    Subroutine,
    /// <summary>Cylinder.</summary>
    Cylinder,
    /// <summary>Circle.</summary>
    Circle,
    /// <summary>Double circle.</summary>
    DoubleCircle,
    /// <summary>Rhombus.</summary>
    Rhombus,
    /// <summary>Hexagon.</summary>
    Hexagon,
    /// <summary>Lean right.</summary>
    LeanRight,
    /// <summary>Lean left.</summary>
    LeanLeft,
    /// <summary>Trapezoid.</summary>
    Trapezoid,
    /// <summary>Trapezoid alternate.</summary>
    TrapezoidAlternate,
    /// <summary>A rectangle with a notch on its left, <c>&gt;text]</c>.</summary>
    Asymmetric,
    /// <summary>Text without a border (<c>shape: text</c>).</summary>
    Text,
    /// <summary>A start state's dot (<c>shape: sm-circ</c>).</summary>
    Start,
    /// <summary>A stop state's ringed dot (<c>shape: fr-circ</c>).</summary>
    Stop,
    /// <summary>A fork or join bar (<c>shape: fork</c>).</summary>
    Fork,
    /// <summary>An ellipse (<c>(-text-)</c>).</summary>
    Ellipse,
    /// <summary>A document with a wavy bottom (<c>shape: doc</c>).</summary>
    Document,
    /// <summary>An upward-pointing triangle (<c>shape: tri</c>).</summary>
    Triangle,
    /// <summary>A downward-pointing triangle (<c>shape: flip-tri</c>).</summary>
    InvertedTriangle,
    /// <summary>A rectangle with a semicircular right end (<c>shape: delay</c>).</summary>
    Delay,
    /// <summary>A cloud (<c>shape: cloud</c>).</summary>
    Cloud,
    /// <summary>A starburst (<c>shape: bang</c>).</summary>
    Bang,
    /// <summary>An hourglass (<c>shape: hourglass</c>, <c>collate</c>).</summary>
    Hourglass,
    /// <summary>A lightning bolt (<c>shape: bolt</c>, <c>com-link</c>, <c>lightning-bolt</c>).</summary>
    Bolt,
    /// <summary>A circle with a cross (<c>shape: cross-circ</c>, <c>summary</c>).</summary>
    CrossedCircle,
    /// <summary>A small hollow circle (<c>shape: sm-circ</c>, <c>start</c>).</summary>
    SmallCircle,
    /// <summary>A state choice diamond (<c>shape: choice</c>).</summary>
    Choice,
    /// <summary>An anchor point (<c>shape: anchor</c>).</summary>
    Anchor,
    /// <summary>A data store, open on its sides (<c>shape: datastore</c>, <c>data-store</c>).</summary>
    Datastore,
    /// <summary>A card with a cut corner (<c>shape: notch-rect</c>, <c>card</c>).</summary>
    NotchedRectangle,
    /// <summary>A loop limit (<c>shape: notch-pent</c>, <c>loop-limit</c>).</summary>
    NotchedPentagon,
    /// <summary>A rectangle with a line along its left (<c>shape: lin-rect</c>, <c>shaded-process</c>).</summary>
    LinedRectangle,
    /// <summary>A rectangle divided near its top (<c>shape: div-rect</c>, <c>divided-process</c>).</summary>
    DividedRectangle,
    /// <summary>Internal storage, a rectangle with two inner lines (<c>shape: win-pane</c>).</summary>
    WindowPane,
    /// <summary>A rectangle with a folded corner tag (<c>shape: tag-rect</c>, <c>tagged-process</c>).</summary>
    TaggedRectangle,
    /// <summary>Manual input, a rectangle with a sloped top (<c>shape: sl-rect</c>, <c>manual-input</c>).</summary>
    SlopedRectangle,
    /// <summary>A folder (<c>shape: folder</c>, <c>directory</c>).</summary>
    Folder,
    /// <summary>A document with a folded corner tag (<c>shape: tag-doc</c>).</summary>
    TaggedDocument,
    /// <summary>A document with a line along its left (<c>shape: lin-doc</c>).</summary>
    LinedDocument,
    /// <summary>A cylinder on its side, direct access storage (<c>shape: h-cyl</c>, <c>das</c>).</summary>
    HorizontalCylinder,
    /// <summary>A disk, a cylinder with an extra line (<c>shape: lin-cyl</c>, <c>disk</c>).</summary>
    LinedCylinder,
    /// <summary>A comment with a brace on its left (<c>shape: brace</c>, <c>brace-l</c>, <c>comment</c>).</summary>
    Brace,
    /// <summary>A comment with a brace on its right (<c>shape: brace-r</c>).</summary>
    BraceRight,
    /// <summary>A comment between braces (<c>shape: braces</c>).</summary>
    Braces,
    /// <summary>A display, with a pointed left and a curved right (<c>shape: curv-trap</c>, <c>display</c>).</summary>
    CurvedTrapezoid,
    /// <summary>Stored data, a bow-tie rectangle (<c>shape: bow-rect</c>, <c>stored-data</c>).</summary>
    BowRectangle,
    /// <summary>Paper tape, a waving flag (<c>shape: flag</c>, <c>paper-tape</c>).</summary>
    Flag,
    /// <summary>A bucket (<c>shape: bucket</c>).</summary>
    Bucket,
    /// <summary>Several documents (<c>shape: docs</c>, <c>st-doc</c>).</summary>
    StackedDocument,
    /// <summary>Several processes (<c>shape: st-rect</c>, <c>procs</c>).</summary>
    StackedRectangle,
    /// <summary>A console window (<c>shape: console</c>).</summary>
    Console,
    /// <summary>A browser window (<c>shape: browser</c>).</summary>
    Browser,
    /// <summary>A person (<c>shape: person</c>).</summary>
    Person,
}
