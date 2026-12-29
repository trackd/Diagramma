namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal readonly record struct AgentflowSettings(LayoutSettings Options, float WrappingWidth, float MinNodeWidth,
    float Padding, float TitleMargin, bool UseMaxWidth, int? ContainerStroke, IReadOnlyList<int> Borders, IReadOnlyList<int> Fills,
    bool Neo = false, (RgbaColor From, RgbaColor To)? BorderGradient = null, LabelFont? LabelFont = null,
    float? StrokeWidth = null, float? Radius = null, bool SuppressShadow = false, AgentflowShadow? Shadow = null);
