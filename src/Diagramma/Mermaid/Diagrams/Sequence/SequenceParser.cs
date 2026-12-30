using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>Pipeline entry for <c>sequenceDiagram</c>.</summary>
internal sealed class SequenceParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static SequenceParser Instance { get; } = new();

    private SequenceParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Sequence,
        InitSection = "sequence",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Sequence;

    string[] IDiagramParser.Headers => ["sequenceDiagram"];
    string[] IDiagramParser.Keywords => [
        "participant", "actor", "create", "destroy", "box", "loop", "alt", "else", "opt", "par", "and", "critical",
        "option", "break", "rect", "note", "activate", "deactivate", "autonumber", "end", "title", "links", "link", "properties",
        "details",
    ];

    /// <summary>Mermaid 13 looks for the word alone; what may follow it is for the parser to say.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("sequenceDiagram", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        SequenceSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => SequenceLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        SequencePixelLowering.Lower(document, options, caption, out scene, out size);
}
