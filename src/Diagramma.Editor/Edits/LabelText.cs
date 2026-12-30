using Diagramma.Mermaid;

namespace Diagramma.Editor.Edits;

/// <summary>
/// A label as Mermaid needs it written. The library's builders know what each place would read as syntax, so a builder writes
/// the label into a small diagram, and the text is taken from there.
/// </summary>
internal static class LabelText {
    /// <summary>The label between double quotes. HTML tags that <paramref name="old"/> had stay tags.</summary>
    public static string Quoted(string label, ReadOnlySpan<char> old = default) => $"\"{Inside(label, old)}\"";

    // A builder writes no label that is the id.
    public static string Inside(string label, ReadOnlySpan<char> old = default) =>
        KeepTags(Between(MermaidDiagram.Flowchart().Node(label == "x" ? "y" : "x", label).ToMermaid(), "[\"", "\"]"), old);

    /// <summary>The label of an entity or its group: a <c>%</c> or a backslash ends that one for Mermaid.</summary>
    public static string Entity(string label, ReadOnlySpan<char> old = default) =>
        Inside(label, old).Replace("%", "#37;", StringComparison.Ordinal).Replace("\\", "#92;", StringComparison.Ordinal);

    /// <summary>The label of a link, which stands behind a colon.</summary>
    public static string AfterColon(string type, string label, ReadOnlySpan<char> old = default) => KeepTags(type switch {
        "class" => Between(MermaidDiagram.ClassDiagram().Class("a").Relation("a", "a", label).ToMermaid(), " : ", "\n"),
        "state" => Between(MermaidDiagram.StateDiagram().State("a").Transition("a", "a", label).ToMermaid(), " : ", "\n"),
        "er" => $"\"{Inside(label)}\"",
        _ => Between(MermaidDiagram.Sequence().Participant("a").Message("a", "a", label).ToMermaid(), "a: ", "\n"),
    }, old);

    private static string Between(string source, string before, string after) {
        int start = source.IndexOf(before, StringComparison.Ordinal) + before.Length;
        return source[start..source.LastIndexOf(after, StringComparison.Ordinal)].TrimEnd('\n');
    }

    private static string KeepTags(string written, ReadOnlySpan<char> old) {
        int open;
        while ((open = old.IndexOf('<')) >= 0) {
            old = old[open..];
            int close = old.IndexOf('>');
            if (close < 0)
                break;
            string tag = old[1..close].ToString();
            if (tag.Length > 0 && !tag.Contains('"', StringComparison.Ordinal))
                written = written.Replace($"#lt;{tag}#gt;", $"<{tag}>", StringComparison.Ordinal);
            old = old[(close + 1)..];
        }
        return written;
    }
}
