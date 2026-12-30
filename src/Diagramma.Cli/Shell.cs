using System.Text;

namespace Diagramma.Cli;

/// <summary>What a run reads from and writes to besides files.</summary>
internal sealed class Shell(Stream input, Stream output, TextWriter error) {
    internal static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Whether a person looks at the output.</summary>
    internal bool IsTerminal { get; init; }

    /// <summary>Whether something is piped in.</summary>
    internal bool HasInput { get; init; }

    /// <summary>How wide the terminal is, in characters.</summary>
    internal int? Columns { get; init; }

    /// <summary>What the terminal shows pictures with; null for text. It is asked only when somebody wants to know.</summary>
    internal Func<TerminalPicture?> Pictures { get; init; } = static () => null;

    /// <summary>Whether what was done stays unsaid.</summary>
    internal bool IsQuiet { get; set; }

    internal Stream Input => input;

    internal Stream Output => output;

    internal TextWriter Error => error;

    internal void Write(ReadOnlySpan<byte> bytes) {
        output.Write(bytes);
        output.Flush();
    }

    internal void Write(string text) => Write(Utf8.GetBytes(text));

    internal void WriteLine(string text) => Write(text + "\n");

    /// <summary>What was done, which --quiet leaves out.</summary>
    internal void Say(string text) {
        if (!IsQuiet)
            WriteLine(text);
    }

    internal void Warn(string text) => error.WriteLine($"diagramma: warning: {text}");
}
