namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// The <c>grid</c> config section as the config readers walk it (Mermaid 13's layout-grid config fragment): its settings
/// (settings.ts <c>gridSettings</c>), <c>curve</c> and <c>edgeCornerRadius</c> (curve.ts) and <c>grid.placements</c>, each key
/// one placement or a list of them. A later source replaces a key an earlier one set, as Mermaid merges config.
/// </summary>
internal sealed class GridConfig {
    private readonly Dictionary<string, (string Value, bool IsString)> _scalars = new(StringComparer.Ordinal);
    private SourceSpan _curve;
    private readonly List<(string Key, List<GridRawPlacement> Entries, bool IsList)> _placements = [];

    /// <summary>Whether <paramref name="path"/> is in the <c>grid</c> section.</summary>
    internal static bool Owns(List<string> path) => path.Count >= 2 && path[0] == "grid";

    /// <summary>
    /// An object or list opens at <paramref name="path"/>: <c>grid.placements.id</c> starts that key afresh, as one placement or
    /// a list; <c>grid.placements.id[]</c> starts the list's next placement.
    /// </summary>
    internal void Opened(List<string> path, bool list) {
        if (path.Count == 3 && path[1] == "placements")
            Start(path[2], list);
        else if (path.Count == 4 && path[1] == "placements" && path[3].Length == 0 && Find(path[2]) is int at && _placements[at].IsList)
            _placements[at].Entries.Add(GridRawPlacement.None);
    }

    /// <summary>A YAML block list item opens under <c>grid.placements.<paramref name="key"/></c>: its first item starts the key afresh as a list.</summary>
    internal void Listed(string key) {
        if (Find(key) is not int at || !_placements[at].IsList)
            Start(key, true);
    }

    /// <summary>A scalar at <paramref name="path"/>, which <see cref="Owns"/>.</summary>
    internal void Take(List<string> path, ReadOnlySpan<char> value, SourceSpan span, bool isString) {
        if (path[1] != "placements") {
            if (path.Count == 2)
                _scalars[path[1]] = (value.ToString(), isString);
            if (path is [_, "curve"])
                _curve = span;
            return;
        }
        // `grid.placements.id: 5` is one placement with nothing in it.
        if (path.Count == 3) {
            Start(path[2], false);
            return;
        }
        bool entry = path.Count == 4 && path[3].Length > 0;
        bool listed = path.Count == 5 && path[3].Length == 0;
        if ((!entry && !listed) || Find(path[2]) is not int at || _placements[at].Entries.Count == 0 || _placements[at].IsList != listed)
            return;
        List<GridRawPlacement> entries = _placements[at].Entries;
        GridRawPlacement placement = entries[^1];
        switch (path[^1]) {
            case "row":
                placement.Row = Coordinate(value, isString);
                break;
            case "column":
                placement.Column = Coordinate(value, isString);
                break;
            case "horizontalAlign":
                placement.HorizontalAlign = isString ? Align(value, horizontal: true) : GridAlign.Unset;
                break;
            case "verticalAlign":
                placement.VerticalAlign = isString ? Align(value, horizontal: false) : GridAlign.Unset;
                break;
            default:
                return;
        }
        entries[^1] = placement;
    }

    /// <summary>The engine's run: the settings with v12's defaults, the placements, and the curve, warning-free until it lays out.</summary>
    internal GridRun Run(MermaidDocument document, SourceSpan span) {
        GridSettings defaults = GridSettings.Defaults;
        double? columns = Length("columns");
        var settings = new GridSettings {
            Columns = columns is { } c ? (int)Math.Min(int.MaxValue, Math.Truncate(c)) : defaults.Columns,
            RowGap = Length("rowGap") ?? defaults.RowGap,
            ColumnGap = Length("columnGap") ?? defaults.ColumnGap,
            CellGap = Length("cellGap") ?? defaults.CellGap,
            ContainerPadding = Length("containerPadding") ?? defaults.ContainerPadding,
            TitleGap = Length("titleGap") ?? defaults.TitleGap,
            HorizontalAlign = SettingAlign("horizontalAlign", true) ?? defaults.HorizontalAlign,
            VerticalAlign = SettingAlign("verticalAlign", false) ?? defaults.VerticalAlign,
        };
        EdgeCurve curve = EdgeCurve.RoundedStep;
        string? unknown = null;
        if (_scalars.TryGetValue("curve", out (string Value, bool IsString) given)) {
            curve = GridLayout.CurveOf(given.IsString ? given.Value : string.Empty, true, out bool bad);
            if (bad || !given.IsString) {
                curve = EdgeCurve.RoundedStep;
                unknown = given.Value;
            }
        }
        List<GridPlacementEntry>? placements = null;
        foreach ((string key, List<GridRawPlacement> entries, bool isList) in _placements)
            (placements ??= []).Add(new GridPlacementEntry(key, [.. entries], isList));
        return new GridRun {
            Document = document,
            Span = span,
            Settings = settings,
            Placements = placements,
            Curve = curve,
            UnknownCurve = unknown,
            CurveSpan = _curve,
            CornerRadius = (float)GridLayout.CornerRadiusOf(Number("edgeCornerRadius")),
        };
    }

    private void Start(string key, bool list) {
        var entries = new List<GridRawPlacement>(1);
        if (!list)
            entries.Add(GridRawPlacement.None);
        if (Find(key) is int at)
            _placements[at] = (key, entries, list);
        else
            _placements.Add((key, entries, list));
    }

    private int? Find(string key) {
        for (int i = 0; i < _placements.Count; i++) {
            if (_placements[i].Key == key)
                return i;
        }
        return null;
    }

    /// <summary>A number setting (not a string, as Mermaid's <c>typeof v === 'number'</c>).</summary>
    private double? Number(string key) =>
        _scalars.TryGetValue(key, out (string Value, bool IsString) v) && !v.IsString
        && double.TryParse(v.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : null;

    /// <summary>settings.ts <c>length</c>: a finite number of at least 0.</summary>
    private double? Length(string key) => Number(key) is { } v && double.IsFinite(v) && v >= 0 ? v : null;

    private GridAlign? SettingAlign(string key, bool horizontal) =>
        _scalars.TryGetValue(key, out (string Value, bool IsString) v) && v.IsString && Align(v.Value, horizontal) is var a && a != GridAlign.Unset ? a : null;

    /// <summary>An alignment as written: <c>left</c>, <c>right</c>, <c>top</c>, <c>bottom</c> or <c>center</c> on its axis, else <see cref="GridAlign.Unset"/>.</summary>
    internal static GridAlign Align(ReadOnlySpan<char> value, bool horizontal) => value switch {
        "center" => GridAlign.Center,
        "left" when horizontal => GridAlign.Start,
        "right" when horizontal => GridAlign.End,
        "top" when !horizontal => GridAlign.Start,
        "bottom" when !horizontal => GridAlign.End,
        _ => GridAlign.Unset,
    };

    /// <summary>A row or column as written: a number, or another value shown as v12 shows it.</summary>
    internal static GridCoordinate Coordinate(ReadOnlySpan<char> value, bool isString) {
        if (isString)
            return GridCoordinate.Other(string.Concat("\"", value.ToString().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal), "\""), "string");
        if (value is "null")
            return GridCoordinate.Other("null", "null");
        if (value is "true" or "false")
            return GridCoordinate.Other(value.ToString(), "boolean");
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            ? GridCoordinate.Of(number)
            : GridCoordinate.Other(string.Concat("\"", value, "\""), "string");
    }
}
