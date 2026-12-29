using System.Globalization;
using System.Text;

namespace Diagramma.Editor;

/// <summary>Collects the text of a C# program: one chain of calls, each on its line, and what the page should tell about it.</summary>
internal sealed class CSharpCode {
    private const string Indent = "    ";
    private readonly StringBuilder _calls = new();
    private readonly SortedSet<string> _usings = new(StringComparer.Ordinal);
    private readonly List<string> _comments = [], _plain = [], _remarks = [];
    private readonly Stack<(int At, string Name)> _open = new();
    private string _one = "", _many = "";

    public List<string> Notes { get; } = [];

    /// <summary>How many lambdas are open.</summary>
    public int Depth => _open.Count;

    public void Using<T>() => _usings.Add(CSharpNames.Of<T>().Namespace);

    /// <summary>Something the page tells; each once.</summary>
    public void Note(string note) {
        if (!Notes.Contains(note))
            Notes.Add(note);
    }

    /// <summary>What the program leaves out: a comment in it, and a note.</summary>
    public void Lost(string what) {
        Note(what);
        what = $"// Not in this program: {CSharpText.Visible(what)}";
        if (!_comments.Contains(what))
            _comments.Add(what);
    }

    /// <summary>A comment of the author, for the line above the next call.</summary>
    public void Remark(string text) {
        Flush();
        _remarks.Add($"// {CSharpText.Visible(text)}");
    }

    /// <summary>One call of the chain. Arguments that are empty are left out.</summary>
    public void Call(string name, params ReadOnlySpan<string?> arguments) {
        Flush();
        Line().Append('.').Append(name).Append('(');
        Arguments(arguments);
        _calls.Append(')');
    }

    /// <summary>A call with nothing but a name; several in a row become one call.</summary>
    public void Plain(string one, string many, string name) {
        if (_one != one)
            Flush();
        (_one, _many) = (one, many);
        _plain.Add(CSharpText.Literal(name));
    }

    /// <summary>A call whose last argument is a lambda with a chain of its own. Its parameter is called as the first argument says, or else <paramref name="parameter"/>.</summary>
    public void Open(string name, string parameter, params ReadOnlySpan<string?> arguments) {
        Flush();
        Line().Append('.').Append(name).Append('(');
        if (Arguments(arguments))
            _calls.Append(", ");
        parameter = arguments.Length > 0 && CSharpText.Variable(arguments[0]) is { } own && !IsTaken(own) ? own : parameter;
        if (IsTaken(parameter))
            parameter += (Depth + 1).ToString(CultureInfo.InvariantCulture);
        _calls.Append(parameter).Append(" => ").Append(parameter);
        _open.Push((_calls.Length, parameter));
    }

    private bool IsTaken(string name) {
        foreach ((_, string open) in _open) {
            if (open == name)
                return true;
        }
        return false;
    }

    /// <summary>Ends the lambda; an argument can stand behind it.</summary>
    public void Close(string argument = "") {
        Flush();
        if (_open.Pop().At == _calls.Length) {
            // Nothing stands in it, and a parameter alone is no statement.
            while (_calls[^1] != '>')
                _calls.Length--;
            _calls.Append(" { }");
        }
        if (argument.Length > 0)
            _calls.Append(", ").Append(argument);
        _calls.Append(')');
    }

    /// <summary>An argument over several lines, indented as the next call is.</summary>
    public string Block(IEnumerable<string> lines, string end) {
        Flush();
        string indent = Margin();
        var text = new StringBuilder();
        foreach (string line in lines) {
            text.Append('\n');
            if (line.Length > 0)
                text.Append(indent).Append(Indent).Append(line);
        }
        return text.Append('\n').Append(indent).Append(end).ToString();
    }

    /// <summary>Mermaid source as an argument.</summary>
    public string Source(string text) {
        Flush();
        return CSharpText.Source(text, Margin() + Indent);
    }

    /// <summary>The whole program around the chain that starts with <paramref name="factory"/>.</summary>
    public string Finish(string factory) {
        Flush();
        while (_open.Count > 0)
            Close();
        StringBuilder program = Head();
        program.Append("var diagram = ").Append(factory).Append(_calls).Append(";\n\n");
        foreach (string remark in _remarks)
            program.Append(remark).Append('\n');
        return program.Append(CultureInfo.InvariantCulture, $"File.WriteAllText(\"diagram.svg\", diagram.{CSharpNames.ToSvg}());\n").ToString();
    }

    /// <summary>A program that draws Mermaid source, for the types without a builder.</summary>
    public string FinishSource(string source) {
        StringBuilder program = Head();
        program.Append("const string source = ").Append(CSharpText.Source(source, Indent, raw: true)).Append(";\n\n");
        return program.Append(CultureInfo.InvariantCulture, $"File.WriteAllText(\"diagram.svg\", {CSharpNames.Mermaid}.{CSharpNames.ToSvg}(source));\n").ToString();
    }

    private StringBuilder Head() {
        var program = new StringBuilder();
        foreach (string name in _usings)
            program.Append("using ").Append(name).Append(";\n");
        program.Append('\n');
        foreach (string comment in _comments)
            program.Append(comment).Append('\n');
        return program;
    }

    private void Flush() {
        if (_plain.Count == 0)
            return;
        Line().Append('.').Append(_plain.Count == 1 ? _one : _many).Append('(').AppendJoin(", ", _plain).Append(')');
        _plain.Clear();
    }

    private string Margin() => new(' ', Indent.Length * (_open.Count + 1));

    private StringBuilder Line() {
        foreach (string remark in _remarks)
            _calls.Append('\n').Append(Margin()).Append(remark);
        _remarks.Clear();
        return _calls.Append('\n').Append(Margin());
    }

    private bool Arguments(ReadOnlySpan<string?> arguments) {
        bool any = false;
        foreach (string? argument in arguments) {
            if (string.IsNullOrEmpty(argument))
                continue;
            _calls.Append(any ? ", " : "").Append(argument);
            any = true;
        }
        return any;
    }
}

/// <summary>Text as C# writes it.</summary>
internal static class CSharpText {
    /// <summary>A string on one line: raw where that reads better than escapes.</summary>
    public static string Literal(string text) {
        bool marks = false, odd = false;
        for (int i = 0; i < text.Length; i++) {
            marks |= text[i] is '"' or '\\';
            odd |= IsOdd(text, i);
        }
        if (!marks && !odd)
            return $"\"{text}\"";
        if (!odd && text[0] != '"' && text[^1] != '"') {
            string quotes = Quotes(text);
            return quotes + text + quotes;
        }
        return Escaped(text);
    }

    /// <summary>A variable's name from a literal of one to three words, such as <c>orderService</c>; null when it makes none.</summary>
    public static string? Variable(string? literal) {
        const int Longest = 20;
        if (literal is not ['"', .. var text, '"'] || text.Length is 0 or > Longest || !char.IsAsciiLetter(text[0]))
            return null;
        var name = new StringBuilder(text.Length);
        bool starts = false;
        foreach (char c in text) {
            if (c is ' ' or '-' or '_')
                starts = true;
            else if (char.IsAsciiLetterOrDigit(c)) {
                name.Append(name.Length == 0 ? char.ToLowerInvariant(c) : starts ? char.ToUpperInvariant(c) : c);
                starts = false;
            }
            else
                return null;
        }
        // HTTP becomes http, not hTTP.
        if (name.Length > 1 && text.AsSpan().IndexOfAnyInRange('a', 'z') < 0)
            return Free(text.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).ToLowerInvariant());
        return Free(name.ToString());

        static string? Free(string name) => Array.IndexOf(s_words, name) >= 0 ? null : name;
    }

    // What C# or the program around the chain has taken.
    private static readonly string[] s_words = [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while", "await", "var", "args", "diagram", "source",
    ];

    public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static string Color(int rgb) => string.Create(CultureInfo.InvariantCulture, $"0x{rgb:x6}");

    /// <summary>Mermaid source: over several lines as a raw string with <paramref name="indent"/>, else as <see cref="Literal"/>.</summary>
    public static string Source(string text, string indent, bool raw = false) {
        text = text.ReplaceLineEndings("\n").TrimEnd('\n');
        for (int i = 0; i < text.Length; i++) {
            if (text[i] != '\n' && text[i] != '\t' && IsOdd(text, i))
                return Escaped(text);
        }
        if (!raw && !text.Contains('\n', StringComparison.Ordinal))
            return Literal(text);
        string quotes = Quotes(text);
        var written = new StringBuilder(quotes);
        foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines()) {
            written.Append('\n');
            if (!line.IsEmpty)
                written.Append(indent).Append(line);
        }
        return written.Append('\n').Append(indent).Append(quotes).ToString();
    }

    /// <summary>Text for a comment: on one line, with nothing that changes how the line reads.</summary>
    public static string Visible(string text) {
        var shown = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
            shown.Append(IsOdd(text, i) ? ' ' : text[i]);
        return shown.ToString();
    }

    private static string Escaped(string text) {
        var written = new StringBuilder("\"", text.Length + 8);
        for (int i = 0; i < text.Length; i++) {
            _ = text[i] switch {
                '"' => written.Append("\\\""),
                '\\' => written.Append("\\\\"),
                '\n' => written.Append("\\n"),
                '\r' => written.Append("\\r"),
                '\t' => written.Append("\\t"),
                _ when IsOdd(text, i) => written.Append(CultureInfo.InvariantCulture, $"\\u{(int)text[i]:x4}"),
                _ => written.Append(text[i]),
            };
        }
        return written.Append('"').ToString();
    }

    /// <summary>Enough quotes that none in the text end it.</summary>
    private static string Quotes(string text) {
        int run = 0, longest = 2;
        foreach (char c in text) {
            run = c == '"' ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }
        return new('"', longest + 1);
    }

    /// <summary>A character that a line of C# cannot hold or a reader cannot see: a control, half a surrogate pair, a line end, a direction mark.</summary>
    private static bool IsOdd(string text, int at) => char.GetUnicodeCategory(text[at]) switch {
        UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned => true,
        UnicodeCategory.Format => text[at] != '\u200d', // it joins emoji
        UnicodeCategory.Surrogate => char.IsHighSurrogate(text[at])
            ? at + 1 == text.Length || !char.IsLowSurrogate(text[at + 1])
            : at == 0 || !char.IsHighSurrogate(text[at - 1]),
        _ => false,
    };
}
