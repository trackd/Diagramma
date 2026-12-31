
namespace Diagramma.Mermaid.Diagrams.ZenUml;

internal static class ZenUmlText {
    internal static string Identity(MermaidDocument document, SourceSpan name, SourceSpan instance, SourceSpan prefix = default) {
        if (instance.Start == 0)
            return Decorated(document, name, prefix, true);
        return string.Create(IdentityLength(document, name, instance) + (prefix.IsEmpty ? 0 : prefix.Length + 1),
            (document, name, instance, prefix), static (target, state) => {
                int written = 0;
                if (!state.prefix.IsEmpty) {
                    state.document.Text(state.prefix).CopyTo(target);
                    written = state.prefix.Length;
                    target[written++] = ' ';
                }
                written += CopyValue(state.document, state.instance, target[written..]);
                target[written++] = ':';
                CopyValue(state.document, state.name, target[written..]);
            });
    }

    internal static int IdentityLength(MermaidDocument document, SourceSpan name, SourceSpan instance) =>
        ValueLength(document, name) + (instance.Start == 0 ? 0 : ValueLength(document, instance) + 1);

    internal static uint IdentityHash(MermaidDocument document, SourceSpan name, SourceSpan instance) {
        var reader = new IdentityReader(document, name, instance);
        uint hash = 2166136261;
        while (reader.Next(out char value))
            hash = unchecked((hash ^ value) * 16777619);
        return hash;
    }

    internal static bool EqualIdentity(MermaidDocument document, SourceSpan name, SourceSpan instance, SourceSpan other, SourceSpan otherInstance) {
        var first = new IdentityReader(document, name, instance);
        var second = new IdentityReader(document, other, otherInstance);
        while (first.Next(out char value)) {
            if (!second.Next(out char otherValue) || value != otherValue)
                return false;
        }

        return !second.Next(out _);
    }

    // Enumerate a virtual instance:Type identity without copying either source slice.
    private ref struct IdentityReader {
        private readonly ReadOnlySpan<char> _first, _second;
        private readonly bool _decodeFirst, _decodeSecond, _composite;
        private int _at;
        private byte _phase;

        internal IdentityReader(MermaidDocument document, SourceSpan name, SourceSpan instance) {
            _composite = instance.Start > 0;
            SourceSpan first = _composite ? instance : name;
            _first = document.Text(first);
            _second = _composite ? document.Text(name) : default;
            _decodeFirst = ShouldDecodeValue(document, first);
            _decodeSecond = ShouldDecodeValue(document, name);
        }

        internal bool Next(out char value) {
            if (_phase == 0) {
                if (_at < _first.Length) {
                    value = _decodeFirst ? Read(_first, ref _at) : _first[_at++];
                    return true;
                }
                _phase = 1;
                _at = 0;
                if (_composite) {
                    value = ':';
                    return true;
                }
            }
            if (_at < _second.Length) {
                value = _decodeSecond ? Read(_second, ref _at) : _second[_at++];
                return true;
            }
            value = default;
            return false;
        }
    }

    internal static string Decorated(MermaidDocument document, SourceSpan value, SourceSpan prefix, bool space) {
        if (prefix.IsEmpty)
            return Decode(document, value);
        return string.Create(prefix.Length + (space ? 1 : 0) + ValueLength(document, value),
            (document, value, prefix, space), static (target, state) => {
                state.document.Text(state.prefix).CopyTo(target);
                int written = state.prefix.Length;
                if (state.space)
                    target[written++] = ' ';
                CopyValue(state.document, state.value, target[written..]);
            });
    }

    internal static string DecoratedLabel(MermaidDocument document, SourceSpan value) {
        SourceSpan prefix = ZenUmlShortcodes.Before(document, value);
        if (prefix.IsEmpty)
            return Label(document, value);
        return Decorated(document, value, prefix, true);
    }

    internal static int PrefixLength(MermaidDocument document, SourceSpan value, bool space = true) {
        SourceSpan prefix = ZenUmlShortcodes.Before(document, value);
        return prefix.IsEmpty ? 0 : prefix.Length + (space ? 1 : 0);
    }

    private static int CopyPrefix(MermaidDocument document, SourceSpan value, Span<char> target, bool space = true) {
        SourceSpan prefix = ZenUmlShortcodes.Before(document, value);
        if (prefix.IsEmpty)
            return 0;
        document.Text(prefix).CopyTo(target);
        if (space)
            target[prefix.Length] = ' ';
        return prefix.Length + (space ? 1 : 0);
    }

    internal static bool IsWrapper(ReadOnlySpan<char> annotation) =>
        annotation.Equals("startuml", StringComparison.OrdinalIgnoreCase) || annotation.Equals("enduml", StringComparison.OrdinalIgnoreCase)
        || annotation.Equals("startzenuml", StringComparison.OrdinalIgnoreCase) || annotation.Equals("endzenuml", StringComparison.OrdinalIgnoreCase);

    // Incomplete quoted tokens keep their literal payload during recovery.
    internal static bool ShouldDecodeValue(MermaidDocument document, SourceSpan span) =>
        span.Start == 0 || document.SourceText[span.Start - 1] != '"'
        || (span.End < document.SourceText.Length && document.SourceText[span.End] == '"');

    internal static int ValueLength(MermaidDocument document, SourceSpan span) =>
        ShouldDecodeValue(document, span) ? DecodedLength(document.Text(span)) : span.Length;

    internal static string Decode(MermaidDocument document, SourceSpan span) =>
        ShouldDecodeValue(document, span) ? Decode(document.Text(span)) : document.Text(span).ToString();

    private static int CopyValue(MermaidDocument document, SourceSpan span, Span<char> target) {
        ReadOnlySpan<char> text = document.Text(span);
        if (!ShouldDecodeValue(document, span)) {
            text.CopyTo(target);
            return text.Length;
        }
        int written = 0;
        for (int at = 0; at < text.Length;)
            target[written++] = Read(text, ref at);
        return written;
    }

    internal static int LabelLength(MermaidDocument document, SourceSpan span) {
        ReadOnlySpan<char> text = document.Text(span);
        return span.Start > 0 && document.SourceText[span.Start - 1] is '"' or '\''
            ? ValueLength(document, span) : text.Trim().Length;
    }

    internal static string Label(MermaidDocument document, SourceSpan span) {
        ReadOnlySpan<char> text = document.Text(span);
        return span.Start > 0 && document.SourceText[span.Start - 1] is '"' or '\''
            ? Decode(document, span) : text.Trim().ToString();
    }
    internal static string Decode(ReadOnlySpan<char> text) {
        int slash = text.IndexOfAny('\\', '"');
        if (slash < 0)
            return text.ToString();
        int length = slash;
        for (int at = slash; at < text.Length; length++)
            Read(text, ref at);
        return string.Create(length, text, static (target, source) => {
            int at = 0;
            for (int index = 0; index < target.Length; index++)
                target[index] = Read(source, ref at);
        });
    }

    internal static bool Equal(ReadOnlySpan<char> first, ReadOnlySpan<char> second, bool decodeFirst = true, bool decodeSecond = true) {
        if (decodeFirst != decodeSecond)
            return decodeFirst ? DecodedEqualsLiteral(first, second) : DecodedEqualsLiteral(second, first);
        if (!decodeFirst)
            return first.SequenceEqual(second);
        int a = 0, b = 0;
        while (a < first.Length && b < second.Length) {
            if (Read(first, ref a) != Read(second, ref b))
                return false;
        }

        return a == first.Length && b == second.Length;
    }

    private static bool DecodedEqualsLiteral(ReadOnlySpan<char> decoded, ReadOnlySpan<char> literal) {
        int first = 0, second = 0;
        while (first < decoded.Length && second < literal.Length) {
            if (Read(decoded, ref first) != literal[second++])
                return false;
        }

        return first == decoded.Length && second == literal.Length;
    }

    internal static uint IdentityHash(ReadOnlySpan<char> text, bool decode = true) {
        uint hash = 2166136261;
        if (!decode) {
            foreach (char value in text)
                hash = unchecked((hash ^ value) * 16777619);
            return hash;
        }
        for (int at = 0; at < text.Length;)
            hash = unchecked((hash ^ Read(text, ref at)) * 16777619);
        return hash;
    }

    /// <summary>A fragment's caption as `alt [ready]`, or `loop [while ready]` with the word written for the kind.</summary>
    internal static string GuardLabel(MermaidDocument document, string keyword, SourceSpan label, ReadOnlySpan<char> written = default) {
        if (label.IsEmpty)
            return keyword;
        ReadOnlySpan<char> text = document.Text(label);
        bool quoted = label.Start > 0 && document.SourceText[label.Start - 1] is '"' or '\'';
        int length = (quoted ? ValueLength(document, label) : text.Trim().Length) + PrefixLength(document, label);
        if (!written.IsEmpty)
            length += written.Length + 1;
        return string.Create(keyword.Length + length + 3, new GuardState(document, keyword, label, quoted, written), static (target, source) => {
            source.Keyword.AsSpan().CopyTo(target);
            int written = source.Keyword.Length;
            target[written++] = ' ';
            target[written++] = '[';
            if (!source.Written.IsEmpty) {
                source.Written.CopyTo(target[written..]);
                written += source.Written.Length;
                target[written++] = ' ';
            }
            written += CopyPrefix(source.Document, source.Label, target[written..]);
            ReadOnlySpan<char> text = source.Document.Text(source.Label);
            if (source.Quoted) {
                written += CopyValue(source.Document, source.Label, target[written..]);
            }
            else {
                text = text.Trim();
                text.CopyTo(target[written..]);
                written += text.Length;
            }
            target[written] = ']';
        });
    }

    private readonly ref struct GuardState(MermaidDocument document, string keyword, SourceSpan label, bool quoted, ReadOnlySpan<char> written) {
        internal readonly MermaidDocument Document = document;
        internal readonly string Keyword = keyword;
        internal readonly SourceSpan Label = label;
        internal readonly bool Quoted = quoted;
        internal readonly ReadOnlySpan<char> Written = written;
    }

    private const string CreationWord = "create";

    internal static long InvocationLength(MermaidDocument document, SourceSpan method, SourceSpan arguments, ZenUmlStatementKind kind, bool decodeMethod = true) =>
        kind == ZenUmlStatementKind.Create ? (document.Text(arguments).Trim() is { IsEmpty: false } text ? text : CreationWord).Length + 2
            : (long)(decodeMethod ? DecodedLength(document.Text(method)) : method.Length) + ArgumentsLength(document, arguments);

    /// <summary>Length of written arguments with their parentheses; a call without parentheses shows none.</summary>
    internal static int ArgumentsLength(MermaidDocument document, SourceSpan arguments) =>
        arguments.Start > 0 ? document.Text(arguments).Trim().Length + 2 : 0;

    /// <summary>The label of a call as `read(id)`, or of a creation as Mermaid writes it: `«id»`, or `«create»` without arguments.</summary>
    internal static string Invocation(MermaidDocument document, SourceSpan method, SourceSpan arguments, bool creation, int length) =>
        string.Create(length, (document, method, arguments, creation), static (target, source) => {
            if (source.creation) {
                ReadOnlySpan<char> text = source.document.Text(source.arguments).Trim();
                target[0] = '«';
                (text.IsEmpty ? CreationWord : text).CopyTo(target[1..]);
                target[^1] = '»';
                return;
            }
            int written = CopyPrefix(source.document, source.method, target, false);
            written += CopyValue(source.document, source.method, target[written..]);
            CopyArguments(source.document, source.arguments, target[written..]);
        });

    /// <summary>Length of a call chain's name: every call, with the arguments of all but the last.</summary>
    internal static long ChainLength(MermaidDocument document, int start, int count) {
        PooledBuffer<ZenUmlCallPartData> parts = document.Table<ZenUmlCallPartData>().Items;
        long length = count - 1;
        for (int index = start; index < start + count; index++) {
            length += PrefixLength(document, parts[index].Name, false) + ValueLength(document, parts[index].Name);
            if (index < start + count - 1)
                length += ArgumentsLength(document, parts[index].Arguments);
        }
        return length;
    }

    private static int CopyChain(MermaidDocument document, int start, int count, Span<char> target) {
        PooledBuffer<ZenUmlCallPartData> parts = document.Table<ZenUmlCallPartData>().Items;
        int written = 0;
        for (int index = start; index < start + count; index++) {
            written += CopyPrefix(document, parts[index].Name, target[written..], false);
            written += CopyValue(document, parts[index].Name, target[written..]);
            if (index == start + count - 1)
                break;
            written += CopyArguments(document, parts[index].Arguments, target[written..]);
            target[written++] = '.';
        }
        return written;
    }

    private static int CopyArguments(MermaidDocument document, SourceSpan arguments, Span<char> target) {
        if (arguments.Start <= 0)
            return 0;
        ReadOnlySpan<char> text = document.Text(arguments).Trim();
        target[0] = '(';
        text.CopyTo(target[1..]);
        target[text.Length + 1] = ')';
        return text.Length + 2;
    }

    internal static string Chain(MermaidDocument document, int start, int count) =>
        string.Create(checked((int)ChainLength(document, start, count)), (document, start, count),
            static (target, source) => CopyChain(source.document, source.start, source.count, target));

    internal static string ChainInvocation(MermaidDocument document, int start, int count, SourceSpan arguments, int length) =>
        string.Create(length, (document, start, count, arguments), static (target, source) => {
            int written = CopyChain(source.document, source.start, source.count, target);
            CopyArguments(source.document, source.arguments, target[written..]);
        });

    internal static long AssignmentLength(MermaidDocument document, SourceSpan type, SourceSpan assignee) =>
        (long)ValueLength(document, type) + ValueLength(document, assignee) + (type.IsEmpty ? 0 : 1);

    /// <summary>An assigned name with its type, as `result:Record`.</summary>
    internal static string Assignment(MermaidDocument document, SourceSpan type, SourceSpan assignee, int length) {
        ReadOnlySpan<char> prefix = document.Text(type);
        if (prefix.IsEmpty)
            return Decode(document, assignee);
        return string.Create(length, (document, type, assignee), static (target, source) => {
            int written = CopyValue(source.document, source.assignee, target);
            target[written++] = ':';
            CopyValue(source.document, source.type, target[written..]);
        });
    }

    internal static string GroupLabel(MermaidDocument document, int start, int count) {
        if (count == 0)
            return string.Empty;
        PooledBuffer<ZenUmlGroupLabelData> items = document.Table<ZenUmlGroupLabelData>().Items;
        if (count == 1)
            return Decorated(document, items[start].Value, ZenUmlShortcodes.Before(document, items[start].Value), true);
        int length = GroupLabelLength(document, start, count);
        return string.Create(length, (document, start, count), static (target, source) => {
            PooledBuffer<ZenUmlGroupLabelData> items = source.document.Table<ZenUmlGroupLabelData>().Items;
            int written = 0;
            for (int index = source.start; index < source.start + source.count; index++) {
                if (index > source.start)
                    target[written++] = ' ';
                written += CopyPrefix(source.document, items[index].Value, target[written..]);
                written += CopyValue(source.document, items[index].Value, target[written..]);
            }
        });
    }

    internal static int GroupLabelLength(MermaidDocument document, int start, int count) {
        if (count == 0)
            return 0;
        PooledBuffer<ZenUmlGroupLabelData> items = document.Table<ZenUmlGroupLabelData>().Items;
        int length = count - 1;
        for (int index = start; index < start + count; index++)
            length += ValueLength(document, items[index].Value) + PrefixLength(document, items[index].Value);
        return length;
    }

    private static int DecodedLength(ReadOnlySpan<char> text) {
        int first = text.IndexOfAny('\\', '"');
        if (first < 0)
            return text.Length;
        int length = first;
        for (int at = first; at < text.Length; length++)
            Read(text, ref at);
        return length;
    }

    private static char Read(ReadOnlySpan<char> text, ref int at) {
        char value = text[at++];
        if (value == '"' && at < text.Length && text[at] == '"') {
            at++;
            return value;
        }
        if (value != '\\' || at == text.Length)
            return value;
        return text[at++] switch { 'n' => '\n', 'r' => '\r', 't' => '\t', char c => c };
    }

    internal static int CommentLength(ReadOnlySpan<char> text) {
        int length = 0;
        int at = 0;
        bool first = true;
        while (NextCommentLine(text, ref at, out ReadOnlySpan<char> line)) {
            if (!first)
                length++;
            length += line.Length;
            first = false;
        }
        return length;
    }

    internal static string Comment(ReadOnlySpan<char> text) =>
        string.Create(CommentLength(text), text, static (target, source) => CopyComment(source, target));

    internal static string Comment(MermaidDocument document, SourceSpan first, SourceSpan second) {
        if (second.IsEmpty)
            return Comment(document.Text(first));
        int length = CommentLength(document.Text(first)) + 1 + CommentLength(document.Text(second));
        return string.Create(length, (document, first, second), static (target, source) => {
            int written = CopyComment(source.document.Text(source.first), target);
            target[written++] = '\n';
            CopyComment(source.document.Text(source.second), target[written..]);
        });
    }

    private static int CopyComment(ReadOnlySpan<char> source, Span<char> target) {
        int written = 0, at = 0;
        bool first = true;
        while (NextCommentLine(source, ref at, out ReadOnlySpan<char> line)) {
            if (!first)
                target[written++] = '\n';
            line.CopyTo(target[written..]);
            written += line.Length;
            first = false;
        }
        return written;
    }

    private static bool NextCommentLine(ReadOnlySpan<char> source, ref int at, out ReadOnlySpan<char> line) {
        while (at < source.Length) {
            if (char.IsWhiteSpace(source[at]) || source[at] is ';' or '\uFEFF') {
                at++;
                continue;
            }
            if (source[at..].StartsWith("/*", StringComparison.Ordinal)) {
                int close = source[(at + 2)..].IndexOf("*/", StringComparison.Ordinal);
                at = close < 0 ? source.Length : at + close + 4;
                continue;
            }
            if (source[at] == '@') {
                int wrapperEnd = at + 1;
                while (wrapperEnd < source.Length && (char.IsAsciiLetterOrDigit(source[wrapperEnd]) || source[wrapperEnd] is '_' or '-'))
                    wrapperEnd++;
                if (IsWrapper(source[(at + 1)..wrapperEnd])) {
                    at = wrapperEnd;
                    continue;
                }
            }
            int start = at;
            int next = source[at..].IndexOfAny('\r', '\n');
            int end = next < 0 ? source.Length : at + next;
            at = next < 0 ? source.Length : end + 1;
            line = source[start..end];
            if (line.StartsWith("//", StringComparison.Ordinal)) {
                line = line[2..];
                if (line.StartsWith(' '))
                    line = line[1..];
                return true;
            }
        }
        line = default;
        return false;
    }
}
