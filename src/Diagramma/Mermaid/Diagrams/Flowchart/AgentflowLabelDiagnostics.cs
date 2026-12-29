using System.Linq;
using System.Text.RegularExpressions;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Reports visible label features that the pixel renderer cannot draw, without losing their text.</summary>
internal sealed partial class AgentflowLabelDiagnostics(MermaidDocument document) {
    private readonly Dictionary<DiagnosticCode, List<SourceSpan>> _locations = [];

    [GeneratedRegex(@"\$\$[\s\S]*?\$\$")]
    private static partial Regex MathSpans();

    internal bool TryRead(string source, bool markdown, SourceSpan span, out List<PixelTextLine> lines, out string plain) {
        source = AgentflowLabelLines.Read(source);
        if (MathSpans().IsMatch(source))
            Add(DiagnosticCode.MathNotRendered, span);
        // Reported with every place that has one, so not by the check below.
        if (MermaidText.HasIcon(source))
            Add(DiagnosticCode.IconNotRendered, span);
        LabelWarnings.Check(document, span, source, markdown, icons: false);
        return RichLabel.TryRead(source, markdown, out lines, out plain);
    }

    internal void Report() {
        foreach (var entry in _locations.OrderBy(entry => entry.Value.Min(span => span.Start))) {
            SourceSpan[] spans = entry.Value.Distinct().OrderBy(span => span.Start).ToArray();
            string message = new Diagnostic(DiagnosticSeverity.Warning, spans[0], entry.Key).Message;
            // Arrange may be called repeatedly on the same retained document.
            if (document.Diagnostics.ToArray().Any(item => item.Code == entry.Key && item.Span == spans[0] && item.Message == message))
                continue;
            DiagnosticRelatedInformation[] related = spans.Skip(1).Select(span => new DiagnosticRelatedInformation(span, message)).ToArray();
            document.Report(DiagnosticSeverity.Warning, spans[0], entry.Key, message, related);
        }
    }

    private void Add(DiagnosticCode code, SourceSpan span) {
        if (!_locations.TryGetValue(code, out List<SourceSpan>? spans))
            _locations[code] = spans = [];
        spans.Add(span);
    }
}
