using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>Pipeline entry for <c>gantt</c>.</summary>
internal sealed class GanttParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static GanttParser Instance { get; } = new();

    private GanttParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "gantt",
        SvgSection = "gantt",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Gantt;

    string[] IDiagramParser.Headers => ["gantt"];
    string[] IDiagramParser.Keywords => ["title", "dateFormat", "axisFormat", "tickInterval", "excludes", "includes", "section", "todayMarker", "weekday", "weekend", "inclusiveEndDates", "topAxis", "click"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("weekday", ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"]), ("weekend", ["friday", "saturday"]), ("excludes", ["weekends", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"]), ("todayMarker", ["off"])];

    /// <summary>Mermaid 13 detects any text that starts with <c>gantt</c> (diagram-gantt parser/detect.ts); the lexer reads the rest.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("gantt", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        GanttSyntaxParser.Parse(document);
        CallbackWarnings.Report(document, CallbackWarnings.Gantt);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => GanttLowering.Lower(document, width, null, culture, now, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => GanttLowering.Lower(document, width, caption, culture, now, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        GanttLowering.Lower(document, options, caption, out scene, out size);
}
