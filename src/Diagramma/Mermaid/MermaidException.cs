namespace Diagramma.Mermaid;

/// <summary>
/// Thrown when a Mermaid source cannot be drawn, shaped as Mermaid 13's <c>MermaidError</c>: a code for the kind of failure, the
/// full message, a one-line <see cref="ShortMessage"/>, the 1-based position, and the error diagnostics with the primary one
/// first.
/// </summary>
/// <remarks>
/// For an error found in the source, <see cref="Exception.Message"/> is the primary diagnostic's code frame
/// (<see cref="DiagnosticFormatter"/>) and, when there are more errors, a last line <c>(N more errors)</c>, as Mermaid
/// writes it. A breached limit is the primary error even when other errors come first. A source over the length limit has
/// no frame: its message is the diagnostic's.
/// </remarks>
/// <example><code>
/// try {
///     MermaidDiagram.ArrangeText("flowchart LR\nA[Start --&gt; B");
/// } catch (MermaidException error) {
///     Console.WriteLine($"Line {error.Line}, column {error.Column}: {error.ShortMessage}");
/// }
/// </code></example>
public sealed class MermaidException : Exception {
    /// <summary>Makes an exception with the code <c>INTERNAL</c>, a standard message and no position.</summary>
    public MermaidException() : this("Diagramma cannot draw this diagram.") { }

    /// <summary>Makes an exception with the code <c>INTERNAL</c>, a message and no position.</summary>
    public MermaidException(string message) : this(message, null) { }

    /// <summary>Makes an exception with the code <c>INTERNAL</c>, a message, a cause and no position.</summary>
    public MermaidException(string message, Exception? innerException) : base(message, innerException) {
        Code = "INTERNAL";
        ShortMessage = FirstLine(message);
    }

    private MermaidException(string code, string message, string shortMessage, int line, int column, SourceSpan span, Diagnostic[] diagnostics)
        : base(message) {
        Code = code;
        ShortMessage = shortMessage;
        Line = line;
        Column = column;
        Offset = span.Start;
        Length = span.Length;
        Diagnostics = diagnostics;
    }

    /// <summary>
    /// Mermaid 13's error code: <c>SYNTAX</c>, <c>SEMANTIC</c>, <c>LIMIT</c>, <c>UNSUPPORTED_DIAGRAM</c>, or
    /// <c>UNSUPPORTED_FORMAT</c> when the source is valid but Diagramma cannot draw it in the output asked for
    /// (<see cref="DiagnosticCodeExtensions.ToMermaidErrorCode"/>).
    /// </summary>
    public string Code { get; }

    /// <summary>One line: the primary diagnostic's message, or the first line of the message when there is none.</summary>
    public string ShortMessage { get; }

    /// <summary>The 1-based line of the primary error; 1 when the failure has no position.</summary>
    public int Line { get; } = 1;

    /// <summary>The 1-based UTF-16 column of the primary error; 1 when the failure has no position.</summary>
    public int Column { get; } = 1;

    /// <summary>The UTF-16 offset of the primary error in the source.</summary>
    public int Offset { get; }

    /// <summary>The UTF-16 length of the primary error's span.</summary>
    public int Length { get; }

    /// <summary>The error diagnostics, the primary one first; empty when the failure has none.</summary>
    public ReadOnlyMemory<Diagnostic> Diagnostics { get; }

    /// <summary>A valid diagram whose picture is larger than an image can be or a profile allows: the code <c>LIMIT</c>, and no position.</summary>
    internal static MermaidException TooLarge(string message) => new("LIMIT", message, message, 1, 1, default, []);

    /// <summary>The exception for a source whose <paramref name="diagnostics"/> have errors, or that cannot be drawn.</summary>
    internal static MermaidException From(string source, ReadOnlySpan<Diagnostic> diagnostics) {
        int count = 0, limit = -1;
        for (int i = 0; i < diagnostics.Length; i++) {
            if (diagnostics[i].Severity != DiagnosticSeverity.Error)
                continue;
            if (limit < 0 && diagnostics[i].Code.IsLimit())
                limit = i;
            count++;
        }
        if (count == 0) {
            string message = diagnostics.IsEmpty
                ? "Diagramma cannot draw this diagram."
                : "Diagramma cannot draw this diagram: " + diagnostics[0];
            return new("UNSUPPORTED_FORMAT", message, message, 1, 1, default, []);
        }

        // Mermaid's errorFromDiagnostics: a breached limit leads, then the other errors in order.
        var errors = new Diagnostic[count];
        int next = 0;
        if (limit >= 0)
            errors[next++] = diagnostics[limit];
        for (int i = 0; i < diagnostics.Length; i++)
            if (diagnostics[i].Severity == DiagnosticSeverity.Error && i != limit)
                errors[next++] = diagnostics[i];

        Diagnostic primary = errors[0];
        SourceSpan span = DiagnosticFormatter.ClampEnd(source, primary.Span);
        (int line, int column) = DiagnosticFormatter.GetPosition(source, primary);
        string text = primary.Code == DiagnosticCode.SourceTooLarge ? primary.Message : Frame(source, primary, count - 1);
        return new(primary.Code.ToMermaidErrorCode(), text, primary.Message, line, column, span, errors);
    }

    /// <summary>The primary error's frame, then <c>(N more error[s])</c> when <paramref name="more"/> is positive.</summary>
    private static string Frame(string source, Diagnostic primary, int more) {
        int frame = DiagnosticFormatter.Measure(source, primary, []);
        int length = frame + (more > 0 ? MoreLength(more) : 0);
        return string.Create(length, (source, primary, more), static (destination, state) => {
            int at = DiagnosticFormatter.Write(state.source, state.primary, [], destination);
            if (state.more == 0)
                return;
            "\n(".CopyTo(destination[at..]);
            at += 2;
            state.more.TryFormat(destination[at..], out int digits, default, CultureInfo.InvariantCulture);
            at += digits;
            (state.more > 1 ? " more errors)" : " more error)").CopyTo(destination[at..]);
        });
    }

    private static int MoreLength(int more) {
        int digits = 1;
        for (int value = more; value >= 10; value /= 10)
            digits++;
        return 2 + digits + (more > 1 ? 13 : 12);
    }

    private static string FirstLine(string message) {
        int end = message.AsSpan().IndexOfAny('\r', '\n');
        return end < 0 ? message : message[..end];
    }
}
