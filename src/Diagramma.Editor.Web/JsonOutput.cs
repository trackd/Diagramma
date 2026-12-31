using System.Buffers;
using System.Buffers.Text;
using System.Text;
using Diagramma.Mermaid;

namespace Diagramma.Editor.Web;

/// <summary>
/// Writes the JSON the page gets, UTF-8 on one line, into memory that the next call uses again. Half of a surrogate pair stays what it was,
/// so that a source comes back unchanged. The page takes this as JSON only, never as HTML, so angle brackets need no \u form.
/// </summary>
internal sealed class JsonOutput : IBufferWriter<byte> {
    private byte[] _text = new byte[4096];
    private int _length;
    private bool _follows;

    /// <summary>Begins an answer: one object.</summary>
    public void Start() {
        Clear();
        Open((byte)'{');
    }

    /// <summary>Forgets what is written. Other text may come first now, and <see cref="StartLine"/> after it.</summary>
    public void Clear() => (_length, _follows) = (0, false);

    /// <summary>Begins the object on a line of its own, below the text before it.</summary>
    public void StartLine() {
        Raw("\n"u8);
        Open((byte)'{');
    }

    public void StartObject() {
        Separate();
        Open((byte)'{');
    }

    public void StartObject(string name) {
        Name(name);
        Open((byte)'{');
    }

    public void EndObject() => Close((byte)'}');

    public void StartArray() {
        Separate();
        Open((byte)'[');
    }

    public void StartArray(string name) {
        Name(name);
        Open((byte)'[');
    }

    public void EndArray() => Close((byte)']');

    public void Text(string name, ReadOnlySpan<char> value) {
        Name(name);
        Quote(value);
    }

    public void Text(ReadOnlySpan<char> value) {
        Separate();
        Quote(value);
        _follows = true;
    }

    public void Number(string name, int value) {
        Name(name);
        Digits(value);
    }

    public void Boolean(string name, bool value) {
        Name(name);
        Raw(value ? "true"u8 : "false"u8);
    }

    public void Null(string name) {
        Name(name);
        Raw("null"u8);
    }

    public void Span(string name, SourceSpan span) {
        StartObject(name);
        Range(span);
        EndObject();
    }

    public void Range(SourceSpan span) {
        Number("start", span.Start);
        Number("length", span.Length);
    }

    /// <summary>A number with two decimals: for a coordinate, finer than a pixel at 4x.</summary>
    public void Decimal(string name, double value) {
        Name(name);
        long hundredths = double.IsFinite(value) ? (long)Math.Round(Math.Clamp(value, -1e9, 1e9) * 100) : 0;
        if (hundredths < 0) {
            Raw("-"u8);
            hundredths = -hundredths;
        }
        Digits(hundredths / 100);
        int rest = (int)(hundredths % 100);
        if (rest == 0)
            return;
        Span<byte> end = Room(3);
        (end[0], end[1], end[2]) = ((byte)'.', (byte)('0' + (rest / 10)), (byte)('0' + (rest % 10)));
        _length += 3;
    }

    /// <summary>Ends the answer, and gives it.</summary>
    public byte[] Finish() {
        EndObject();
        return _text.AsSpan(0, _length).ToArray();
    }

    void IBufferWriter<byte>.Advance(int count) => _length += count;
    Memory<byte> IBufferWriter<byte>.GetMemory(int sizeHint) {
        Room(Math.Max(sizeHint, 1));
        return _text.AsMemory(_length);
    }
    Span<byte> IBufferWriter<byte>.GetSpan(int sizeHint) => Room(Math.Max(sizeHint, 1));

    private void Open(byte bracket) {
        Room(1)[0] = bracket;
        _length++;
        _follows = false;
    }

    private void Close(byte bracket) {
        Room(1)[0] = bracket;
        _length++;
        _follows = true;
    }

    private void Separate() {
        if (_follows)
            Raw(","u8);
    }

    private void Name(string name) {
        // The names are few, short and ASCII: a loop costs less than an encoder in WebAssembly.
        Span<byte> room = Room(name.Length + 4);
        int at = 0;
        if (_follows)
            room[at++] = (byte)',';
        room[at++] = (byte)'"';
        foreach (char letter in name)
            room[at++] = (byte)letter;
        room[at++] = (byte)'"';
        room[at++] = (byte)':';
        _length += at;
        _follows = true;
    }

    private void Quote(ReadOnlySpan<char> value) {
        // Every letter may need a \u form of six bytes.
        Span<byte> room = Room((value.Length * 6) + 2);
        int at = 0;
        room[at++] = (byte)'"';
        for (int i = 0; i < value.Length; i++) {
            char c = value[i];
            if (c is '"' or '\\') {
                room[at++] = (byte)'\\';
                room[at++] = (byte)c;
            }
            else if (c is >= ' ' and < '\u0080') {
                room[at++] = (byte)c;
            }
            else if (c >= '\u0080' && Rune.DecodeFromUtf16(value[i..], out Rune rune, out int letters) == OperationStatus.Done) {
                at += rune.EncodeToUtf8(room[at..]);
                i += letters - 1;
            }
            else {
                (room[at], room[at + 1], room[at + 2], room[at + 3]) = ((byte)'\\', (byte)'u', Hex(c >> 12), Hex(c >> 8));
                (room[at + 4], room[at + 5]) = (Hex(c >> 4), Hex(c));
                at += 6;
            }
        }
        room[at++] = (byte)'"';
        _length += at;

        static byte Hex(int digit) {
            return "0123456789abcdef"u8[digit & 15];
        }
    }

    private void Digits(long value) {
        Utf8Formatter.TryFormat(value, Room(20), out int written);
        _length += written;
    }

    private void Raw(ReadOnlySpan<byte> text) {
        text.CopyTo(Room(text.Length));
        _length += text.Length;
    }

    private Span<byte> Room(int count) {
        if (_text.Length - _length < count)
            Array.Resize(ref _text, Math.Max(_text.Length * 2, _length + count));
        return _text.AsSpan(_length);
    }
}
