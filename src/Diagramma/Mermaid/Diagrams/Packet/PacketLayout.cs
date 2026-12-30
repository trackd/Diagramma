using Diagramma.Mermaid.Diagrams.Flowchart;
using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Scenes.SceneComposer;
using Node = Diagramma.Layout.Cells.GraphLayout.Node;

namespace Diagramma.Mermaid.Diagrams.Packet;

/// <summary>
/// Packet scene path: parse into a <see cref="MermaidDocument"/>, then draw the fields as rows of 32, 16, 8 or 4 bits (whatever
/// fits three columns per bit). A field whose range or label does not fit its cell shows a reference letter and a legend line.
/// Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class PacketLayout {
    internal const int MinWidth = 12;
    internal const int MaxBit = 4095;
    private const string References = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    /// <summary>
    /// Writes the reference of the field at <paramref name="index"/> into <paramref name="into"/> (at least three characters, as
    /// a packet has at most 10,000 fields by default) and returns its length: one character of <see cref="References"/> for the
    /// first 64 fields, then two (<c>AA</c>, <c>AB</c>, ...), then three, so every field has its own.
    /// </summary>
    internal static int WriteReference(int index, Span<char> into) {
        int length = 1;
        for (int rest = (index / References.Length) - 1; rest >= 0; rest = (rest / References.Length) - 1)
            length++;
        for (int k = length - 1, rest = index; k >= 0; k--, rest = (rest / References.Length) - 1)
            into[k] = References[rest % References.Length];
        return length;
    }

    /// <summary>
    /// <paramref name="before"/>, the bits and the label. Not interpolated: once the JIT has optimised it, an interpolated string
    /// can box the numbers for a while.
    /// </summary>
    private static string BitRange(string before, int start, int end, string between, string label) {
        Span<char> bits = stackalloc char[23];
        start.TryFormat(bits, out int length, provider: CultureInfo.InvariantCulture);
        bits[length++] = '-';
        end.TryFormat(bits[length..], out int written, provider: CultureInfo.InvariantCulture);
        return string.Concat(before, bits[..(length + written)], between, label);
    }

    /// <summary>The reference of the field at <paramref name="index"/> (<see cref="WriteReference"/>).</summary>
    internal static string Reference(int index) {
        Buffer16<char> buffer = default;
        return new string(buffer[..WriteReference(index, buffer)]);
    }

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) => Read(document, width, null, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        bool drawn = Read(document, 80, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, PixelChart? chart, out TextScene? scene) {
        scene = null;
        // A field label's unescaped text, one at a time: a stackalloc in the loop would have this method fully optimised on a cold start.
        Buffer128<char> labelBuffer = default;
        if (chart is null && document.HasErrors)
            return false;
        string? title = null;
        var fields = new List<(int Start, int End, string Label)>();
        var fieldSpans = chart is null ? null : new List<SourceSpan>();
        SourceSpan keyword = default;
        bool truncated = false;
        // Every field counts against the limit, drawn or past the bit cap: the host node limit in pixels (Mermaid 13
        // limits.spec.ts), Mermaid 13's default in text.
        int counted = 0, limit = chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.PacketDiagram:
                    keyword = document.Data<PacketDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    LabelWarnings.CheckWritten(document, text);
                    title = LabelMarkup.Decode(document, chart, document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.PacketField: {
                    if (++counted > limit)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(limit, "fields", chart is not null));
                    ref PacketFieldData data = ref document.Data<PacketFieldData>(row);
                    if (truncated)
                        break;
                    // Mermaid draws up to its row cap and warns that the bits past it are not drawn; this renderer's cap is lower.
                    int end = data.End;
                    if (end > MaxBit) {
                        truncated = true;
                        document.Report(DiagnosticSeverity.Warning, data.Bounds, DiagnosticCode.ValueOutOfRange);
                        if (data.Start > MaxBit)
                            break;
                        end = MaxBit;
                    }
                    LabelWarnings.CheckWritten(document, data.Label);
                    var written = MermaidText.UnescapeLangium(MermaidText.WithoutComments(document.Text(data.Label)[1..^1]), labelBuffer, lineFeeds: true, writtenBreaks: true);
                    // Pixels leave out blank lines, and a carriage return ends a line (core/src/text/label-source.ts labelSource).
                    string label = LabelMarkup.Decode(document, chart, chart is null ? written : AgentflowLabelLines.Read(written), unquote: false, quoted: true);
                    if (!ValidDiagramLabel(label))
                        return document.Fail(data.Label, DiagnosticCode.InvalidLabelText);
                    fields.Add((data.Start, end, label));
                    fieldSpans?.Add(current.Span);
                    break;
                }
            }
        }

        if (fields.Count == 0 && chart is not null)
            return chart.Empty(title);
        if (fields.Count == 0)
            return SceneComposer.TitleAlone(document, title, keyword, width, out scene);
        if (chart is not null)
            return Draw(chart, fields, fieldSpans!, title, PacketConfiguration.PacketGeometry(document),
                PacketConfiguration.PacketPaint(document, chart.Options));
        return (width >= MinWidth && Draw(document, fields, title, width, out scene)) || document.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    private static bool Draw(MermaidDocument document, List<(int Start, int End, string Label)> fields, string? title, int width, out TextScene? scene) {
        scene = null;
        int previous = fields[^1].End;
        int columns = Math.Min(width, 160);
        // `packet.bitsPerRow`, `bitOrder` and `showBits` as Mermaid 13's text reads them (diagram-packet ascii.ts): the rows hold the
        // configured bits, however wide that draws; without one, 32 bits or as many as fit three columns a bit.
        PacketConfiguration.PacketSettings settings = PacketConfiguration.PacketGeometry(document);
        bool showBits = settings.ShowBits ?? true, descending = settings.Descending ?? false;
        int bitsPerRow = settings.BitsPerRow ?? 32;
        if (settings.BitsPerRow is null) {
            while ((columns - 1) / bitsPerRow < 3 && bitsPerRow > 4)
                bitsPerRow /= 2;
        }
        else
            columns = Math.Max(columns, (2 * bitsPerRow) + 1);
        int rows = (previous / bitsPerRow) + 1;
        var pieces = new List<(Node Node, int Width)>();
        var legends = new List<string>();
        for (int i = 0; i < fields.Count; i++) {
            (int start, int end, string label) = fields[i];
            bool legend = false;
            for (int row = start / bitsPerRow; row <= end / bitsPerRow; row++) {
                int first = Math.Max(start, row * bitsPerRow);
                int last = Math.Min(end, (row * bitsPerRow) + bitsPerRow - 1);
                // Descending, bit 0 is a row's rightmost and a range is written from its high bit.
                int left = descending ? bitsPerRow - 1 - (last % bitsPerRow) : first % bitsPerRow;
                int x = left * (columns - 1) / bitsPerRow;
                int right = (left + last - first + 1) * (columns - 1) / bitsPerRow;
                int cellWidth = right - x + 1;
                string range = !showBits ? string.Empty : first == last ? first.ToString(CultureInfo.InvariantCulture)
                    : descending ? string.Create(CultureInfo.InvariantCulture, $"{last}-{first}") : string.Create(CultureInfo.InvariantCulture, $"{first}-{last}");
                var lines = new List<string>();
                if (!Wrap(label, cellWidth - 2, lines))
                    return false;
                var node = new Node("$bits" + first) { X = x, Y = row * 5, Label = label };
                if (lines.Count > 1 || TerminalCells.Measure(range) > cellWidth - 2) {
                    legend = true;
                    node.Lines.Add(Reference(i));
                }
                else {
                    if (showBits)
                        node.Lines.Add(range);
                    node.Lines.AddRange(lines);
                }

                pieces.Add((node, cellWidth));
            }

            string listed = legend ? label.Replace('\n', ' ') : label;
            if (legend && !Wrap(!showBits ? string.Create(CultureInfo.InvariantCulture, $"{Reference(i)}: {listed}")
                    : descending ? string.Create(CultureInfo.InvariantCulture, $"{Reference(i)}: {end}-{start} {listed}")
                    : string.Create(CultureInfo.InvariantCulture, $"{Reference(i)}: {start}-{end} {listed}"), columns, legends))
                return false;
        }

        int height = (rows * 5) + (legends.Count == 0 ? 0 : legends.Count + 1);
        if (!MermaidLimits.FitsText(columns, height))
            return false;
        var canvas = new CellCanvas(columns, height);
        foreach ((Node node, int cellWidth) in pieces)
            canvas.Node(node, cellWidth, 5);
        // The side two neighbours of a row share joins both their tops and bottoms.
        for (int i = 1; i < pieces.Count; i++) {
            Node left = pieces[i - 1].Item1, right = pieces[i].Item1;
            if (left.Y != right.Y || left.X + pieces[i - 1].Item2 - 1 != right.X)
                continue;
            canvas.Put(right.X, right.Y, '┬');
            canvas.Put(right.X, right.Y + 4, '┴');
        }
        for (int i = 0; i < legends.Count; i++)
            canvas.Label(0, (rows * 5) + 1 + i, legends[i]);
        return canvas.TryBuild(out string cells) && Caption(canvas.Scene(document.Source, cells), title, width, out scene);
    }
}
