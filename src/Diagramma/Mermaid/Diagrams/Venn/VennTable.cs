using System.Linq;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>
/// The venn diagram as text, as Mermaid 13 writes it (diagram-venn's ascii.ts): a table with a row per <c>set</c> and
/// <c>union</c> in source order, a column per set marking the sets each row is in (<c>●</c>, <c>x</c> in ASCII), its size (with
/// <c>(default)</c> when the source gave none), and the <c>text</c> notes of each region beside it. A note on a region with no
/// entry adds a row for it. The last title, else the front matter's, is the first line. The circles have no text form.
/// </summary>
internal static class VennTable {
    private sealed class Row(string[] members, string[] label, string size) {
        internal readonly string[] Members = members;
        internal readonly string[] Label = label;
        internal readonly string Size = size;
        internal readonly List<string[]> Notes = [];
    }

    internal static bool Arrange(MermaidDocument document, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        string[]? title = null;
        var rows = new List<Row>();
        var regions = new Dictionary<string, Row>(StringComparer.Ordinal);
        var columns = new List<(string Id, string[] Label)>();
        var named = new HashSet<string>(StringComparer.Ordinal);
        SourceSpan style = default;
        bool styled = false;
        var labels = new TextDrops.Labels(document, ThemeReader.MarkdownAlwaysOn(document));
        for (int row = 1; row < document.NodeCount; row++) {
            var node = new SyntaxNode(document, row);
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title: {
                    // The last title with text, else the front matter's (D218).
                    SourceSpan span = new Title(node).TextSpan;
                    labels.Check(span, document.Text(span));
                    string[] lines = Lines(LabelMarkup.Decode(document, null, document.Text(span)));
                    if (lines.Length > 0)
                        title = lines;
                    break;
                }
                case SyntaxKind.VennArea: {
                    if (rows.Count == MermaidLimits.MaxNodes)
                        return document.Fail(node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MermaidLimits.MaxNodes, "rows", host: false));
                    var area = new VennArea(node);
                    string[] members = Members(area.Members);
                    string key = string.Join('\n', members);
                    double? written = area.Size;
                    double size = written is { } value && value >= 0 && double.IsFinite(value * value) ? value : written is null ? 10.0 / (members.Length * members.Length) : 0;
                    if (area.HasLabel)
                        labels.Check(node.Span, area.Label, area.LabelForm == TextForm.Quoted);
                    string label = area.HasLabel && area.Label.Length > 0 ? LabelMarkup.Decode(document, null, Breaks(MermaidText.WithoutComments(area.Label)), quoted: area.LabelForm == TextForm.Quoted) : members.Length == 1 ? Own(area, members[0]) : string.Join(" + ", members.Select(static id => Decode(id)));
                    var entry = new Row(members, Lines(label), written is null ? string.Concat(Format(size, precise: false), " (default)") : Format(size, precise: true));
                    rows.Add(entry);
                    regions.TryAdd(key, entry);
                    if (members.Length == 1 && named.Add(members[0]))
                        columns.Add((members[0], Lines(Own(area, members[0]))));
                    break;
                }
                case SyntaxKind.VennText: {
                    var text = new VennText(node);
                    string[] members = Members(text.TryGetArea(out VennArea owner) ? owner.Members : text.Members);
                    string key = string.Join('\n', members);
                    if (!regions.TryGetValue(key, out Row? region)) {
                        region = new Row(members, Lines(string.Join(" + ", members.Select(static id => Decode(id)))), string.Empty);
                        rows.Add(region);
                        regions.Add(key, region);
                    }
                    bool quoted = (text.HasLabel ? text.LabelForm : text.IdForm) == TextForm.Quoted;
                    labels.Check(node.Span, text.HasLabel ? text.Label : text.Id, quoted);
                    region.Notes.Add(Lines(LabelMarkup.Decode(document, null, Breaks(MermaidText.WithoutComments(text.HasLabel ? text.Label : text.Id)), quoted: quoted)));
                    break;
                }
                case SyntaxKind.VennStyle:
                    if (!styled)
                        (styled, style) = (true, node.Span);
                    break;
            }
        }
        if (title is null && caption is not null && Lines(caption) is { Length: > 0 } heading)
            title = heading;
        labels.Finish();
        // Text output has no colours: every style statement is lost (Mermaid's TextColours).
        if (styled)
            TextDrops.Warn(document, style, "support for some visual styling");
        string ascii = Draw(title, rows, columns, ascii: true).Write();
        return Draw(title, rows, columns, ascii: false).Arrange(document, ascii, out scene);
    }

    /// <summary>The member ids of a region as Mermaid keeps them: sorted by UTF-16 code unit, a repeat kept (<c>union A,A</c> is <c>A + A</c>).</summary>
    /// <summary>The name of a set that has no label, as the set's label.</summary>
    private static string Own(VennArea area, string id) =>
        LabelMarkup.Decode(area.Node.Document, null, id, quoted: HasQuotedName(area));

    /// <summary>Whether the name of a set is written in double quotes, which <see cref="VennMember.Name"/> leaves out.</summary>
    internal static bool HasQuotedName(VennArea area) {
        foreach (VennMember member in area.Members)
            return member.NameForm == TextForm.Quoted;
        return false;
    }

    private static string[] Members(SyntaxChildren<VennMember> members) {
        var ids = new List<string>();
        foreach (VennMember member in members)
            ids.Add(member.Name.ToString());
        ids.Sort(StringComparer.Ordinal);
        return [.. ids];
    }

    /// <summary>A label's lines as Mermaid lays them out in cells, not wrapped.</summary>
    /// <summary>A carriage return as a line break, as Mermaid's cell layout reads it (decoding would make it a space, as SVG text does).</summary>
    private static ReadOnlySpan<char> Breaks(ReadOnlySpan<char> text) =>
        text.IndexOf('\r') < 0 ? text : text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static string[] Lines(string text) => [.. TextDrops.Lines(text)];

    private static int Width(string[] lines) {
        int widest = 0;
        foreach (string line in lines)
            widest = Math.Max(widest, TerminalCells.Measure(line));
        return widest;
    }

    /// <summary>
    /// A size as Mermaid writes it: as JavaScript prints the number written, or a default one to four significant digits
    /// (<c>formatSize</c>).
    /// </summary>
    private static string Format(double size, bool precise) {
        if (!precise && size != Math.Floor(size))
            size = double.Parse(size.ToString("G4", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        Span<char> digits = stackalloc char[64];
        return digits[..JavaScriptNumber.Write(size, digits)].ToString();
    }

    /// <summary>Writes a label's lines from (<paramref name="x"/>, <paramref name="y"/>); returns the row after them.</summary>
    private static int Label(CellSketch sketch, int x, int y, string[] lines) {
        foreach (string line in lines)
            sketch.Text(x, y++, line);
        return y;
    }

    private static CellSketch Draw(string[]? title, List<Row> rows, List<(string Id, string[] Label)> columns, bool ascii) {
        var sketch = new CellSketch(ascii);
        int top = title is null ? 0 : Label(sketch, 0, 0, title);
        if (rows.Count == 0)
            return sketch;
        sketch.Text(0, top, "Region");
        int x = 6;
        foreach (Row row in rows)
            x = Math.Max(x, Width(row.Label));
        x += 2;
        int headerEnd = top + 1;
        var at = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach ((string id, string[] label) in columns) {
            at[id] = x;
            headerEnd = Math.Max(headerEnd, Label(sketch, x, top, label));
            x += Math.Max(1, Width(label)) + 2;
        }
        sketch.Text(x, top, "Size");
        int sizeX = x, noteX = x + 4;
        bool notes = false;
        foreach (Row row in rows) {
            noteX = Math.Max(noteX, x + TerminalCells.Measure(row.Size));
            notes |= row.Notes.Count > 0;
        }
        noteX += 2;
        if (notes)
            sketch.Text(noteX, top, "Text");
        int y = headerEnd;
        foreach (Row row in rows) {
            int bottom = Label(sketch, 0, y, row.Label);
            foreach (string member in row.Members) {
                if (at.TryGetValue(member, out int column))
                    sketch.Put(column, y, ascii ? 'x' : '●');
            }
            sketch.Text(sizeX, y, row.Size);
            int noteY = y;
            foreach (string[] note in row.Notes)
                noteY = Label(sketch, noteX, noteY, note);
            y = Math.Max(y + 1, Math.Max(bottom, noteY));
        }
        return sketch;
    }
}
