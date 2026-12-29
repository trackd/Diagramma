namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// Mermaid 13's <c>CALLBACK_IGNORED</c>: a flowchart, class or gantt diagram with a callback (<c>click A callback</c>,
/// <c>click A call f()</c>, class <c>callback A "f"</c>, gantt <c>click t call f()</c>) warns once at parse, at the first
/// callback, unless the interactions plugin claims callbacks. Diagramma never runs a callback: it keeps each one as a
/// <see cref="SceneCallback"/> for the host to dispatch, so the warning is always given.
/// </summary>
internal static class CallbackWarnings {
    /// <summary>The flowchart family's message, where Mermaid says to install its plugin (shared/src/parser/flow-parser.ts).</summary>
    internal const string Flowchart = "`click … callback` and `call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.";
    /// <summary>The class diagram's message (diagram-class/src/parser/parser.ts).</summary>
    internal const string Class = "`callback` and `click … call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.";
    /// <summary>The gantt chart's message (diagram-gantt/src/parser/callbacks.ts).</summary>
    internal const string Gantt = "`click … call` runs nothing by itself; the program that draws the diagram gets it if its security settings allow it.";

    /// <summary>
    /// Warns at the first callback of a document that parsed without errors; with <paramref name="classTargets"/>, only a callback
    /// on a declared class counts, as Mermaid's class model keeps no other.
    /// </summary>
    internal static void Report(MermaidDocument document, string message, bool classTargets = false) {
        if (document.HasErrors)
            return;
        foreach (Click click in document.Descendants<Click>()) {
            if (click.Action != ClickAction.Callback)
                continue;
            if (classTargets && (!click.TryGetTarget(out SyntaxNode target) || target.Kind != SyntaxKind.ClassNode))
                continue;
            document.Report(DiagnosticSeverity.Warning, click.Node.Span, DiagnosticCode.CallbackIgnored, message, default);
            return;
        }
    }
}
