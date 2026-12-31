using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests;

/// <summary>The scene of a parsed document, or null where it cannot be drawn, for a test that then reads the document's diagnostics.</summary>
internal static class OrNull {
    internal static PixelScene? Arrange(MermaidDocument document, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) =>
        MermaidDiagram.TryArrange(document, out PixelScene? scene, layout, cancellationToken) ? scene : null;

    internal static TextScene? ArrangeText(MermaidDocument document, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) =>
        MermaidDiagram.TryArrangeText(document, out TextScene? scene, layout, cancellationToken) ? scene : null;
}
