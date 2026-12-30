namespace Diagramma.Mermaid.Generation;

/// <summary>The builders of a diagram's containers.</summary>
internal static class BuilderParts {
    /// <summary>The builder of a container, which is made once and kept, also by <see cref="MermaidBuilder.Clear"/>.</summary>
    internal static TPart Open<TDiagram, TPart>(ref List<TPart?>? parts, TDiagram diagram, int container, Func<TDiagram, int, TPart> make) where TPart : class {
        parts ??= [];
        while (parts.Count <= container)
            parts.Add(null); // another kind of builder may stand for some of them
        return parts[container] ??= make(diagram, container);
    }

    /// <summary>A <c>style</c> statement for each name.</summary>
    internal static void Style(MermaidSource source, MermaidStyle style, ReadOnlySpan<string> names) {
        if (style.IsDefault)
            return;
        foreach (string name in names) {
            string id = source.Names.Use(name).Id!;
            source.Tail.Write("style ");
            source.Tail.Write(id);
            style.WriteTo(source.Tail);
        }
    }
}
