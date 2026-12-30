using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>Parser for ZenUML's source-spanned invocation language.</summary>
internal sealed class ZenUmlParser : IDiagramParser, IConfiguredDiagram, ITextLayout, IPixelLayout {
    internal static ZenUmlParser Instance { get; } = new();
    private ZenUmlParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.ZenUml,
        ThemeSection = "zenuml",
        SvgSection = "zenuml",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.ZenUml;

    string[] IDiagramParser.Headers => ["zenuml"];
    string[] IDiagramParser.Keywords => ["title", "if", "while", "for", "loop", "try", "catch", "finally", "return", "new", "par", "opt", "critical", "section", "group"];

    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("zenuml", StringComparison.Ordinal)
        && (header.Length == 6 || !char.IsLetterOrDigit(header[6]) && header[6] is not ('_' or '-'));
    void IDiagramParser.Parse(MermaidDocument document) => ZenUmlSyntaxParser.Parse(document);
    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => ZenUmlTextLayout.Arrange(document, width, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        ZenUmlPixelLayout.Arrange(document, options, caption, out scene, out size);
}
