using System.Buffers;
using System.Text;

namespace Diagramma.Imaging.Buffers;

/// <summary>
/// UTF-8 written into pooled chunks and read back once as a string: growing never copies what is written, as
/// <see cref="ByteBuffer"/>'s doubling does, and the chunks go back to the pool. A sequence that a chunk ends in the
/// middle of moves to the next one, so every chunk decodes on its own to what <see cref="Encoding.UTF8"/> gives for
/// all the bytes in one span.
/// </summary>
internal sealed class Utf8Chunks : IBufferWriter<byte>, IDisposable {
    private const int ChunkSize = 1 << 16, MaxChunkSize = 1 << 20;
    private readonly List<(byte[] Bytes, int Length)> _full = [];
    private byte[] _current = [];
    private int _used;

    /// <inheritdoc/>
    public void Advance(int count) {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > _current.Length - _used)
            throw new InvalidOperationException("Advanced past the requested buffer.");
        _used += count;
    }

    /// <inheritdoc/>
    public Memory<byte> GetMemory(int sizeHint = 0) {
        Ensure(sizeHint);
        return _current.AsMemory(_used);
    }

    /// <inheritdoc/>
    public Span<byte> GetSpan(int sizeHint = 0) {
        Ensure(sizeHint);
        return _current.AsSpan(_used);
    }

    /// <summary>How many bytes have been written.</summary>
    public long Length {
        get {
            long length = _used;
            foreach ((_, int count) in _full)
                length += count;
            return length;
        }
    }

    /// <summary>The bytes written, decoded as UTF-8.</summary>
    public override string ToString() {
        if (_full.Count == 0)
            return Encoding.UTF8.GetString(_current.AsSpan(0, _used));
        long length = Encoding.UTF8.GetCharCount(_current.AsSpan(0, _used));
        foreach ((byte[] bytes, int count) in _full)
            length += Encoding.UTF8.GetCharCount(bytes.AsSpan(0, count));
        return string.Create(checked((int)length), this, static (chars, chunks) => {
            int at = 0;
            foreach ((byte[] bytes, int count) in chunks._full)
                at += Encoding.UTF8.GetChars(bytes.AsSpan(0, count), chars[at..]);
            Encoding.UTF8.GetChars(chunks._current.AsSpan(0, chunks._used), chars[at..]);
        });
    }

    /// <summary>Gives the chunks back to the pool.</summary>
    public void Dispose() {
        foreach ((byte[] bytes, _) in _full)
            ArrayPool<byte>.Shared.Return(bytes);
        _full.Clear();
        if (_current.Length > 0)
            ArrayPool<byte>.Shared.Return(_current);
        _current = [];
        _used = 0;
    }

    private void Ensure(int sizeHint) {
        int needed = Math.Max(sizeHint, 1);
        if (_current.Length - _used >= needed)
            return;
        int keep = IncompleteTail(_current.AsSpan(0, _used));
        int carried = _used - keep;
        // Each chunk twice the last, up to a mebibyte: a large drawing takes a few rents from the pool, not one per 64 KiB.
        int size = _current.Length == 0 ? ChunkSize : (int)Math.Min(MaxChunkSize, 2L * _current.Length);
        byte[] next = ArrayPool<byte>.Shared.Rent(Math.Max(checked(needed + carried), size));
        _current.AsSpan(keep, carried).CopyTo(next);
        if (keep > 0)
            _full.Add((_current, keep));
        else if (_current.Length > 0)
            ArrayPool<byte>.Shared.Return(_current);
        (_current, _used) = (next, carried);
    }

    /// <summary>Where a multi-byte sequence starts that <paramref name="bytes"/> end before it is complete, else their length.</summary>
    private static int IncompleteTail(ReadOnlySpan<byte> bytes) {
        for (int back = 1; back <= 3 && back <= bytes.Length; back++) {
            byte b = bytes[^back];
            if ((b & 0xC0) == 0x80)
                continue;
            int length = b >= 0xF0 ? 4 : b >= 0xE0 ? 3 : b >= 0xC0 ? 2 : 1;
            return length > back ? bytes.Length - back : bytes.Length;
        }
        return bytes.Length;
    }
}
