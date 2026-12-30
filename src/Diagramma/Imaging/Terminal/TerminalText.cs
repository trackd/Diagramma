namespace Diagramma.Imaging.Terminal;

/// <summary>
/// The text every terminal protocol writes: literals, decimal numbers and base64. Generic on the writer, so a struct or
/// sealed writer is called directly and no call goes through <see cref="IBufferWriter{T}"/> unless the caller holds one.
/// </summary>
internal static class TerminalText {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Write<TWriter>(TWriter output, char value) where TWriter : IBufferWriter<char> {
        output.GetSpan(1)[0] = value;
        output.Advance(1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Write<TWriter>(TWriter output, ReadOnlySpan<char> value) where TWriter : IBufferWriter<char> {
        value.CopyTo(output.GetSpan(value.Length));
        output.Advance(value.Length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Write<TWriter>(TWriter output, int value) where TWriter : IBufferWriter<char> {
        value.TryFormat(output.GetSpan(11), out int written, default, CultureInfo.InvariantCulture);
        output.Advance(written);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Write<TWriter>(TWriter output, uint value) where TWriter : IBufferWriter<char> {
        value.TryFormat(output.GetSpan(10), out int written, default, CultureInfo.InvariantCulture);
        output.Advance(written);
    }

    /// <summary>Writes a number that is not negative into a span the caller sized, and returns its length.</summary>
    internal static int Digits(Span<char> buffer, int value) {
        int length = 1;
        for (int rest = value; rest >= 10; rest /= 10)
            length++;
        for (int i = length - 1; i >= 0; i--, value /= 10)
            buffer[i] = (char)('0' + (value % 10));
        return length;
    }

    /// <summary>Writes bytes as base64, padded: a caller that writes in pieces passes multiples of three until the last.</summary>
    internal static void Base64<TWriter>(TWriter output, ReadOnlySpan<byte> bytes) where TWriter : IBufferWriter<char> {
        Span<char> target = output.GetSpan(((bytes.Length + 2) / 3) * 4);
        Convert.TryToBase64Chars(bytes, target, out int written);
        output.Advance(written);
    }
}
