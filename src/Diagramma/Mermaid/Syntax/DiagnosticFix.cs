namespace Diagramma.Mermaid;

/// <summary>One place of a <see cref="DiagnosticFix"/>: what stands at <see cref="Span"/> is replaced by <see cref="Text"/>.</summary>
public readonly record struct DiagnosticFixChange {
    internal DiagnosticFixChange(SourceSpan span, string text) {
        (Span, Text) = (span, text);
    }

    /// <summary>The place in the source. An empty one is a place to insert at.</summary>
    public SourceSpan Span { get; }

    /// <summary>What stands there afterwards.</summary>
    public string Text { get; }
}

/// <summary>
/// A correction for a mistake (<see cref="MermaidDiagram.GetFixes"/>). It was tried: the text it gives no longer has the mistake, and no
/// new error or warning. Several fixes with the same <see cref="Diagnostic"/> are a choice, the likeliest first.
/// </summary>
public sealed class DiagnosticFix {
    private readonly string _source;
    private readonly DiagnosticFixChange[] _changes;

    internal DiagnosticFix(string source, Diagnostic diagnostic, string title, DiagnosticFixChange[] changes) {
        (_source, Diagnostic, Title, _changes) = (source, diagnostic, title, changes);
    }

    /// <summary>The mistake.</summary>
    public Diagnostic Diagnostic { get; }

    /// <summary>What the fix does, in a few words for a button: <c>Add 'end'</c>.</summary>
    public string Title { get; }

    /// <summary>What it replaces in the source, in order and apart from each other. Everything else stays as it is.</summary>
    public ReadOnlySpan<DiagnosticFixChange> Changes => _changes;

    /// <summary>The corrected source.</summary>
    /// <param name="source">The text that has the mistake: <see cref="MermaidDocument.Source"/>.</param>
    /// <exception cref="ArgumentException">It is another text, as after a change or another fix. Ask for the fixes of that one.</exception>
    public string Apply(string source) {
        ArgumentNullException.ThrowIfNull(source);
        return source == _source ? Write(_source, _changes) : throw new ArgumentException("The fix is for another text. Parse this one and get its fixes.", nameof(source));
    }

    internal static string Write(string source, DiagnosticFixChange[] changes) {
        int length = source.Length;
        foreach (DiagnosticFixChange change in changes)
            length += change.Text.Length - change.Span.Length;
        return string.Create(length, (source, changes), static (output, state) => {
            ReadOnlySpan<char> rest = state.source;
            int at = 0;
            foreach (DiagnosticFixChange change in state.changes) {
                ReadOnlySpan<char> kept = rest[at..change.Span.Start];
                kept.CopyTo(output);
                change.Text.CopyTo(output[kept.Length..]);
                output = output[(kept.Length + change.Text.Length)..];
                at = change.Span.End;
            }
            rest[at..].CopyTo(output);
        });
    }
}
