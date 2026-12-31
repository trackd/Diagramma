using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Syntax;

/// <summary>A typed view over a <see cref="SyntaxNode"/>. <see cref="Accepts"/> decides which kinds the view covers.</summary>
[Experimental(Experiments.SyntaxTrees)]
public interface ISyntaxNode<TSelf> where TSelf : struct, ISyntaxNode<TSelf> {
    /// <summary>True when rows of <paramref name="kind"/> can be viewed as this handle.</summary>
    static abstract bool Accepts(SyntaxKind kind);
    /// <summary>Wraps <paramref name="node"/>. Callers check <see cref="Accepts"/> first.</summary>
    static abstract TSelf Create(SyntaxNode node);
    /// <summary>The row this handle views.</summary>
    SyntaxNode Node { get; }
}

/// <summary>
/// Handle to one row of a <see cref="MermaidDocument"/>, like <c>JsonElement</c>: a document reference and an index.
/// A handle used after its document is disposed or reparsed throws <see cref="ObjectDisposedException"/>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SyntaxNode : ISyntaxNode<SyntaxNode>, IEquatable<SyntaxNode> {
    private readonly MermaidDocument? _document;
    private readonly int _index;
    private readonly int _version;

    internal SyntaxNode(MermaidDocument document, int index) {
        _document = document;
        _index = index;
        _version = document.Version;
    }

    /// <summary>A handle of the parse that <paramref name="version"/> is of, which the document may have left since.</summary>
    internal SyntaxNode(MermaidDocument document, int index, int version) {
        _document = document;
        _index = index;
        _version = version;
    }

    /// <summary>The document this node belongs to; throws for a default handle.</summary>
    public MermaidDocument Document => _document ?? throw new InvalidOperationException("Default syntax node.");
    /// <summary>The row index in the document. Stable until the next parse.</summary>
    public int Index => _index;
    /// <summary>True when it is default.</summary>
    public bool IsDefault => _document is null;

    internal ref SyntaxRow Row {
        get {
            MermaidDocument document = Document;
            document.CheckVersion(_version);
            return ref document.Row(_index);
        }
    }

    /// <summary>Which <see cref="SyntaxKind"/> this is.</summary>
    public SyntaxKind Kind => Row.Kind;
    /// <summary>The source span of the span.</summary>
    public SourceSpan Span => Row.Span;
    /// <summary>The text as written: untrusted, with any control character the source has, so do not print it to a terminal as it is.</summary>
    public ReadOnlySpan<char> Text => Row.Kind == SyntaxKind.Directive ? Row.Span.Of(Document.AuthoredText) : Document.Text(Row.Span);
    /// <summary>The 1-based line of the span's start.</summary>
    public int Line => Document.GetLineColumn(Row.Span.Start).Line;
    /// <summary>The 1-based column of the span's start.</summary>
    public int Column => Document.GetLineColumn(Row.Span.Start).Column;

    /// <summary>The parent node, or a default handle for the root.</summary>
    public SyntaxNode Parent => Row.Parent is var parent and >= 0 ? new(Document, parent) : default;
    /// <summary>The direct children in source order.</summary>
    public SyntaxChildren Children() => new(Document, Row.FirstChild);
    /// <summary>The direct children that match <typeparamref name="T"/>, in source order; nested scopes are not entered.</summary>
    public SyntaxChildren<T> Children<T>() where T : struct, ISyntaxNode<T> => new(Document, Row.FirstChild);
    /// <summary>Pre-order descendants that match <typeparamref name="T"/>, entering nested scopes.</summary>
    public SyntaxDescendants<T> Descendants<T>() where T : struct, ISyntaxNode<T> => new(Document, _index, _version);

    /// <summary>True when this row can be viewed as <typeparamref name="T"/>.</summary>
    public bool Is<T>() where T : struct, ISyntaxNode<T> => !IsDefault && T.Accepts(Kind);
    /// <summary>This row viewed as <typeparamref name="T"/>; throws <see cref="InvalidCastException"/> when it is not one.</summary>
    public T As<T>() where T : struct, ISyntaxNode<T> => Is<T>() ? T.Create(this) : throw new InvalidCastException($"{Kind} is not {typeof(T).Name}.");

    internal ref T Data<T>() where T : struct => ref Document.Table<T>().Items[Row.Payload];

    static bool ISyntaxNode<SyntaxNode>.Accepts(SyntaxKind kind) => kind != SyntaxKind.None;
    static SyntaxNode ISyntaxNode<SyntaxNode>.Create(SyntaxNode node) => node;
    SyntaxNode ISyntaxNode<SyntaxNode>.Node => this;

    /// <summary>True when both handles view the same row of the same document.</summary>
    public bool Equals(SyntaxNode other) => ReferenceEquals(_document, other._document) && _index == other._index && _version == other._version;
    /// <summary>True when <paramref name="obj"/> is an equal <see cref="SyntaxNode"/>.</summary>
    public override bool Equals(object? obj) => obj is SyntaxNode other && Equals(other);
    /// <summary>A hash of the document and row.</summary>
    public override int GetHashCode() => HashCode.Combine(_document, _index, _version);
    /// <summary>True when both handles view the same row.</summary>
    public static bool operator ==(SyntaxNode left, SyntaxNode right) {
        return left.Equals(right);
    }

    /// <summary>True when the handles view different rows.</summary>
    public static bool operator !=(SyntaxNode left, SyntaxNode right) {
        return !left.Equals(right);
    }

    /// <summary>A one-line description for logs.</summary>
    public override string ToString() => IsDefault ? "(default)" : $"{Kind} {Span}";
}

/// <summary>Direct children in source order. Struct enumerator; <c>foreach</c> allocates nothing.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SyntaxChildren {
    private readonly MermaidDocument? _document;
    private readonly int _first;
    private readonly int _version;

    internal SyntaxChildren(MermaidDocument document, int first) {
        _document = document;
        _first = first;
        _version = document.Version;
    }

    /// <summary>Starts the enumeration.</summary>
    public Enumerator GetEnumerator() => new(_document, _first, _version);

    /// <summary>The struct enumerator; <c>foreach</c> allocates nothing.</summary>
    public struct Enumerator {
        private readonly MermaidDocument? _document;
        private readonly int _version;
        private int _next;
        private int _current;

        internal Enumerator(MermaidDocument? document, int first, int version) {
            _document = document;
            _version = version;
            _next = document is null ? -1 : first;
            _current = -1;
        }

        /// <summary>The current child.</summary>
        public readonly SyntaxNode Current => new(_document!, _current, _version);

        /// <summary>Moves to the next item.</summary>
        public bool MoveNext() {
            if (_next < 0)
                return false;
            _document!.CheckVersion(_version);
            _current = _next;
            _next = _document.Row(_current).NextSibling;
            return true;
        }
    }
}

/// <summary>Direct children of one node that match <typeparamref name="T"/>. Struct enumerator; <c>foreach</c> allocates nothing.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SyntaxChildren<T> where T : struct, ISyntaxNode<T> {
    private readonly MermaidDocument? _document;
    private readonly int _first;
    private readonly int _version;

    internal SyntaxChildren(MermaidDocument document, int first) {
        _document = document;
        _first = first;
        _version = document.Version;
    }

    /// <summary>Starts the enumeration.</summary>
    public Enumerator GetEnumerator() => new(_document, _first, _version);

    /// <summary>Walks sibling links, skipping rows <typeparamref name="T"/> does not accept.</summary>
    public struct Enumerator {
        private readonly MermaidDocument? _document;
        private readonly int _version;
        private int _next;
        private int _current;

        internal Enumerator(MermaidDocument? document, int first, int version) {
            _document = document;
            _version = version;
            _next = document is null ? -1 : first;
            _current = -1;
        }

        /// <summary>The current child.</summary>
        public readonly T Current => T.Create(new SyntaxNode(_document!, _current, _version));

        /// <summary>Moves to the next matching child.</summary>
        public bool MoveNext() {
            if (_next < 0)
                return false;
            _document!.CheckVersion(_version);
            while (_next >= 0) {
                _current = _next;
                ref SyntaxRow row = ref _document.Row(_current);
                _next = row.NextSibling;
                if (T.Accepts(row.Kind))
                    return true;
            }

            return false;
        }
    }
}

/// <summary>Pre-order descendants of one node that match <typeparamref name="T"/>. Walks parent links, so it needs no stack and allocates nothing.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SyntaxDescendants<T> where T : struct, ISyntaxNode<T> {
    private readonly MermaidDocument? _document;
    private readonly int _root;
    private readonly int _version;

    internal SyntaxDescendants(MermaidDocument document, int root, int version) {
        _document = document;
        _root = root;
        _version = version;
    }

    /// <summary>Starts the enumeration.</summary>
    public Enumerator GetEnumerator() => new(_document, _root, _version);

    /// <summary>The struct enumerator; <c>foreach</c> allocates nothing.</summary>
    public struct Enumerator {
        private readonly MermaidDocument? _document;
        private readonly int _version;
        private readonly int _root;
        private int _current;

        internal Enumerator(MermaidDocument? document, int root, int version) {
            _document = document;
            _version = version;
            _root = root;
            _current = document is null ? -1 : root;
        }

        /// <summary>The current node.</summary>
        public readonly T Current => T.Create(new SyntaxNode(_document!, _current, _version));

        /// <summary>Moves to the next item.</summary>
        public bool MoveNext() {
            if (_current < 0)
                return false;
            _document!.CheckVersion(_version);
            ReadOnlySpan<SyntaxRow> rows = _document.Rows;
            if (rows.IsEmpty)
                return false;
            do {
                _current = Next(rows, _current);
            }
            while (_current >= 0 && !T.Accepts(rows[_current].Kind));
            return _current >= 0;
        }

        private readonly int Next(ReadOnlySpan<SyntaxRow> rows, int index) {
            if (rows[index].FirstChild >= 0)
                return rows[index].FirstChild;
            for (; index != _root; index = rows[index].Parent) {
                if (rows[index].NextSibling >= 0)
                    return rows[index].NextSibling;
            }

            return -1;
        }
    }
}
