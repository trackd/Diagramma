using System.Buffers;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Json;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Sequence;

internal static class SequenceLabelText {
    /// <summary>The visible text of a label, without its markdown marks; see <see cref="TryReadMarkdown"/>.</summary>
    internal static string Read(MermaidDocument document, SourceSpan span, TextForm form, bool alwaysOn) =>
        TryReadMarkdown(document, span, form, alwaysOn, out _, out string plain) ? plain : Decode(document, span, form);

    /// <summary>
    /// Reads a label Mermaid 13 draws as markdown: one written as a quoted markdown string (<c>"`…`"</c>), or any under
    /// <c>markdownAlwaysOn</c>; and any other whose tags give its words a style. A label with math is markdown only when it says so
    /// itself: markdown would take TeX's escapes.
    /// <paramref name="runs"/> is null when <paramref name="plain"/> is all there is.
    /// </summary>
    internal static bool TryReadMarkdown(MermaidDocument document, SourceSpan span, TextForm form, bool alwaysOn, out List<PixelTextLine>? runs, out string plain) {
        runs = null;
        plain = string.Empty;
        ReadOnlySpan<char> text = document.Text(span).Trim();
        bool marked = form == TextForm.Plain && text is ['"', '`', .. var inner, '`', '"'] && !inner.Contains('`');
        LabelWarnings.Check(document, span, marked ? text[2..^2] : text, marked || alwaysOn);
        // With ImageLabels on, a plain label that holds an `<img>` is read for it, as Mermaid 13 reads every label's images.
        if (!marked && !alwaysOn && form == TextForm.Plain && LabelImages.On && text.Contains("<img", StringComparison.OrdinalIgnoreCase)
            && RichLabel.TryReadSequence(CutText.Cooked(text).AsMemory(), out var images, out plain)) {
            runs = images;
            return true;
        }
        if (!marked && !alwaysOn && text.Contains('<')
            && RichLabel.TryReadTags(form == TextForm.Plain ? CutText.Cooked(text) : Cook(document, span, form), sequence: true, out var tagged, out plain)) {
            runs = tagged;
            return true;
        }
        if (text.IsEmpty || !marked && (!alwaysOn || MermaidLabelText.HasMath(text)))
            return false;
        string source = marked ? CutText.Cooked(text[2..^2]) : form == TextForm.Plain ? CutText.Cooked(text) : Cook(document, span, form);
        if (!MermaidLabelText.NeedsMarkup(source, true)) {
            plain = SyntaxReader.Decode(source, unquote: false);
            return true;
        }
        if (!RichLabel.TryRead(source, true, out var lines, out plain))
            return true;
        MermaidLabelText.SpaceTabs(lines);
        plain = plain.Replace('\t', ' ');
        runs = lines;
        return true;
    }

    /// <summary>A YAML alias without its escapes.</summary>
    private static string Cook(MermaidDocument document, SourceSpan span, TextForm form) {
        var writer = TextBufferWriter.Rent();
        try {
            var reader = new YamlFlowText(document.Text(new(span.Start - 1, span.Length + 2)),
                form == TextForm.Quoted ? DataEncoding.YamlDouble : DataEncoding.YamlSingle);
            while (reader.MoveNext(out char unit))
                writer.Write(unit);
            return writer.ToString();
        }
        finally {
            TextBufferWriter.Return(writer);
        }
    }

    internal static string Decode(MermaidDocument document, SourceSpan span, TextForm form) {
        ReadOnlySpan<char> raw = document.Text(span);
        if (raw.Contains("%%", StringComparison.Ordinal))
            return SyntaxReader.Decode((form == TextForm.Plain ? CutText.Cooked(raw) : CutText.Cooked(Cook(document, span, form))).Replace('\t', ' '), unquote: false, markdown: false);
        bool escaped = form != TextForm.Plain && raw.IndexOf(form == TextForm.Quoted ? '\\' : '\'') >= 0;
        if (!escaped && !raw.Contains('\t'))
            return SyntaxReader.Decode(raw, unquote: false, markdown: false);
        return DecodeUnits(document, span, form, raw, escaped);
    }

    /// <summary>
    /// <see cref="Decode"/>'s copy with escapes applied and tabs as spaces, apart from it so that only this path zeroes its fixed
    /// scratch (a stackalloc would have the loops compiled fully optimised on a cold start).
    /// </summary>
    private static string DecodeUnits(MermaidDocument document, SourceSpan span, TextForm form, ReadOnlySpan<char> raw, bool escaped) {
        char[]? rented = null;
        Buffer256<char> decodedBuffer = default;
        Span<char> decoded = raw.Length <= 256 ? decodedBuffer[..raw.Length] : (rented = ArrayPool<char>.Shared.Rent(raw.Length));
        try {
            int written = 0;
            if (escaped) {
                var reader = new YamlFlowText(document.Text(new(span.Start - 1, span.Length + 2)),
                    form == TextForm.Quoted ? DataEncoding.YamlDouble : DataEncoding.YamlSingle);
                while (reader.MoveNext(out char unit))
                    decoded[written++] = unit == '\t' ? ' ' : unit;
            }
            else {
                foreach (char unit in raw)
                    decoded[written++] = unit == '\t' ? ' ' : unit;
            }
            return SyntaxReader.Decode(decoded[..written], unquote: false, markdown: false);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }
}
