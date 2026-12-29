using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Web;

/// <summary>Writes the JSON the page gets. Half of a surrogate pair stays what it was, so that a source comes back unchanged.</summary>
internal sealed class JsonOutput : IDisposable {
    // The page takes this as JSON only, never as HTML, so quotes and angle brackets need no \u form.
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, SkipValidation = true };
    private readonly ArrayBufferWriter<byte> _buffer = new(4096);

    public JsonOutput() => Writer = new Utf8JsonWriter(_buffer, Options);

    public Utf8JsonWriter Writer { get; }

    public void Text(string name, ReadOnlySpan<char> value) {
        Writer.WritePropertyName(name);
        Text(value);
    }

    public void Text(ReadOnlySpan<char> value) {
        if (!HasLoneSurrogate(value)) {
            Writer.WriteStringValue(value);
            return;
        }
        var raw = new StringBuilder(value.Length + 16).Append('"');
        for (int i = 0; i < value.Length; i++) {
            char c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                raw.Append(c).Append(value[++i]);
            else if (c is '"' or '\\')
                raw.Append('\\').Append(c);
            else if (c < ' ' || char.IsSurrogate(c))
                raw.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:x4}");
            else
                raw.Append(c);
        }
        Writer.WriteRawValue(raw.Append('"').ToString(), skipInputValidation: true);
    }

    public void Span(string name, SourceSpan span) {
        Writer.WriteStartObject(name);
        Range(span);
        Writer.WriteEndObject();
    }

    public void Range(SourceSpan span) {
        Writer.WriteNumber("start", span.Start);
        Writer.WriteNumber("length", span.Length);
    }

    /// <summary>A coordinate; two decimals are finer than a pixel at 4x.</summary>
    public void Coordinate(string name, float value) =>
        Writer.WriteNumber(name, float.IsFinite(value) ? Math.Round((decimal)Math.Clamp(value, -1e9f, 1e9f), 2) : 0);

    public string Finish() {
        Writer.Flush();
        return Encoding.UTF8.GetString(_buffer.WrittenSpan);
    }

    public void Dispose() => Writer.Dispose();

    private static bool HasLoneSurrogate(ReadOnlySpan<char> value) {
        int at = value.IndexOfAnyInRange('\uD800', '\uDFFF');
        for (; at >= 0 && at < value.Length; at++) {
            if (!char.IsSurrogate(value[at]))
                continue;
            if (!char.IsHighSurrogate(value[at]) || at + 1 == value.Length || !char.IsLowSurrogate(value[at + 1]))
                return true;
            at++;
        }
        return false;
    }
}
