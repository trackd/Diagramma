using Diagramma.Charts;

namespace Diagramma.Mermaid.Diagrams.Sankey;

internal static partial class SankeyLayout {
    private static bool Draw(MermaidDocument document, PixelChart chart, List<Node> nodes, List<Flow> flows) {
        // Mermaid 13 has one sankey layout in every theme (600 by 400, justified columns, labels beside the bars); the theme gives only colours.
        var look = new SankeyLook();
        var content = new FlowContent { Look = look };
        (string? linkColor, SourceSpan span, Dictionary<string, string> nodeColors) = SankeyConfiguration.SankeyColors(document);
        if (linkColor is not null) {
            switch (linkColor) {
                case "gradient":
                    break;
                case "source":
                    look.LinkColor = SankeyLinkColor.Source;
                    break;
                case "target":
                    look.LinkColor = SankeyLinkColor.Target;
                    break;
                default:
                    if (StyleDirectives.StyleRegistry.Color(linkColor, out TextColor color)) {
                        look.LinkColor = SankeyLinkColor.Fixed;
                        look.FixedLinkColor = color.Paint;
                    }
                    else {
                        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
                    }

                    break;
            }
        }
        if (nodeColors.Count > 0) {
            // An entry is found by the name as written, marks included, and not by the label drawn for it.
            var byName = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach ((string name, string value) in nodeColors) {
                if (StyleDirectives.StyleRegistry.Color(value, out TextColor color))
                    byName[name] = color.Paint;
                else
                    document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
            }
            if (byName.Count > 0) {
                look.NodeColors = new int?[nodes.Count];
                for (int i = 0; i < nodes.Count; i++) {
                    if (byName.TryGetValue(AgentflowLabelLines.WithoutEnd(SyntaxReader.Folded(nodes[i].Name)), out int color))
                        look.NodeColors[i] = color;
                }
            }
        }
        for (int i = 0; i < nodes.Count; i++) {
            string name = AgentflowLabelLines.WithoutEnd(SyntaxReader.Folded(nodes[i].Name));
            content.Places.Add(name);
            // Tags, entities and line breaks are read in any name.
            bool markdown = nodes[i].Markdown;
            if (nodes[i].Marked)
                name = name[1..^1];
            if (MermaidLabelText.HasMath(name) || (!markdown && !MermaidLabelText.NeedsMarkup(name, false)))
                continue;
            bool read = RichLabel.TryRead(name, markdown, out List<PixelTextLine> lines, out string plain);
            if (markdown || read)
                content.Places[^1] = plain;
            if (!read || !LabelMarkup.Styled(lines))
                continue;
            MermaidLabelText.SpaceTabs(lines);
            look.Labels ??= [.. new List<PixelTextLine>?[nodes.Count]];
            look.Labels[i] = lines;
        }
        foreach (Flow flow in flows)
            content.Flows.Add(new ChartFlow(flow.From, flow.To, flow.Value));
        try {
            (int? Width, int? Height, float? NodeWidth, float? NodePadding) geometry = SankeyConfiguration.SankeySize(document);
            int width = geometry.Width ?? 600, height = geometry.Height ?? 400;
            look.NodeWidth = geometry.NodeWidth;
            look.NodePadding = geometry.NodePadding;
            (bool? ShowValues, string? Prefix, string? Suffix) labels = SankeyConfiguration.SankeyLabels(document);
            look.ShowValues = labels.ShowValues;
            look.Prefix = labels.Prefix ?? string.Empty;
            look.Suffix = labels.Suffix ?? string.Empty;
            look.Alignment = SankeyConfiguration.SankeyAlignment(document);
            look.OutlinedLabels = SankeyConfiguration.SankeyOutlinedLabels(document);
            if (chart.Options.Width is float available)
                width = Math.Min(width, (int)Math.Clamp(MathF.Ceiling(available), 1, 16384)); // A wider page leaves the drawing its own width, as in 13.0.0.
            int first = chart.Scene.PartCount;
            foreach (Node node in nodes)
                chart.Scene.Part(ScenePartKind.Node, string.Empty, Shown(node), sourceSpan: node.Span, ast: AstNames.On ? new("node:", AstNames.Written(node) ?? node.Name) : null);
            foreach (Flow flow in flows)
                chart.Scene.Part(ScenePartKind.Edge, string.Empty, string.Empty, first + flow.From, first + flow.To, true, sourceSpan: flow.Span);
            var view = ChartView.Draw(new ChartModel { Content = content }, chart, width, height);
            foreach (ChartShape shape in view.ContentShapes) {
                int part = first + (shape.Series == 1 ? shape.Index : nodes.Count + shape.Index);
                if (shape.Value <= 0 || shape.Max.X <= shape.Min.X || shape.Max.Y <= shape.Min.Y)
                    continue;
                if (shape.Outline is { } outline)
                    chart.Scene.Area(part, outline);
                else
                    chart.Scene.Area(part, shape.Min, shape.Max);
            }
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException) {
            // Flows in a circle.
            return false;
        }
    }
}
