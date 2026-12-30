using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Pipeline entry for the five legacy C4 macro views and the source-spanned <c>c4-beta</c> language.</summary>
internal sealed class C4Parser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static C4Parser Instance { get; } = new();

    private C4Parser() { }

    private static readonly DiagramProfile C4Profile = new() {
        ThemeSection = "c4",
        SvgSection = "c4",
        MarkdownScope = ConfigurationNumbers.Key.C4MarkdownAlwaysOn,
    };

    private static readonly DiagramProfile BetaProfile = new() {
        Family = DiagramFamily.C4Beta,
        ThemeSection = "c4beta",
        ThemeChainSection = "c4",
        SvgSection = "c4",
        MarkdownScope = ConfigurationNumbers.Key.C4MarkdownAlwaysOn,
        UseMaxWidth = static document => C4Configuration.C4BetaGeometry(document).UseMaxWidth,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => C4BetaSyntaxParser.IsBeta(document) ? BetaProfile : C4Profile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.C4;

    string[] IDiagramParser.Headers => ["C4Context", "C4Container", "C4Component", "C4Dynamic", "C4Deployment", "c4-beta"];
    string[] IDiagramParser.Keywords => [
        "title", "Person", "Person_Ext", "System", "System_Ext", "SystemDb", "SystemDb_Ext", "SystemQueue", "SystemQueue_Ext", "Container", "Container_Ext", "ContainerDb",
        "ContainerDb_Ext", "ContainerQueue", "ContainerQueue_Ext", "Component", "Component_Ext", "ComponentDb", "ComponentDb_Ext", "ComponentQueue", "ComponentQueue_Ext", "Boundary", "Enterprise_Boundary", "System_Boundary",
        "Container_Boundary", "Deployment_Node", "Node", "Node_L", "Node_R", "Rel", "BiRel", "Rel_Up", "Rel_Down", "Rel_Left", "Rel_Right", "Rel_Back",
        "RelIndex", "UpdateElementStyle", "UpdateRelStyle", "UpdateLayoutConfig", "direction",
    ];

    public bool CanParse(ReadOnlySpan<char> header) => C4BetaSyntaxParser.IsHeader(header) || C4SyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        if (C4BetaSyntaxParser.IsHeader(document.SourceText[Preamble.HeaderStart(document.SourceText)..]))
            C4BetaSyntaxParser.Parse(document);
        else
            C4SyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        return C4BetaSyntaxParser.IsBeta(document) ? C4BetaLowering.Lower(document, width, out scene) : C4Lowering.Lower(document, width, out scene);
    }

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) {
        if (C4BetaSyntaxParser.IsBeta(document)) {
            return C4BetaLowering.Lower(document, options, caption, out scene, out size);
        }
        return C4Lowering.Lower(document, options, caption, out scene, out size);
    }
}
