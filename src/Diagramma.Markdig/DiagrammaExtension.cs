using System.Globalization;
using Markdig;
using Markdig.Renderers;

namespace Diagramma.Markdig;

internal sealed class DiagrammaExtension(DiagrammaMarkdownOptions options) : IMarkdownExtension {
    private readonly string _drawing = Describe(options);

    public void Setup(MarkdownPipelineBuilder pipeline) {
    }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) {
        // In front of all others; what is no diagram goes on to the one that would have had it.
        if (renderer is HtmlRenderer && !renderer.ObjectRenderers.Contains<DiagramBlockRenderer>())
            renderer.ObjectRenderers.Insert(0, new DiagramBlockRenderer(options, _drawing));
    }

    /// <summary>What changes a drawing, as a text that is the same in every process and culture: two pipelines may write the same diagram on one page.</summary>
    private static string Describe(DiagrammaMarkdownOptions options) {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try {
            return options.ToString();
        }
        finally {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
