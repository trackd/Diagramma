using Diagramma.Layout;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Http;

namespace Diagramma.AspNetCore;

/// <summary><c>Results.Extensions.Diagram(...)</c>: a response with the picture of a Mermaid diagram.</summary>
public static class DiagramResultExtensions {
    /// <summary>
    /// Answers with the picture of a Mermaid text, which may be a stranger's: it is drawn under <see cref="SecurityProfile.Strict"/>, with at most
    /// 4,194,304 pixels in a PNG, unless <paramref name="layout"/> has a <see cref="PixelLayoutOptions.Security"/> of its own.
    /// A text with a mistake, or a diagram that is too large, is answered with status 422 and problem details.
    /// </summary>
    /// <param name="results"><c>Results.Extensions</c> or <c>TypedResults.Extensions</c>.</param>
    /// <param name="source">The Mermaid text.</param>
    /// <param name="format">SVG or PNG. When null the <c>Accept</c> header of the request says it: SVG, unless it prefers PNG.</param>
    /// <param name="theme">The theme, which wins over the one that the diagram names.</param>
    /// <param name="width">The width in pixels to fit into, for the types of diagram that can; a positive number.</param>
    /// <param name="scale">How many times larger a PNG is: above 0 and at most 8, where 2 is right for a screen of high resolution. An SVG is sharp at every size.</param>
    /// <param name="layout">Every other setting; the defaults when null.</param>
    /// <returns>The result, for the endpoint to return.</returns>
    /// <example><code>
    /// WebApplication app = WebApplication.Create(args);
    /// app.MapGet("/diagram", (string source) =&gt; Results.Extensions.Diagram(source));
    /// app.Run();
    /// </code></example>
    public static DiagramHttpResult Diagram(this IResultExtensions results, string source, DiagramFormat? format = null, DiagramTheme? theme = null,
        float? width = null, float scale = 1, PixelLayoutOptions? layout = null) {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(source);
        return new(source, isBuilt: false, format, theme, width, scale, layout);
    }

    /// <summary>
    /// Answers with the picture of a diagram that your program built. As for a text, but it may have any length. The diagram is read during this call, so
    /// a later change to it doesn't show.
    /// </summary>
    /// <param name="results"><c>Results.Extensions</c> or <c>TypedResults.Extensions</c>.</param>
    /// <param name="diagram">The diagram.</param>
    /// <param name="format">SVG or PNG. When null the <c>Accept</c> header of the request says it: SVG, unless it prefers PNG.</param>
    /// <param name="theme">The theme, which wins over the one that the diagram names.</param>
    /// <param name="width">The width in pixels to fit into, for the types of diagram that can; a positive number.</param>
    /// <param name="scale">How many times larger a PNG is: above 0 and at most 8, where 2 is right for a screen of high resolution. An SVG is sharp at every size.</param>
    /// <param name="layout">Every other setting; the defaults when null.</param>
    /// <returns>The result, for the endpoint to return.</returns>
    /// <example><code>
    /// app.MapGet("/tickets.png", () =&gt; {
    ///     PieChartBuilder tickets = MermaidDiagram.PieChart().Title("Tickets").Slice("Open", 2).Slice("Done", 5);
    ///     return Results.Extensions.Diagram(tickets, DiagramFormat.Png);
    /// });
    /// </code></example>
    public static DiagramHttpResult Diagram(this IResultExtensions results, MermaidBuilder diagram, DiagramFormat? format = null, DiagramTheme? theme = null,
        float? width = null, float scale = 1, PixelLayoutOptions? layout = null) {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(diagram);
        return new(diagram.ToMermaid(), isBuilt: true, format, theme, width, scale, layout);
    }
}
