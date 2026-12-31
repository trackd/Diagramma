namespace Diagramma.Layout;

/// <summary>Finds the style of classes that a mindmap, Kanban board or tree view names but does not define.</summary>
/// <remarks>
/// Diagramma loads no style sheets, so this is where your own styles come in. It is asked for each class in the order of the source, each time
/// a diagram is laid out. A later class wins over an earlier one, and their text decorations add up. In a tree view a class changes
/// only the color and decoration of the name; what else it sets is reported as <c>NotRendered</c>.
/// It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.
/// </remarks>
public interface IDiagramClassResolver {
    /// <summary>Finds the style of one class.</summary>
    /// <param name="name">The name of the class, without the <c>:::</c> before it.</param>
    /// <param name="span">Where the name stands in the source.</param>
    /// <param name="style">The style. What it does not set stays as it is.</param>
    /// <returns>True when the class is known; false to draw without it, with a warning.</returns>
    bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style);
}
