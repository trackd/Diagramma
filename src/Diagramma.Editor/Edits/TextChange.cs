using System.Text;
using Diagramma.Mermaid;

namespace Diagramma.Editor.Edits;

/// <summary>
/// Collects pieces of a text to replace and applies them together, so that whatever no piece covers stays as it was.
/// </summary>
internal abstract class TextChange {
    private readonly List<(int Start, int End, string Text)> _changes = [];
    private (int Change, int Offset, int Length)? _select;

    protected TextChange(string source) {
        Source = source;
        int line = source.IndexOf('\n', StringComparison.Ordinal);
        Eol = line > 0 && source[line - 1] == '\r' ? "\r\n" : "\n";
    }

    protected string Source { get; }
    protected string Eol { get; }

    /// <summary>The new source and what to select in it.</summary>
    public (string Source, SourceSpan Select) Finish() {
        // Pieces at the same place keep the order in which they were asked for.
        int[] order = new int[_changes.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = i;
        Array.Sort(order, (a, b) => _changes[a].Start != _changes[b].Start ? _changes[a].Start.CompareTo(_changes[b].Start) : a.CompareTo(b));
        var text = new StringBuilder(Source.Length + 64);
        int at = 0;
        SourceSpan select = default;
        bool selected = false;
        foreach (int index in order) {
            (int start, int end, string written) = _changes[index];
            if (start < at) {
                if (end <= at && written.Length == 0)
                    continue; // inside something already taken out
                if (written.Length > 0)
                    throw new EditException("This change cannot be made here.");
                start = at;
            }
            text.Append(Source, at, start - at);
            if (_select is { } wanted ? wanted.Change == index : !selected) {
                select = _select is { } part ? new(text.Length + part.Offset, part.Length)
                    : new(text.Length + written.Length - written.AsSpan().TrimStart().Length, written.AsSpan().Trim().Length);
                selected = true;
            }
            text.Append(written);
            at = end;
        }
        text.Append(Source, at, Source.Length - at);
        return (text.ToString(), select);
    }

    protected void Replace(int start, int end, string text) => _changes.Add((start, end, text));
    protected void Replace(SourceSpan span, string text) => Replace(span.Start, span.End, text);
    protected void Insert(int at, string text) => Replace(at, at, text);

    /// <summary>Selects <paramref name="part"/> within the text of the last change.</summary>
    protected void SelectLast(string part) =>
        _select = _changes[^1].Text.LastIndexOf(part, StringComparison.Ordinal) is var at and >= 0 ? (_changes.Count - 1, at, part.Length) : null;

    /// <summary>What the page selects after the edit: a later piece of the same edit does not take it over.</summary>
    protected (int Change, int Offset, int Length)? Selection { get => _select; set => _select = value; }

    /// <summary>The text of the last change, without the space around it.</summary>
    protected string Written() => _changes[^1].Text.Trim();

    /// <summary>Takes out a statement, and its line when nothing else is on it.</summary>
    protected void Remove(SourceSpan span) {
        (int start, int end) = (span.Start, span.End);
        while (start > 0 && Source[start - 1] is ' ' or '\t')
            start--;
        while (end < Source.Length && Source[end] is ' ' or '\t' or ';' or '\r')
            end++;
        bool first = start == 0 || Source[start - 1] == '\n';
        if (first && end < Source.Length && Source[end] == '\n') {
            end++;
        }
        else if (first && end == Source.Length) {
            // The last line, without an end of its own: the one before it goes.
            if (start > 0)
                start -= start > 1 && Source[start - 2] == '\r' ? 2 : 1;
        }
        else {
            if (end < Source.Length && Source[end] == '\n' && Source[end - 1] == '\r')
                end--;
            start = span.Start;
        }
        Replace(start, end, "");
    }

    protected int LineStart(int at) => Source.LastIndexOf('\n', Math.Max(0, at - 1)) is var line && at == 0 ? 0 : line + 1;

    protected string IndentAt(int at) {
        int start = LineStart(at);
        int end = start;
        while (end < at && Source[end] is ' ' or '\t')
            end++;
        return Source[start..end];
    }

    protected static bool IsPlainId(string id) {
        if (id.Length == 0 || !(char.IsAsciiLetter(id[0]) || id[0] == '_'))
            return false;
        foreach (char value in id) {
            if (!char.IsAsciiLetterOrDigit(value) && value != '_')
                return false;
        }
        return true;
    }
}
