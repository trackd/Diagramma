namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Shared measured caption budget for both C4 syntaxes.</summary>
internal static class C4Caption {
    internal static float WrapWidth(in LayoutSettings options, float margin) => options.AvailableWidth is float available
        ? MathF.Max(options.Font.Size * 4, available - margin * 2) : float.PositiveInfinity;
}
