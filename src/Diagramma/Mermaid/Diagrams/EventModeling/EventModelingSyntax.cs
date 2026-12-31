using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>The kind of an event modeling frame.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum EventModelingKind : byte {
    /// <summary>User interface.</summary>
    Ui,
    /// <summary>Automation processor.</summary>
    Processor,
    /// <summary>Command.</summary>
    Command,
    /// <summary>Read model.</summary>
    ReadModel,
    /// <summary>Event.</summary>
    Event,
}

internal struct EventModelingFrameData {
    public SourceSpan Id, Name, DataRef, KindKeyword;
    public EventModelingKind Kind;
    public bool Reset, HasDataRef;
}

internal struct EventModelingNameData {
    public SourceSpan Name;
}

internal struct EventModelingDataData {
    public SourceSpan Text, Type;
    public ReadOnlyMemory<char>? PreprocessedText;
    public string? NormalizedValue;
    public bool HasType;
}

/// <summary>A given/when/then step's role.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum EventModelingPhase : byte {
    /// <summary>A precondition.</summary>
    Given,
    /// <summary>An action.</summary>
    When,
    /// <summary>An expected outcome.</summary>
    Then,
}

internal struct EventModelingStepData {
    public SourceSpan Name, KindKeyword;
    public EventModelingKind Kind;
    public EventModelingPhase Phase;
}

/// <summary>An <c>eventmodeling</c> diagram.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingDiagram : ISyntaxNode<EventModelingDiagram> {
    internal EventModelingDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The frames in source order.</summary>
    public SyntaxChildren<EventModelingFrame> Frames => Node.Children<EventModelingFrame>();
    /// <summary>The declared entities.</summary>
    public SyntaxChildren<EventModelingEntity> Entities => Node.Children<EventModelingEntity>();
    /// <summary>The named data blocks.</summary>
    public SyntaxChildren<EventModelingDataBlock> DataBlocks => Node.Children<EventModelingDataBlock>();
    /// <summary>Notes on frames.</summary>
    public SyntaxChildren<EventModelingNote> Notes => Node.Children<EventModelingNote>();
    /// <summary>Given/when/then scenarios.</summary>
    public SyntaxChildren<EventModelingScenario> Scenarios => Node.Children<EventModelingScenario>();
    static bool ISyntaxNode<EventModelingDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingDiagram;
    static EventModelingDiagram ISyntaxNode<EventModelingDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A timeframe or reset frame.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingFrame : ISyntaxNode<EventModelingFrame> {
    internal EventModelingFrame(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EventModelingFrameData Data => ref Node.Data<EventModelingFrameData>();
    /// <summary>The frame identifier's source range.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The frame identifier.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>The frame identifier after directive preprocessing.</summary>
    public string GetIdText() => EventModelingPreprocessor.RemoveDirectives(Id);
    /// <summary>The qualified frame name's source range.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The qualified frame name as written, including any intervening trivia.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The qualified frame name without intervening whitespace or trivia.</summary>
    public string GetNameText() => EventModelingParser.NormalizeName(Name);
    /// <summary>The semantic frame kind.</summary>
    public EventModelingKind Kind => Data.Kind;
    /// <summary>The frame kind keyword's source range.</summary>
    public SourceSpan KindKeywordSpan => Data.KindKeyword;
    /// <summary>The frame kind keyword as written.</summary>
    public ReadOnlySpan<char> KindKeyword => Node.Document.Text(KindKeywordSpan);
    /// <summary>The frame kind keyword after directive preprocessing.</summary>
    public string GetKindKeywordText() => EventModelingPreprocessor.RemoveDirectives(KindKeyword);
    /// <summary>Whether this is a reset frame.</summary>
    public bool IsReset => Data.Reset;
    /// <summary>Explicit source frame references.</summary>
    public SyntaxChildren<EventModelingSource> Sources => Node.Children<EventModelingSource>();
    /// <summary>Whether the frame names a data block.</summary>
    public bool HasDataReference => Data.HasDataRef;
    /// <summary>The source range of the referenced data block name.</summary>
    public SourceSpan DataReferenceSpan => Data.DataRef;
    /// <summary>The referenced data block name, or an empty span.</summary>
    public ReadOnlySpan<char> DataReference => Node.Document.Text(Data.DataRef);
    /// <summary>The referenced data name after directive preprocessing.</summary>
    public string GetDataReferenceText() => EventModelingPreprocessor.RemoveDirectives(DataReference);
    /// <summary>Inline data, if present.</summary>
    public SyntaxChildren<EventModelingData> InlineData => Node.Children<EventModelingData>();
    static bool ISyntaxNode<EventModelingFrame>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingFrame;
    static EventModelingFrame ISyntaxNode<EventModelingFrame>.Create(SyntaxNode node) => new(node);
}

/// <summary>An explicit <c>-&gt;&gt; id</c> source frame reference.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingSource : ISyntaxNode<EventModelingSource> {
    internal EventModelingSource(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The source frame identifier's range.</summary>
    public SourceSpan IdSpan => Node.Data<EventModelingNameData>().Name;
    /// <summary>The source frame identifier.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>The source identifier after directive preprocessing.</summary>
    public string GetIdText() => EventModelingPreprocessor.RemoveDirectives(Id);
    static bool ISyntaxNode<EventModelingSource>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingSource;
    static EventModelingSource ISyntaxNode<EventModelingSource>.Create(SyntaxNode node) => new(node);
}

/// <summary>An entity declaration.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingEntity : ISyntaxNode<EventModelingEntity> {
    internal EventModelingEntity(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The entity name's range.</summary>
    public SourceSpan NameSpan => Node.Data<EventModelingNameData>().Name;
    /// <summary>The qualified entity name as written, including any intervening trivia.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The qualified entity name without intervening whitespace or trivia.</summary>
    public string GetNameText() => EventModelingParser.NormalizeName(Name);
    static bool ISyntaxNode<EventModelingEntity>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingEntity;
    static EventModelingEntity ISyntaxNode<EventModelingEntity>.Create(SyntaxNode node) => new(node);
}

/// <summary>Data between braces or quotes, optionally marked with a backtick-delimited type.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingData : ISyntaxNode<EventModelingData> {
    internal EventModelingData(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EventModelingDataData Data => ref Node.Data<EventModelingDataData>();
    /// <summary>The source range of the data content, without delimiters.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The raw content, without delimiters.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>Data content with Mermaid entity codes decoded, tabs expanded and common indentation removed.</summary>
    public string GetValueText() {
        ref EventModelingDataData data = ref Data;
        if (data.NormalizedValue is { } value)
            return value;
        ReadOnlySpan<char> text = data.PreprocessedText is { } prepared ? prepared.Span : Node.Document.Text(data.Text);
        if (data.PreprocessedText is null && text.Contains("%%{", StringComparison.Ordinal)) {
            var withoutDirectives = TextBufferWriter.Rent();
            try {
                EventModelingPreprocessor.RemoveDirectives(text, withoutDirectives);
                return data.NormalizedValue = Normalize(withoutDirectives.WrittenSpan);
            }
            finally {
                TextBufferWriter.Return(withoutDirectives);
            }
        }
        return data.NormalizedValue = Normalize(text);
    }
    /// <summary>Whether a data type was written.</summary>
    public bool HasType => Data.HasType;
    /// <summary>The data type's source range.</summary>
    public SourceSpan TypeSpan => Data.Type;
    /// <summary>The data type as written, or an empty span.</summary>
    public ReadOnlySpan<char> Type => Node.Document.Text(Data.Type);
    /// <summary>The data type after directive preprocessing.</summary>
    public string GetTypeText() => EventModelingPreprocessor.RemoveDirectives(Type);
    static bool ISyntaxNode<EventModelingData>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingData;
    static EventModelingData ISyntaxNode<EventModelingData>.Create(SyntaxNode node) => new(node);

    private static string Normalize(ReadOnlySpan<char> value) {
        var expanded = TextBufferWriter.Rent();
        try {
            DecodeAndExpandTabs(value, expanded);
            ReadOnlySpan<char> text = expanded.WrittenSpan;
            int first = -1, last = -1;
            for (int start = 0; start <= text.Length;) {
                int relativeEnd = text[start..].IndexOf('\n');
                int end = relativeEnd < 0 ? text.Length : start + relativeEnd;
                if (!JavaScriptWhitespace.TrimStart(text[start..end]).IsEmpty) {
                    if (first < 0)
                        first = start;
                    last = end;
                }
                if (relativeEnd < 0)
                    break;
                start = end + 1;
            }
            if (first < 0)
                return string.Empty;

            int indent = int.MaxValue;
            for (int start = first; start <= last;) {
                int relativeEnd = text[start..last].IndexOf('\n');
                int end = relativeEnd < 0 ? last : start + relativeEnd;
                ReadOnlySpan<char> line = text[start..end];
                ReadOnlySpan<char> trimmed = JavaScriptWhitespace.TrimStart(line);
                if (!trimmed.IsEmpty)
                    indent = Math.Min(indent, line.Length - trimmed.Length);
                if (relativeEnd < 0)
                    break;
                start = end + 1;
            }

            int length = 0;
            for (int start = first; start <= last;) {
                int relativeEnd = text[start..last].IndexOf('\n');
                int end = relativeEnd < 0 ? last : start + relativeEnd;
                ReadOnlySpan<char> line = text[start..end];
                length += JavaScriptWhitespace.TrimEnd(line[Math.Min(indent, line.Length)..]).Length;
                if (relativeEnd < 0)
                    break;
                length++;
                start = end + 1;
            }
            (ReadOnlyMemory<char> WrittenMemory, int first, int last, int indent) state = (expanded.WrittenMemory, first, last, indent);
            return string.Create(length, state, static (destination, state) => {
                ReadOnlySpan<char> text = state.WrittenMemory.Span;
                int written = 0;
                for (int start = state.first; start <= state.last;) {
                    int relativeEnd = text[start..state.last].IndexOf('\n');
                    int end = relativeEnd < 0 ? state.last : start + relativeEnd;
                    ReadOnlySpan<char> line = text[start..end];
                    ReadOnlySpan<char> trimmed = JavaScriptWhitespace.TrimEnd(line[Math.Min(state.indent, line.Length)..]);
                    trimmed.CopyTo(destination[written..]);
                    written += trimmed.Length;
                    if (relativeEnd < 0)
                        break;
                    destination[written++] = '\n';
                    start = end + 1;
                }
            });
        }
        finally {
            TextBufferWriter.Return(expanded);
        }
    }

    private static void DecodeAndExpandTabs(ReadOnlySpan<char> text, TextBufferWriter output) {
        int column = 0;
        Span<char> encoded = stackalloc char[2];
        for (int i = 0; i < text.Length; i++) {
            if (text[i] == '\r') {
                WriteExpanded('\n', output, ref column);
                if (i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                continue;
            }
            if (text[i] != '#') {
                WriteExpanded(text[i], output, ref column);
                continue;
            }
            int end = i + 1;
            while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
                end++;
            if (end == i + 1 || end >= text.Length || text[end] != ';') {
                WriteExpanded('#', output, ref column);
                continue;
            }
            ReadOnlySpan<char> name = text.Slice(i + 1, end - i - 1);
            bool numeric = true;
            foreach (char character in name)
                numeric &= char.IsAsciiDigit(character);
            if (numeric) {
                if (name.Length > 7) {
                    WriteExpanded("&#", output, ref column);
                    WriteExpanded(name, output, ref column);
                    WriteExpanded(';', output, ref column);
                }
                else {
                    int code = int.Parse(name, NumberStyles.None, CultureInfo.InvariantCulture);
                    if (code <= 0 || !Rune.TryCreate(code, out Rune rune))
                        rune = Rune.ReplacementChar;
                    WriteExpanded(encoded[..rune.EncodeToUtf16(encoded)], output, ref column);
                }
            }
            else if (Entity(name) is { } decoded) {
                WriteExpanded(decoded, output, ref column);
            }
            else {
                WriteExpanded(text.Slice(i, end - i + 1), output, ref column);
            }

            i = end;
        }
    }

    private static void WriteExpanded(char value, TextBufferWriter output, ref int column) {
        if (value == '\n') {
            output.Write(value);
            column = 0;
        }
        else if (value == '\t') {
            int spaces = 4 - (column % 4);
            for (int i = 0; i < spaces; i++)
                output.Write(' ');
            column += spaces;
        }
        else {
            output.Write(value);
            column++;
        }
    }

    private static void WriteExpanded(ReadOnlySpan<char> value, TextBufferWriter output, ref int column) {
        foreach (char character in value)
            WriteExpanded(character, output, ref column);
    }

    internal static string NormalizeTagQuotes(ReadOnlySpan<char> text) {
        TextBufferWriter? changed = null;
        int copied = 0;
        int at = 0;
        while (at < text.Length) {
            int relativeAt = text[at..].IndexOf('<');
            if (relativeAt < 0)
                break;
            at += relativeAt;
            if (at + 1 == text.Length || !(char.IsAsciiLetterOrDigit(text[at + 1]) || text[at + 1] == '_')) {
                at++;
                continue;
            }
            int relativeEnd = text[(at + 1)..].IndexOf('>');
            int end = relativeEnd < 0 ? -1 : at + 1 + relativeEnd;
            if (end < 0)
                break;
            for (int i = at + 1; i + 1 < end; i++) {
                if (text[i] != '=' || text[i + 1] != '"')
                    continue;
                int relativeClose = text.Slice(i + 2, end - i - 2).IndexOf('"');
                if (relativeClose < 0)
                    break;
                int close = i + 2 + relativeClose;
                changed ??= TextBufferWriter.Rent();
                changed.Write(text.Slice(copied, i + 1 - copied));
                changed.Write('\'');
                changed.Write(text.Slice(i + 2, close - i - 2));
                changed.Write('\'');
                copied = close + 1;
                i = close;
            }
            at = end + 1;
        }
        if (changed is null)
            return text.ToString();
        try {
            changed.Write(text[copied..]);
            return changed.ToString();
        }
        finally {
            TextBufferWriter.Return(changed);
        }
    }

    internal static string DecodeEntities(ReadOnlySpan<char> text) {
        if (text.IndexOf('#') < 0)
            return text.ToString();
        var result = TextBufferWriter.Rent();
        Span<char> encoded = stackalloc char[2];
        try {
            for (int i = 0; i < text.Length; i++) {
                if (text[i] != '#') {
                    result.Write(text[i]);
                    continue;
                }
                int end = i + 1;
                while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
                    end++;
                if (end == i + 1 || end >= text.Length || text[end] != ';') {
                    result.Write('#');
                    continue;
                }
                ReadOnlySpan<char> name = text.Slice(i + 1, end - i - 1);
                bool numeric = true;
                foreach (char c in name)
                    numeric &= char.IsAsciiDigit(c);
                if (numeric) {
                    if (name.Length > 7) {
                        result.Write("&#");
                        result.Write(name);
                        result.Write(';');
                    }
                    else {
                        int code = int.Parse(name, NumberStyles.None, CultureInfo.InvariantCulture);
                        if (code <= 0 || !Rune.TryCreate(code, out Rune rune))
                            rune = Rune.ReplacementChar;
                        result.Write(encoded[..rune.EncodeToUtf16(encoded)]);
                    }
                }
                else if (Entity(name) is char decoded) {
                    result.Write(decoded);
                }
                else {
                    result.Write(text.Slice(i, end - i + 1));
                }

                i = end;
            }
            return result.ToString();
        }
        finally {
            TextBufferWriter.Return(result);
        }
    }

    private static char? Entity(ReadOnlySpan<char> name) => name switch {
        "check" => '\u2713',
        "colon" => ':',
        "semi" => ';',
        "vert" or "verbar" => '|',
        "lpar" => '(',
        "rpar" => ')',
        "lsqb" => '[',
        "rsqb" => ']',
        "lcub" => '{',
        "rcub" => '}',
        "num" => '#',
        "excl" => '!',
        "quest" => '?',
        "commat" => '@',
        "equals" => '=',
        "plus" => '+',
        "comma" => ',',
        "period" => '.',
        "sol" => '/',
        "bsol" => '\\',
        "grave" => '`',
        "lowbar" => '_',
        "percnt" => '%',
        "dollar" => '$',
        "ast" => '*',
        "amp" => '&',
        "lt" => '<',
        "gt" => '>',
        "quot" => '"',
        "apos" => '\'',
        "nbsp" => '\u00a0',
        "shy" => '\u00ad',
        "copy" => '\u00a9',
        "reg" => '\u00ae',
        "trade" => '\u2122',
        "deg" => '\u00b0',
        "plusmn" => '\u00b1',
        "times" => '\u00d7',
        "divide" => '\u00f7',
        "middot" => '\u00b7',
        "bull" => '\u2022',
        "hellip" => '\u2026',
        "ndash" => '\u2013',
        "mdash" => '\u2014',
        "lsquo" => '\u2018',
        "rsquo" => '\u2019',
        "ldquo" => '\u201c',
        "rdquo" => '\u201d',
        "laquo" => '\u00ab',
        "raquo" => '\u00bb',
        "sect" => '\u00a7',
        "para" => '\u00b6',
        "euro" => '\u20ac',
        "pound" => '\u00a3',
        "yen" => '\u00a5',
        "cent" => '\u00a2',
        "larr" => '\u2190',
        "rarr" => '\u2192',
        "uarr" => '\u2191',
        "darr" => '\u2193',
        "harr" => '\u2194',
        "rArr" => '\u21d2',
        "lArr" => '\u21d0',
        "hArr" => '\u21d4',
        "ne" => '\u2260',
        "le" => '\u2264',
        "ge" => '\u2265',
        "infin" => '\u221e',
        "hearts" => '\u2665',
        _ => null,
    };
}

/// <summary>A named <c>data</c> block.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingDataBlock : ISyntaxNode<EventModelingDataBlock> {
    internal EventModelingDataBlock(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The block name's source range.</summary>
    public SourceSpan NameSpan => Node.Data<EventModelingNameData>().Name;
    /// <summary>The block name.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The data name after directive preprocessing.</summary>
    public string GetNameText() => EventModelingPreprocessor.RemoveDirectives(Name);
    /// <summary>The block's data.</summary>
    public SyntaxChildren<EventModelingData> Data => Node.Children<EventModelingData>();
    static bool ISyntaxNode<EventModelingDataBlock>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingDataBlock;
    static EventModelingDataBlock ISyntaxNode<EventModelingDataBlock>.Create(SyntaxNode node) => new(node);
}

/// <summary>A note associated with a frame.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingNote : ISyntaxNode<EventModelingNote> {
    internal EventModelingNote(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The frame identifier's source range.</summary>
    public SourceSpan FrameSpan => Node.Data<EventModelingNameData>().Name;
    /// <summary>The frame identifier.</summary>
    public ReadOnlySpan<char> Frame => Node.Document.Text(FrameSpan);
    /// <summary>The frame identifier after directive preprocessing.</summary>
    public string GetFrameText() => EventModelingPreprocessor.RemoveDirectives(Frame);
    /// <summary>The note's data.</summary>
    public SyntaxChildren<EventModelingData> Data => Node.Children<EventModelingData>();
    static bool ISyntaxNode<EventModelingNote>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingNote;
    static EventModelingNote ISyntaxNode<EventModelingNote>.Create(SyntaxNode node) => new(node);
}

/// <summary>A given/when/then scenario associated with a frame.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingScenario : ISyntaxNode<EventModelingScenario> {
    internal EventModelingScenario(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The frame identifier's source range.</summary>
    public SourceSpan FrameSpan => Node.Data<EventModelingNameData>().Name;
    /// <summary>The frame identifier.</summary>
    public ReadOnlySpan<char> Frame => Node.Document.Text(FrameSpan);
    /// <summary>The frame identifier after directive preprocessing.</summary>
    public string GetFrameText() => EventModelingPreprocessor.RemoveDirectives(Frame);
    /// <summary>Scenario steps in source order.</summary>
    public SyntaxChildren<EventModelingStep> Steps => Node.Children<EventModelingStep>();
    static bool ISyntaxNode<EventModelingScenario>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingScenario;
    static EventModelingScenario ISyntaxNode<EventModelingScenario>.Create(SyntaxNode node) => new(node);
}

/// <summary>A step of a given/when/then scenario.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EventModelingStep : ISyntaxNode<EventModelingStep> {
    internal EventModelingStep(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EventModelingStepData Data => ref Node.Data<EventModelingStepData>();
    /// <summary>The phase containing this step.</summary>
    public EventModelingPhase Phase => Data.Phase;
    /// <summary>The semantic kind of the step.</summary>
    public EventModelingKind Kind => Data.Kind;
    /// <summary>The step kind keyword's source range.</summary>
    public SourceSpan KindKeywordSpan => Data.KindKeyword;
    /// <summary>The step kind keyword as written.</summary>
    public ReadOnlySpan<char> KindKeyword => Node.Document.Text(KindKeywordSpan);
    /// <summary>The step kind keyword after directive preprocessing.</summary>
    public string GetKindKeywordText() => EventModelingPreprocessor.RemoveDirectives(KindKeyword);
    /// <summary>The entity name's source range.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The entity name.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>The entity name after directive preprocessing.</summary>
    public string GetNameText() => EventModelingPreprocessor.RemoveDirectives(Name);
    static bool ISyntaxNode<EventModelingStep>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EventModelingStep;
    static EventModelingStep ISyntaxNode<EventModelingStep>.Create(SyntaxNode node) => new(node);
}
