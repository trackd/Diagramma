using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Syntax;

[Flags]
internal enum PreambleFlags : byte {
    None = 0,
    Quoted = 1,
    Block = 2,
    Multiline = 4,
    /// <summary>An <c>init</c> directive whose arguments Mermaid 13 rejects as JSON; it is ignored.</summary>
    InvalidJson = 8,
}

/// <summary>Shared side-table row for every preamble kind: a key or name, a value, and the raw value as written.</summary>
internal struct PreambleData {
    public SourceSpan Key;
    public SourceSpan Value;
    public SourceSpan Raw;
    public string? NormalizedValue;
    public PreambleFlags Flags;
}

/// <summary>The directive types Mermaid acts on. Other names are kept as <see cref="Unknown"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum DirectiveKind : byte {
    /// <summary>A name Mermaid does not act on; see <see cref="Directive.Name"/>.</summary>
    Unknown,
    /// <summary><c>init</c> or <c>initialize</c>: a configuration object.</summary>
    Init,
    /// <summary><c>wrap</c>: wrap long labels.</summary>
    Wrap,
}

/// <summary>
/// The <c>---</c> … <c>---</c> YAML block at the start of the source. The span covers both fences; the children are one
/// <see cref="FrontMatterEntry"/> per top-level key in source order. Only top-level <c>key: value</c> lines are read;
/// nested YAML (such as <c>config:</c>) stays one raw span for the host to parse. At most one per document, a child of
/// <see cref="MermaidDocument.Root"/> before the diagram.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FrontMatter : ISyntaxNode<FrontMatter> {
    internal FrontMatter(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }

    /// <summary>The YAML between the fences, raw.</summary>
    public SourceSpan ContentSpan => Node.Data<PreambleData>().Value;
    /// <summary>The text of <see cref="ContentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Content => Node.Document.Text(ContentSpan);

    /// <summary>The entries in source order.</summary>
    public SyntaxChildren Entries => Node.Children();

    /// <summary>Finds the top-level entry named <paramref name="key"/> (ordinal).</summary>
    public bool TryGetEntry(ReadOnlySpan<char> key, out FrontMatterEntry entry) {
        foreach (SyntaxNode child in Node.Children()) {
            if (child.Kind == SyntaxKind.FrontMatterEntry && new FrontMatterEntry(child).Key.SequenceEqual(key)) {
                entry = new(child);
                return true;
            }
        }

        entry = default;
        return false;
    }

    /// <summary>The <c>title:</c> value without quotes, or empty when there is none; see <see cref="HasTitle"/>.</summary>
    public SourceSpan TitleSpan => TryGetEntry("title", out FrontMatterEntry entry) ? entry.ValueSpan : default;
    /// <summary>True when the title was written.</summary>
    public bool HasTitle => TryGetEntry("title", out _);
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(TitleSpan);
    /// <summary>The title with its YAML escapes decoded (<see cref="FrontMatterEntry.DecodedValue"/>), or empty.</summary>
    internal ReadOnlySpan<char> DecodedTitle => TryGetEntry("title", out FrontMatterEntry entry) ? entry.DecodedValue : default;

    /// <summary>The <c>displayMode:</c> value (gantt reads <c>compact</c>), or empty.</summary>
    public SourceSpan DisplayModeSpan => TryGetEntry("displayMode", out FrontMatterEntry entry) ? entry.ValueSpan : default;
    /// <summary>The text of <see cref="DisplayModeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> DisplayMode => Node.Document.Text(DisplayModeSpan);
    /// <summary>True when the display mode was written.</summary>
    public bool HasDisplayMode => TryGetEntry("displayMode", out _);

    /// <summary>The raw nested YAML under <c>config:</c>, indentation included, or empty.</summary>
    public SourceSpan ConfigSpan => TryGetEntry("config", out FrontMatterEntry entry) ? entry.ValueSpan : default;
    /// <summary>The text of <see cref="ConfigSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Config => Node.Document.Text(ConfigSpan);
    /// <summary>True when the config was written.</summary>
    public bool HasConfig => TryGetEntry("config", out _);

    static bool ISyntaxNode<FrontMatter>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FrontMatter;
    static FrontMatter ISyntaxNode<FrontMatter>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// One top-level <c>key: value</c> of the front matter. The span covers the key line and any indented lines under it. A
/// value written on the key line is trimmed, with a trailing <c># comment</c> removed and surrounding quotes excluded
/// (<see cref="ValueForm"/>); a value on the indented lines below (<see cref="IsBlock"/>) is the raw YAML block.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FrontMatterEntry : ISyntaxNode<FrontMatterEntry> {
    internal FrontMatterEntry(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref PreambleData Data => ref Node.Data<PreambleData>();

    /// <summary>Where <see cref="Key"/> is written in the source.</summary>
    public SourceSpan KeySpan => Data.Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);

    /// <summary>The value: inside the quotes when <see cref="ValueForm"/> is quoted, the raw indented YAML when <see cref="IsBlock"/>.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>
    /// The value as Mermaid's YAML reader reads it: a quoted scalar with its escapes (<c>\"</c>, <c>\u00e9</c>, <c>''</c>)
    /// decoded, otherwise <see cref="Value"/>.
    /// </summary>
    internal ReadOnlySpan<char> DecodedValue => Data.NormalizedValue is string decoded ? decoded : Value;

    /// <summary>The value as written, quotes included.</summary>
    public SourceSpan RawValueSpan => Data.Raw;
    /// <summary>The text of <see cref="RawValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> RawValue => Node.Document.Text(RawValueSpan);

    /// <summary>Whether the value was a double-quoted (<see cref="TextForm.Quoted"/>) or single-quoted (<see cref="TextForm.SingleQuoted"/>) scalar.</summary>
    public TextForm ValueForm => (Data.Flags & PreambleFlags.Quoted) != 0 ? TextForms.Of(Node.Document, Data.Raw, TextForm.Quoted | TextForm.SingleQuoted) : TextForm.Plain;

    /// <summary>The value continues on indented lines (nested mappings, lists, or block scalars).</summary>
    public bool IsBlock => (Data.Flags & PreambleFlags.Block) != 0;

    static bool ISyntaxNode<FrontMatterEntry>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FrontMatterEntry;
    static FrontMatterEntry ISyntaxNode<FrontMatterEntry>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>%%{name: arguments}%%</c> or <c>%%{name}%%</c>, which may span lines. The span runs from <c>%%{</c> through <c>}%%</c>.
/// The arguments are the raw JSON-like text; the tree does not parse it. A child of the root before the header, otherwise of
/// the diagram.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct Directive : ISyntaxNode<Directive> {
    internal Directive(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref PreambleData Data => ref Node.Data<PreambleData>();

    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Key;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => NameSpan.Of(Node.Document.AuthoredText);

    /// <summary>Which <see cref="DirectiveKind"/> this is.</summary>
    public DirectiveKind Kind => Name switch {
        "init" or "initialize" => DirectiveKind.Init,
        "wrap" => DirectiveKind.Wrap,
        _ => DirectiveKind.Unknown,
    };

    /// <summary>The trimmed text after the name (and its optional <c>:</c>) up to <c>}%%</c>.</summary>
    public SourceSpan ArgumentsSpan => Data.Value;
    /// <summary>The text of <see cref="ArgumentsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Arguments => ArgumentsSpan.Of(Node.Document.AuthoredText);
    /// <summary>True when the arguments was written.</summary>
    public bool HasArguments => !Data.Value.IsEmpty;
    /// <summary>
    /// False for an <c>init</c> directive whose arguments are not JSON once <c>'</c> is read as <c>"</c>. Mermaid 13 ignores such a
    /// directive, so it applies no configuration; the parser reports a warning at its arguments.
    /// </summary>
    public bool IsApplied => (Data.Flags & PreambleFlags.InvalidJson) == 0;

    static bool ISyntaxNode<Directive>.Accepts(SyntaxKind kind) => kind == SyntaxKind.Directive;
    static Directive ISyntaxNode<Directive>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>accTitle: text</c>. The text runs to the end of the line, trimmed. The last one wins.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AccessibleTitle : ISyntaxNode<AccessibleTitle> {
    internal AccessibleTitle(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Node.Data<PreambleData>().Value;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    internal ReadOnlySpan<char> NormalizedText => Node.Data<PreambleData>().NormalizedValue is string value ? value.AsSpan() : Text;
    /// <summary>The text after the preprocessing of the diagram's type.</summary>
    public string GetText() => NormalizedText.ToString();

    static bool ISyntaxNode<AccessibleTitle>.Accepts(SyntaxKind kind) => kind == SyntaxKind.AccessibleTitle;
    static AccessibleTitle ISyntaxNode<AccessibleTitle>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>accDescr: text</c> or <c>accDescr { text }</c>, whose text may span lines. The text is trimmed; for the brace form
/// it is the inside of the braces, line breaks and indentation kept (<see cref="IsMultiline"/>). The last one wins.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AccessibleDescription : ISyntaxNode<AccessibleDescription> {
    internal AccessibleDescription(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Node.Data<PreambleData>().Value;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    internal ReadOnlySpan<char> NormalizedText => Node.Data<PreambleData>().NormalizedValue is string value ? value.AsSpan() : Text;
    /// <summary>The text after the preprocessing of the diagram's type.</summary>
    public string GetText() => NormalizedText.ToString();

    /// <summary>Written as <c>accDescr { … }</c>.</summary>
    public bool IsMultiline => (Node.Data<PreambleData>().Flags & PreambleFlags.Multiline) != 0;

    static bool ISyntaxNode<AccessibleDescription>.Accepts(SyntaxKind kind) => kind == SyntaxKind.AccessibleDescription;
    static AccessibleDescription ISyntaxNode<AccessibleDescription>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A diagram's body title (<c>title text</c>), the same kind in every type. See <see cref="MermaidDocument.TryGetTitle"/> for the front-matter fallback.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct Title : ISyntaxNode<Title> {
    internal Title(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }

    /// <summary>The trimmed title text.</summary>
    public SourceSpan TextSpan => Node.Data<PreambleData>().Value;

    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    internal ReadOnlySpan<char> NormalizedText => Node.Data<PreambleData>().NormalizedValue is string value ? value.AsSpan() : Text;
    /// <summary>The text after the preprocessing of the diagram's type.</summary>
    public string GetText() => NormalizedText.ToString();

    static bool ISyntaxNode<Title>.Accepts(SyntaxKind kind) => kind == SyntaxKind.Title;
    static Title ISyntaxNode<Title>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A named setting, which may be preserved even when not rendered: state's <c>scale 350 width</c> and <c>hide empty
/// description</c>, C4's <c>direction LR</c> (used by the Mermaid 13 pixel layout), architecture's <c>align row a b</c>, kanban's <c>::icon(name)</c>, and
/// sequence's <c>link</c>, <c>links</c>, <c>properties</c> and <c>details</c>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct Setting : ISyntaxNode<Setting> {
    internal Setting(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<PreambleData>().Key;
    /// <summary>The word that names the statement.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<PreambleData>().Value;
    /// <summary>What follows the name, trimmed.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<Setting>.Accepts(SyntaxKind kind) => kind == SyntaxKind.Setting;
    static Setting ISyntaxNode<Setting>.Create(SyntaxNode node) => new(node);

    internal static int Add(MermaidDocument document, int start, int end, SourceSpan name, SourceSpan value, int parent, bool notRendered = true) {
        int payload = document.Table<PreambleData>().Items.Add(new PreambleData { Key = name, Value = value, Raw = value });
        if (notRendered)
            document.Report(DiagnosticSeverity.Info, SourceSpan.FromBounds(start, end), DiagnosticCode.NotRendered);
        return document.AddRow(SyntaxKind.Setting, SourceSpan.FromBounds(start, end), parent, payload);
    }

    /// <summary><c>name value</c>: the first word and the rest.</summary>
    internal static int Add(MermaidDocument document, int start, int end, int parent, bool notRendered = true) {
        ReadOnlySpan<char> source = document.SourceText;
        int word = start;
        while (word < end && !char.IsWhiteSpace(source[word]))
            word++;
        return Add(document, start, end, SourceSpan.FromBounds(start, word), SourceLines.Trim(source, word, end), parent, notRendered);
    }
}
