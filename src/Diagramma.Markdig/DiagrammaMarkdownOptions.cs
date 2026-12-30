using Diagramma.Layout;

namespace Diagramma.Markdig;

/// <summary>How the diagrams of a Markdown text are drawn. New options draw as Mermaid 13 does, for diagrams from strangers.</summary>
/// <example><code>
/// var options = new DiagrammaMarkdownOptions {
///     Theme = DiagramTheme.Default,
///     DarkTheme = DiagramTheme.Dark,
///     Layout = new PixelLayoutOptions { WrapWidth = 160 },
///     CssClass = "wide",
/// };
/// MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(options).Build();
/// </code></example>
public sealed record DiagrammaMarkdownOptions {
    /// <summary>The theme of every diagram, also of one that names its own. When null, a diagram has the theme that it names, or that of the <see cref="Layout"/>.</summary>
    public DiagramTheme? Theme { get; init; }

    /// <summary>
    /// A second theme, for dark pages. Each diagram is then written twice, in <c>&lt;div class="diagramma-light"&gt;</c> and in
    /// <c>&lt;div class="diagramma-dark" hidden&gt;</c>, and the style sheet of the page says which one shows. That doubles the HTML of the diagrams. When null, each is written once.
    /// </summary>
    public DiagramTheme? DarkTheme { get; init; }

    /// <summary>Widths, distances, fonts, and what finds icons and images; the defaults when null. Its <see cref="PixelLayoutOptions.Security"/> stays null: set <see cref="Security"/>. Its <see cref="PixelLayoutOptions.IncludeSource"/> has no effect: a page never holds the Mermaid text of a drawing.</summary>
    public PixelLayoutOptions? Layout { get; init; }

    /// <summary>
    /// What a diagram may do and how large it may get: <see cref="SecurityProfile.Strict"/> unless you change it. With a
    /// <see cref="SecurityProfile.Deadline"/>, the diagrams of one text together may take ten times as long; those after that are shown as text.
    /// </summary>
    public SecurityProfile Security { get; init; } = SecurityProfile.Strict;

    /// <summary>More classes for the <c>&lt;div class="diagramma"&gt;</c> around each diagram, with a space between two.</summary>
    public string? CssClass { get; init; }
}
