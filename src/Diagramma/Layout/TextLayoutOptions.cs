namespace Diagramma.Layout;

/// <summary>How a diagram is laid out as text: the columns to fit into, the culture and the trust. <see cref="PixelLayoutOptions"/> are the same for SVG and images.</summary>
/// <example><code>
/// var layout = new TextLayoutOptions { Width = 40, Security = SecurityProfile.Strict };
/// Console.WriteLine(MermaidDiagram.ToText("timeline\n2004 : Facebook : Google\n2005 : YouTube", layout: layout));
/// </code></example>
public sealed record TextLayoutOptions {
    /// <summary>What a call without options draws with.</summary>
    internal static readonly TextLayoutOptions Default = new();

    /// <summary>The columns to fit into, at least 8; 80 by default.</summary>
    public int Width { get; init; } = 80;
    /// <summary>
    /// The culture for the dates and numbers the drawing shows, as <see cref="PixelLayoutOptions.Culture"/> is for SVG and PNG;
    /// null writes them as Mermaid 13 does on every machine.
    /// </summary>
    public CultureInfo? Culture { get; init; }
    /// <summary>
    /// The time the drawing reads as now, as <see cref="PixelLayoutOptions.Now"/> is for SVG and PNG: a Gantt chart's today
    /// marker and the parts of a date its format leaves out. Null reads the local clock.
    /// </summary>
    public DateTime? Now { get; init; }
    /// <summary>
    /// How much the source is trusted, as <see cref="PixelLayoutOptions.Security"/> is for SVG and PNG; the scene keeps it for what it is
    /// written as. A source over <see cref="SecurityProfile.MaxSourceLength"/> is refused before it is read. Null sets no more limits
    /// than the library's own.
    /// </summary>
    public SecurityProfile? Security { get; init; }
}
