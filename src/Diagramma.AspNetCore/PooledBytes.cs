using System.Buffers;

namespace Diagramma.AspNetCore;

/// <summary>What is written, in blocks of the shared pool, each twice the last: growing copies nothing, and no two blocks have the same size.</summary>
internal sealed class PooledBytes : IBufferWriter<byte>, IDisposable {
    private const int FirstBlock = 1 << 15;
    private readonly List<(byte[] Bytes, int Length)> _full = [];
    private byte[] _current = [];
    private int _used;

    internal long Length { get; private set; }

    /// <summary>How many blocks there are.</summary>
    internal int Count => _full.Count + 1;

    internal ReadOnlyMemory<byte> this[int block] => block < _full.Count ? _full[block].Bytes.AsMemory(0, _full[block].Length) : _current.AsMemory(0, _used);

    /// <inheritdoc/>
    public void Advance(int count) {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _current.Length - _used);
        _used += count;
        Length += count;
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

    /// <summary>Gives the blocks back to the pool.</summary>
    public void Dispose() {
        foreach ((byte[] bytes, _) in _full)
            ArrayPool<byte>.Shared.Return(bytes);
        _full.Clear();
        if (_current.Length > 0)
            ArrayPool<byte>.Shared.Return(_current);
        _current = [];
        (_used, Length) = (0, 0);
    }

    private void Ensure(int sizeHint) {
        if (_current.Length - _used >= Math.Max(sizeHint, 1))
            return;
        byte[] next = ArrayPool<byte>.Shared.Rent(Math.Max(sizeHint, _current.Length == 0 ? FirstBlock : (int)Math.Min(Array.MaxLength, 2L * _current.Length)));
        if (_current.Length > 0)
            _full.Add((_current, _used));
        (_current, _used) = (next, 0);
    }
}
