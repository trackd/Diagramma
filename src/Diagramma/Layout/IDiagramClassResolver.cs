namespace Diagramma.Layout;

/// <summary>Resolves external classes to portable styles for Mindmap, Kanban and TreeView pixel layouts.</summary>
/// <remarks>
/// Diagramma does not load stylesheets. The host resolves its own CSS or class registry and returns the
/// supported paint properties. Classes are visited in source order on each arrangement; later specified
/// colors and border properties replace earlier ones, and text decorations combine.
/// TreeView classes apply color and decoration to the name label; box/border properties report <c>NotRendered</c>.
/// </remarks>
public interface IDiagramClassResolver {
    /// <summary>Tries to resolve one class name without copying it from the source.</summary>
    /// <param name="name">The raw class name, without the <c>:::</c> marker.</param>
    /// <param name="span">The class name's UTF-16 range in the original source.</param>
    /// <param name="style">The resolved paint properties; unspecified properties retain the built-in style.</param>
    /// <returns>True when the class is available; false to retain the built-in fallback and its diagnostic.</returns>
    bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style);
}
