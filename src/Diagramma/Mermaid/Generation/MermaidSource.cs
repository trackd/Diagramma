using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Text;

namespace Diagramma.Mermaid.Generation;

/// <summary>
/// The source of a diagram while it is built. Each call of a builder writes its own line at once, so nothing is kept but text
/// and names. There are up to three parts, because elements, what links them and styles stand apart in the source but may be
/// added in any order.
/// </summary>
/// <remarks>
/// Once the source was written, only a compact copy of it stays here and the memory is kept for another builder; adding something
/// afterwards takes memory again. That happens only if a single thread has used the builder, because another one could still
/// write to the memory. A thread other than the first marks the source as shared before it gets to the memory, and both that and
/// giving the memory back hold the lock.
/// </remarks>
internal sealed class MermaidSource(string keyword, SourceSyntax syntax) {
    private readonly Lock _gate = new();
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private SourceMemory? _memory;
    private bool _isShared, _keepsMemory;
    private string? _title;
    private MermaidSettings? _settings;

    // The compact copy: the text as a string, or as bytes if nobody asked for a string and it is ASCII.
    private string? _text;
    private byte[]? _ascii;
    private NameEntry[] _names = [];
    private SourceContainer[] _containers = [];
    private SourceRun[] _runs = [];
    private int _elementsAt, _stepsAt, _stepsLength, _tailAt;

    internal SourceText Elements => Memory.Elements;

    /// <summary>The boxes, subgraphs or the like, or whatever holds elements in this diagram type.</summary>
    internal SourceContainers Containers => Memory.Containers;

    /// <summary>The edges, relations or messages. Writing here ends the block that ended last for good.</summary>
    internal SourceText Steps {
        get {
            SourceText steps = Memory.Steps;
            if (EndedBlock is not null) {
                EndedBlock = null;
                steps.Write("end\n");
            }
            return steps;
        }
    }

    internal SourceText Tail => Memory.Tail;

    internal NameTable Names => Memory.Names;

    /// <summary>The block of a sequence diagram that ended last, while nothing follows it: its <c>end</c> waits for another branch.</summary>
    internal SequenceBlockKind? EndedBlock { get; set; }

    /// <summary>The number of open blocks of a sequence diagram.</summary>
    internal int Depth { get; set; }

    private SourceMemory Memory => _memory is { } memory && _thread == Environment.CurrentManagedThreadId ? memory : Open();

    internal void SetTitle(string title) {
        _ = Memory;
        _title = title;
    }

    internal void SetSettings(MermaidSettings? settings) {
        _ = Memory;
        _settings = settings;
    }

    /// <summary>Empties the source. A builder that is cleared will be used again, so from now on it keeps its memory.</summary>
    internal void Clear() {
        lock (_gate) {
            (_text, _ascii, _names, _containers, _runs) = (null, null, [], [], []);
            _keepsMemory = true;
        }
        Memory.Clear();
        _title = null;
        Depth = 0;
        EndedBlock = null;
    }

    /// <summary>The section with a title, which is added the first time it is named.</summary>
    /// <param name="parent">The container the call is made on.</param>
    /// <param name="key">What names the section among all names.</param>
    /// <param name="title">The title.</param>
    /// <param name="place">How the title is written.</param>
    internal int Section(int parent, string key, string title, TextPlace place) {
        if (parent != 0)
            throw new InvalidOperationException("A section cannot stand in another section.");
        ref NameEntry entry = ref Names.Use(key);
        if (entry.Number == 0) {
            entry = ref Names.Declare(key);
            entry.Number = Containers.Add(0, title);
            SourceText output = Elements;
            output.Write("section ");
            SourceWriter.Text(output, title.Length == 0 ? " " : title, place);
            output.Write('\n');
            Containers.EndHead();
        }
        return entry.Number;
    }

    /// <summary>The whole source as a string.</summary>
    /// <param name="missing">How to add an element that is used but missing.</param>
    internal string ToText(string missing) {
        lock (_gate) {
            if (_text is not null)
                return _text;
            TextBufferWriter output = TextBufferWriter.Rent();
            try {
                Compose(output, missing);
                string text = output.ToString();
                if (_memory is null)
                    (_text, _ascii) = (text, null);
                else
                    GiveBack(text, null);
                return text;
            }
            finally {
                TextBufferWriter.Return(output);
            }
        }
    }

    /// <summary>Writes the whole source.</summary>
    /// <param name="output">Where to.</param>
    /// <param name="missing">How to add an element that is used but missing.</param>
    internal void WriteTo(TextBufferWriter output, string missing) {
        lock (_gate) {
            Compose(output, missing);
            if (_memory is null || !CanGiveBack)
                return;
            ReadOnlySpan<char> text = output.WrittenSpan;
            if (Ascii.IsValid(text)) {
                byte[] bytes = GC.AllocateUninitializedArray<byte>(text.Length);
                _ = Ascii.FromUtf16(text, bytes, out _);
                GiveBack(null, bytes);
            }
            else
                GiveBack(text.ToString(), null);
        }
    }

    private bool CanGiveBack => !_isShared && !_keepsMemory && _thread == Environment.CurrentManagedThreadId;

    private void Compose(TextBufferWriter output, string missing) {
        if (_memory is null && (_text is not null || _ascii is not null)) {
            WriteCopy(output);
            return;
        }
        SourceMemory memory = Memory; // a builder that nothing was added to has none yet
        memory.Names.ThrowIfUndeclared(missing);
        if (Depth > 0)
            throw new InvalidOperationException("A block is still open. Write the diagram after its lambda has returned or its scope was disposed.");
        SourceSettings.Write(output, keyword, _title, _settings);
        output.Write(keyword);
        _elementsAt = output.Length;
        memory.Containers.WriteTo(output, syntax);
        _stepsAt = output.Length;
        _stepsLength = memory.Steps.Length;
        output.Write(memory.Steps.Written);
        if (EndedBlock is not null) // stays open here, since a branch may still follow
            output.Write("end\n");
        _tailAt = output.Length;
        output.Write(memory.Tail.Written);
    }

    private void WriteCopy(TextBufferWriter output) {
        if (_ascii is null) {
            output.Write(_text);
            return;
        }
        _ = Ascii.ToUtf16(_ascii, output.GetSpan(_ascii.Length), out int written);
        output.Advance(written);
    }

    private void GiveBack(string? text, byte[]? ascii) {
        if (!CanGiveBack)
            return;
        SourceMemory memory = _memory!;
        _names = memory.Names.Copy();
        (_containers, _runs) = memory.Containers.Copy(_elementsAt);
        (_text, _ascii) = (text, ascii);
        _memory = null;
        SourceMemory.GiveBack(memory);
    }

    private SourceMemory Open() {
        lock (_gate) {
            _isShared |= _thread != Environment.CurrentManagedThreadId;
            if (_memory is { } present)
                return present;
            SourceMemory memory = SourceMemory.Take();
            memory.Names.Syntax = memory.Containers.Syntax = syntax;
            if (_text is not null || _ascii is not null) {
                TextBufferWriter copy = TextBufferWriter.Rent();
                try {
                    WriteCopy(copy);
                    ReadOnlySpan<char> text = copy.WrittenSpan;
                    memory.Elements.Write(text[_elementsAt.._stepsAt]);
                    memory.Steps.Write(text.Slice(_stepsAt, _stepsLength));
                    memory.Tail.Write(text[_tailAt..]);
                }
                finally {
                    TextBufferWriter.Return(copy);
                }
                memory.Names.Load(_names);
                memory.Containers.Load(_containers, _runs);
                (_text, _ascii, _names, _containers, _runs) = (null, null, [], [], []);
            }
            return _memory = memory;
        }
    }
}
