using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid.Diagrams;

/// <summary>
/// The node shapes flowcharts define and other diagrams borrow (a block's <c>@{ shape }</c>): the names, and the shape each
/// is drawn as in pixels and in cells.
/// </summary>
internal static class NodeShapes {
    /// <summary>The shape an <c>@{ shape: … }</c> names, or null for a name flowcharts do not know.</summary>
    internal static FlowchartNodeShape? Named(ReadOnlySpan<char> name) => FlowchartSyntaxParser.Shape(name);

    /// <summary>
    /// The shape pixels draw. <paramref name="ellipse"/> draws an ellipse as itself rather than as its cell shape;
    /// the Mermaid 13 switches take that version's document and compact hexagon.
    /// </summary>
    internal static ShapeKind Pixels(FlowchartNodeShape shape, bool ellipse = false, bool mermaid13Document = false, bool mermaid13Hexagon = false) =>
        FlowchartShapes.TryPixels(shape, out ShapeKind pixelShape) ? pixelShape : shape switch {
            FlowchartNodeShape.Asymmetric => PixelShapes.Asymmetric,
            FlowchartNodeShape.Ellipse when ellipse => PixelShapes.Ellipse,
            FlowchartNodeShape.Document => mermaid13Document ? PixelShapes.Mermaid13Document : PixelShapes.Document,
            FlowchartNodeShape.Triangle => PixelShapes.Triangle,
            FlowchartNodeShape.InvertedTriangle => PixelShapes.InvertedTriangle,
            FlowchartNodeShape.Delay => PixelShapes.Delay,
            FlowchartNodeShape.Cloud => PixelShapes.Cloud,
            FlowchartNodeShape.Hexagon when mermaid13Hexagon => PixelShapes.Mermaid13Hexagon,
            _ => Cells(shape),
        };

    /// <summary>The shape cells draw. An hourglass is no diamond there: that would read as a decision.</summary>
    internal static ShapeKind Cells(FlowchartNodeShape shape) => shape switch {
        FlowchartNodeShape.Hourglass => ShapeKind.Rectangle,
        FlowchartNodeShape.Brace or FlowchartNodeShape.BraceRight or FlowchartNodeShape.Braces => ShapeKind.Text,
        FlowchartNodeShape.Bucket => ShapeKind.Cylinder,
        FlowchartNodeShape.Person => ShapeKind.RoundedRectangle,
        _ => ClassicShape(FlowchartShapes.Nearest(shape)),
    };

    private static ShapeKind ClassicShape(FlowchartNodeShape shape) => shape switch {
        FlowchartNodeShape.Rounded => ShapeKind.RoundedRectangle,
        FlowchartNodeShape.Stadium => ShapeKind.Stadium,
        FlowchartNodeShape.Ellipse => ShapeKind.Stadium,
        FlowchartNodeShape.Delay => ShapeKind.Stadium,
        FlowchartNodeShape.Triangle => ShapeKind.Trapezoid,
        FlowchartNodeShape.InvertedTriangle => ShapeKind.TrapezoidAlternate,
        FlowchartNodeShape.Subroutine => ShapeKind.Subroutine,
        FlowchartNodeShape.Cylinder => ShapeKind.Cylinder,
        FlowchartNodeShape.Circle => ShapeKind.Circle,
        FlowchartNodeShape.DoubleCircle => ShapeKind.DoubleCircle,
        FlowchartNodeShape.Rhombus => ShapeKind.Decision,
        FlowchartNodeShape.Hexagon => ShapeKind.Hexagon,
        FlowchartNodeShape.LeanRight => ShapeKind.Parallelogram,
        FlowchartNodeShape.LeanLeft => ShapeKind.ParallelogramAlternate,
        FlowchartNodeShape.Trapezoid => ShapeKind.Trapezoid,
        FlowchartNodeShape.TrapezoidAlternate => ShapeKind.TrapezoidAlternate,
        FlowchartNodeShape.Text => ShapeKind.Text,
        FlowchartNodeShape.Start => ShapeKind.InitialState,
        FlowchartNodeShape.Stop => ShapeKind.FinalState,
        FlowchartNodeShape.Fork => ShapeKind.ForkState,
        _ => ShapeKind.Rectangle
    };
}
