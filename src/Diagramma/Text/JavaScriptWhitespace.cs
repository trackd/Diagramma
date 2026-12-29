namespace Diagramma.Text;

internal static class JavaScriptWhitespace {
    internal static bool IsSpace(char value) =>
        value == '\ufeff' || (value != '\u0085' && char.IsWhiteSpace(value));
    internal static bool IsJsonSpace(char value) =>
        value is ' ' or '\t' or '\r' or '\n';

    internal static ReadOnlySpan<char> TrimStart(ReadOnlySpan<char> text) {
        int start = 0;
        while (start < text.Length && IsSpace(text[start]))
            start++;
        return text[start..];
    }

    internal static ReadOnlySpan<char> TrimEnd(ReadOnlySpan<char> text) {
        int end = text.Length;
        while (end > 0 && IsSpace(text[end - 1]))
            end--;
        return text[..end];
    }
}
