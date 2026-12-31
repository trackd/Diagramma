using System.Text;
using DemaConsulting.CanvasNet.ImageSources;
using DemaConsulting.CanvasNet.Viewer;
using Meziantou.Framework.Mermaid;

namespace Comparison;

/// <summary>
/// Each library from Mermaid text to the text of an SVG, by its shortest public way and with its own defaults, as its readme shows it.
/// Whoever knows a better way for one of them: please open an issue.
/// </summary>
internal static class Libraries {
    public static readonly (string Name, Type Of, Func<string, string> ToSvg)[] All = [
        ("Diagramma", typeof(Diagramma.Mermaid.MermaidDiagram), static source => Diagramma.Mermaid.MermaidDiagram.ToSvg(source)),
        ("CanvasNet", typeof(CanvasNetViewer), CanvasNetSvg),
        ("ChartForgeX", typeof(ChartForgeX.Mermaid.MermaidRenderer), ChartForgeXSvg),
        ("Mermaider", typeof(Mermaider.MermaidRenderer), static source => Mermaider.MermaidRenderer.RenderSvg(source)),
        ("Meziantou", typeof(MermaidDocument), MeziantouSvg),
    ];

    private static string ChartForgeXSvg(string source) {
        ChartForgeX.Mermaid.MermaidParseResult<ChartForgeX.Mermaid.MermaidDocument> parsed = new ChartForgeX.Mermaid.MermaidParser().Parse(source);
        return parsed.HasErrors || parsed.Document is null
            ? throw new InvalidOperationException(string.Join("; ", parsed.Diagnostics.Select(static said => said.Message)))
            : ChartForgeX.Mermaid.MermaidRenderer.ToSvg(parsed.Document);
    }

    private static string MeziantouSvg(string source) {
        if (!Meziantou.Framework.Mermaid.MermaidDocument.TryParse(source, Meziantou.Framework.Mermaid.MermaidParseOptions.Default, out MermaidDocument? document, out MermaidParseError error) || document is null)
            throw new InvalidOperationException(error.ToString());
        var options = new Meziantou.Framework.VectorGraphics.SvgRenderOptions();
        return document.Content switch {
            Meziantou.Framework.Diagrams.Diagram diagram => diagram.ToSvg(options),
            MermaidChart chart => chart.ToSvg(options),
            Meziantou.Framework.Charts.Plot plot => plot.ToSvg(options),
            var other => throw new NotSupportedException($"no SVG of {other?.GetType().Name}"),
        };
    }

    // Its Mermaid package draws pixels only; the Viewer package of the same family makes the SVG.
    private static string CanvasNetSvg(string source) {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));
        using ViewerPicture picture = DemaConsulting.CanvasNet.Viewer.CanvasNetViewer.RenderPicture(stream, DemaConsulting.FileScope.ContentLocation.Parse("diagram.mmd"), new ViewerRenderOptions());
        // A type that it does not draw is an empty picture with this message.
        foreach (ImageSourceDiagnostic said in picture.Diagnostics) {
            if (said.Code == "mermaid-diagram-unsupported")
                throw new NotSupportedException(said.Message);
        }

        return picture.Svg ?? throw new InvalidOperationException("no SVG");
    }
}
