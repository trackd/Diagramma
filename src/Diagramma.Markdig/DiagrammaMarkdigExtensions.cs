using Diagramma;
using Diagramma.Markdig;

namespace Markdig;

/// <summary>Adds Diagramma to Markdig.</summary>
public static class DiagrammaMarkdigExtensions {
    /// <summary>
    /// Draws the <c>mermaid</c> blocks as SVG in the HTML. A block with a mistake shows its message and its text in a
    /// <c>&lt;div class="diagramma-error"&gt;</c>; no block makes the pipeline throw. It goes with every other extension, before or after it.
    /// The diagrams of one text together may take ten times the <see cref="Diagramma.SecurityProfile.Deadline"/>, 20 seconds unless you change it.
    /// </summary>
    /// <param name="pipeline">The pipeline to add it to.</param>
    /// <param name="options">The themes, the limits and the rest of the drawing; the defaults when null. The options of a second call replace those of the first.</param>
    /// <returns>The same pipeline, to go on with.</returns>
    /// <exception cref="ArgumentException">The <see cref="DiagrammaMarkdownOptions.Layout"/> has a profile of its own, or <see cref="DiagrammaMarkdownOptions.Security"/> is null.</exception>
    /// <example><code>
    /// string markdown = """
    ///     # Orders
    ///
    ///     ```mermaid
    ///     flowchart LR
    ///     Cart --&gt; Order --&gt; Invoice
    ///     ```
    ///     """;
    ///
    /// MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();
    /// string html = Markdown.ToHtml(markdown, pipeline);
    /// </code></example>
    public static MarkdownPipelineBuilder UseDiagramma(this MarkdownPipelineBuilder pipeline, DiagrammaMarkdownOptions? options = null) {
        ArgumentNullException.ThrowIfNull(pipeline);
        options ??= new();
        if (options.Security is null)
            throw new ArgumentException("Security is null. For no limits, set SecurityProfile.Standard.", nameof(options));
        if (options.Layout?.Security is not null)
            throw new ArgumentException("Set Security on the DiagrammaMarkdownOptions, not in their Layout.", nameof(options));
        pipeline.Extensions.ReplaceOrAdd<DiagrammaExtension>(new DiagrammaExtension(options));
        return pipeline;
    }
}
