namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>Retains authored Class interactions without executing callbacks or changing painted geometry.</summary>
internal static class ClassInteractions {
    internal static void Attach(MermaidDocument document, PixelGraph graph, PixelSceneBuilder scene) {
        AttachNoteLinks(document, graph, scene);
        foreach (Click click in document.Descendants<Click>()) {
            if (click.TryGetTarget(out _)) {
                AttachTargets(document, graph, scene);
                return;
            }
        }
    }

    /// <summary>A note holding an <c>&lt;a href&gt;</c> is a link in Mermaid: its note keeps the first one's address and target.</summary>
    private static void AttachNoteLinks(MermaidDocument document, PixelGraph graph, PixelSceneBuilder scene) {
        for (int part = 0; part < graph.Boxes.Count; part++) {
            PixelGraph.Box box = graph.Boxes[part];
            if (!box.IsNote || box.SourceSpan is not { } span)
                continue;
            ReadOnlySpan<char> text = document.Text(span);
            int anchor = text.IndexOf("<a", StringComparison.OrdinalIgnoreCase);
            if (anchor < 0 || anchor + 2 >= text.Length || !char.IsWhiteSpace(text[anchor + 2]))
                continue;
            int tagEnd = text[anchor..].IndexOf('>');
            ReadOnlySpan<char> tag = tagEnd < 0 ? text[anchor..] : text.Slice(anchor, tagEnd);
            if (!TryReadAttribute(tag, "href", out Range url))
                continue;
            int start = span.Start + anchor;
            string? target = TryReadAttribute(tag, "target", out Range window) ? tag[window].ToString() : null;
            scene.Interactions(part, new SceneLink(tag[url].ToString(), target) { SourceSpan = SourceSpan.FromBounds(start + url.Start.Value, start + url.End.Value) },
                Array.Empty<SceneCallback>(), null, null);
        }
    }

    /// <summary>The quoted value of <paramref name="name"/><c>=</c> in an HTML tag.</summary>
    private static bool TryReadAttribute(ReadOnlySpan<char> tag, ReadOnlySpan<char> name, out Range value) {
        value = default;
        for (int at = 0; at <= tag.Length - name.Length;) {
            int found = tag[at..].IndexOf(name, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
                return false;
            int i = at + found + name.Length;
            at = i;
            if (at - name.Length - 1 < 0 || !char.IsWhiteSpace(tag[at - name.Length - 1]))
                continue;
            while (i < tag.Length && char.IsWhiteSpace(tag[i]))
                i++;
            if (i >= tag.Length || tag[i] != '=')
                continue;
            i++;
            while (i < tag.Length && char.IsWhiteSpace(tag[i]))
                i++;
            if (i >= tag.Length || tag[i] is not ('\'' or '"'))
                continue;
            int close = tag[(i + 1)..].IndexOf(tag[i]);
            if (close <= 0)
                return false;
            value = new Range(i + 1, i + 1 + close);
            return true;
        }
        return false;
    }

    private static void AttachTargets(MermaidDocument document, PixelGraph graph, PixelSceneBuilder scene) {
        for (int part = 0; part < graph.Boxes.Count; part++) {
            PixelGraph.Box box = graph.Boxes[part];
            if (box.IsCluster || box.IsNote)
                continue;
            int link = -1, tooltip = -1;
            List<SceneCallback>? callbacks = null;
            foreach (Click click in document.Descendants<Click>()) {
                if (!click.TryGetTarget(out SyntaxNode target) || target.Kind != SyntaxKind.ClassNode)
                    continue;
                SourceSpan name = target.Data<ClassNodeData>().Id;
                if (!ClassNames.Equal(document.Text(name), ClassNames.Literal(document, name), box.Id.AsSpan(), true))
                    continue;
                // Native Class ignores empty/omitted tooltips rather than clearing an earlier value.
                if (!click.Tooltip.IsEmpty)
                    tooltip = click.Node.Index;
                if (click.Action == ClickAction.Link) {
                    link = click.Node.Index;
                }
                else {
                    callbacks ??= [];
                    callbacks.Add(new(click.Value.ToString(), click.Arguments.IsEmpty ? null : click.Arguments.ToString()) {
                        SourceSpan = click.Node.Span,
                    });
                }
            }
            if (link < 0 && tooltip < 0 && callbacks is null)
                continue;
            SceneLink? retainedLink = null;
            if (link >= 0) {
                var click = new Click(new SyntaxNode(document, link));
                retainedLink = new(click.Value.ToString(), click.WindowSpan.IsEmpty ? "_blank" : document.Text(click.WindowSpan).ToString()) {
                    SourceSpan = click.Node.Span,
                };
            }
            Click tip = tooltip >= 0 ? new Click(new SyntaxNode(document, tooltip)) : default;
            scene.Interactions(part, retainedLink, callbacks is null ? Array.Empty<SceneCallback>() : callbacks.AsReadOnly(),
                tooltip >= 0 ? tip.Tooltip.ToString() : null, tooltip >= 0 ? tip.TooltipSpan : null);
        }
    }
}
