using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>
/// Kanban scene path: parse into a <see cref="MermaidDocument"/>, then draw the columns side by side (wrapping to more rows when
/// narrow) with their cards stacked inside. Metadata adds a line per entry, and priority colours the card's border. Renderer limits
/// are 3xx diagnostics.
/// </summary>
internal static partial class KanbanLayout {
    internal const int MinWidth = 12;

    private sealed class Column(Node node) {
        /// <summary>What makes a column written again the same one: its id, or its text without one.</summary>
        internal required string Key { get; init; }
        internal readonly Node Header = node;
        internal readonly List<Node> Cards = [];
        internal List<PixelTextLine>? Runs;
        internal int Height;
    }

    private sealed class CardDetails(string title, List<PixelTextLine>? runs) {
        internal string Title = title;
        internal List<PixelTextLine>? TitleRuns = runs, AssignedRuns, TicketRuns;
        internal string? Assigned, Ticket, Priority;
        /// <summary>The ticket as written, which the link names.</summary>
        internal string? TicketId;
        internal SourceSpan TicketSpan;
        internal int TicketStart;
        internal string? TicketField;
    }

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) => Read(document, width, null, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        float? padding = KanbanConfiguration.KanbanGeometry(document).Padding;
        var chart = new PixelChart(padding.HasValue ? options with { Margin = padding.Value } : options, caption);
        bool drawn = Read(document, 80, chart, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, PixelChart? chart, out TextScene? scene) {
        scene = null;
        // A metadata value's unquoted text, one at a time: a stackalloc in the loop would have this method fully optimised on a cold start.
        Buffer128<char> quotedBuffer = default;
        if (chart is null && document.HasErrors)
            return false;
        var columns = new List<Column>();
        int open = -1; // the column that cards are added to
        Dictionary<Node, CardDetails>? details = chart is not null ? [] : null;
        Node? item = null;
        bool metadata = false;
        int text = 0;
        int classCount = 0;
        SourceSpan keyword = default;
        // Mermaid reads this type's labels as markdown. A name without a shape, a ticket's or a person's is drawn as written.
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "kanban", byDefault: true);
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.KanbanDiagram:
                    keyword = document.Data<KanbanDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.StyleClassReference when chart is not null && item is not null:
                    SceneStyle style = item.Style;
                    bool applied = HostClassStyles.Apply(document, current.Span, ref style, chart.Options.ClassResolver, ref classCount, chart.Options.MaxStyleEntries);
                    item.Style = style;
                    if (!applied)
                        return false;
                    break;
                case SyntaxKind.StyleClassReference:
                    HostClassStyles.Unresolved(document, current.Span);
                    break;
                case SyntaxKind.Setting when item is not null: {
                    var setting = new Setting(new SyntaxNode(document, row));
                    if (!setting.Name.Equals("icon", StringComparison.OrdinalIgnoreCase))
                        break;
                    SetIcon(document, chart, item, document.Text(setting.ValueSpan), setting.ValueSpan, current.Span);
                    break;
                }
                case SyntaxKind.KanbanColumn:
                case SyntaxKind.KanbanCard: {
                    ref KanbanItemData data = ref document.Data<KanbanItemData>(row);
                    if (data.Ordinal > (chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes))
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes, "columns and cards", chart is not null));
                    ReadOnlySpan<char> raw = MermaidLabelText.LineFeeds(CutText.Cooked(document.Text(data.Label)), dropBlankLines: chart is not null);
                    (string label, List<PixelTextLine>? runs) = MermaidLabelText.ReadText(document, data.Label, raw,
                        markdown && (data.HasBrackets || !MermaidLabelText.IsName(raw)), unquote: data.HasBrackets);
                    if (label.Length == 0 && data.HasBrackets && Decode(raw).Trim('"').Length > 0)
                        label = " "; // blanks between quotes are a label in Mermaid
                    if (label.Length == 0 || !ValidDiagramLabel(label))
                        return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
                    bool column = current.Kind == SyntaxKind.KanbanColumn;
                    (metadata, text) = (false, label.Length);
                    // A column without an id has its text as its id (diagram-kanban parser.ts addItem).
                    ReadOnlySpan<char> own = data.Id.IsEmpty ? raw.Trim() : document.Text(data.Id);
                    if (data.Id.IsEmpty && own is ['"', .. var inner, '"'])
                        own = inner.Trim();
                    if (column && Written(columns, own) is var same and >= 0) {
                        // Mermaid keeps one column per id: a repeated column takes its cards into the first, and one
                        // written with a shape gives it its label (Mermaid 13 D855).
                        (open, item) = (same, columns[same].Header);
                        if (data.HasBrackets)
                            (item.Label, columns[same].Runs) = (label, runs);
                        break;
                    }
                    string id = data.Id.IsEmpty ? "$kanban" + data.Ordinal.ToString(CultureInfo.InvariantCulture) : document.Text(data.Id).ToString();
                    item = new Node(id) { Label = label, Shape = column ? ShapeKind.Cluster : ShapeKind.RoundedRectangle, LeftText = !column, SourceSpan = current.Span };
                    if (column) {
                        open = columns.Count;
                        columns.Add(new(item) { Runs = runs, Key = own.SequenceEqual(label) ? label : own.ToString() });
                    }
                    else {
                        columns[open].Cards.Add(item);
                        details?.Add(item, new(label, runs));
                    }
                    break;
                }
                case SyntaxKind.KanbanMetadata: {
                    ref KanbanMetadataData data = ref document.Data<KanbanMetadataData>(row);
                    // Mermaid reads each value with JavaScript truthiness: a falsy one changes nothing.
                    if (Falsy(document, data.Value))
                        break;
                    bool ofColumn = document.Row(current.Parent).Kind == SyntaxKind.KanbanColumn;
                    // A key Mermaid 13 does not define, and a column's metadata other than its label and icon, change nothing it draws;
                    // an icon is dropped from text with a warning (diagram-kanban ascii/warnings.ts).
                    if (data.Kind == KanbanMetadataKind.Unknown || (ofColumn && data.Kind != KanbanMetadataKind.Label)) {
                        if (chart is null && document.Text(data.Key) is "icon")
                            TextDrops.Warn(document, current.Span, "icons (::icon() and @{ icon })");
                        else if (document.Text(data.Key) is "icon")
                            SetIcon(document, chart, item!, YamlValue(document, data.Value, quotedBuffer), data.Value, current.Span);
                        else
                            document.Report(DiagnosticSeverity.Info, current.Span, DiagnosticCode.NotRendered);
                        break;
                    }
                    ReadOnlySpan<char> written = YamlValue(document, data.Value, quotedBuffer);
                    // A priority that is not a string keeps its source text; other values are read as JavaScript writes them.
                    string? list = data.Kind == KanbanMetadataKind.Priority ? null : FlowList(written);
                    bool singleQuoted = data.Value.Start > 0 && document.SourceText[data.Value.Start - 1] == '\'';
                    ReadOnlySpan<char> source = list is null || singleQuoted ? list : Unquote(list);
                    (string value, List<PixelTextLine>? runs) = list is null ? new(Decode(written), null)
                        : MermaidLabelText.ReadText(document, data.Value, MermaidLabelText.LineFeeds(source, dropBlankLines: chart is not null), markdown && (data.Kind == KanbanMetadataKind.Label || !MermaidLabelText.IsName(source)));
                    if (value.Length == 0 || !ValidDiagramLabel(value))
                        return document.FailOnce(data.Value, DiagnosticCode.InvalidLabelText);
                    if (data.Kind == KanbanMetadataKind.Label) {
                        // Only the text changes: the lines other metadata added stay.
                        item!.Label = value + (metadata ? item.Label[text..] : string.Empty);
                        if (ofColumn)
                            columns[open].Runs = runs;
                        if (details is not null && details.TryGetValue(item, out CardDetails? card)) {
                            card.TicketStart += value.Length - text;
                            (card.Title, card.TitleRuns) = (value, runs);
                        }
                        text = value.Length;
                        break;
                    }

                    metadata = true;
                    if (details is not null && details.TryGetValue(item!, out CardDetails? cardDetails)) {
                        switch (data.Kind) {
                            case KanbanMetadataKind.Assigned:
                                (cardDetails.Assigned, cardDetails.AssignedRuns) = (value, runs);
                                break;
                            case KanbanMetadataKind.Ticket:
                                (cardDetails.Ticket, cardDetails.TicketRuns) = (value, runs);
                                cardDetails.TicketId = Decode(source, unquote: false, markdown: false);
                                cardDetails.TicketSpan = data.Value;
                                cardDetails.TicketStart = item!.Label.Length + 1;
                                cardDetails.TicketField = document.Text(data.Key).ToString() + ": " + value;
                                break;
                            case KanbanMetadataKind.Priority:
                                cardDetails.Priority = value;
                                break;
                        }
                    }
                    if (data.Kind == KanbanMetadataKind.Priority) {
                        // Mermaid 13 draws a card whose priority it does not know, with a warning and no priority mark.
                        if (value is not ("Very High" or "High" or "Medium" or "Low" or "Very Low"))
                            document.Report(DiagnosticSeverity.Warning, data.Value, DiagnosticCode.InvalidValue);
                        if (chart is null && value is "Very High" or "High" or "Low" or "Very Low")
                            item!.Style = new() { Stroke = TextColor.Of(value is "Very High" or "High" ? 0xe45756 : 0x54a24b) };
                    }

                    item!.Label += "\n" + document.Text(data.Key).ToString() + ": " + value;
                    break;
                }
            }
        }

        // Mermaid draws an empty canvas; the terminal has nothing to show.
        if (columns.Count == 0)
            return chart is not null ? chart.Finish(chart.Margin * 2, chart.Begin(null) + chart.Margin) : document.FailOnce(keyword, DiagnosticCode.EmptyDiagram);
        if (chart is not null)
            return Draw(document, chart, columns, details!, KanbanConfiguration.KanbanGeometry(document).SectionWidth, KanbanConfiguration.KanbanTicketUrl(document));
        return (width >= MinWidth && Draw(document, columns, width, out scene)) || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    /// <summary>A single-quoted YAML value's text, where <c>''</c> stands for one quote.</summary>
    /// <summary>
    /// Whether a metadata value is falsy in JavaScript once YAML reads it: empty, a null,
    /// <c>false</c>, a zero or NaN (Mermaid's <c>if (doc.label)</c>).
    /// </summary>
    private static void SetIcon(MermaidDocument document, PixelChart? chart, Node item, ReadOnlySpan<char> reference, SourceSpan value, SourceSpan span) {
        if (chart is not null && PixelIcons.Resolve(reference, value, chart.Options.IconResolver, out DiagramIcon icon)) {
            (item.IconGlyph, item.IconFace, item.IconFallback) = (icon.Glyph, icon.Face, false);
        }
        else {
            (item.IconGlyph, item.IconFace, item.IconFallback) = (null, null, !reference.Trim().IsEmpty);
            HostClassStyles.Unresolved(document, span);
        }
    }

    private static bool Falsy(MermaidDocument document, SourceSpan value) {
        ReadOnlySpan<char> text = document.Text(value);
        if (text.IsEmpty)
            return true; // `''`, or nothing: YAML's null
        if (text is "\"\"")
            return true;
        if (value.Start > 0 && document.SourceText[value.Start - 1] == '\'')
            return false; // a quoted string that is not empty
        return text switch {
            "~" or "null" or "Null" or "NULL" or "false" or "False" or "FALSE" or ".nan" or ".NaN" or ".NAN" => true,
            _ => Zero(text),
        };

        // YAML 1.2 core schema integers and floats whose value is zero: 0, -0, +0.0, 0e5, 0x0, 0o0.
        static bool Zero(ReadOnlySpan<char> text) {
            if (text[0] is '+' or '-')
                text = text[1..];
            if (text.Length > 2 && text[0] == '0' && text[1] is 'x' or 'o')
                return !text[2..].ContainsAnyExcept('0');
            int digits = 0;
            int i = 0;
            for (; i < text.Length && text[i] is (>= '0' and <= '9') or '.'; i++) {
                if (text[i] is not '.' and not '0')
                    return false;
                if (text[i] != '.')
                    digits++;
            }
            if (digits == 0 || text[..i].Count('.') > 1)
                return false;
            if (i == text.Length)
                return true;
            if (text[i] is not ('e' or 'E'))
                return false;
            ReadOnlySpan<char> exponent = text[(i + 1)..];
            if (!exponent.IsEmpty && exponent[0] is '+' or '-')
                exponent = exponent[1..];
            return !exponent.IsEmpty && !exponent.ContainsAnyExcept(MermaidText.Digits);
        }
    }

    /// <summary>A value with the escapes of its YAML quotes decoded; double quotes stay around it, for the callers to take off.</summary>
    private static ReadOnlySpan<char> YamlValue(MermaidDocument document, SourceSpan value, Span<char> scratch) {
        ReadOnlySpan<char> text = document.Text(value);
        if (text is ['"', .., '"'] && text.Contains('\\'))
            return YamlQuoted.TryRead(text[1..^1], '"', out string? decoded) && decoded is not null ? $"\"{decoded}\"" : text;
        if (value.Start == 0 || document.SourceText[value.Start - 1] != '\'' || !text.Contains("''", StringComparison.Ordinal))
            return text;
        Span<char> buffer = text.Length <= scratch.Length ? scratch : new char[text.Length];
        int length = 0;
        for (int at = 0; at < text.Length; at++) {
            buffer[length++] = text[at];
            if (text[at] == '\'' && at + 1 < text.Length && text[at + 1] == '\'')
                at++;
        }
        return buffer[..length];
    }

    /// <summary>
    /// A flow list <c>[a, 'b']</c> as JavaScript's <c>String()</c> writes the array YAML reads: its items joined with <c>,</c>.
    /// Any other value as it is.
    /// </summary>
    private static string FlowList(ReadOnlySpan<char> value) {
        if (value.Length < 2 || value[0] != '[' || value[^1] != ']')
            return value.ToString();
        var builder = TextBufferWriter.Rent();
        try {
            ReadOnlySpan<char> rest = value[1..^1];
            bool first = true;
            while (true) {
                int comma = rest.IndexOf(',');
                ReadOnlySpan<char> item = (comma < 0 ? rest : rest[..comma]).Trim();
                if (comma < 0 && item.IsEmpty && !first)
                    break;
                if (!first)
                    builder.Write(',');
                if (item.Length >= 2 && item[0] is '"' or '\'' && item[^1] == item[0])
                    item = item[1..^1];
                builder.Write(item is "null" or "~" ? [] : item);
                first = false;
                if (comma < 0)
                    break;
                rest = rest[(comma + 1)..];
            }
            return builder.ToString();
        }
        finally {
            TextBufferWriter.Return(builder);
        }
    }

    /// <summary>The column whose written id is <paramref name="id"/>, or -1.</summary>
    private static int Written(List<Column> columns, ReadOnlySpan<char> id) {
        for (int i = 0; i < columns.Count; i++) {
            if (id.SequenceEqual(columns[i].Key))
                return i;
        }
        return -1;
    }

    private static bool Draw(MermaidDocument document, List<Column> columns, int width, out TextScene? scene) {
        scene = null;
        int perRow = (int)Math.Min(columns.Count, Math.Max(1, (width + 2L) / 18));
        int columnWidth = Math.Min(40, (Math.Min(width, 240) - ((perRow - 1) * 2)) / perRow);
        int canvasWidth = (columnWidth * perRow) + ((perRow - 1) * 2);
        int height = 0;
        for (int i = 0; i < columns.Count; i++) {
            Column column = columns[i];
            if (!Wrap(column.Header.Label, columnWidth - 2, column.Header.Lines))
                return false;
            column.Height = column.Header.Lines.Count + 3;
            foreach (Node card in column.Cards) {
                if (!Wrap(card.Label, columnWidth - 6, card.Lines))
                    return false;
                column.Height += card.Lines.Count + 3;
            }

            if (i % perRow == 0)
                height += 2;
            if ((i + 1) % perRow == 0 || i == columns.Count - 1) {
                int first = i - (i % perRow);
                int rowHeight = 0;
                for (int j = first; j <= i; j++)
                    rowHeight = Math.Max(rowHeight, columns[j].Height);
                height += rowHeight;
            }
        }

        height -= 2;
        if (!MermaidLimits.FitsText(canvasWidth, height))
            return false;
        var canvas = new CellCanvas(canvasWidth, height);
        int y = 0;
        for (int i = 0; i < columns.Count; i += perRow) {
            int rowHeight = 0;
            for (int j = i; j < Math.Min(columns.Count, i + perRow); j++)
                rowHeight = Math.Max(rowHeight, columns[j].Height);
            for (int j = i; j < Math.Min(columns.Count, i + perRow); j++) {
                Column column = columns[j];
                column.Header.X = (j - i) * (columnWidth + 2);
                column.Header.Y = y;
                canvas.Node(column.Header, columnWidth, rowHeight);
                int cardY = y + column.Header.Lines.Count + 2;
                foreach (Node card in column.Cards) {
                    card.X = column.Header.X + 2;
                    card.Y = cardY;
                    canvas.Node(card, columnWidth - 4, card.Lines.Count + 2);
                    cardY += card.Lines.Count + 3;
                }
            }

            y += rowHeight + 2;
        }

        if (!canvas.TryBuild(out string cells))
            return false;
        scene = canvas.Scene(document.Source, cells);
        return true;
    }
}
