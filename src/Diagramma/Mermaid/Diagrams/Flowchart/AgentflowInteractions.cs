namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Copies inert interaction metadata to original visible identities, never to their collapse redirects.</summary>
internal static class AgentflowInteractions {
    internal static void Attach(MermaidDocument document, PixelSceneBuilder scene, ReadOnlySpan<int> visibleRows) {
        var visible = new Dictionary<string, (int Row, int Part)>(StringComparer.Ordinal);
        int part = 0;
        foreach (int row in visibleRows) {
            // The written identifier, or the generated anonymous-flow identifier.
            ref readonly FlowchartNodeData node = ref new SyntaxNode(document, row).Data<FlowchartNodeData>();
            visible[node.GeneratedId ?? document.Text(node.Id).ToString()] = (row, part++);
        }
        var links = new Dictionary<int, SceneLink>();
        var callbacks = new Dictionary<int, List<SceneCallback>>();
        var tooltips = new Dictionary<int, (string Text, SourceSpan Span)>();
        foreach (Click click in document.Descendants<Click>()) {
            foreach ((SourceSpan Span, int Row) binding in click.Node.Data<ClickData>().AgentflowTargets ?? []) {
                if (!visible.TryGetValue(document.Text(binding.Span).ToString(), out (int Row, int Part) target))
                    continue;
                if (click.HasTooltip)
                    tooltips[target.Part] = (click.Tooltip.ToString(), click.TooltipSpan);
                if (click.Action == ClickAction.Callback) {
                    if (!callbacks.TryGetValue(target.Part, out List<SceneCallback>? list))
                        callbacks[target.Part] = list = [];
                    list.Add(new(click.Value.ToString(), click.Arguments.IsEmpty ? null : click.Arguments.ToString()) {
                        SourceSpan = click.Node.Span,
                    });
                    continue;
                }
                // Links bind only to vertices present at the declaration; flow links remain declarations.
                if (binding.Row != target.Row || document.Row(binding.Row).Kind != SyntaxKind.FlowchartNode)
                    continue;
                ref readonly FlowchartNodeData data = ref document.Table<FlowchartNodeData>().Items[document.Row(binding.Row).Payload];
                if (data.AgentflowConnectorReplaced && click.Node.Span.Start < data.AgentflowConnectorDeclaration.Start)
                    continue;
                links[target.Part] = new(click.Value.ToString(), click.WindowSpan.IsEmpty ? null : document.Text(click.WindowSpan).ToString()) {
                    SourceSpan = click.Node.Span,
                };
            }
        }
        foreach ((int Row, int Part) target in visible.Values) {
            SceneLink? link = links.GetValueOrDefault(target.Part);
            if (link is not null && !link.TryGetSafeUrl(relativeOnly: false, out _))
                ReportRefused(document, link);
            callbacks.TryGetValue(target.Part, out List<SceneCallback>? list);
            bool hasTooltip = tooltips.TryGetValue(target.Part, out (string Text, SourceSpan Span) tooltip);
            if (link is null && list is null && !hasTooltip)
                continue;
            scene.Interactions(target.Part, link, list is null ? Array.Empty<SceneCallback>() : Array.AsReadOnly(list.ToArray()),
                hasTooltip ? tooltip.Text : null, hasTooltip ? tooltip.Span : null);
        }
    }

    /// <summary>
    /// Mermaid 13's <c>URL_REFUSED</c>, for each drawn node whose last link is refused (core svg/url.ts <c>checkUrl</c>). A document
    /// arranged again as its host resizes warns no second time, and one statement with several targets warns once.
    /// </summary>
    internal static void ReportRefused(MermaidDocument document, SceneLink link) {
        SourceSpan span = link.SourceSpan ?? default;
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.UrlRefused && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.UrlRefused, LabelImages.RefusedLinkMessage(link.Url), default);
    }
}
