using System.Text;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Visible field text and optional measured runs; the syntax keeps the original quoted spans.</summary>
internal static class C4BetaLabels {
    internal readonly record struct Field(string Text, List<PixelTextLine>? Runs);

    internal static Field Read(MermaidDocument document, SourceSpan span, TextForm form) =>
        ReadDecoded(document, span, C4BetaText.Decode(document, span), form);

    internal static Field ReadLiteral(MermaidDocument document, SourceSpan span, bool markdown) {
        ReadOnlySpan<char> text = document.Text(span);
        if (text.Length >= 4 && text.StartsWith("\"`") && text.EndsWith("`\"") && !text[2..^2].Contains('`')) {
            text = text[2..^2];
            markdown = true;
        }
        return ReadDecoded(document, span, text.ToString(), markdown ? TextForm.Markdown : TextForm.Plain);
    }

    private static Field ReadDecoded(MermaidDocument document, SourceSpan span, string text, TextForm form) {
        LabelWarnings.Check(document, span, text, (form & TextForm.Markdown) != 0);
        text = MermaidText.OneSpace(MermaidText.ReadBreaks(Lines(text)));
        if (!NeedsMarkup(text, form))
            return new(text, null);
        bool styled = RichLabel.TryRead(text, (form & TextForm.Markdown) != 0, out var runs, out string plain);
        if (styled)
            MermaidLabelText.SpaceTabs(runs);
        return new(plain, styled ? runs : null);
    }

    /// <summary>Written line breaks part lines and make no empty ones, as in Mermaid 13; <c>&lt;br&gt;</c> does.</summary>
    private static string Lines(string text) {
        if (!text.Contains('\n') && !text.Contains("\\n", StringComparison.Ordinal))
            return text;
        var lines = new StringBuilder(text.Length);
        ReadOnlySpan<char> rest = text;
        while (!rest.IsEmpty) {
            int end = rest.IndexOf('\n'), written = rest.IndexOf("\\n", StringComparison.Ordinal);
            bool escape = written >= 0 && (end < 0 || written < end);
            int length = escape ? written : end < 0 ? rest.Length : end;
            ReadOnlySpan<char> line = rest[..length].Trim();
            if (!line.IsEmpty)
                (lines.Length > 0 ? lines.Append('\n') : lines).Append(line);
            rest = rest[Math.Min(rest.Length, length + (escape ? 2 : 1))..];
        }
        return lines.ToString();
    }

    internal static bool NeedsMarkup(ReadOnlySpan<char> text, TextForm form) {
        if (text.IndexOfAny('<', '&', '\t') >= 0 || text.IndexOf("  ") >= 0)
            return true;
        int at = 0;
        while (at < text.Length) {
            int next = text[at..].IndexOf('#');
            if (next < 0)
                break;
            at += next;
            if (MermaidText.HashEntityLength(text[at..]) > 0)
                return true;
            at++;
        }
        return (form & TextForm.Markdown) != 0 && (text.IndexOfAny("*_`\\") >= 0 || text.Contains("- ", StringComparison.Ordinal));
    }

    /// <summary>Appends text to the current logical line; only explicit newlines create another line.</summary>
    internal static void Append(List<PixelTextLine> target, string value, LabelDecoration decoration = LabelDecoration.None) {
        if (target.Count == 0)
            target.Add(new([]));
        int at = 0;
        foreach (Range range in value.AsSpan().Split('\n')) {
            if (at++ > 0)
                target.Add(new([]));
            if (range.Start.Value != range.End.Value)
                target[^1].Runs.Add(new(range.Start.Value == 0 && range.End.Value == value.Length ? value : value[range], decoration));
        }
    }

    internal static void Append(List<PixelTextLine> target, Field field, LabelDecoration decoration = LabelDecoration.None) {
        if (field.Runs is not { Count: > 0 } source) {
            Append(target, field.Text, decoration);
            return;
        }
        if (target.Count == 0)
            target.Add(new([], source[0].Bullet));
        for (int line = 0; line < source.Count; line++) {
            if (line > 0)
                target.Add(new(new List<PixelTextRun>(source[line].Runs.Count), source[line].Bullet));
            foreach (PixelTextRun run in source[line].Runs)
                target[^1].Runs.Add(run with { Decoration = run.Decoration | decoration });
        }
    }
}
