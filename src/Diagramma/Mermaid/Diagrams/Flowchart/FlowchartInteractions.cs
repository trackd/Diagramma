namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Retains <c>click</c> links, tooltips and callbacks on flowchart nodes as Mermaid 13 binds them: ids are the
/// comma-separated names as written; a link binds only to a node declared before the statement and the last one wins;
/// a tooltip binds by id whenever the node is declared, the last one winning, and an empty one leaves none; callbacks
/// are kept, never run. An unknown window is dropped when the SVG is written, as Mermaid drops it.
/// </summary>
/// <remarks>Ids are compared as source spans; only the retained values become strings.</remarks>
internal static class FlowchartInteractions {
    internal static bool Any(MermaidDocument document) {
        foreach (Click _ in document.Descendants<Click>())
            return true;
        return false;
    }

    internal static void Attach(MermaidDocument document, PixelSceneBuilder scene, List<FlowchartPixelLayout.Box> boxes) {
        for (int part = 0; part < boxes.Count; part++) {
            FlowchartPixelLayout.Box box = boxes[part];
            if (box.IsCluster)
                continue;
            ReadOnlySpan<char> id = Id(document, box.Row);
            int declared = document.Row(box.Row).Span.Start;
            int link = -1, tooltip = -1, calls = 0;
            foreach (Click click in document.Descendants<Click>()) {
                if (!Targets(document, click, id))
                    continue;
                if (click.HasTooltip)
                    tooltip = click.Node.Index;
                if (click.Action == ClickAction.Callback)
                    calls++;
                else if (declared < click.Node.Span.Start)
                    link = click.Node.Index;
            }
            if (link < 0 && calls == 0 && (tooltip < 0 || new Click(new SyntaxNode(document, tooltip)).Tooltip.IsEmpty))
                continue;
            scene.Interactions(part, Link(document, link), Callbacks(document, id, calls), Tooltip(document, tooltip, out SourceSpan? span), span);
        }
    }

    private static ReadOnlySpan<char> Id(MermaidDocument document, int row) {
        ref readonly FlowchartNodeData data = ref document.Table<FlowchartNodeData>().Items[document.Row(row).Payload];
        return data.GeneratedId is { } generated ? generated : document.Text(data.Id);
    }

    private static bool Targets(MermaidDocument document, Click click, ReadOnlySpan<char> id) {
        foreach (SourceSpan target in click.Targets) {
            if (document.Text(target).SequenceEqual(id))
                return true;
        }

        return false;
    }

    private static SceneLink? Link(MermaidDocument document, int row) {
        if (row < 0)
            return null;
        var click = new Click(new SyntaxNode(document, row));
        return new(click.Value.Trim().ToString(), click.WindowSpan.IsEmpty ? null : document.Text(click.WindowSpan).ToString()) {
            SourceSpan = click.Node.Span,
        };
    }

    private static IReadOnlyList<SceneCallback> Callbacks(MermaidDocument document, ReadOnlySpan<char> id, int count) {
        if (count == 0)
            return Array.Empty<SceneCallback>();
        var callbacks = new SceneCallback[count];
        int next = 0;
        foreach (Click click in document.Descendants<Click>()) {
            if (click.Action == ClickAction.Callback && Targets(document, click, id))
                callbacks[next++] = new(click.Value.ToString(), click.HasArguments ? click.Arguments.ToString() : null) { SourceSpan = click.Node.Span };
        }

        return Array.AsReadOnly(callbacks); // public: not castable back to a mutable array
    }

    private static string? Tooltip(MermaidDocument document, int row, out SourceSpan? span) {
        span = null;
        if (row < 0)
            return null;
        var click = new Click(new SyntaxNode(document, row));
        if (click.Tooltip.IsEmpty)
            return null;
        span = click.TooltipSpan;
        return click.Tooltip.ToString();
    }
}
