using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Syntax;

[Flags]
internal enum StyleFlags : byte {
    None = 0,
    CssClass = 1,
    Important = 2,
    Default = 4,
    /// <summary><c>names:::classes</c>: <see cref="StyleStatementData.Targets"/> are the names, <see cref="StyleStatementData.Value"/> the classes.</summary>
    Shorthand = 8,
}

/// <summary>Shared side-table row for <c>classDef</c>, <c>class</c>/<c>cssClass</c>, <c>style</c> and <c>linkStyle</c>.</summary>
internal struct StyleStatementData {
    public SourceSpan Targets;
    public SourceSpan Value;
    public SourceSpan Interpolate;
    public StyleFlags Flags;
}

internal struct StyleDeclarationData {
    public SourceSpan Property;
    public SourceSpan Value;
    public StyleFlags Flags;
}

internal struct LinkStyleTargetData {
    /// <summary>The row index in the document. Stable until the next parse.</summary>
    public int Index;
    public StyleFlags Flags;
}

internal struct ClassRefData {
    public int Owner;
}

internal struct ClickData {
    public List<(SourceSpan Span, int Row)>? AgentflowTargets;
    public SourceSpan Target;
    public int Node;
    /// <summary>Whether the click opens a link or calls a function.</summary>
    public ClickAction Action;
    public SourceSpan Value;
    public SourceSpan Arguments;
    public SourceSpan Tooltip;
    public SourceSpan Window;
    public bool HasArguments;
    public bool HasTooltip;
}

/// <summary>What a <see cref="Click"/> does.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ClickAction : byte {
    /// <summary>Opens <see cref="Click.Value"/> as a URL (<c>href "url"</c>, a bare <c>"url"</c>, or class <c>link</c>).</summary>
    Link,
    /// <summary>Calls the function named <see cref="Click.Value"/> (<c>callback</c>, <c>call fn(args)</c>, a bare name, or class <c>callback</c>).</summary>
    Callback,
}

/// <summary>The window a <see cref="ClickAction.Link"/> opens in.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum LinkTarget : byte {
    /// <summary>No window was written.</summary>
    None,
    /// <summary>A name other than the four below; see <see cref="Click.WindowSpan"/>.</summary>
    Unknown,
    /// <summary>Self.</summary>
    Self,
    /// <summary>Blank.</summary>
    Blank,
    /// <summary>Parent.</summary>
    Parent,
    /// <summary>Top.</summary>
    Top,
}

/// <summary>A comma-separated list of names, each trimmed. Struct enumerator; <c>foreach</c> allocates nothing.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct NameList {
    private readonly MermaidDocument _document;
    private readonly SourceSpan _span;
    private readonly int _version;

    internal NameList(MermaidDocument document, SourceSpan span) {
        _document = document;
        _span = span;
        _version = document.Version;
    }

    /// <summary>Starts the enumeration.</summary>
    public Enumerator GetEnumerator() => new(_document, _span, _version);

    /// <summary>The struct enumerator; <c>foreach</c> allocates nothing.</summary>
    public struct Enumerator {
        private readonly MermaidDocument _document;
        private readonly int _version;
        private readonly int _end;
        private int _next;

        internal Enumerator(MermaidDocument document, SourceSpan span, int version) {
            _document = document;
            _version = version;
            _next = span.Start;
            _end = span.End;
            Current = default;
        }

        /// <summary>The source span of the current.</summary>
        public SourceSpan Current { get; private set; }

        /// <summary>Moves to the next item.</summary>
        public bool MoveNext() {
            if (_next > _end || _document is null)
                return false;
            _document.CheckVersion(_version);
            ReadOnlySpan<char> source = _document.SourceText;
            int comma = source[_next.._end].IndexOf(',');
            int stop = comma < 0 ? _end : _next + comma;
            Current = Trim(source, _next, stop);
            _next = stop + 1;
            return true;
        }

        private static SourceSpan Trim(ReadOnlySpan<char> source, int start, int end) {
            while (start < end && char.IsWhiteSpace(source[start]))
                start++;
            while (end > start && char.IsWhiteSpace(source[end - 1]))
                end--;
            return SourceSpan.FromBounds(start, end);
        }
    }
}

/// <summary>
/// <c>classDef names declarations</c>. The span is the statement; the children are its <see cref="StyleDeclaration"/>s.
/// <see cref="IsDefault"/> when one of the names is <c>default</c>, which styles every node without a class.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StyleClassDefinition : ISyntaxNode<StyleClassDefinition> {
    internal StyleClassDefinition(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StyleStatementData Data => ref Node.Data<StyleStatementData>();

    /// <summary>Where <see cref="Names"/> is written in the source.</summary>
    public SourceSpan NamesSpan => Data.Targets;
    /// <summary>The value written at <see cref="NamesSpan"/>.</summary>
    public NameList Names => new(Node.Document, Data.Targets);

    /// <summary>The raw declaration text after the names.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The <see cref="StyleDeclaration"/> children, one per <c>property:value</c>.</summary>
    public SyntaxChildren Declarations => Node.Children();

    /// <summary>True for <c>classDef default</c>, which styles every node without a class.</summary>
    public bool IsDefault {
        get {
            foreach (SourceSpan name in Names) {
                if (Node.Document.Text(name) is "default")
                    return true;
            }

            return false;
        }
    }

    static bool ISyntaxNode<StyleClassDefinition>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StyleClassDefinition;
    static StyleClassDefinition ISyntaxNode<StyleClassDefinition>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>class targets classNames</c> or <c>cssClass "targets" classNames</c>. Targets are ids; the type resolves them.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StyleClassAssignment : ISyntaxNode<StyleClassAssignment> {
    internal StyleClassAssignment(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StyleStatementData Data => ref Node.Data<StyleStatementData>();

    /// <summary>The target list, without the quotes of a <c>cssClass</c> list.</summary>
    public SourceSpan TargetsSpan => Data.Targets;
    /// <summary>The value written at <see cref="TargetsSpan"/>.</summary>
    public NameList Targets => new(Node.Document, Data.Targets);
    /// <summary>Where <see cref="Classes"/> is written in the source.</summary>
    public SourceSpan ClassesSpan => Data.Value;
    /// <summary>The value written at <see cref="ClassesSpan"/>.</summary>
    public NameList Classes => new(Node.Document, Data.Value);

    /// <summary>Written as <c>cssClass</c>.</summary>
    public bool IsCssClass => (Data.Flags & StyleFlags.CssClass) != 0;

    static bool ISyntaxNode<StyleClassAssignment>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StyleClassAssignment;
    static StyleClassAssignment ISyntaxNode<StyleClassAssignment>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>style targets declarations</c>: styles named nodes directly. The children are its <see cref="StyleDeclaration"/>s.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StyleStatement : ISyntaxNode<StyleStatement> {
    internal StyleStatement(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StyleStatementData Data => ref Node.Data<StyleStatementData>();

    /// <summary>Where <see cref="Targets"/> is written in the source.</summary>
    public SourceSpan TargetsSpan => Data.Targets;
    /// <summary>The value written at <see cref="TargetsSpan"/>.</summary>
    public NameList Targets => new(Node.Document, Data.Targets);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The <see cref="StyleDeclaration"/> children, one per <c>property:value</c>.</summary>
    public SyntaxChildren Declarations => Node.Children();

    static bool ISyntaxNode<StyleStatement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StyleStatement;
    static StyleStatement ISyntaxNode<StyleStatement>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// An inline <c>:::name</c>. The span is the name. <see cref="Owner"/> is the element it styles; the row's parent is the
/// statement it was written in (a node, a declaration, a transition, …).
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StyleClassReference : ISyntaxNode<StyleClassReference> {
    internal StyleClassReference(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }

    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Span;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Text;

    /// <summary>The styled element.</summary>
    public SyntaxNode Owner => Node.Row.Payload is var payload and >= 0 && Node.Document.Table<ClassRefData>().Items[payload].Owner is var owner and >= 0
        ? new(Node.Document, owner)
        : Node.Parent;

    static bool ISyntaxNode<StyleClassReference>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StyleClassReference;
    static StyleClassReference ISyntaxNode<StyleClassReference>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>property: value</c> of a style list, with a trailing <c>!important</c> excluded from the value.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StyleDeclaration : ISyntaxNode<StyleDeclaration> {
    internal StyleDeclaration(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StyleDeclarationData Data => ref Node.Data<StyleDeclarationData>();

    /// <summary>Where <see cref="Property"/> is written in the source.</summary>
    public SourceSpan PropertySpan => Data.Property;
    /// <summary>The text of <see cref="PropertySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Property => Node.Document.Text(PropertySpan);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>True when it is important.</summary>
    public bool IsImportant => (Data.Flags & StyleFlags.Important) != 0;

    static bool ISyntaxNode<StyleDeclaration>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StyleDeclaration;
    static StyleDeclaration ISyntaxNode<StyleDeclaration>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>linkStyle targets [interpolate curve] [declarations]</c> (flowchart and block). The children are the
/// <see cref="LinkStyleTarget"/>s, then the <see cref="StyleDeclaration"/>s.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct LinkStyle : ISyntaxNode<LinkStyle> {
    internal LinkStyle(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StyleStatementData Data => ref Node.Data<StyleStatementData>();

    /// <summary>Where <see cref="Targets"/> is written in the source.</summary>
    public SourceSpan TargetsSpan => Data.Targets;
    /// <summary>The text of <see cref="TargetsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Targets => Node.Document.Text(TargetsSpan);

    /// <summary>The text after the targets: <c>interpolate</c> and the declarations.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    /// <summary>The curve name after <c>interpolate</c>, or empty; see <see cref="HasInterpolate"/>.</summary>
    public SourceSpan InterpolateSpan => Data.Interpolate;
    /// <summary>The text of <see cref="InterpolateSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Interpolate => Node.Document.Text(InterpolateSpan);
    /// <summary>True when the interpolate was written.</summary>
    public bool HasInterpolate => !Data.Interpolate.IsEmpty;

    /// <summary>Targets and declarations, in source order; filter with <see cref="SyntaxNode.Is{T}"/>.</summary>
    public SyntaxChildren Children => Node.Children();

    static bool ISyntaxNode<LinkStyle>.Accepts(SyntaxKind kind) => kind == SyntaxKind.LinkStyle;
    static LinkStyle ISyntaxNode<LinkStyle>.Create(SyntaxNode node) => new(node);
}

/// <summary>One target of a <see cref="LinkStyle"/>: <c>default</c> or a zero-based edge index.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct LinkStyleTarget : ISyntaxNode<LinkStyleTarget> {
    internal LinkStyleTarget(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref LinkStyleTargetData Data => ref Node.Data<LinkStyleTargetData>();

    /// <summary>True when it is default.</summary>
    public bool IsDefault => (Data.Flags & StyleFlags.Default) != 0;

    /// <summary>The edge index, or null for <c>default</c>.</summary>
    public int? Index => IsDefault ? null : Data.Index;

    static bool ISyntaxNode<LinkStyleTarget>.Accepts(SyntaxKind kind) => kind == SyntaxKind.LinkStyleTarget;
    static LinkStyleTarget ISyntaxNode<LinkStyleTarget>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>click id …</c>, and class diagrams' <c>link</c> and <c>callback</c>: a link URL or a callback name, its arguments,
/// a tooltip and a link window. Spans exclude quotes.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct Click : ISyntaxNode<Click> {
    internal Click(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ClickData Data => ref Node.Data<ClickData>();

    /// <summary>The clicked id as written.</summary>
    public SourceSpan TargetSpan => Data.Target;
    /// <summary>The text of <see cref="TargetSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(TargetSpan);
    /// <summary>The comma-separated target identifiers as written.</summary>
    public NameList Targets => new(Node.Document, Data.Target);

    /// <summary>The element <see cref="Target"/> names; false when it was not declared before the click.</summary>
    public bool TryGetTarget(out SyntaxNode target) {
        int row = Data.Node;
        target = row < 0 ? default : new SyntaxNode(Node.Document, row);
        return row >= 0;
    }

    /// <summary>Whether the click opens a link or calls a function.</summary>
    public ClickAction Action => Data.Action;

    /// <summary>The URL (<see cref="ClickAction.Link"/>) or the callback name (<see cref="ClickAction.Callback"/>).</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    /// <summary>The text inside a callback's parentheses; see <see cref="HasArguments"/>.</summary>
    public SourceSpan ArgumentsSpan => Data.Arguments;
    /// <summary>The text of <see cref="ArgumentsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Arguments => Node.Document.Text(ArgumentsSpan);
    /// <summary>True when the arguments was written.</summary>
    public bool HasArguments => Data.HasArguments;

    /// <summary>Where <see cref="Tooltip"/> is written in the source.</summary>
    public SourceSpan TooltipSpan => Data.Tooltip;
    /// <summary>The text of <see cref="TooltipSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Tooltip => Node.Document.Text(TooltipSpan);
    /// <summary>True when the tooltip was written.</summary>
    public bool HasTooltip => Data.HasTooltip;

    /// <summary>Where <see cref="Window"/> is written in the source.</summary>
    public SourceSpan WindowSpan => Data.Window;
    /// <summary>The value written at <see cref="WindowSpan"/>.</summary>
    public LinkTarget Window => Data.Window.IsEmpty ? LinkTarget.None : Node.Document.Text(Data.Window) switch {
        "_self" => LinkTarget.Self,
        "_blank" => LinkTarget.Blank,
        "_parent" => LinkTarget.Parent,
        "_top" => LinkTarget.Top,
        _ => LinkTarget.Unknown,
    };

    static bool ISyntaxNode<Click>.Accepts(SyntaxKind kind) => kind == SyntaxKind.Click;
    static Click ISyntaxNode<Click>.Create(SyntaxNode node) => new(node);
}
