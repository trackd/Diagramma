namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>External class resolution without source strings or a retained host-style cache.</summary>
internal static class HostClassStyles {
    internal static bool Apply(MermaidDocument document, SourceSpan span, ref SceneStyle style,
        IDiagramClassResolver? resolver, ref int count, int limit) {
        if (++count > limit) {
            document.ErrorOnce(span, DiagnosticCode.StyleLimitExceeded, Diagrams.Cap.Styles(limit, "classes on boxes", host: true));
            return false;
        }
        if (resolver is null || !resolver.TryResolve(document.Text(span), span, out SceneStyle resolved) || !Valid(resolved)) {
            Unresolved(document, span);
            return true;
        }
        style = style.Merge(resolved);
        return true;
    }

    internal static bool ApplyList(MermaidDocument document, SourceSpan span, ref SceneStyle style,
        IDiagramClassResolver? resolver, ref int count, int limit) {
        ReadOnlySpan<char> names = document.Text(span);
        int at = 0;
        while (at < names.Length) {
            while (at < names.Length && char.IsWhiteSpace(names[at]))
                at++;
            int start = at;
            while (at < names.Length && !char.IsWhiteSpace(names[at]))
                at++;
            if (at > start && !Apply(document, new(span.Start + start, at - start), ref style, resolver, ref count, limit))
                return false;
        }
        return true;
    }

    private static bool Valid(SceneStyle style) => style.StrokeDash is not { } dash || dash.IsValid;

    internal static void Unresolved(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Severity == DiagnosticSeverity.Info && diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return;
        }
        document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
    }
}
