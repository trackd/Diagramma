using System.Buffers;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// The links of a label (Mermaid 13's core/src/text/link-label.ts): <c>&lt;a href target title&gt;</c>, and <c>[text](url "title")</c>
/// where markdown is read. The URL is checked as a click statement's is (core/src/svg/url.ts <c>checkUrl</c>); one it refuses
/// draws its text plain with <see cref="DiagnosticCode.UrlRefused"/>. Text output has no links and warns <see cref="DiagnosticCode.AsciiDropped"/> once.
/// </summary>
internal static class LabelLinks {
    private const string AsciiMessage = "Text output has no links (<a>): shown as plain text.";

    /// <summary>The link of the <c>&lt;a&gt;</c> tag <paramref name="tag"/>, or null when it names no URL or a refused one.</summary>
    internal static LabelLink? Html(ReadOnlySpan<char> tag) {
        if (LabelImages.Ascii)
            return null;
        LabelImages.Attributes written = LabelImages.Read(tag);
        return Resolve(LabelImages.Value(written.Href, written.HasHref), Target(written.Target.Trim()), LabelImages.Value(written.Title, written.HasTitle));
    }

    /// <summary>The link of a markdown link whose text ends at the <c>]</c> <paramref name="close"/> and which ends before <paramref name="end"/>.</summary>
    internal static LabelLink? Markdown(ReadOnlySpan<char> source, int close, int stop, int end) {
        if (LabelImages.Ascii)
            return null;
        LabelImages.Tail(source, close + 2, stop, end, new StringBuilder(), out string destination, out string? title);
        return Resolve(destination, "_blank", title);
    }

    private static LabelLink? Resolve(string? url, string target, string? title) =>
        url is not null && url.Trim() is { Length: > 0 } written && SvgLinks.Check(written, relativeOnly: false) is { } safe ? new(safe, target, title) : null;

    // An unknown target is left out, and a link without one opens beside the drawing (checkLinkTarget, resolveLink).
    private static string Target(ReadOnlySpan<char> written) => written switch {
        "_self" => "_self",
        "_parent" => "_parent",
        "_top" => "_top",
        _ => "_blank",
    };

    /// <summary>Mermaid 13's warnings for the links of one label: a refused URL's, or in text output one for the document.</summary>
    internal static void Check(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text, bool markdown) {
        // ZenUML text and plain sequence text show links as written (RichLabel).
        if (!(markdown && text.Contains("](", StringComparison.Ordinal)) && !text.Contains("<a", StringComparison.OrdinalIgnoreCase)
            || document.Parser is ZenUmlParser || !markdown && document.Parser is SequenceParser)
            return;
        int[]? brackets = null;
        bool open = false;
        foreach (Range range in text.SplitAny('\r', '\n')) {
            ReadOnlySpan<char> line = text[range];
            brackets?.AsSpan(0, line.Length).Clear();
            for (int at = 0; at < line.Length; at++) {
                switch (line[at]) {
                    case '\\' when markdown:
                        at++;
                        break;
                    case '`' when markdown && line[(at + 1)..].IndexOf('`') is var tick and > 0:
                        at += tick + 1;
                        break;
                    case '<' when RichLabel.Anchor(line, at, out int end, out bool closing) && closing == open:
                        open = !closing;
                        if (open)
                            FoundHtml(document, span, line[at..end]);
                        at = end - 1;
                        break;
                    case '!' when markdown && at + 1 < line.Length && line[at + 1] == '[':
                        at++;
                        break;
                    case '[' when markdown && !open:
                        if (brackets is null) {
                            brackets = ArrayPool<int>.Shared.Rent(text.Length);
                            brackets.AsSpan(0, line.Length).Clear();
                        }
                        if (RichLabel.Link(line, at, line.Length, brackets, out int close, out int next)) {
                            LabelImages.Tail(line, close + 2, line.Length, next, new StringBuilder(), out string destination, out _);
                            Found(document, span, destination);
                            at = next - 1;
                        }
                        break;
                }
            }
        }
        if (brackets is not null)
            ArrayPool<int>.Shared.Return(brackets);

    }

    private static void FoundHtml(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> tag) {
        LabelImages.Attributes written = LabelImages.Read(tag);
        if (!Found(document, span, LabelImages.Value(written.Href, written.HasHref)) || written.Target.Trim() is not { Length: > 0 } target
            || target is "_self" or "_blank" or "_parent" or "_top")
            return;
        Report(document, span, DiagnosticCode.LinkTargetDropped,
            $"Link target \"{target[..Math.Min(target.Length, 100)]}\" was dropped: use _self, _blank, _parent or _top.", once: false);
    }

    /// <summary>Warns for a link's URL, and says whether the label has the link.</summary>
    private static bool Found(MermaidDocument document, SourceSpan span, string? url) {
        if (url?.Trim() is not { Length: > 0 } written)
            return false;
        bool text = LabelImages.Ascii;
        if (!text && SvgLinks.Check(written, relativeOnly: false) is not null)
            return true;
        Report(document, span, text ? DiagnosticCode.AsciiDropped : DiagnosticCode.UrlRefused, text ? AsciiMessage : LabelImages.RefusedLinkMessage(written), once: text);
        return false;
    }

    private static void Report(MermaidDocument document, SourceSpan span, DiagnosticCode code, string message, bool once) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Message == message && (once || diagnostic.Span == span))
                return;
        }
        document.Report(DiagnosticSeverity.Warning, span, code, message, default);
    }
}
