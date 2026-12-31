using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Ordered data tables with connections originating at the row that owns each child.</summary>
internal sealed partial class JsonLayout : IDisposable {
    private sealed class Row(JsonDatum value, string key, string display, PixelText keyText, PixelText text) {
        internal readonly JsonDatum Value = value;
        internal readonly string Key = key;
        internal readonly string Display = display;
        internal readonly PixelText KeyText = keyText, Text = text;
        internal float Top, Height;
        internal int Part, Lane, PaintedPorts;
        internal int Swatch = -1;
        internal bool Folded {
            get => (PaintedPorts & 4) != 0;
            set => PaintedPorts = value ? PaintedPorts | 4 : PaintedPorts & ~4;
        }
    }
    private sealed class Box(JsonDatum value, string path, string name, PixelText? header, int depth, bool open) {
        internal readonly JsonDatum Value = value;
        internal readonly string Path = path;
        /// <summary>The key or index of the row the box leads from; <c>$</c> for the root.</summary>
        internal readonly string Name = name;
        internal readonly PixelText? Header = header;
        internal readonly int Depth = depth;
        internal readonly bool Open = open;
        internal bool Stub;
        /// <summary>The header's text; empty for the root.</summary>
        internal string Title = string.Empty;
        internal readonly List<Row> Rows = [];
        internal float KeyWidth, Width, Height;
        /// <summary>How many rows have a box of their own, and the last of them.</summary>
        internal int Part, Ports, LastLinked;
    }
    private readonly MermaidDocument _document;
    private readonly PixelChart _chart;
    private readonly List<Box> _boxes = [];
    private readonly List<(int From, int Row, int To)> _edges = [];
    private LayeredGraph _graph = new(pooled: true);

    public void Dispose() => _graph.Dispose();

    private HashSet<int>? _folded;
    private HashSet<int>? _expanded;
    private JsonStyles? _styles;
    /// <summary>The front-matter title, the root box's header (diagram-json layout/boxes.ts, D793).</summary>
    private readonly string? _caption;
    /// <summary>
    /// Mermaid 13's lengths (diagram-json layout/metrics.ts <c>JSON_METRICS</c>): beside the text, above and below a row's and a
    /// header's, between the key and value columns. The host's <see cref="PixelLayoutOptions.Padding"/> scales them; its default draws Mermaid's.
    /// </summary>
    private readonly float _padX, _rowPad, _headerPad, _columnGap;
    /// <summary>A swatch and the gap after it, and the room of a folded row's dots.</summary>
    private const float SwatchRoom = 20, FoldRoom = 26;
    /// <summary>Between boxes in a rank and between ranks (<c>spacing</c>), where the host keeps <see cref="PixelLayoutOptions"/>'s own 50.</summary>
    private const float BoxGap = 24, RankGap = 80, HostGap = 50;
    private readonly float _valueWidth;
    private readonly int _collapseDepth;
    private readonly int _maxStyleEntries;
    private readonly JsonAppearance? _appearance;
    private bool _failed;
    private int _nodes;

    private JsonLayout(MermaidDocument document, in LayoutSettings options, string? caption) {
        _document = document;
        LayoutSettings resolved = options;
        if (options.ReadsSourceTheme && !options.JsonThemeResolved && ThemeReader.HasConfiguration(document))
            resolved = ThemeReader.Apply(document, options);
        _appearance = resolved.JsonAppearance;
        LabelFont font = _appearance?.Font ?? resolved.Theme?.Tokens.Font(resolved.Font) ?? resolved.Font;
        if (_appearance is null && font.Face is null && resolved.FontResolver is { } resolver)
            font = font with { Face = resolver.Resolve(font.Family, font.Kind) };
        _chart = new(resolved with { Font = font }, null);
        _caption = caption;
        float scale = MathF.Max(0.6f, options.Padding / 10);
        (_padX, _rowPad, _headerPad, _columnGap) = (14 * scale, 8 * scale, 10 * scale, 16 * scale);
        ThemeReader.JsonSettings settings = ThemeReader.JsonGeometry(document);
        _valueWidth = MathF.Min(options.HasWrapWidth ? options.WrapWidth : float.PositiveInfinity, settings.MaxValueWidth ?? 300);
        _collapseDepth = settings.CollapseDepth ?? int.MaxValue;
        _maxStyleEntries = options.MaxStyleEntries;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        using var renderer = new JsonLayout(document, options, caption);
        scene = renderer._chart.Scene;
        size = default;
        if (!renderer.Boxes(out DiagramDirection direction) || !renderer.Draw(direction))
            return false;
        size = renderer._chart.Size;
        return true;
    }

    /// <summary>
    /// Mermaid 13's text output (diagram-json's ascii.ts): the same boxes laid out in cells, each a frame with its header, a rule under
    /// it and a row per key, keys and values in two columns, with a line from each parent to its child.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        using var renderer = new JsonLayout(document, new LayoutSettings(), null);
        if (!renderer.Boxes(out DiagramDirection direction))
            return false;
        var nodes = new List<Node>(renderer._boxes.Count);
        foreach (Box box in renderer._boxes) {
            var rows = new List<string[]>(box.Rows.Count);
            // A value of several lines takes a table row a line, its key on the first (a table cell is one line).
            foreach (Row row in box.Rows) {
                string key = InCells(row.Key), display = InCells(row.Display);
                foreach (Range line in display.AsSpan().Split('\n')) {
                    rows.Add([key, display[line]]);
                    key = string.Empty;
                }
            }
            nodes.Add(new Node(box.Path) {
                // A table's rows follow its name, a line each (GraphLayout.TableHeader).
                Label = rows.Count > 0 ? string.Concat(InCells(box.Title), new string('\n', rows.Count)) : InCells(box.Title),
                Shape = ShapeKind.Entity,
                Table = rows.Count > 0 ? rows : null,
            });
        }
        var edges = new List<Edge>(renderer._edges.Count);
        foreach ((int from, _, int to) in renderer._edges) {
            if (to >= 0)
                edges.Add(new Edge(from, to, string.Empty, true, false));
        }
        if (!MermaidLimits.FitsCellLayout(document, nodes.Count))
            return false;
        return GraphLayout.Arrange(nodes, edges, DiagramDirections.Keyword(direction).AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
            || document.Fail(renderer._boxes[0].Value.Node.Span, DiagnosticCode.LayoutFailed);
    }

    /// <summary>A text for a terminal, which reads U+0080 to U+009F as controls too: escaped as the others are. A picture has them as they are.</summary>
    private static string InCells(string text) {
        if (!text.AsSpan().ContainsAny(ControlText.Controls))
            return text;
        var escaped = new StringBuilder(text.Length + 8);
        foreach (char unit in text) {
            if (unit is >= '\u0080' and <= '\u009f')
                escaped.Append(CultureInfo.InvariantCulture, $"\\u{(int)unit:x4}");
            else
                escaped.Append(unit);
        }
        return escaped.ToString();
    }

    /// <summary>The boxes and the edges between them, from the root; the views and styles first.</summary>
    private bool Boxes(out DiagramDirection direction) {
        MermaidDocument document = _document;
        JsonLayout renderer = this;
        direction = default;
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>()) {
            if (!diagram.TryGetRoot(out JsonDatum root))
                return false;
            bool styled = false;
            foreach (JsonStatement statement in diagram.Statements) {
                if (statement.Kind == JsonStatementKind.View) {
                    ref JsonStatementData data = ref statement.Data;
                    if (!JsonPath.Resolve(root, document.Text(data.Path), out JsonDatum value) || !Nonempty(value) || (data.Collapsed && value.Node == root.Node)) {
                        document.Report(DiagnosticSeverity.Warning, data.Path, DiagnosticCode.InvalidDataPath);
                    }
                    else if (data.Collapsed) {
                        (renderer._folded ??= []).Add(value.Node.Index);
                        renderer._expanded?.Remove(value.Node.Index);
                    }
                    else {
                        renderer._folded?.Remove(value.Node.Index);
                        if (renderer._collapseDepth != int.MaxValue)
                            (renderer._expanded ??= []).Add(value.Node.Index);
                    }
                }
                else if (statement.Kind != JsonStatementKind.Direction) {
                    styled = true;
                }
            }
            if (styled) {
                renderer._styles = new(document, _maxStyleEntries, renderer._chart.Options);
                if (!renderer._styles.Read(diagram, root))
                    return false;
            }
            renderer.AddBox(root, "$", "$", "$", 0, 0, open: renderer._expanded?.Contains(root.Node.Index) == true);
            direction = diagram.Direction;
            return !renderer._failed;
        }
        return false;
    }

    private void Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        if (!_failed)
            _document.Error(span, code, cap);
        _failed = true;
    }

    /// <summary>Reports a cap of the layout options, with what the whole data has: the boxes are not all known yet.</summary>
    private void FailCap(SourceSpan span, DiagnosticCode code) {
        if (!_failed) {
            int values = 0, collections = 0, references = 0;
            for (int row = 0; row < _document.NodeCount; row++) {
                if (_document.Row(row).Kind != SyntaxKind.JsonDatum)
                    continue;
                var value = new JsonDatum(new SyntaxNode(_document, row));
                values++;
                if (value.Kind == JsonDatumKind.Alias)
                    references++;
                else if (Nonempty(value))
                    collections++;
            }
            _document.Report(DiagnosticSeverity.Error, span, code, code == DiagnosticCode.TooManyEdges
                ? string.Create(CultureInfo.InvariantCulture, $"This drawing has more than the {_chart.Options.MaxEdges:N0} links that PixelLayoutOptions.MaxEdges allows: the data has {collections:N0} collections and {references:N0} references.")
                : string.Create(CultureInfo.InvariantCulture, $"This drawing has more than the {_chart.Options.MaxNodes:N0} boxes and rows that PixelLayoutOptions.MaxNodes allows: the data has {values:N0} values, {collections:N0} of them collections."), default);
        }
        _failed = true;
    }

    private PixelText Text(string text, SourceSpan span, bool bold = false, bool value = false, bool block = false, LabelFont? font = null, float? lineHeight = null) {
        if (text.Length > _chart.Options.MaxLabelLength) {
            Fail(span, DiagnosticCode.TextTooLong, Cap.Length(_chart.Options.MaxLabelLength, "A value", host: true, text.Length));
            return new(ReadOnlyMemory<char>.Empty, _chart.Font, 1, bold);
        }
        // Mermaid 13 wraps a value only (layout.ts); a host's width, or a key or header over 512 characters, breaks those too, as in a class box.
        float width = value ? _valueWidth : _chart.Options.HasWrapWidth || text.Length > 512 ? _chart.Options.WrapWidth : float.PositiveInfinity;
        return new(text.AsMemory(), font ?? _chart.Font, width, bold, lineHeight: lineHeight, breakLongWords: true, preserveWhitespace: block, literal: true);
    }

    private int AddBox(JsonDatum value, string path, string name, string header, int depth, int paintDepth, bool stub = false, bool open = false) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (_failed)
            return -1;
        if (depth > _chart.Options.MaxDepth) {
            Fail(value.Node.Span, DiagnosticCode.NestingTooDeep, Cap.Depth(_chart.Options.MaxDepth, "Values", host: true));
            return -1;
        }
        if (_nodes++ >= _chart.Options.MaxNodes) {
            FailCap(value.Node.Span, DiagnosticCode.TooManyNodes);
            return -1;
        }
        int index = _boxes.Count;
        bool headerBold = ((_styles?.Decoration(value, true, LabelDecoration.Bold) ?? LabelDecoration.Bold) & LabelDecoration.Bold) != 0;
        LabelFont headerFont = Spaced(_styles?.Font(value, true, _chart.Font) ?? _chart.Font, _styles?.For(value, true) ?? default);
        float? headerLeading = _styles?.LineHeight(value, true, headerFont.Size)?.Resolve(headerFont.Size);
        string title = path == "$" ? _caption ?? string.Empty : Display(header);
        var box = new Box(value, path, name, path == "$" && title.Length == 0 ? null : Text(title, value.Node.Span, headerBold, font: headerFont, lineHeight: headerLeading), paintDepth, open) { Stub = stub, Title = title };
        _boxes.Add(box);
        if (stub) {
            box.Width = (box.Header?.Size.X ?? 0) + (_padX * 2) + FoldRoom;
            box.Height = HeaderHeight(box);
            return index;
        }
        if (value.Kind == JsonDatumKind.Object) {
            foreach (JsonMember member in value.Members) {
                if (member.TryGetValue(out JsonDatum child)) {
                    if (member.KeyLength > _chart.Options.MaxLabelLength) {
                        Fail(member.RawKeySpan, DiagnosticCode.TextTooLong, Cap.Length(_chart.Options.MaxLabelLength, "A key", host: true, member.KeyLength));
                        break;
                    }
                    string key = member.GetKeyText();
                    AddRow(box, child, DisplayString(key), key);
                    Child(index, box.Rows.Count - 1, child, path, key, depth + 1);
                }
                if (_failed)
                    break;
            }
        }
        else if (value.Kind == JsonDatumKind.Array) {
            int item = 0;
            foreach (JsonDatum child in value.Items) {
                string key = item.ToString(CultureInfo.InvariantCulture);
                AddRow(box, child, key, key);
                Child(index, box.Rows.Count - 1, child, path, key, depth + 1);
                item++;
                if (_failed)
                    break;
            }
        }
        if (box.Rows.Count == 0)
            AddRow(box, value, string.Empty);
        box.Width = (box.Header?.Size.X ?? 0) + (_padX * 2);
        float values = 0;
        foreach (Row row in box.Rows) {
            box.KeyWidth = MathF.Max(box.KeyWidth, row.KeyText.Size.X);
            values = MathF.Max(values, row.Text.Size.X + (row.Swatch < 0 ? 0 : SwatchRoom) + (row.Folded ? FoldRoom : 0));
        }
        if (box.KeyWidth > 0)
            box.KeyWidth += _columnGap;
        box.Width = MathF.Max(box.Width, box.KeyWidth + values + (_padX * 2));
        box.Height = HeaderHeight(box);
        foreach (Row row in box.Rows) {
            row.Top = box.Height;
            row.Height = MathF.Max(row.KeyText.Size.Y, row.Text.Size.Y) + (_rowPad * 2);
            box.Height += row.Height;
        }
        return index;
    }

    private float HeaderHeight(Box box) => box.Header is { } header ? header.Size.Y + (_headerPad * 2) : 0;

    private void AddRow(Box box, JsonDatum value, string key, string? name = null) {
        if (_nodes++ >= _chart.Options.MaxNodes) {
            FailCap(value.Node.Span, DiagnosticCode.TooManyNodes);
            return;
        }
        JsonDatum displayed = value.TryGetAliasTarget(out JsonDatum target) ? target : value;
        int length = displayed.Kind == JsonDatumKind.String ? displayed.StringLength : displayed.Kind == JsonDatumKind.Number ? displayed.RawText.Length : 0;
        if (value.Kind == JsonDatumKind.Alias)
            length = Nonempty(displayed) ? value.ReferenceName.Length + 1 : length + value.ReferenceName.Length + 4;
        if (length > _chart.Options.MaxLabelLength) {
            Fail(value.Node.Span, DiagnosticCode.TextTooLong, Cap.Length(_chart.Options.MaxLabelLength, "A value", host: true, length));
            return;
        }
        string text = Cell(value);
        bool folded = Folded(box, value);
        bool bold = (RowDecoration(box, value, LabelDecoration.None) & LabelDecoration.Bold) != 0;
        LabelFont rowFont = Spaced(_styles?.Font(box.Value, true, _chart.Font) ?? _chart.Font, _styles?.For(box.Value, true) ?? default);
        JsonLineHeight? leading = _styles?.LineHeight(box.Value, true, rowFont.Size);
        if (!Boxed(box, value) && _styles is not null) {
            rowFont = Spaced(_styles.Font(value, false, rowFont), _styles.For(value, false));
            leading = _styles.LineHeight(value, false, rowFont.Size, leading);
        }
        float? lineHeight = leading?.Resolve(rowFont.Size);
        int swatch = -1;
        if (displayed.Kind == JsonDatumKind.String && displayed.Node.Data<JsonDatumData>().Encoding != DataEncoding.Literal && text.Length is 4 or 7 && text[0] == '#' &&
            ThemeVariables.TryColor(text, 0xffffff, out int color)) {
            swatch = color;
        }

        if (value.Kind == JsonDatumKind.Alias && displayed.Kind == JsonDatumKind.String && displayed.Node.Data<JsonDatumData>().Encoding != DataEncoding.Literal) {
            int end = text.IndexOf(" (*", StringComparison.Ordinal);
            if (end is 4 or 7 && text[0] == '#' && ThemeVariables.TryColor(text.AsSpan(0, end), 0xffffff, out int aliasColor))
                swatch = aliasColor;
        }
        box.Rows.Add(new(value, key, text + (folded ? " …" : string.Empty), Text(key, value.Node.Span, bold, font: rowFont, lineHeight: lineHeight), Text(text, value.Node.Span, bold, value: true, block: displayed.IsLiteralBlock, font: rowFont, lineHeight: lineHeight)) { Folded = folded, Swatch = swatch });
        // The key as it reads, before it is made visible. The one row of a value that has none has no name.
        if (AstNames.On && name is not null)
            AstNames.Tell(box.Rows[^1], name);
    }

    private SceneStyle RowStyle(Box box, JsonDatum value) {
        if (_styles is null)
            return default;
        // A visible collection's style belongs to its table, never its parent's summary band.
        bool boxed = Boxed(box, value);
        SceneStyle own = boxed ? default : _styles.For(value, false);
        SceneStyle parent = _styles.For(box.Value, true);
        SceneStyle inherited = new() { Color = parent.Color, Decoration = parent.Decoration };
        return inherited.Merge(own);
    }

    private bool Boxed(Box box, JsonDatum value) => value.Node == box.Value.Node || (Nonempty(value) && !Folded(box, value) && !Fan(value));

    private LabelDecoration RowDecoration(Box box, JsonDatum value, LabelDecoration fallback) {
        if (_styles is null)
            return fallback;
        LabelDecoration inherited = _styles.Decoration(box.Value, true, fallback);
        return Boxed(box, value) ? inherited : _styles.Decoration(value, false, inherited);
    }

    private void Child(int parent, int row, JsonDatum value, string parentPath, string key, int depth) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (!Nonempty(value) || _failed || Folded(_boxes[parent], value))
            return;
        // Scalars and hidden collections need no displayed path strings.
        string path = Step(parentPath, key, _boxes[parent].Value.Kind == JsonDatumKind.Array);
        _boxes[parent].Rows[row].Lane = _boxes[parent].Ports++;
        _boxes[parent].LastLinked = row;
        // A collection-only array is represented by its parent's summary and individual item boxes.
        if (Fan(value)) {
            int item = 0;
            foreach (JsonDatum child in value.Items) {
                Connect(parent, row, child, path, key, depth + 1, item);
                item++;
                if (_failed)
                    break;
            }
        }
        else {
            Connect(parent, row, value, path, key, depth);
        }
    }

    // A box's header is the key of the row it leads from; an item of an array is named by its array's box (`name[i]`), and an
    // item of a fanned-out array by its row (packages/diagram-json/src/layout/boxes.ts `boxesOf`, `rows`).
    private void Connect(int parent, int row, JsonDatum value, string path, string key, int depth, int item = -1) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Row source = _boxes[parent].Rows[row];
        if (!Visible(_boxes[parent], source.Value, value, out bool open, out bool stub))
            return;
        if (_edges.Count >= _chart.Options.MaxEdges) {
            FailCap(value.Node.Span, DiagnosticCode.TooManyEdges);
            return;
        }
        string name = key, header = _boxes[parent].Value.Kind == JsonDatumKind.Array ? _boxes[parent].Name + "[" + key + "]" : key;
        if (item >= 0) {
            name = item.ToString(CultureInfo.InvariantCulture);
            path += "[" + name + "]";
            header = key + "[" + name + "]";
        }
        // Reserve before recursion so the limit includes ancestors as well as completed branches.
        int edge = _edges.Count;
        _edges.Add((parent, row, -1));
        int child = AddBox(value, path, name, header, depth, _boxes[parent].Depth + 1, stub, open);
        _edges[edge] = (parent, row, child);
    }

    private bool Visible(Box parent, JsonDatum row, JsonDatum value, out bool open, out bool stub) {
        open = parent.Open || _expanded?.Contains(row.Node.Index) == true || _expanded?.Contains(value.Node.Index) == true;
        bool explicitFold = _folded?.Contains(value.Node.Index) == true;
        bool depthFold = parent.Depth + 1 > _collapseDepth && !open;
        stub = explicitFold && value.Node != row.Node && !depthFold && _folded?.Contains(row.Node.Index) != true;
        return stub || (!explicitFold && !depthFold && _folded?.Contains(row.Node.Index) != true);
    }

    private bool Folded(Box parent, JsonDatum value) {
        if (_folded is null && _collapseDepth == int.MaxValue)
            return false;
        if (!Nonempty(value))
            return false;
        if (_folded?.Contains(value.Node.Index) == true)
            return true;
        if (!Fan(value))
            return !Visible(parent, value, value, out _, out _);
        foreach (JsonDatum item in value.Items) {
            if (Visible(parent, value, item, out _, out _))
                return false;
        }

        return true;
    }

    private static bool Nonempty(JsonDatum value) {
        if (value.Kind == JsonDatumKind.Object) {
            foreach (JsonMember _ in value.Members)
                return true;
        }
        else if (value.Kind == JsonDatumKind.Array) {
            foreach (JsonDatum _ in value.Items)
                return true;
        }
        return false;
    }

    private static bool Fan(JsonDatum value) {
        if (value.Kind != JsonDatumKind.Array)
            return false;
        bool any = false;
        foreach (JsonDatum item in value.Items) {
            if (!Nonempty(item))
                return false;
            any = true;
        }
        return any;
    }

    private static string Cell(JsonDatum value) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (value.TryGetAliasTarget(out JsonDatum target))
            return Nonempty(target) ? "*" + value.ReferenceName.ToString() : Cell(target) + " (*" + value.ReferenceName.ToString() + ")";
        if (value.Kind == JsonDatumKind.String) {
            string text = value.GetString();
            return value.IsLiteralBlock ? Display(text.EndsWith('\n') ? text[..^1] : text, multiline: true) : DisplayString(text);
        }
        if (value.Kind == JsonDatumKind.Boolean)
            return value.GetBoolean() ? "true" : "false";
        if (value.Kind == JsonDatumKind.Null)
            return "null";
        if (value.Kind is not (JsonDatumKind.Object or JsonDatumKind.Array))
            return value.RawText.ToString();
        int count = 0;
        if (value.Kind == JsonDatumKind.Object) {
            foreach (JsonMember _ in value.Members)
                count++;
            return count == 0 ? "{ }" : "{" + count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " key}" : " keys}");
        }
        foreach (JsonDatum _ in value.Items)
            count++;
        return count == 0 ? "[ ]" : "[" + count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " item]" : " items]");
    }

    /// <summary>The path of a value: its key or, in an array, its index after the path of what it is in.</summary>
    internal static string Step(string parent, string key, bool item) => item ? parent + "[" + key + "]" : Path(parent, key);

    private static string Path(string parent, string key) {
        bool identifier = key.Length > 0 && (char.IsAsciiLetter(key[0]) || key[0] is '_' or '$');
        for (int i = 1; identifier && i < key.Length; i++)
            identifier = char.IsAsciiLetterOrDigit(key[i]) || key[i] is '_' or '$';
        if (identifier && (key != "$" || parent != "$"))
            return parent == "$" ? key : parent + "." + key;
        return (parent == "$" ? string.Empty : parent) + "[" + JsonText.Quote(key) + "]";
    }

    // An empty string, or one with a space at an end, is quoted so it stays visible; a control character is escaped (`\n`) and
    // shows by itself, as Mermaid 13 draws it (layout/boxes.ts drawn()).
    private static string DisplayString(string text) => text.Length == 0 || Blank(text[0]) || Blank(text[^1]) ? JsonText.Quote(text) : Display(text);

    private static bool Blank(char unit) => unit >= ' ' && char.IsWhiteSpace(unit);

    private static string Display(string text, bool multiline = false) {
        StringBuilder? escaped = null;
        for (int i = 0; i < text.Length; i++) {
            char unit = text[i];
            bool pair = char.IsHighSurrogate(unit) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
            if ((unit < ' ' && !(multiline && unit == '\n')) || unit == 0x7f || (char.IsSurrogate(unit) && !pair)) {
                escaped ??= new StringBuilder(text.Length + 8).Append(text.AsSpan(0, i));
                escaped.Append(unit switch { '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", '\b' => "\\b", '\f' => "\\f", _ => "\\u" + ((int)unit).ToString("x4", CultureInfo.InvariantCulture) });
            }
            else {
                escaped?.Append(unit);
                if (pair) {
                    escaped?.Append(text[i + 1]);
                    i++;
                }
            }
        }
        return escaped?.ToString() ?? text;
    }

    /// <summary>An edge enters a box at the middle of its header, or of the box where it has none (layout/layout.ts <c>targetPort</c>).</summary>
    private float EntryHeight(Box box) => box.Header is null ? box.Height : HeaderHeight(box);

    private void AlignChain(float margin) {
        int count = _boxes.Count;
        if (count < 2 || _edges.Count != count - 1)
            return;
        // DFS insertion gives a pure chain consecutive identities. Branches have multiple
        // boxes in a rank and retain the layered layout's collision-free placement.
        for (int i = 0; i < _edges.Count; i++) {
            if (_edges[i].From != i || _edges[i].To != i + 1)
                return;
        }

        Vector2[]? rented = null;
        Buffer128<Vector2> centerBuffer = default;
        Span<Vector2> centers = count <= 128 ? centerBuffer[..count] : (rented = ArrayPool<Vector2>.Shared.Rent(count)).AsSpan(0, count);
        try {
            for (int i = 0; i < count; i++)
                centers[i] = _graph.Items[i].Center;
            for (int i = count - 2; i >= 0; i--) {
                Row row = _boxes[i].Rows[_edges[i].Row];
                float header = EntryHeight(_boxes[i + 1]);
                centers[i].Y = centers[i + 1].Y - (_boxes[i + 1].Height / 2) + (header / 2)
                    - row.Top - (row.Height / 2) + (_boxes[i].Height / 2);
            }
            _graph.PlaceNodes(centers, margin);
        }
        finally {
            if (rented is not null)
                ArrayPool<Vector2>.Shared.Return(rented);
        }
    }

    /// <summary>The most links of one box that have more than one way to choose from, and the most work the choice among all lines is.</summary>
    private const int MostWeighed = 48, MostMeetings = 20_000_000;

    /// <summary>
    /// A tree link's way through the gap between its box and the next, each row on a lane of its own: beside the box, or beside the one it
    /// goes to where another box reaches into the gap. Null where neither is free, or where an engine puts the box elsewhere.
    /// </summary>
    private Vector2[]? ThroughGap(int edge, FlowDirection flow, float channels, bool left, Vector2 start, Vector2 end) {
        (int from, int rowIndex, int to) = _edges[edge];
        LayeredGraph.Item a = _graph.Items[from], b = _graph.Items[to];
        float lane = 8 + (_boxes[from].Rows[rowIndex].Lane * LanePitch);
        if (flow is FlowDirection.Left or FlowDirection.Right) {
            if (left ? b.Right > a.Left - 16 : b.Left < a.Right + 16)
                return null;
            if (MathF.Abs(start.Y - end.Y) < 0.01f && Free(start, end, from, to))
                return [start, new(end.X, start.Y)];
            float near = left ? a.Left - lane : a.Right + lane, far = left ? b.Right + channels - lane : b.Left - channels + lane;
            return Bent(near) ?? Bent(far);
        }
        bool down = flow == FlowDirection.Down;
        if (down ? b.Top < a.Bottom + 16 : b.Bottom > a.Top - 16)
            return null;
        float x = left ? a.Left - lane : a.Right + lane, entry = Math.Clamp(x, b.Left + 8, b.Right - 8);
        Vector2 corner = new(entry, start.Y), target = new(entry, end.Y);
        if ((left ? entry <= a.Left - 8 : entry >= a.Right + 8) && Free(start, corner, from, to) && Free(corner, target, from, to))
            return [start, corner, target];
        return Round(down ? a.Bottom + lane : a.Top - lane) ?? Round(down ? b.Top - channels + lane : b.Bottom + channels - lane);

        Vector2[]? Bent(float at) {
            Vector2 first = new(at, start.Y), second = new(at, end.Y);
            return (left ? at < a.Left && at > b.Right : at > a.Right && at < b.Left) && Free(start, first, from, to) && Free(first, second, from, to) && Free(second, end, from, to)
                ? [start, first, second, end] : null;
        }

        Vector2[]? Round(float at) {
            Vector2 first = new(x, start.Y), second = new(x, at), third = new(end.X, at);
            return (down ? at > a.Bottom && at < b.Top : at < a.Top && at > b.Bottom) && Free(start, first, from, to) && Free(first, second, from, to) && Free(second, third, from, to) && Free(third, end, from, to)
                ? [start, first, second, third, end] : null;
        }
    }

    /// <summary>
    /// The lanes engine's route for a link, which goes round the boxes on the way, from the row that holds the value. Mermaid 13
    /// starts it in the middle of a side of the box, and then moves the boxes over each other (<c>alignRanks</c>), which the engine does not expect.
    /// </summary>
    private Vector2[] FromRow(int edge, FlowDirection flow, List<Vector2[]> routes) {
        (List<Vector2[]> ways, int turning) = Ways(edge, flow);
        if (turning > 0)
            return ways[0];
        // Lines that go to other levels may still meet there: another distance or the other side, where that crosses fewer or keeps clear of a box.
        (Vector2[] best, int fewest) = (ways[0], int.MaxValue);
        for (int i = 0; i < ways.Count && fewest > 0; i++) {
            if (IsClear(ways[i], edge) && Meetings(ways[i], edge, routes, ofBox: true) is var meetings && meetings < fewest)
                (best, fewest) = (ways[i], meetings);
        }

        return best;
    }

    /// <summary>
    /// The ways from a link's row on to the lanes engine's route: the route itself, only higher or lower, where nothing is in its way; then
    /// round the side of the box, at each distance its links need, from <c>Turning</c> on.
    /// </summary>
    private (List<Vector2[]> Ways, int Turning) Ways(int edge, FlowDirection flow) {
        (int from, int rowIndex, int to) = _edges[edge];
        LayeredGraph.Item box = _graph.Items[from];
        Row row = _boxes[from].Rows[rowIndex];
        float y = box.Top + row.Top + (row.Height / 2);
        Vector2[] route = _graph.Route(edge).ToArray();
        Vector2 first = route[0], second = route[1];
        var ways = new List<Vector2[]>();
        bool side = MathF.Abs(first.Y - second.Y) < 0.01f;
        // One that leaves the box at a side and turns, or runs straight at the row's height, only starts higher or lower, where nothing is in its way.
        if (side && (MathF.Abs(first.Y - y) < 0.01f ||
            (route.Length > 2 && Free(new(first.X, y), new(second.X, y), from, to) && Free(new(second.X, y), second, from, to)))) {
            ways.Add([new(first.X, y), new(second.X, y), .. route[2..]]);
        }

        int turning = ways.Count;
        bool left = flow == FlowDirection.Left || (flow != FlowDirection.Right && (side ? second.X < first.X : route.Length > 2 && route[2].X < first.X));
        float level = side ? first.Y : route.Length > 2 ? second.Y : (first.Y + second.Y) / 2;
        Vector2[] rest = side ? route[1..] : route.Length > 2 ? route[2..] : [new(second.X, level), second];
        // Of the rows whose lines go down, a lower one turns closer to the box, and the other way round.
        int closer = 0, links = 0;
        for (int other = 0; other < _edges.Count; other++) {
            if (_edges[other].From == from) {
                links++;
                if (level > y ? _edges[other].Row > rowIndex : _edges[other].Row < rowIndex)
                    closer++;
            }
        }

        ways.Add(Turning(left, closer));
        if (links <= MostWeighed) {
            for (int at = 0; at < 2; at++) {
                for (int distance = 0; distance < links; distance++)
                    ways.Add(Turning(left == (at == 0), distance));
            }
        }

        return (ways, turning);

        Vector2[] Turning(bool left, int distance) {
            float x = left ? box.Left - 8 - (distance * LanePitch) : box.Right + 8 + (distance * LanePitch);
            return [new(left ? box.Left : box.Right, y), new(x, y), new(x, level), .. rest];
        }
    }

    /// <summary>Whether what leads from the row to the lanes engine's route keeps clear of the other boxes.</summary>
    private bool IsClear(Vector2[] way, int edge) {
        (int from, _, int to) = _edges[edge];
        for (int i = 1; i < Math.Min(way.Length, 4); i++) {
            if (!Free(way[i - 1], way[i], i < 3 ? from : -1, i == way.Length - 1 ? to : -1))
                return false;
        }

        return true;
    }

    /// <summary>Whether a line runs in right angles and off every box all the way, its own two included, as not every engine's route does.</summary>
    private bool RunsClear(Vector2[] way, int edge) {
        (int from, _, int to) = _edges[edge];
        for (int i = 1; i < way.Length; i++) {
            Vector2 a = way[i - 1], b = way[i];
            if ((MathF.Abs(a.X - b.X) > 0.01f && MathF.Abs(a.Y - b.Y) > 0.01f) || !Free(a, b, from, to) || Enters(a, b, from) || Enters(a, b, to))
                return false;
        }
        return true;

        bool Enters(Vector2 a, Vector2 b, int box) {
            LayeredGraph.Item item = _graph.Items[box];
            return PixelRoutes.Crosses(a, b, new(item.Left + 1, item.Top + 1), new(item.Right - 1, item.Bottom - 1));
        }
    }

    /// <summary>How often a line meets the others, or those <paramref name="ofBox"/> it leaves: crosses one or runs along it.</summary>
    private int Meetings(Vector2[] line, int edge, List<Vector2[]> routes, bool ofBox) {
        (int from, int row, _) = _edges[edge];
        int count = 0;
        for (int drawn = 0; drawn < routes.Count; drawn++) {
            if (drawn == edge || (ofBox && _edges[drawn].From != from))
                continue;
            bool sameRow = _edges[drawn].From == from && _edges[drawn].Row == row;
            Vector2[] other = routes[drawn];
            for (int i = 1; i < line.Length; i++) {
                for (int j = 1; j < other.Length; j++) {
                    // Links of one row leave it together.
                    if (!(sameRow && i <= 2 && j <= 2) && Meet(line[i - 1], line[i], other[j - 1], other[j]))
                        count++;
                }
            }
        }
        return count;

        static bool Meet(Vector2 a, Vector2 b, Vector2 c, Vector2 d) {
            return MathF.Max(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) <= MathF.Min(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) + 0.01f &&
            MathF.Max(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)) <= MathF.Min(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) + 0.01f;
        }
    }

    /// <summary>
    /// With every line in its place each link chooses once more, now among all of them: a way that meets fewer, or as many in fewer
    /// turns. Among its ways is the one straight from the row to a run beside the box that the route comes to later, since what the route
    /// did before, over the top of the box perhaps, would lead the line back beside itself.
    /// </summary>
    private void ChooseAgain(List<Vector2[]> routes, FlowDirection flow, bool whole) {
        long work = 0;
        var runs = new RunIndex(routes);
        for (int e = 0; e < routes.Count; e++) {
            int meets = runs.MeetsAny(routes[e], e) ? Meetings(routes[e], e, routes, ofBox: false) : 0;
            bool back = GoesBack(routes[e]);
            if (meets == 0 && !back)
                continue;
            List<Vector2[]> ways = Ways(e, flow).Ways;
            Joined(e, ways);
            foreach (Vector2[] way in ways) {
                if ((work += routes.Count * 16L) > MostMeetings)
                    return;
                bool its = GoesBack(way);
                if ((whole ? RunsClear(way, e) : IsClear(way, e)) && Meetings(way, e, routes, ofBox: false) is var fewer &&
                    ((fewer < meets && (back || !its)) || (fewer == meets && ((back && !its) || (back == its && way.Length < routes[e].Length))))) {
                    (routes[e], meets, back) = (way, fewer, its);
                    runs.Change(e);
                }
            }
        }

        void Joined(int edge, List<Vector2[]> ways) {
            LayeredGraph.Item box = _graph.Items[_edges[edge].From];
            Row row = _boxes[_edges[edge].From].Rows[_edges[edge].Row];
            float y = box.Top + row.Top + (row.Height / 2);
            Vector2[] route = _graph.Route(edge).ToArray();
            for (int i = route.Length - 1; i > 1; i--) {
                if (route[i].X is var x && MathF.Abs(route[i - 1].X - x) < 0.01f && (x <= box.Left - 8 || x >= box.Right + 8))
                    ways.Add([new(x < box.X ? box.Left : box.Right, y), new(x, y), .. route[i..]]);
            }
        }

        // Whether it runs up and down again, or the other way round, with no more between than two lines need.
        bool GoesBack(Vector2[] line) {
            for (int i = 1; i < line.Length; i++) {
                for (int j = i + 2; j < line.Length; j += 2) {
                    if (MathF.Abs(line[i].X - line[i - 1].X) < 0.01f && MathF.Abs(line[j].X - line[j - 1].X) < 0.01f && MathF.Abs(line[i].X - line[j].X) < 2 * LanePitch
                        && (line[i].Y - line[i - 1].Y) * (line[j].Y - line[j - 1].Y) < 0) {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Between two lanes: Mermaid 13's <c>trackPitch</c> (core/src/layout/units.ts), or what the host sets as
    /// <see cref="PixelLayoutOptions.EdgeSpacing"/>, which is for lines past boxes.
    /// </summary>
    private float LanePitch => _chart.Options.EdgeSpacing == LayoutSettings.DefaultEdgeSpacing ? OrthogonalRoutes.TrackPitch : _chart.Options.EdgeSpacing;

    /// <summary>Adds the links of YAML's references, from the row that names an anchor to the box it stands for.</summary>
    private bool AddReferences() {
        for (int from = 0; from < _boxes.Count; from++) {
            for (int row = 0; row < _boxes[from].Rows.Count; row++) {
                JsonDatum alias = _boxes[from].Rows[row].Value;
                if (!alias.TryGetAliasTarget(out JsonDatum target) || !Nonempty(target))
                    continue;
                for (int to = 0; to < _boxes.Count; to++) {
                    bool match = _boxes[to].Value.Node == target.Node;
                    if (!match && Fan(target)) {
                        foreach (JsonDatum item in target.Items)
                            match |= item.Node == _boxes[to].Value.Node;
                    }

                    if (!match)
                        continue;
                    if (_edges.Count >= _chart.Options.MaxEdges) {
                        FailCap(alias.Node.Span, DiagnosticCode.TooManyEdges);
                        return false;
                    }
                    _edges.Add((from, row, to));
                }
            }
        }
        return true;
    }

    /// <summary>Under the other engines a grid of no more boxes than this bounds the search by itself: 4,800 references take up to three seconds.</summary>
    private const int SmallGrid = 110;

    /// <summary>Out of the row and over to the box in right angles, whatever is in between.</summary>
    private static List<Vector2> PlainRoute(Vector2 start, Vector2 leave, Vector2 end, Vector2 arrive) {
        Vector2 from = start + (leave * PixelRouter.Clear), to = end + (arrive * PixelRouter.Clear);
        return [start, from, new(from.X, to.Y), to, end];
    }

    /// <summary>Warns once which references and links are drawn on a plain route, by name or key and line.</summary>
    private void ReportPlain(List<int> plain) {
        const int Named = 20;
        var names = new StringBuilder();
        bool others = false;
        for (int i = 0; i < Math.Min(plain.Count, Named); i++) {
            Row row = _boxes[_edges[plain[i]].From].Rows[_edges[plain[i]].Row];
            SyntaxNode value = row.Value.Node;
            string name = IsReference(_edges[plain[i]]) ? _document.Text(value.Span).ToString() : row.Key;
            names.Append(CultureInfo.InvariantCulture, $"{(i == 0 ? "" : ", ")}{name} on line {value.Line}");
            others |= !IsReference(_edges[plain[i]]);
        }
        if (plain.Count > Named)
            names.Append(CultureInfo.InvariantCulture, $" and {plain.Count - Named} more");
        _document.Report(DiagnosticSeverity.Warning, _boxes[_edges[plain[0]].From].Rows[_edges[plain[0]].Row].Value.Node.Span, DiagnosticCode.StraightRoutes, string.Create(CultureInfo.InvariantCulture,
            $"{plain.Count} {(others ? "link" : "reference")}{(plain.Count == 1 ? " is" : "s are")} drawn on a plain route, which may run behind boxes and along other lines, for the search had no steps left for another: {names}."), default);

    }

    private bool Draw(DiagramDirection direction) {
        FlowDirection flow = DiagramDirections.Flow(direction);
        LayoutSettings options = _chart.Options;
        // Mermaid's own engine holds the links at their rows. The others know no such places: their boxes are lined up and linked here.
        bool held = options.Engine is GraphEngine.Default or GraphEngine.Layered;
        int treeEdges = _edges.Count;
        if (held && !AddReferences())
            return false;
        if (!held) {
            foreach (Box box in _boxes)
                _graph.AddNode(box.Width, box.Height);
            foreach ((int from, _, int to) in _edges)
                _graph.AddEdge(from, to);
        }
        int rows = 0;
        foreach (Box box in _boxes)
            rows = Math.Max(rows, box.Ports);
        bool horizontal = flow is FlowDirection.Left or FlowDirection.Right;
        float channels = 16 + (rows * LanePitch);
        ReadOnlyMemory<char>[]? names = null;
        if (options.Engine == GraphEngine.Swimlane) {
            // One lane, whose equal boxes go by their paths.
            _graph.LaneFacts = new LaneItem[_boxes.Count];
            names = new ReadOnlyMemory<char>[_boxes.Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = _boxes[i].Path.AsMemory();
        }
        float between = options.NodeSpacing == HostGap ? BoxGap : options.NodeSpacing, apart = options.RankSpacing == HostGap ? RankGap : options.RankSpacing;
        if (held ? !FitRows(ref flow, new(between, apart, options.EdgeSpacing, options.Margin, options.MaxVertices))
            : !GraphEngines.Arrange(_graph, flow, new(MathF.Max(horizontal ? 0 : channels * 2, between), MathF.Max(channels, apart),
                options.EdgeSpacing, options.Margin, options.MaxVertices), options, ids: names)) {
            _failed = !MermaidLimits.FailLayout(_document, _boxes[0].Value.Node.Span);
            return false;
        }
        if (horizontal && !held && names is null)
            AlignChain(options.Margin);
        if (!held)
            IndexBoxes();
        // References never participate in the other engines' ranking or in recursive box creation.
        if (!held && !AddReferences())
            return false;
        // Finds the references their way, and the links that have none through their own gap.
        PixelRouter? router = null;
        if (!held && (names is null || _edges.Count > treeEdges)) {
            router = new() { Work = _boxes.Count <= SmallGrid ? null : new() };
            foreach (LayeredGraph.Item item in _graph.Items)
                router.AddBox(new(item.Left, item.Top), new(item.Right, item.Bottom));
        }
        float top = _chart.BeginUntitled(_caption, null) - options.Margin;
        var shift = new Vector2(0, top);
        PixelSceneBuilder scene = _chart.Scene;
        int stroke = (_appearance?.Color(JsonPaint.Edge) ?? options.Theme?.Line ?? PixelScene.Foreground).Rgb;
        int fill = _appearance?.Color(JsonPaint.Box) ?? BodyFill(options.Theme);
        // jsonHeaderTextColor and jsonStringColor are primaryTextColor; a value colour that misses AA on the box falls back to
        // textColor (diagram-json theme/table.ts).
        int readable = PrimaryText(options.Theme), text = (options.Theme?.Text ?? 0x28253d).Rgb;
        int primaryBorder = PrimaryBorder(options.Theme);
        bool dark = options.Theme?.DarkRules == true;
        int keyInk = _appearance?.Color(JsonPaint.Key) ?? ValueColor(null, fill, readable, text, dark);
        int stringInk = _appearance?.Color(JsonPaint.String) ?? ValueColor(JsonDatumKind.String, fill, readable, text, dark);
        int numberInk = _appearance?.Color(JsonPaint.Number) ?? ValueColor(JsonDatumKind.Number, fill, readable, text, dark);
        int booleanInk = _appearance?.Color(JsonPaint.Boolean) ?? ValueColor(JsonDatumKind.Boolean, fill, readable, text, dark);
        int nullInk = _appearance?.Color(JsonPaint.Null) ?? ValueColor(JsonDatumKind.Null, fill, readable, text, dark);
        int summaryInk = _appearance?.Color(JsonPaint.Summary) ?? ValueColor(JsonDatumKind.Object, fill, readable, text, dark);
        bool inkWritten = _appearance?.InkWritten == true;
        int separator = _appearance?.Color(JsonPaint.Separator) ?? ThemeVariables.Mix(fill, primaryBorder, 0.88);
        int collapsed = _appearance?.Color(JsonPaint.Collapsed) ?? Contrast(fill, (options.Theme?.ClusterStroke ?? 0xbdbccc).Rgb, summaryInk);
        ThemeTokens tokens = options.Theme?.Tokens ?? ThemeTokens.Classic;
        float radius = _appearance?.Radius ?? tokens.Radius, strokeWidth = _appearance?.StrokeWidth ?? tokens.StrokeWidth;
        foreach (Box box in _boxes) {
            box.Part = scene.Part(ScenePartKind.Node, string.Empty, box.Path, sourceSpan: box.Value.Node.Span, ast: AstNames.On ? new(string.Empty, box.Path) : null);
            foreach (Row row in box.Rows) {
                row.Part = scene.Part(ScenePartKind.Node, string.Empty, row.Key.Length == 0 ? row.Display : row.Key + ": " + row.Display, box.Part, sourceSpan: row.Value.Node.Span,
                    ast: AstNames.Written(row) is { } name ? new(string.Empty, name, box.Value.Kind == JsonDatumKind.Array ? "[]" : string.Empty) : AstName.None);
            }
        }
        Vector2 low = Vector2.Zero, high = new(_graph.Width, _graph.Height);
        // Literal wide outlines can exceed the layout margin. Keep their ink inside the published canvas.
        for (int i = 0; i < _boxes.Count; i++) {
            LayeredGraph.Item item = _graph.Items[i];
            JsonStyles.StrokeStyle outline = _styles?.Stroke(_boxes[i].Value, true) ?? default;
            float width = outline.Width ?? strokeWidth;
            float reach = width <= 0 || outline.Opacity == 0 ? 0 : width + 1;
            low = Vector2.Min(low, new Vector2(item.Left - reach, item.Top - reach));
            high = Vector2.Max(high, new Vector2(item.Right + reach, item.Bottom + reach));
        }
        if (_appearance?.Shadow is { } shadowBounds) {
            foreach (LayeredGraph.Item item in _graph.Items) {
                low = Vector2.Min(low, new Vector2(item.Left, item.Top) + shadowBounds.Offset - new Vector2(options.Margin));
                high = Vector2.Max(high, new Vector2(item.Right, item.Bottom) + shadowBounds.Offset + new Vector2(options.Margin));
            }
        }

        Vector2[][]? rowRoutes = held ? RowRoutes(flow) : null;
        int vertices = _boxes.Count;
        var routes = new List<Vector2[]>(_edges.Count);
        int aside = 0;
        // The links with room in their own gap first, so that those that have to search keep clear of them.
        Vector2[]?[]? gaps = held || names is not null ? null : new Vector2[treeEdges][];
        // The boxes that references enter, and the marks: the rows whose lines leave, each at its side.
        HashSet<int>? named = null;
        HashSet<(int Box, int Row, bool Left)>? marks = gaps is null || options.Engine == GraphEngine.TidyTree ? null : new(_edges.Count);
        for (int i = 0; marks is not null && i < _edges.Count; i++) {
            marks.Add((_edges[i].From, _edges[i].Row, i < treeEdges ? Ends(i).Left : Side(i).Left));
            if (i >= treeEdges)
                (named ??= []).Add(_edges[i].To);
        }
        for (int i = 0; i < gaps?.Length; i++) {
            (Vector2 start, bool left, Vector2 end, FlowDirection way) = Ends(i);
            gaps[i] = Level(i, way, start) ?? ThroughGap(i, way, channels, left, start, end);
            if (gaps[i] is { } line)
                router!.AddRoute(line);
        }
        foreach ((int from, int rowIndex, int to) in _edges) {
            LayeredGraph.Item a = _graph.Items[from], b = _graph.Items[to];
            Row row = _boxes[from].Rows[rowIndex];
            float entry = b.Top + (EntryHeight(_boxes[to]) / 2);
            Vector2[] route;
            if (rowRoutes is not null) {
                route = rowRoutes[routes.Count];
            }
            else if (routes.Count >= treeEdges) {
                (bool below, bool targetLeft) = Side(routes.Count);
                Vector2 start = new(targetLeft ? a.Left : a.Right, a.Top + row.Top + (row.Height / 2));
                Vector2 end = from == to ? new(a.X, a.Top) : new(targetLeft == below ? b.Left : b.Right, entry);
                Vector2 leave = targetLeft ? -Vector2.UnitX : Vector2.UnitX;
                Vector2 arrive = from == to ? -Vector2.UnitY : below ? leave : -leave;
                bool clear = from != to && !PixelRoutes.Crosses(start, end, new(a.Left, a.Top), new(a.Right, a.Bottom)) &&
                    !PixelRoutes.Crosses(start, end, new(b.Left, b.Top), new(b.Right, b.Bottom));
                // Straight only in line with an axis, as every other line here runs.
                List<Vector2>? direct = clear && (start.X == end.X || start.Y == end.Y) ? router!.Straight(start, end, (new(a.Left, a.Top), new(a.Right, a.Bottom)), (new(b.Left, b.Top), new(b.Right, b.Bottom))) : null;
                if (direct is null && below && from != to) {
                    // Down the side both boxes share, outside the lanes of the rows' own links.
                    float lane = 8 + ((_boxes[from].Ports + aside) * LanePitch), x = targetLeft ? MathF.Min(a.Left, b.Left) - lane : MathF.Max(a.Right, b.Right) + lane;
                    if (Free(new(x, start.Y), start, from, to) && Free(new(x, start.Y), new(x, end.Y), from, to) && Free(new(x, end.Y), end, from, to))
                        direct = [start, new(x, start.Y), new(x, end.Y), end];
                    // Not along or across a line that is there already: the search knows them all.
                    if (direct is not null && Meetings([.. direct], routes.Count, routes, ofBox: false) > 0)
                        direct = null;
                    if (direct is not null)
                        router!.AddRoute(CollectionsMarshal.AsSpan(direct));
                    aside++;
                }
                if (direct is null && !router!.TryRoute(start, leave, end, arrive, PixelRouter.Clear, out direct)) {
                    direct = PlainRoute(start, leave, end, arrive);
                    (_plain ??= []).Add(routes.Count);
                }
                route = [.. direct];
            }
            else {
                route = gaps is null ? FromRow(routes.Count, flow, routes) : gaps[routes.Count] ?? Searched(routes.Count);
            }

            if (vertices + route.Length > options.MaxVertices) {
                _failed = !MermaidLimits.FailVertices(_document, row.Value.Node.Span, options.MaxVertices, vertices + route.Length);
                return false;
            }
            vertices += route.Length;
            routes.Add(route);
            if (!held && routes.Count == treeEdges) {
                ChooseAgain(routes, flow, whole: gaps is not null);
                if (router is not null && treeEdges < _edges.Count) {
                    router.ForgetRoutes();
                    foreach (Vector2[] line in routes)
                        router.AddRoute(line);
                }
            }
        }
        if (_plain is not null)
            ReportPlain(_plain);
        foreach (Vector2[] route in routes) {
            foreach (Vector2 point in route) {
                low = Vector2.Min(low, point - new Vector2(options.Margin));
                high = Vector2.Max(high, point + new Vector2(options.Margin));
            }
        }
        // Routes may go outside the layout's margin. Translate geometry and labels together before publishing.
        shift -= low;
        for (int i = 0; i < routes.Count; i++) {
            Vector2[] route = routes[i];
            for (int p = 0; p < route.Length; p++)
                route[p] += shift;
            // One stroke, so that the dashes of a reference go on round its corners.
            StrokePattern? dashes = IsReference(_edges[i]) ? (6, 4) : null;
            scene.StrokePolyline(route, new RgbaColor(stroke), 1.5f * PixelScene.LinePixel, dashes.HasValue, dashes);
            scene.RoundLast();
            (int from, int row, int to) = _edges[i];
            int part = scene.Part(ScenePartKind.Edge, string.Empty, string.Empty, _boxes[from].Rows[row].Part, _boxes[to].Part, sourceSpan: _boxes[from].Rows[row].Value.Node.Span);
            scene.Line(part, route);
        }
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            LayeredGraph.Item item = _graph.Items[i];
            Vector2 min = new Vector2(item.Left, item.Top) + shift, max = new Vector2(item.Right, item.Bottom) + shift;
            scene.Area(box.Part, min, max);
            SceneStyle boxStyle = _styles?.For(box.Value, true) ?? default;
            JsonStyles.StrokeStyle boxStroke = _styles?.Stroke(box.Value, true) ?? default;
            float outlineWidth = boxStroke.Width ?? boxStyle.Width ?? strokeWidth;
            int border = boxStyle.Stroke.IsDefault ? _appearance?.Border(box.Depth) ?? DepthBorder(options.Theme, box.Depth, primaryBorder) : boxStyle.Stroke.Paint;
            int page = (options.Theme?.Background ?? 0xffffff).Rgb, body = Body(boxStyle, fill, page);
            (int Commands, int Labels) boxStart = scene.Recorded;
            float boxRadius = MathF.Min(radius, MathF.Min(box.Width, box.Height) / 2);
            if (_appearance?.Shadow is { } shadow)
                scene.FillRectangle(min + shadow.Offset, max + shadow.Offset, boxRadius, shadow.Ink);
            else if (options.Theme is { CastsShadow: true })
                GraphDrawing.DropShadow(scene, min, max, boxRadius, options.Theme);
            scene.FillRectangle(min, max, boxRadius, Translucent(boxStyle, fill));
            // The outline first: the header and the rules stay inside it (diagram-json render/render.ts drawBox, band, rule).
            if (outlineWidth > 0 && boxStroke.Opacity != 0)
                scene.StrokeRectangle(min, max, boxRadius, new RgbaColor(border, boxStroke.Opacity ?? 255), outlineWidth * PixelScene.LinePixel, boxStyle.StrokeDash);
            if (boxStyle.More is not null || boxStyle.LineCap is not null)
                scene.Fade(boxStart, new SceneStyle { More = boxStyle.More, LineCap = boxStyle.LineCap });
            float inset = MathF.Min(outlineWidth / 2, MathF.Min(box.Width, box.Height) / 4);
            if (box.Header is { } heading) {
                float header = HeaderHeight(box);
                int tint = _appearance?.Header(box.Depth) ?? DepthHeader(options.Theme, box.Depth);
                float innerRadius = MathF.Max(0, boxRadius - inset);
                scene.FillRectangle(min + new Vector2(inset), new(max.X - inset, min.Y + header - inset), innerRadius, tint);
                if (!box.Stub && header > boxRadius)
                    scene.FillRectangle(new(min.X + inset, min.Y + boxRadius), new(max.X - inset, min.Y + header), 0, tint);
                int headerInk = Ink(boxStyle.Color, _appearance?.Color(JsonPaint.HeaderText) ?? readable, tint, inkWritten);
                heading.Draw(scene, new(min.X + _padX + (heading.Size.X / 2), min.Y + (header / 2)), headerInk,
                    _styles?.Decoration(box.Value, true, LabelDecoration.Bold) ?? LabelDecoration.Bold, leftAligned: true);
                if (box.Stub)
                    Collapse(new(max.X - _padX, min.Y + (header / 2)), tint);
            }
            foreach (Row row in box.Rows) {
                float y = min.Y + row.Top;
                SceneStyle rowStyle = RowStyle(box, row.Value);
                JsonStyles.StrokeStyle rowStroke = Boxed(box, row.Value) ? default : _styles?.Stroke(row.Value, false) ?? default;
                int background = rowStyle.Fill.IsDefault ? body : ThemeVariables.Mix(rowStyle.Fill.Over(body), body, (rowStyle.FillOpacity ?? 255) / 255.0);
                (int Commands, int Labels) rowStart = scene.Recorded;
                if (!rowStyle.Fill.IsDefault || !rowStyle.Stroke.IsDefault) {
                    // The band fills the row from outline to outline, clear of the rules, and is round where the box is (drawBand).
                    bool first = row.Top <= 0, last = row == box.Rows[^1];
                    float line = MathF.Min(rowStroke.Width ?? rowStyle.Width ?? 1, row.Height / 2), half = (line > 0 ? line : 1) / 2;
                    float round = MathF.Max(0, MathF.Min(MathF.Min(boxRadius - inset, row.Height / 2), (box.Width / 2) - inset) - half);
                    Vector2 bandMin = new(min.X + inset + half, y + (first ? inset : 0.5f) + half), bandMax = new(max.X - inset - half, y + row.Height - (last ? inset : 0.5f) - half);
                    // A row has no outline of its own: a width or a dash pattern without a stroke draws none.
                    RgbaColor? filled = rowStyle.Fill.IsDefault ? null : Translucent(rowStyle, body);
                    RgbaColor? outlined = rowStyle.Stroke.IsDefault || line <= 0 || rowStroke.Opacity == 0 ? null : new RgbaColor(rowStyle.Stroke.Paint, rowStroke.Opacity ?? 255);
                    if (round > 0 && (first || last)) {
                        Buffer32<Vector2> buffer = default;
                        ReadOnlySpan<Vector2> band = Band(buffer, bandMin, bandMax, first ? round : 0, last ? round : 0);
                        if (filled is { } ink)
                            scene.FillPolygon(band, ink);
                        if (outlined is { } edge)
                            scene.StrokePolygon(band, edge, line * PixelScene.LinePixel, rowStyle.StrokeDash);
                    }
                    else {
                        if (filled is { } ink)
                            scene.FillRectangle(bandMin, bandMax, 0, ink);
                        if (outlined is { } edge)
                            scene.StrokeRectangle(bandMin, bandMax, 0, edge, line * PixelScene.LinePixel, rowStyle.StrokeDash);
                    }
                }
                if (rowStyle.More is not null || rowStyle.LineCap is not null)
                    scene.Fade(rowStart, new SceneStyle { More = rowStyle.More, LineCap = rowStyle.LineCap });
                scene.Fade(rowStart, new SceneStyle { Opacity = rowStyle.Opacity });
                if (row.Top > 0) {
                    bool headerRule = row.Top == box.Rows[0].Top && box.Header is not null;
                    scene.StrokeLine(new(min.X + inset, y), new(max.X - inset, y), headerRule ? border : separator, PixelScene.LinePixel);
                }
                (int Commands, int Labels) rowWords = scene.Recorded;
                int keys = Ink(rowStyle.Color, box.Value.Kind == JsonDatumKind.Array ? summaryInk : keyInk, background);
                row.KeyText.Draw(scene, new(min.X + _padX + (row.KeyText.Size.X / 2), y + (row.Height / 2)), keys, RowDecoration(box, row.Value, LabelDecoration.None), leftAligned: true);
                JsonDatumKind displayKind = row.Value.TryGetAliasTarget(out JsonDatum target) ? target.Kind : row.Value.Kind;
                int valueInk = Ink(rowStyle.Color, displayKind switch {
                    JsonDatumKind.Number => numberInk,
                    JsonDatumKind.Boolean => booleanInk,
                    JsonDatumKind.Null => nullInk,
                    JsonDatumKind.Object or JsonDatumKind.Array => summaryInk,
                    _ => stringInk
                }, background, inkWritten && displayKind is JsonDatumKind.String);
                LabelDecoration decoration = RowDecoration(box, row.Value, displayKind == JsonDatumKind.Null ? LabelDecoration.Italic : LabelDecoration.None);
                float valueX = min.X + _padX + box.KeyWidth;
                if (row.Swatch is >= 0 and int swatch) {
                    Vector2 swatchMin = new(valueX, y + (row.Height / 2) - 6), swatchMax = swatchMin + new Vector2(12);
                    scene.FillRectangle(swatchMin, swatchMax, 3, swatch);
                    scene.StrokeRectangle(swatchMin, swatchMax, 3, _appearance?.Color(JsonPaint.Swatch) ?? primaryBorder, 1);
                    valueX += SwatchRoom;
                }
                // Every value starts at its column, wrapped lines included (render.ts draws text-anchor="start").
                row.Text.Draw(scene, new(valueX + (row.Text.Size.X / 2), y + (row.Height / 2)), valueInk, decoration, leftAligned: true);
                if (row.Folded)
                    Collapse(new(max.X - _padX, y + (row.Height / 2)), background);
                scene.Fade(rowWords, new SceneStyle { Opacity = rowStyle.Opacity });
                scene.Area(row.Part, new(min.X, y), new(max.X, y + row.Height));
            }
            scene.Fade(boxStart, new SceneStyle { Opacity = boxStyle.Opacity });
        }
        for (int i = 0; i < routes.Count; i++) {
            (int from, int rowIndex, _) = _edges[i];
            Row row = _boxes[from].Rows[rowIndex];
            Vector2 point = routes[i][0];
            int side = point.X < _graph.Items[from].X + shift.X ? 1 : 2;
            if ((row.PaintedPorts & side) != 0)
                continue;
            row.PaintedPorts |= side;
            Box owner = _boxes[from];
            SceneStyle ownerStyle = _styles?.For(owner.Value, true) ?? default;
            int border = ownerStyle.Stroke.IsDefault ? _appearance?.Border(owner.Depth) ?? DepthBorder(options.Theme, owner.Depth, primaryBorder) : ownerStyle.Stroke.Paint;
            int portFill = Body(ownerStyle, fill, (options.Theme?.Background ?? 0xffffff).Rgb);
            scene.FillEllipse(point, new Vector2(4), portFill);
            scene.StrokeEllipse(point, new Vector2(4), border, 2 * PixelScene.LinePixel);
        }
        _chart.Finish(high.X - low.X, high.Y - low.Y + top);
        return true;

        // Whether a box stands right below the one that links to it, and the side of that one the link leaves: to a box below on the left
        // past the rows further down, whose boxes are on the right.
        (bool Below, bool Left) Side(int edge) {
            (int from, int row, int to) = _edges[edge];
            float across = _graph.Items[to].X - _graph.Items[from].X;
            bool below = MathF.Abs(across) < 1;
            return (below, below ? row < _boxes[from].LastLinked : across < 0);
        }

        // Which way a tree link goes: along the flow, except to a box that an engine without ranks puts across it. One beside its box is
        // entered at the side that faces it, one above or below from there.
        FlowDirection Way(LayeredGraph.Item a, LayeredGraph.Item b) {
            FlowDirection aside = b.X < a.X ? FlowDirection.Left : FlowDirection.Right, upright = b.Y < a.Y ? FlowDirection.Up : FlowDirection.Down;
            bool beside = b.Left >= a.Right + 16 || b.Right <= a.Left - 16, over = b.Top >= a.Bottom + 16 || b.Bottom <= a.Top - 16;
            return beside && (horizontal || !over) ? aside : over ? upright : flow;
        }

        // Straight from the row into the side of the box, where the row is as high as that box and nothing stands between. A tidy tree has
        // each box in line with its parent already. References enter at the height of the box's key, so a link along the flow does too where
        // there is one: at another height the two would cross on their way in. Nor does it enter at a mark, as if it were that row's line.
        Vector2[]? Level(int edge, FlowDirection way, Vector2 start) {
            if (way is not (FlowDirection.Left or FlowDirection.Right) || marks is null)
                return null;
            (int from, _, int to) = _edges[edge];
            if (way == flow && named?.Contains(to) == true)
                return null;
            LayeredGraph.Item b = _graph.Items[to];
            Vector2 end = new(way == FlowDirection.Left ? b.Right : b.Left, start.Y);
            if (start.Y < b.Top + 12 || start.Y > b.Bottom - 12 || !Free(start, end, from, to))
                return null;
            List<Row> rows = _boxes[to].Rows;
            for (int i = 0; i < rows.Count; i++) {
                if (MathF.Abs(b.Top + rows[i].Top + (rows[i].Height / 2) - start.Y) < LanePitch && marks.Contains((to, i, way == FlowDirection.Right)))
                    return null;
            }

            return [start, end];
        }

        // Where a tree link leaves its row and enters the box it goes to.
        (Vector2 Start, bool Left, Vector2 End, FlowDirection Way) Ends(int edge) {
            (int from, int rowIndex, int to) = _edges[edge];
            LayeredGraph.Item a = _graph.Items[from], b = _graph.Items[to];
            Row row = _boxes[from].Rows[rowIndex];
            FlowDirection way = Way(a, b);
            bool left = way == FlowDirection.Left || (way != FlowDirection.Right && Side(edge).Left);
            float entry = b.Top + (EntryHeight(_boxes[to]) / 2);
            return (new(left ? a.Left : a.Right, a.Top + row.Top + (row.Height / 2)), left, way switch {
                FlowDirection.Down => new(b.X, b.Top),
                FlowDirection.Up => new(b.X, b.Bottom),
                FlowDirection.Left => new(b.Right, entry),
                _ => new(b.Left, entry),
            }, way);
        }

        // Round everything in the way, and clear of the lines so far.
        Vector2[] Searched(int edge) {
            (Vector2 start, bool left, Vector2 end, FlowDirection way) = Ends(edge);
            Vector2 arrive = way switch { FlowDirection.Down => -Vector2.UnitY, FlowDirection.Up => Vector2.UnitY, FlowDirection.Left => Vector2.UnitX, _ => -Vector2.UnitX };
            Vector2 leave = left ? -Vector2.UnitX : Vector2.UnitX;
            if (!router!.TryRoute(start, leave, end, arrive, PixelRouter.Clear, out List<Vector2> found)) {
                found = PlainRoute(start, leave, end, arrive);
                (_plain ??= []).Add(edge);
            }
            return [.. found];
        }

        void Collapse(Vector2 right, int background) {
            int ink = PixelChart.ReadableOn(collapsed, background);
            for (int dot = 0; dot < 3; dot++)
                scene.FillEllipse(right - new Vector2(2 + (dot * 7), 0), new Vector2(2), ink);
        }

        // The colour a style writes stays as written; any other gives way where it does not read.
        static int Ink(TextColor written, int own, int ground, bool asWritten = false) {
            return !written.IsDefault ? written.Paint : asWritten ? own : PixelChart.ReadableOn(own, ground);
        }
    }

    // jsonBorder<n> and jsonHeaderBkg<n> (diagram-json theme/table.ts): slot n of the theme's borderColorArray and bkgColorArray
    // where it carries them (the indigo and redux-color themes; their dark ones carry no fills), else primaryBorderColor and
    // clusterBkg at every depth.
    private static int DepthBorder(DiagramTheme? theme, int depth, int primaryBorder) =>
        theme?.ReduxColorSlots == true ? DiagramTheme.ReduxNodeStyle(depth).Stroke.Rgb : primaryBorder;

    private static int DepthHeader(DiagramTheme? theme, int depth) =>
        theme is { ReduxColorSlots: true, IsDark: not true } ? DiagramTheme.ReduxNodeStyle(depth).Fill.Rgb : theme?.ClusterFill.Rgb ?? 0xf9f9fb;

    internal static int PrimaryBorder(DiagramTheme? theme) => (theme?.PrimaryBorder ?? theme?.NodeStroke ?? 0x28253d).Rgb;
    private static int PrimaryText(DiagramTheme? theme) => (theme?.PrimaryText ?? theme?.NodeText ?? 0x28253d).Rgb;

    // jsonBoxBkg: the page under the indigo family (D909), mainBkg otherwise (diagram-json theme/table.ts).
    internal static int BodyFill(DiagramTheme? theme) => theme is null ? 0xffffff
        : theme.Tokens.Family == ThemeFamily.Indigo ? theme.Background.Rgb : theme.NodeFill.Rgb;

    /// <summary>A row's band as an outline: square corners, or an arc of <paramref name="above"/> at the top ones and of <paramref name="below"/> at the bottom ones.</summary>
    private static ReadOnlySpan<Vector2> Band(Span<Vector2> points, Vector2 low, Vector2 high, float above, float below) {
        const int steps = 6;
        int count = 0;
        for (int corner = 0; corner < 4; corner++) {
            bool right = corner is 1 or 2, bottom = corner >= 2;
            float radius = bottom ? below : above;
            Vector2 at = new(right ? high.X : low.X, bottom ? high.Y : low.Y);
            if (radius <= 0) {
                points[count++] = at;
                continue;
            }
            Vector2 center = at + new Vector2(right ? -radius : radius, bottom ? -radius : radius);
            for (int step = 0; step <= steps; step++) {
                (float sin, float cos) = Angle.SinCos((corner + 2 + ((float)step / steps)) * (MathF.PI / 2));
                points[count++] = center + (new Vector2(cos, sin) * radius);
            }
        }
        return points[..count];
    }

    private static LabelFont Spaced(LabelFont font, in SceneStyle style) => style.Font(font, 1);

    // An author's fill as it is painted, where Body is what it looks like on the page.
    private static RgbaColor Translucent(in SceneStyle style, int fallback) {
        RgbaColor ink = new(style.Fill.IsDefault ? fallback : style.Fill.Rgb, style.Fill.IsDefault ? (byte)255 : style.Fill.Alpha);
        return style.FillOpacity is byte share ? ink with { Alpha = PixelSceneBuilder.Thin(ink.Alpha, share) } : ink;
    }

    private static int Body(SceneStyle style, int fallback, int canvas) {
        int color = style.Fill.IsDefault ? fallback : style.Fill.Over(canvas);
        return style.FillOpacity is byte alpha && alpha < 255 ? ThemeVariables.Mix(color, canvas, alpha / 255.0) : color;
    }

    // The value colours are contrast(jsonBoxBkg, <hue>, textColor), with lighter hues under a dark theme and under darkMode.
    private static int ValueColor(JsonDatumKind? kind, int background, int primaryText, int text, bool dark) => kind switch {
        null => Contrast(background, dark ? 0xa5b4fc : 0x4b48c9, text),
        JsonDatumKind.Number => Contrast(background, dark ? 0xfdba74 : 0xb4530a, text),
        JsonDatumKind.Boolean => Contrast(background, dark ? 0x5eead4 : 0x0b7a5c, text),
        JsonDatumKind.Null => Contrast(background, dark ? 0xa8a5be : 0x6b6880, text),
        JsonDatumKind.Object or JsonDatumKind.Array => Contrast(background, dark ? 0xb4b2c6 : 0x5c5a72, text),
        _ => Readable(primaryText, background),
    };

    /// <summary>Mermaid's <c>contrast(bg, a, b)</c> (core/src/theme/dsl.ts): <paramref name="color"/>, unless it misses AA on the background and <paramref name="other"/> reads better.</summary>
    private static int Contrast(int background, int color, int other) {
        double first = Ratio(color, background);
        return first >= 4.5 || Ratio(other, background) <= first ? color : other;
    }

    private static double Ratio(int color, int background) => PixelChart.ContrastRatio(color, background);

    private static int Readable(int color, int background) => PixelChart.ReadableOn(color, background);
}
