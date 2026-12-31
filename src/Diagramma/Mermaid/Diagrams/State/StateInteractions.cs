namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>Retains the final native URL declaration on visible root states.</summary>
internal static class StateInteractions {
    internal static void Attach(MermaidDocument document, PixelGraph graph, PixelSceneBuilder scene) {
        bool any = false;
        foreach (Click click in document.Descendants<Click>()) {
            bool supported = NativeForm(document, click);
            if (supported) {
                supported = false;
                for (int part = 0; part < graph.Boxes.Count; part++) {
                    if (RootState(graph.Boxes[part]) && graph.Boxes[part].Id.AsSpan().SequenceEqual(click.Target)) {
                        supported = true;
                        break;
                    }
                }
            }
            if (supported)
                any = true;
            else
                Omitted(document, click.Node.Span);
        }
        if (!any)
            return;
        for (int part = 0; part < graph.Boxes.Count; part++) {
            PixelGraph.Box box = graph.Boxes[part];
            if (!RootState(box))
                continue;
            int last = -1;
            foreach (Click click in document.Descendants<Click>()) {
                if (NativeForm(document, click) && box.Id.AsSpan().SequenceEqual(click.Target))
                    last = click.Node.Index;
            }

            if (last < 0)
                continue;
            var active = new Click(new SyntaxNode(document, last));
            // An empty URL clears the interaction; earlier declarations were never copied.
            if (active.Value.IsEmpty)
                continue;
            scene.Interactions(part, new SceneLink(active.Value.ToString(), "_blank") { SourceSpan = active.Node.Span },
                Array.Empty<SceneCallback>(), active.HasTooltip ? active.Tooltip.ToString() : null,
                active.HasTooltip ? active.TooltipSpan : null);
        }
    }

    private static bool RootState(PixelGraph.Box box) => !box.IsCluster && !box.IsNote && box.Parent < 0 && !box.Id.StartsWith('$');

    private static bool NativeForm(MermaidDocument document, Click click) {
        if (click.Action != ClickAction.Link || !click.WindowSpan.IsEmpty || click.Node.Parent.Kind != SyntaxKind.StateDiagram)
            return false;
        ReadOnlySpan<char> prefix = document.SourceText[click.TargetSpan.End..click.ValueSpan.Start];
        if (prefix.IsEmpty || prefix[^1] != '"')
            return false;
        prefix = prefix[..^1].Trim();
        return click.HasTooltip ? prefix.IsEmpty : prefix is "href";
    }

    private static void Omitted(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Info && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
    }
}
