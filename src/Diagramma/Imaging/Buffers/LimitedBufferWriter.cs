namespace Diagramma.Imaging.Buffers;

/// <summary>Counts what goes into <paramref name="output"/> and throws before more than <paramref name="limit"/> bytes are in it.</summary>
internal sealed class LimitedBufferWriter(IBufferWriter<byte> output, long limit) : IBufferWriter<byte> {
    private long _left = limit;

    /// <inheritdoc/>
    public void Advance(int count) {
        if (count > _left)
            throw MermaidException.TooLarge(SecurityProfile.SvgTooLong);
        output.Advance(count);
        _left -= count;
    }

    /// <inheritdoc/>
    public Memory<byte> GetMemory(int sizeHint = 0) => output.GetMemory(sizeHint);

    /// <inheritdoc/>
    public Span<byte> GetSpan(int sizeHint = 0) => output.GetSpan(sizeHint);
}
