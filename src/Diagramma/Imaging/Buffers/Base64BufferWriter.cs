using System.Buffers.Text;

namespace Diagramma.Imaging.Buffers;

/// <summary>Streams encoded binary chunks into UTF-8 base64, retaining only pooled scratch and two carry bytes.</summary>
internal sealed class Base64BufferWriter(IBufferWriter<byte> output) : IBufferWriter<byte>, IDisposable {
    private byte[]? _buffer;
    private byte _first, _second;
    private int _carry;

    public Memory<byte> GetMemory(int sizeHint = 0) {
        Reserve(sizeHint);
        return _buffer;
    }

    public Span<byte> GetSpan(int sizeHint = 0) {
        Reserve(sizeHint);
        return _buffer;
    }

    private void Reserve(int sizeHint) {
        ArgumentOutOfRangeException.ThrowIfNegative(sizeHint);
        int length = Math.Max(4096, sizeHint);
        if (_buffer is not null && _buffer.Length >= length)
            return;
        if (_buffer is not null)
            ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = ArrayPool<byte>.Shared.Rent(length);
    }

    public void Advance(int count) {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
            return;
        if (_buffer is null || count > _buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(count));
        ReadOnlySpan<byte> bytes = _buffer.AsSpan(0, count);
        if (_carry > 0) {
            Span<byte> first = stackalloc byte[3];
            first[0] = _first;
            first[1] = _second;
            int take = Math.Min(3 - _carry, bytes.Length);
            bytes[..take].CopyTo(first[_carry..]);
            int ready = _carry + take;
            if (ready < 3) {
                (_first, _second, _carry) = (first[0], first[1], ready);
                return;
            }
            Encode(first);
            bytes = bytes[take..];
            _carry = 0;
        }
        int whole = bytes.Length / 3 * 3;
        Encode(bytes[..whole]);
        bytes = bytes[whole..];
        _carry = bytes.Length;
        if (_carry > 0)
            _first = bytes[0];
        if (_carry > 1)
            _second = bytes[1];
    }

    internal void Complete() {
        if (_carry > 0) {
            Span<byte> tail = stackalloc byte[2];
            (tail[0], tail[1]) = (_first, _second);
            Encode(tail[.._carry]);
            _carry = 0;
        }
    }

    private void Encode(ReadOnlySpan<byte> bytes) {
        if (bytes.IsEmpty)
            return;
        int length = (bytes.Length + 2) / 3 * 4;
        OperationStatus status = Base64.EncodeToUtf8(bytes, output.GetSpan(length), out _, out int written);
        if (status != OperationStatus.Done)
            throw new InvalidOperationException("Base64 output buffer was too small.");
        output.Advance(written);
    }

    public void Dispose() {
        if (_buffer is not null)
            ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = null;
        _carry = 0;
    }
}
