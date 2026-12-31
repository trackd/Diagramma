namespace Diagramma.Layout;

/// <summary>
/// Gives the pixels of the images that flowcharts and swimlanes name, and of those in labels under <see cref="PixelLayoutOptions.ImageLabels"/>.
/// </summary>
/// <remarks>It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.</remarks>
public interface IDiagramImageResolver {
    /// <summary>Finds one image.</summary>
    /// <param name="reference">The URL or name of the image as the source has it, without blanks around it. The library does not fetch it.</param>
    /// <param name="span">Where it stands in the source; empty for an image in a label.</param>
    /// <param name="image">The pixels. Don't change them while a scene uses them.</param>
    /// <returns>True when there is an image; false to draw what stands for a missing one.</returns>
    bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image);
}
