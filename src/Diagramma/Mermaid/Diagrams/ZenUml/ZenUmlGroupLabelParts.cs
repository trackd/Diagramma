using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>One source-backed name in a ZenUML group header.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlGroupLabelPart {
    private readonly MermaidDocument _document;
    private readonly int _index;
    internal ZenUmlGroupLabelPart(MermaidDocument document, int index) {
        _document = document;
        _index = index;
    }
    private ref ZenUmlGroupLabelData Data => ref _document.Table<ZenUmlGroupLabelData>().Items[_index];
    /// <summary>The complete source token, including quote delimiters when present.</summary>
    public SourceSpan Span => Data.Span;
    /// <summary>The original value source, without quote delimiters.</summary>
    public SourceSpan TextSpan => Data.Value;
    /// <summary>The original value text.</summary>
    public ReadOnlySpan<char> Text => _document.Text(TextSpan);
    /// <summary>The decoded value, or literal payload of an incomplete quoted token.</summary>
    public string GetText() => ZenUmlText.Decode(_document, TextSpan);
}

/// <summary>A borrowed, allocation-free view of a group's label parts.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlGroupLabelParts {
    private readonly MermaidDocument _document;
    private readonly int _start;
    internal ZenUmlGroupLabelParts(MermaidDocument document, int start, int count) {
        _document = document;
        _start = start;
        Count = count;
    }
    /// <summary>The number of label parts.</summary>
    public int Count { get; }
    /// <summary>The source-backed part at the given zero-based index.</summary>
    public ZenUmlGroupLabelPart this[int index] {
        get {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return new(_document, _start + index);
        }
    }
    /// <summary>Enumerates the parts without materializing their values.</summary>
    public Enumerator GetEnumerator() => new(_document, _start, Count);

    /// <summary>An allocation-free group-label enumerator.</summary>
    public struct Enumerator {
        private readonly MermaidDocument _document;
        private readonly int _end;
        private int _at;
        internal Enumerator(MermaidDocument document, int start, int count) {
            _document = document;
            _end = start + count;
            _at = start - 1;
        }
        /// <summary>The current source-backed part, valid after a successful <see cref="MoveNext"/>.</summary>
        public readonly ZenUmlGroupLabelPart Current => new(_document, _at);
        /// <summary>Advances to the next part.</summary>
        public bool MoveNext() {
            if (_at + 1 >= _end)
                return false;
            _at++;
            return true;
        }
    }
}
