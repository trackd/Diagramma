using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Info;

internal sealed class InfoParser : IDiagramParser, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static InfoParser Instance { get; } = new();
    private InfoParser() { }

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Info;

    string[] IDiagramParser.Headers => ["info"];

    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("info", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        InfoSyntaxParser.Parse(document);
    }

    /// <summary>The version line both outputs draw: <c>v</c> and the version of the Diagramma that drew it, as Mermaid 13 draws its own.</summary>
    private static string Version => field ??= "v" + typeof(InfoParser).Assembly.GetName().Version!.ToString(3);

    /// <summary>Mermaid 13's text output (diagram-info's ascii.ts): the one line <c>v&lt;version&gt;</c>, the same in both charsets, with no title.</summary>
    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => Lower(document, out scene);

    /// <summary>Like the SVG, the text draws no front matter title (Mermaid 13's D218).</summary>
    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => Lower(document, out scene);

    private static bool Lower(MermaidDocument document, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        List<CellText.Item> items = CellText.Begin();
        CellText.Label(items, 0, 0, Version);
        CellText.Shape(items, 0, 0, Version.Length, 1, "info");
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: false, out scene);
    }

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, null);
        scene = chart.Scene;
        string version = Version;
        LabelFont font = options.Font with { Size = 32 };
        float width = font.Measure(version);
        float shift = MathF.Max(0, (width / 2) - 100);
        float x = 100 + shift, y = 40 - (font.Size * 0.35f);
        chart.Put(version, font, x, y, width,
            options.Theme?.Text ?? PixelScene.Foreground, anchor: GeometryAnchor.Middle);
        for (int i = 1; i < document.NodeCount; i++) {
            if (document.Row(i).Kind != SyntaxKind.InfoDiagram)
                continue;
            int part = scene.Part(ScenePartKind.Node, "info", version, sourceSpan: new SourceSpan(document.Row(i).Span.Start, 4));
            scene.Area(part, new(x - (width / 2), y - (font.LineHeight / 2)), new(x + (width / 2), y + (font.LineHeight / 2)));
            break;
        }
        chart.Finish(400 + shift, 100);
        size = chart.Size;
        return true;
    }
}
