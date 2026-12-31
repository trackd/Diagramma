namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// The diagnostics of a <see cref="MermaidDocument"/> as they are reported: one list that the parse writes, and one for each draw, which
/// begins with what the parse found. Used by one thread at a time.
/// </summary>
internal sealed class DiagnosticList {
    internal PooledBuffer<Diagnostic> Items;

    /// <summary>Whether an error was reported, kept or not.</summary>
    internal bool HasErrors;

    /// <summary>
    /// Whether the list holds an error below code 300 (parse and layout), one from 300 (the cell path's limits), and the
    /// <see cref="DiagnosticCode.TooManyDiagnostics"/> warning.
    /// </summary>
    internal bool KeptError, KeptLimitError, Capped;

    /// <summary>How many of these the document's host has taken.</summary>
    internal int Adopted;

    /// <summary>Above 0 while what is reported is about the configuration, which a cache of the document takes.</summary>
    internal int Caching;

    /// <summary>How many of the document's kept diagnostics of its configuration were looked for here.</summary>
    internal int Repeated;

    // The warnings among the first diagnostics, once there are many; and the span and code of the first ones, for Reported.
    private HashSet<(SourceSpan Span, DiagnosticCode Code)>? _warned, _reported;
    private int _warnedCount, _reportedCount;

    /// <summary>Whether a warning with <paramref name="span"/> and <paramref name="code"/> is here.</summary>
    internal bool Warned(SourceSpan span, DiagnosticCode code) {
        ReadOnlySpan<Diagnostic> diagnostics = Items.Span;
        if (diagnostics.Length > 32) {
            _warned ??= [];
            foreach (Diagnostic diagnostic in diagnostics[_warnedCount..]) {
                if (diagnostic.Severity == DiagnosticSeverity.Warning)
                    _warned.Add((diagnostic.Span, diagnostic.Code));
            }

            _warnedCount = diagnostics.Length;
            return _warned.Contains((span, code));
        }
        foreach (Diagnostic diagnostic in diagnostics) {
            if (diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Span == span && diagnostic.Code == code)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a diagnostic with <paramref name="span"/> and <paramref name="code"/> is here, of any severity. An embedded diagram
    /// asks once per report; a set grown by the diagnostics added since the last ask keeps that linear where a scan was quadratic.
    /// </summary>
    internal bool Reported(SourceSpan span, DiagnosticCode code) {
        ReadOnlySpan<Diagnostic> diagnostics = Items.Span;
        if (_reportedCount > diagnostics.Length)
            ForgetReported();
        _reported ??= [];
        foreach (Diagnostic diagnostic in diagnostics[_reportedCount..])
            _reported.Add((diagnostic.Span, diagnostic.Code));
        _reportedCount = diagnostics.Length;
        return _reported.Contains((span, code));
    }

    internal void ForgetReported() => (_reported, _reportedCount) = (null, 0);

    private (Diagrams.Cap Cap, DiagnosticCode Code, string? Text) _limit;

    /// <summary>
    /// The message of <paramref name="cap"/>. The last one is kept: a document that is refused is refused for the same limit each time it is
    /// drawn, with its earlier diagnostics rewound.
    /// </summary>
    internal string? Message(in Diagrams.Cap cap, DiagnosticCode code) {
        if (_limit.Text is null || _limit.Code != code || _limit.Cap != cap)
            _limit = (cap, code, cap.Message(code));
        return _limit.Text;
    }

    /// <summary>Keeps the first <paramref name="count"/>.</summary>
    internal void Rewind(int count) {
        if ((uint)count > (uint)Items.Count)
            throw new ArgumentOutOfRangeException(nameof(count));
        while (Items.Count > count)
            Items.RemoveLast();
        Repeated = 0;
        if (count < _reportedCount)
            ForgetReported();
        if (count < _warnedCount)
            (_warned, _warnedCount) = (null, 0);
        HasErrors = KeptError = KeptLimitError = Capped = false;
        foreach (Diagnostic diagnostic in Items.Span) {
            Capped |= diagnostic.Code == DiagnosticCode.TooManyDiagnostics;
            if (diagnostic.Severity != DiagnosticSeverity.Error)
                continue;
            HasErrors = true;
            _ = (int)diagnostic.Code < 300 ? KeptError = true : KeptLimitError = true;
        }
    }

    internal void Clear() {
        Items.Clear();
        HasErrors = KeptError = KeptLimitError = Capped = false;
        Adopted = Caching = Repeated = 0;
        (_warned, _warnedCount) = (null, 0);
        ForgetReported();
    }

    /// <summary>Begins again with what <paramref name="parse"/> holds.</summary>
    internal void Copy(DiagnosticList parse) {
        Clear();
        foreach (Diagnostic diagnostic in parse.Items.Span)
            Items.Add(diagnostic);
        (HasErrors, KeptError, KeptLimitError, Capped, Adopted) = (parse.HasErrors, parse.KeptError, parse.KeptLimitError, parse.Capped, parse.Adopted);
    }
}
