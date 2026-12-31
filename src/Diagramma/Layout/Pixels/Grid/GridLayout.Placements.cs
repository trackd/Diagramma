namespace Diagramma.Layout.Pixels.Grid;

/// <summary>A row or column as the author wrote it: absent, a number, or a value of another kind, shown as Mermaid shows it.</summary>
internal readonly record struct GridCoordinate(bool Set, double Value, string? Shown = null, string? Kind = null) {
    internal static GridCoordinate Of(double value) => new(true, value);
    /// <summary>A value that is no number: <paramref name="shown"/> as JavaScript prints it (a string quoted), and its <c>typeof</c>.</summary>
    internal static GridCoordinate Other(string shown, string kind) => new(true, double.NaN, shown, kind);
}

/// <summary>A placement before it is checked: from <c>grid.placements</c> or from the item itself. Unknown alignments are <see cref="GridAlign.Unset"/>.</summary>
internal struct GridRawPlacement {
    internal GridCoordinate Row, Column;
    internal GridAlign HorizontalAlign, VerticalAlign;
    internal static GridRawPlacement None => new() { HorizontalAlign = GridAlign.Unset, VerticalAlign = GridAlign.Unset };
}

/// <summary>One key of <c>grid.placements</c>: its entries, and whether the author gave them as a list.</summary>
internal sealed record GridPlacementEntry(string Key, GridRawPlacement[] Entries, bool IsList);

internal sealed partial class GridLayout {
    // ---- placements.ts resolvePlacements ----

    /// <summary>JavaScript's <c>Number.MAX_SAFE_INTEGER</c>.</summary>
    private const double MaxSafe = 9007199254740991;

    /// <summary>How JavaScript's <c>String(number)</c> prints <paramref name="v"/>, near enough for a message.</summary>
    private static string JsNumber(double v) {
        if (double.IsNaN(v))
            return "NaN";
        if (double.IsInfinity(v))
            return v > 0 ? "Infinity" : "-Infinity";
        if (v == Math.Floor(v) && Math.Abs(v) < 1e21)
            return v.ToString("F0", CultureInfo.InvariantCulture);
        string r = v.ToString("R", CultureInfo.InvariantCulture);
        int e = r.IndexOf('E');
        if (e < 0)
            return r;
        int exponent = int.Parse(r.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        return string.Concat(r.AsSpan(0, e), exponent < 0 ? "e-" : "e+", Math.Abs(exponent).ToString(CultureInfo.InvariantCulture));
    }

    private static GridLayoutException Invalid(string id, string field, in GridCoordinate given) {
        string shown, kind;
        if (given.Shown is { } s) {
            (shown, kind) = (s, given.Kind ?? "object");
        }
        else if (double.IsNaN(given.Value)) {
            (shown, kind) = ("null", "null");
        }
        else {
            (shown, kind) = (JsNumber(given.Value), "number");
        }
        return new(GridDiagnostic.InvalidCoordinate, string.Concat(
            "Invalid ", field, " for placement \"", id, "\": expected a safe integer; received ", shown, " (", kind, ")."));
    }

    private static long? Coordinate(string id, string field, in GridCoordinate c) {
        if (!c.Set)
            return null;
        if (c.Shown is not null || !double.IsFinite(c.Value) || c.Value != Math.Floor(c.Value) || Math.Abs(c.Value) > MaxSafe)
            throw Invalid(id, field, c);
        return (long)c.Value;
    }

    /// <summary>placements.ts <c>checked</c>.</summary>
    internal static GridPlacement Checked(string id, in GridRawPlacement raw) => new() {
        Row = Coordinate(id, "row", raw.Row),
        Column = Coordinate(id, "column", raw.Column),
        HorizontalAlign = raw.HorizontalAlign,
        VerticalAlign = raw.VerticalAlign,
    };

    /// <summary>
    /// placements.ts <c>resolvePlacements</c>: checks <paramref name="map"/> (<c>grid.placements</c>, keys that start with <c>__</c>
    /// left out) and each item's own placement (<paramref name="own"/>, keyed by <paramref name="keys"/> or the item's id), merges
    /// them, own values first, into <see cref="GridInput.Placements"/>, and warns of map keys that name nothing or have entries left
    /// over. Throws <see cref="GridLayoutException"/> for a coordinate that is no safe integer.
    /// </summary>
    internal static void ResolvePlacements(GridInput input, IReadOnlyList<GridPlacementEntry>? map, GridRawPlacement[]? own, string?[]? keys, List<(GridDiagnostic Code, string Message)> warnings) {
        int items = input.Items;
        var checkedMap = new Dictionary<string, GridPlacement[]>(StringComparer.Ordinal);
        var order = new List<string>();
        if (map is not null) {
            foreach (GridPlacementEntry entry in map) {
                if (entry.Key.StartsWith("__", StringComparison.Ordinal))
                    continue;
                var list = new GridPlacement[entry.Entries.Length];
                for (int i = 0; i < list.Length; i++) {
                    string id = entry.IsList ? string.Concat(entry.Key, "[", i.ToString(CultureInfo.InvariantCulture), "]") : entry.Key;
                    list[i] = Checked(id, entry.Entries[i]);
                }
                if (checkedMap.TryAdd(entry.Key, list))
                    order.Add(entry.Key);
                else
                    checkedMap[entry.Key] = list;
            }
        }
        var probe = new GridLayout(input);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        GridPlacement[]? result = null;
        for (int item = 0; item < items; item++) {
            string id = probe.Id(item);
            string key = keys is not null && item < keys.Length && keys[item] is { } k ? k : id;
            int n = seen.GetValueOrDefault(key);
            seen[key] = n + 1;
            GridPlacement p = checkedMap.TryGetValue(key, out GridPlacement[]? list) && n < list.Length ? list[n] : GridPlacement.None;
            if (own is not null && item < own.Length) {
                GridPlacement mine = Checked(id, own[item]);
                p.Row = mine.Row ?? p.Row;
                p.Column = mine.Column ?? p.Column;
                if (mine.HorizontalAlign != GridAlign.Unset)
                    p.HorizontalAlign = mine.HorizontalAlign;
                if (mine.VerticalAlign != GridAlign.Unset)
                    p.VerticalAlign = mine.VerticalAlign;
            }
            if (!p.IsEmpty)
                (result ??= CreateNone(items))[item] = p;
        }
        input.Placements = result;
        foreach (string key in order) {
            int length = checkedMap[key].Length, n = seen.GetValueOrDefault(key);
            if (n == 0) {
                warnings.Add((GridDiagnostic.PlacementUnknownId, string.Concat("grid.placements names \"", key, "\", which is no node or group of this diagram; ignored.")));
            }
            else if (length > n) {
                warnings.Add((GridDiagnostic.PlacementExtra, string.Concat(
                    "grid.placements has ", length.ToString(CultureInfo.InvariantCulture), " entries for \"", key, "\", which occurs ",
                    n.ToString(CultureInfo.InvariantCulture), " time(s); the last ", (length - n).ToString(CultureInfo.InvariantCulture), " are ignored.")));
            }
        }

        static GridPlacement[] CreateNone(int items) {
            var a = new GridPlacement[items];
            Array.Fill(a, GridPlacement.None);
            return a;
        }
    }
}
