using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>What the renderers need to know about a <see cref="FlowchartNodeShape"/> beyond its name.</summary>
internal static class FlowchartShapes {
    /// <summary>The pixel shape of one that only pixel layout draws as itself; false for the shapes cells draw too.</summary>
    internal static bool TryPixels(FlowchartNodeShape shape, out ShapeKind kind) {
        kind = shape switch {
            FlowchartNodeShape.Bang => PixelShapes.Bang,
            FlowchartNodeShape.Hourglass => PixelShapes.Hourglass,
            FlowchartNodeShape.Bolt => PixelShapes.Bolt,
            FlowchartNodeShape.CrossedCircle => PixelShapes.CrossedCircle,
            FlowchartNodeShape.SmallCircle => PixelShapes.SmallCircle,
            FlowchartNodeShape.Choice => PixelShapes.Choice,
            FlowchartNodeShape.Anchor => PixelShapes.Anchor,
            FlowchartNodeShape.Datastore => PixelShapes.Datastore,
            FlowchartNodeShape.NotchedRectangle => PixelShapes.NotchedRectangle,
            FlowchartNodeShape.NotchedPentagon => PixelShapes.NotchedPentagon,
            FlowchartNodeShape.LinedRectangle => PixelShapes.LinedRectangle,
            FlowchartNodeShape.DividedRectangle => PixelShapes.DividedRectangle,
            FlowchartNodeShape.WindowPane => PixelShapes.WindowPane,
            FlowchartNodeShape.TaggedRectangle => PixelShapes.TaggedRectangle,
            FlowchartNodeShape.SlopedRectangle => PixelShapes.SlopedRectangle,
            FlowchartNodeShape.Folder => PixelShapes.Folder,
            FlowchartNodeShape.TaggedDocument => PixelShapes.TaggedDocument,
            FlowchartNodeShape.LinedDocument => PixelShapes.LinedDocument,
            FlowchartNodeShape.HorizontalCylinder => PixelShapes.HorizontalCylinder,
            FlowchartNodeShape.LinedCylinder => PixelShapes.LinedCylinder,
            FlowchartNodeShape.Brace => PixelShapes.Brace,
            FlowchartNodeShape.BraceRight => PixelShapes.BraceRight,
            FlowchartNodeShape.Braces => PixelShapes.Braces,
            FlowchartNodeShape.CurvedTrapezoid => PixelShapes.CurvedTrapezoid,
            FlowchartNodeShape.BowRectangle => PixelShapes.BowRectangle,
            FlowchartNodeShape.Flag => PixelShapes.Flag,
            FlowchartNodeShape.Bucket => PixelShapes.Bucket,
            FlowchartNodeShape.StackedDocument => PixelShapes.StackedDocument,
            FlowchartNodeShape.StackedRectangle => PixelShapes.StackedRectangle,
            FlowchartNodeShape.Console => PixelShapes.Console,
            FlowchartNodeShape.Browser => PixelShapes.Browser,
            FlowchartNodeShape.Person => PixelShapes.Person,
            _ => default,
        };
        return shape > FlowchartNodeShape.Cloud;
    }

    /// <summary>The nearest of the shapes cells draw.</summary>
    internal static FlowchartNodeShape Nearest(FlowchartNodeShape shape) => shape switch {
        <= FlowchartNodeShape.Cloud => shape,
        FlowchartNodeShape.Hourglass or FlowchartNodeShape.Choice => FlowchartNodeShape.Rhombus,
        FlowchartNodeShape.CrossedCircle => FlowchartNodeShape.Circle,
        FlowchartNodeShape.SmallCircle => FlowchartNodeShape.Start,
        FlowchartNodeShape.Anchor => FlowchartNodeShape.Text,
        FlowchartNodeShape.SlopedRectangle => FlowchartNodeShape.LeanRight,
        FlowchartNodeShape.Datastore or FlowchartNodeShape.HorizontalCylinder or FlowchartNodeShape.LinedCylinder => FlowchartNodeShape.Cylinder,
        FlowchartNodeShape.CurvedTrapezoid => FlowchartNodeShape.Hexagon,
        FlowchartNodeShape.Person => FlowchartNodeShape.Circle,
        _ => FlowchartNodeShape.Rectangle,
    };

    /// <summary>Whether cells draw another shape than pixels do.</summary>
    internal static bool IsApproximateInCells(FlowchartNodeShape shape) => shape is FlowchartNodeShape.Document or FlowchartNodeShape.Triangle
        or FlowchartNodeShape.InvertedTriangle or FlowchartNodeShape.Delay || (shape >= FlowchartNodeShape.Cloud && shape != FlowchartNodeShape.SmallCircle);

    /// <summary>What cells write in a symbol nobody labeled: which symbol the picture shows there. Null for shapes that show their label.</summary>
    internal static string? SymbolName(FlowchartNodeShape shape) => shape switch {
        FlowchartNodeShape.Hourglass => "(hourglass)",
        FlowchartNodeShape.Bolt => "(lightning bolt)",
        FlowchartNodeShape.CrossedCircle => "(crossed circle)",
        FlowchartNodeShape.Choice => "(choice)",
        FlowchartNodeShape.Anchor => "·",
        _ => null,
    };

    /// <summary>The label of a node without a box, between the braces the picture has beside it.</summary>
    internal static string Braced(FlowchartNodeShape shape, string label) => shape switch {
        FlowchartNodeShape.Brace => $"{{ {label}",
        FlowchartNodeShape.BraceRight => $"{label} }}",
        FlowchartNodeShape.Braces => $"{{ {label} }}",
        _ => label,
    };
}
