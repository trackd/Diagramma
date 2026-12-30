using System.Globalization;
using System.Text;

namespace Diagramma.Editor.CSharp;

/// <summary>Collects the text of a C# program: one chain of calls, each on its line, and what the page should tell about it.</summary>
internal sealed class CSharpCode {
    private const string Indent = "    ", Diagram = "diagram";
    private const int Long = 12; // lines of a lambda, from which on a variable reads better
    private readonly StringBuilder _calls = new();
    private readonly SortedSet<string> _usings = new(StringComparer.Ordinal);
    private readonly List<string> _comments = [], _plain = [], _remarks = [];
    private readonly Stack<(int At, string Name)> _open = new();
    private readonly HashSet<string> _parameters = new(StringComparer.Ordinal) { Diagram }, _variables = new(StringComparer.Ordinal) { Diagram };
    private readonly StringBuilder _statements = new(), _values = new();
    private (int Line, int Head, int Arguments, int Parameter) _part; // where these of the lambda in the diagram itself begin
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

    /// <summary>Gives a value a variable above the diagram, and returns its name.</summary>
    /// <param name="name">What it is called, if that is a name in C# and free.</param>
    /// <param name="other">What it is called if not.</param>
    /// <param name="value">The value.</param>
    public string Value(string name, string other, string value) {
        name = CSharpText.Variable($"\"{name}\"") ?? other;
        name = Free(name, taken => _variables.Contains(taken) || _parameters.Contains(taken), 2);
        _variables.Add(name);
        _parameters.Add(name);
        _values.Append("var ").Append(name).Append(" = ").Append(value).Append(";\n");
        return name;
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
        _plain.Add(name);
    }

    /// <summary>Takes back the names of the last <see cref="Plain(string, string, string)"/> calls.</summary>
    public List<string> TakePlain() {
        List<string> names = [.. _plain];
        _plain.Clear();
        return names;
    }

    /// <summary>Gives back some of what <see cref="TakePlain"/> took.</summary>
    public void Plain(List<string> names) => _plain.AddRange(names);

    /// <summary>A call whose last argument is a lambda with a chain of its own. Its parameter is called as the first argument says, or else <paramref name="parameter"/>.</summary>
    public void Open(string name, string parameter, params ReadOnlySpan<string?> arguments) =>
        OpenAs(name, arguments.Length > 0 && CSharpText.Variable(arguments[0]) is { } own && !IsTaken(own) ? own : parameter, arguments);

    /// <summary>Opens a call whose last argument is a lambda with a parameter of this name.</summary>
    public void OpenAs(string name, string parameter, params ReadOnlySpan<string?> arguments) {
        Flush();
        int line = _calls.Length;
        Line().Append('.');
        int head = _calls.Length;
        _calls.Append(name).Append('(');
        int inner = _calls.Length;
        if (Arguments(arguments))
            _calls.Append(", ");
        if (Depth == 0)
            _part = (line, head, inner, _calls.Length);
        if (IsTaken(parameter))
            parameter = Free(parameter, IsTaken, Depth + 1);
        if (Depth > 0)
            _parameters.Add(parameter);
        _calls.Append(parameter).Append(" => ").Append(parameter);
        _open.Push((_calls.Length, parameter));
    }

    private bool IsTaken(string name) {
        foreach ((_, string open) in _open) {
            if (open == name)
                return true;
        }
        return _variables.Contains(name);
    }

    private static string Free(string name, Predicate<string> isTaken, int number) {
        string free = name;
        for (; isTaken(free); number++)
            free = name + number.ToString(CultureInfo.InvariantCulture);
        return free;
    }

    /// <summary>Ends the lambda; an argument can stand behind it.</summary>
    /// <param name="argument">The argument.</param>
    /// <param name="parameterName">Its name, if a call without the lambda needs that.</param>
    /// <param name="lambdaName">The name of the lambda's own argument, if one before it is left out.</param>
    public void Close(string argument = "", string parameterName = "", string lambdaName = "") {
        Flush();
        (int at, string parameter) = _open.Pop();
        if (_open.Count == 0) {
            if (CSharpNames.Containers.Contains(_calls.ToString(_part.Head, _part.Arguments - _part.Head - 1)) && IsLong(at)) {
                Variable(at, parameter, argument.Length > 0 && parameterName.Length > 0 ? $"{parameterName}: {argument}" : argument);
                return;
            }
            _parameters.Add(parameter);
        }
        if (at == _calls.Length) {
            // Nothing stands in it, and a parameter alone is no statement.
            while (_calls[^1] != '>')
                _calls.Length--;
            _calls.Append(" { }");
        }
        if (lambdaName.Length > 0)
            _calls.Insert(at - (2 * parameter.Length) - " => ".Length, $"{lambdaName}: ");
        if (argument.Length > 0)
            _calls.Append(", ").Append(argument);
        _calls.Append(')');
    }

    private bool IsLong(int from) {
        int lines = 0;
        for (int at = from; at < _calls.Length; at++) {
            if (_calls[at] == '\n' && ++lines > Long)
                return true;
        }
        return false;
    }

    /// <summary>Ends the statement before the lambda, and makes one of the lambda: <c>var back = diagram.InSubgraph("back")…</c></summary>
    private void Variable(int at, string name, string argument) {
        string head = _calls.ToString(_part.Head, _part.Parameter - _part.Head), calls = _calls.ToString(at, _calls.Length - at);
        string above = _calls.ToString(_part.Line, _part.Head - _part.Line - 1); // comments, each on its line
        _calls.Length = _part.Line;
        EndStatement();
        name = Free(name, _parameters.Contains, 2);
        _variables.Add(name);
        _parameters.Add(name);
        if (head.EndsWith(", ", StringComparison.Ordinal))
            head = head[..^2];
        _statements.Append('\n').Append(above.TrimEnd(' ').Replace("\n" + Indent, "\n", StringComparison.Ordinal).TrimStart('\n'));
        _statements.Append("var ").Append(name).Append(" = ").Append(Diagram).Append(".In").Append(head);
        if (argument.Length > 0)
            _statements.Append(head.EndsWith('(') ? "" : ", ").Append(argument);
        _statements.Append(')').Append(calls.Replace("\n" + Indent, "\n", StringComparison.Ordinal)).Append(";\n");
    }

    /// <summary>Ends the chain of the diagram itself, if it has calls. The first is the declaration, which <see cref="Finish"/> begins.</summary>
    private void EndStatement() {
        if (_statements.Length == 0)
            _statements.Append(_calls).Append(";\n");
        else if (_calls.Length > 0) {
            int first = _calls.ToString().IndexOf("\n" + Indent + ".", StringComparison.Ordinal);
            string above = _calls.ToString(0, first).Replace("\n" + Indent, "\n", StringComparison.Ordinal), calls = _calls.ToString(first, _calls.Length - first);
            _statements.Append(above).Append('\n').Append(Diagram).Append(calls.IndexOf('\n', 1) < 0 ? calls.TrimStart() : calls).Append(";\n");
        }
        _calls.Clear();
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
        EndStatement();
        StringBuilder program = Head();
        program.Append(_values).Append(CultureInfo.InvariantCulture, $"var {Diagram} = ").Append(factory).Append(_statements).Append('\n');
        foreach (string remark in _remarks)
            program.Append(remark).Append('\n');
        return program.Append(CultureInfo.InvariantCulture, $"File.WriteAllText(\"diagram.svg\", {Diagram}.{CSharpNames.ToSvg}());\n").ToString();
    }

    /// <summary>A program that draws Mermaid source, for the types without a builder.</summary>
    public string FinishSource(string source) {
        StringBuilder program = Head();
        program.Append("const string source = ").Append(CSharpText.Source(source, Indent, raw: true)).Append(";\n\n");
        return program.Append(CultureInfo.InvariantCulture, $"File.WriteAllText(\"diagram.svg\", {CSharpNames.Mermaid}.{CSharpNames.ToSvg}(source));\n").ToString();
    }

    /// <summary>What makes the program a file that <c>dotnet run</c> takes as it is: its framework and package, and how to run it.</summary>
    private StringBuilder Head() {
        var program = new StringBuilder("#:property TargetFramework=net10.0\n#:package Diagramma@" + DiagrammaPackage.Version + "\n\n");
        foreach (string name in _usings)
            program.Append("using ").Append(name).Append(";\n");
        program.Append("\n// Save as a .cs file and run with dotnet run --file <file.cs>.\n");
        foreach (string comment in _comments)
            program.Append(comment).Append('\n');
        return program;
    }

    private void Flush() {
        if (_plain.Count == 0)
            return;
        Line().Append('.').Append(_plain.Count == 1 ? _one : _many).Append('(').AppendJoin(", ", _plain.ConvertAll(CSharpText.Literal)).Append(')');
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
