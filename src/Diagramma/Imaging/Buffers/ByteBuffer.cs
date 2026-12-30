namespace Diagramma.Imaging.Buffers;

/// <summary>
/// Owned, reusable byte storage: an <see cref="IBufferWriter{T}"/> for PNG output. <see cref="Clear"/> keeps the
/// capacity, so encoding into the same buffer again allocates nothing once it has grown.
/// </summary>
internal sealed class ByteBuffer : IBufferWriter<byte> {
    private GrowableBuffer<byte> _bytes;

    /// <summary>Creates a buffer with an initial capacity.</summary>
    public ByteBuffer(int capacity = 4096) {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        _bytes = new GrowableBuffer<byte>(capacity);
    }

    /// <summary>Bytes written.</summary>
    public int Length => _bytes.Length;
    /// <summary>The bytes written so far. Overwritten after <see cref="Clear"/>.</summary>
    public ReadOnlySpan<byte> Span => _bytes.Span;
    /// <summary>The bytes written so far, as memory.</summary>
    public ReadOnlyMemory<byte> Memory => _bytes.Memory;

    /// <summary>Forgets the content and keeps the capacity.</summary>
    public void Clear() => _bytes.Clear();

    /// <inheritdoc/>
    public void Advance(int count) => _bytes.Advance(count);

    /// <inheritdoc/>
    public Memory<byte> GetMemory(int sizeHint = 0) => _bytes.GetMemory(sizeHint);

    /// <inheritdoc/>
    public Span<byte> GetSpan(int sizeHint = 0) => _bytes.GetSpan(sizeHint);

    /// <summary>Copies the content to a new array.</summary>
    public byte[] ToArray() => Span.ToArray();
}

/// <summary>
/// The growing array under <see cref="ByteBuffer"/> and <see cref="SixelPayload"/>: what an <see cref="IBufferWriter{T}"/>
/// does, as a struct its owner holds in a field, so the owner's calls stay direct. It doubles, from 256 at least.
/// </summary>
internal struct GrowableBuffer<T>(int capacity = 0) {
    private T[] _items = capacity == 0 ? [] : new T[capacity];

    public int Length { get; private set; }
    public readonly ReadOnlySpan<T> Span => _items.AsSpan(0, Length);
    public readonly ReadOnlyMemory<T> Memory => _items.AsMemory(0, Length);

    public void Clear() => Length = 0;

    public void Advance(int count) {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > _items.Length - Length)
            throw new InvalidOperationException("Advanced past the requested buffer.");
        Length += count;
    }

    public Memory<T> GetMemory(int sizeHint) {
        Ensure(sizeHint);
        return _items.AsMemory(Length);
    }

    public Span<T> GetSpan(int sizeHint) {
        Ensure(sizeHint);
        return _items.AsSpan(Length);
    }

    private void Ensure(int sizeHint) {
        int needed = checked(Length + Math.Max(sizeHint, 1));
        if (needed > _items.Length)
            Array.Resize(ref _items, Math.Max(needed, Math.Max(256, _items.Length * 2)));
    }
}

/// <summary>What a stream that only takes writes has: every other member refuses.</summary>
internal abstract class WriteOnlyStream : Stream {
    public sealed override bool CanRead => false;
    public sealed override bool CanSeek => false;
    public sealed override bool CanWrite => true;
    public sealed override long Length => throw new NotSupportedException();
    public sealed override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public sealed override void Flush() {
    }
    public sealed override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public sealed override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public sealed override void SetLength(long value) => throw new NotSupportedException();
    public sealed override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
    public abstract override void Write(ReadOnlySpan<byte> buffer);
}

/// <summary>A write-only stream over an <see cref="IBufferWriter{T}"/>, so <c>ZLibStream</c> can target one.</summary>
internal sealed class BufferWriterStream(IBufferWriter<byte> output) : WriteOnlyStream {
    public override void Write(ReadOnlySpan<byte> buffer) {
        buffer.CopyTo(output.GetSpan(buffer.Length));
        output.Advance(buffer.Length);
    }
}
