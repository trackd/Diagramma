namespace Diagramma.Sixel;

/// <summary>
/// Owned, reusable replay storage for one encoded frame. Encode straight into it
/// (it is an <see cref="IBufferWriter{T}"/>); <see cref="Clear"/> keeps the capacity.
/// </summary>
internal sealed class SixelPayload : IBufferWriter<char> {
    private Imaging.Buffers.GrowableBuffer<char> _characters = new(0);
    public int Length => _characters.Length;
    /// <summary>The span as written.</summary>
    public ReadOnlySpan<char> Span => _characters.Span;

    public void Clear() => _characters.Clear();

    public void Advance(int count) => _characters.Advance(count);

    public Memory<char> GetMemory(int sizeHint = 0) => _characters.GetMemory(sizeHint);

    public Span<char> GetSpan(int sizeHint = 0) => _characters.GetSpan(sizeHint);

    public override string ToString() => new(Span);
}
