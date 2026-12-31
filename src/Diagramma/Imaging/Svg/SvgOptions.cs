namespace Diagramma;

/// <summary>Settings that only an SVG has. Its size, colors and labels come from <see cref="RasterOptions"/>.</summary>
public readonly record struct SvgOptions {
    /// <summary>The default label font: <c>ui-monospace, Consolas, monospace</c>.</summary>
    public static string DefaultFontFamily => "ui-monospace, Consolas, monospace";

    /// <summary>Creates options with the default font family.</summary>
    public SvgOptions() {
    }

    /// <summary>CSS font-family list for labels. Labels sit on monospace cells, so a monospace family fits best. Null or empty means <see cref="DefaultFontFamily"/>.</summary>
    public string? FontFamily { get; init; } = DefaultFontFamily;
    /// <summary>Whether to leave the links and tooltips of the diagram out of the SVG.</summary>
    public bool DisableInteractions { get; init; }
    /// <summary>Allows only relative SVG links; the default also permits HTTP, HTTPS and mail links.</summary>
    public bool RelativeLinksOnly { get; init; }
    /// <summary>
    /// The id of the <c>&lt;svg&gt;</c>, which the other ids in it start with. Give each SVG in one HTML page its own. Null or empty takes
    /// <see cref="PixelLayoutOptions.IdPrefix"/>.
    /// </summary>
    /// <remarks>
    /// A good id is a letter or <c>_</c>, then up to 63 letters, digits, <c>_</c> and <c>-</c>. With any other, the ids inside start with <c>p-</c>
    /// and a hash of it, as in Mermaid 13. Without an id here and in the layout, the <c>&lt;svg&gt;</c> has none, and the others start with
    /// <c>diagramma-</c> and are the same in two drawings only for what is the same in both.
    /// </remarks>
    public string? IdPrefix { get; init; }
    /// <summary>
    /// Whether the SVG writes its colors as CSS variables, so that the page around it can change them, as Mermaid 13 does by default. Off by default.
    /// </summary>
    /// <remarks>
    /// <para>A color of the scene's <see cref="PixelScene.Theme"/> is written as <c>var(--mermaid-&lt;name&gt;,#rrggbb)</c>, with the name of the theme
    /// variable: <c>mainBkg</c>, <c>nodeBorder</c>, <c>lineColor</c>, <c>pie1</c> and so on. When two variables have the same color, the first is used.
    /// A color that Mermaid works out from a variable is written as a color.</para>
    /// <para>The SVG also gets Mermaid's class names, for style sheets: <c>mermaid mermaid-&lt;type&gt;</c> on the root, and names such as <c>node</c>,
    /// <c>cluster</c> and <c>edge flowchart-link</c> on its parts.</para>
    /// </remarks>
    public bool CssVariables { get; init; }
    /// <summary>What text does with BiDi controls: the stricter of the scene's profile and the writer's (<see cref="SecurityProfile.Apply"/>).</summary>
    internal BidiPolicy Bidi { get; init; }
    /// <summary>The hosts that links and images may name (<see cref="SecurityProfile.AllowedHosts"/>), or null for all.</summary>
    internal HostList? Hosts { get; init; }
    /// <summary>The label images the SVG may name (<see cref="SecurityProfile.References"/>): whoever opens the SVG fetches them.</summary>
    internal ReferencePolicy References { get; init; }
}
