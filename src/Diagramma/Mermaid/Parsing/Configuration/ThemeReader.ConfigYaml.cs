using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Indented YAML configuration from front matter.</summary>
internal static partial class ThemeReader {
    // ----- YAML

    /// <summary>Nested <c>key: value</c> lines. A value may be a flow mapping on one line.</summary>
    private static void Yaml(ReadOnlySpan<char> text, Found found, Span<Setting> numbers = default, List<int>? levels = null, List<string>? path = null) {
        found.YamlValues = true;
        levels?.Clear();
        path?.Clear();
        levels ??= [];
        path ??= [];
        int skipUntil = 0;
        foreach (Range range in text.Split('\n')) {
            if (range.Start.GetOffset(text.Length) < skipUntil)
                continue;
            ReadOnlySpan<char> raw = text[range], line = raw.Trim();
            if (line.IsEmpty || line[0] == '#')
                continue;
            int lead = raw.Length - raw.TrimStart().Length;
            if (line[0] == '-') {
                found.Keys?.ListItem();
                if (GridListItem(raw, range.Start.GetOffset(text.Length), levels, path, found))
                    continue;
                // `- key: value`: the item is a level of its own, and the rest of the line a line of its map (or of a list in it).
                while (ConfigurationColorList.Dash(line) && levels.Count <= MaxDepth) {
                    ListItem(lead, levels, path, found);
                    lead += line.Length - line[1..].TrimStart().Length;
                    line = line[1..].TrimStart();
                }
                if (line.IsEmpty || line[0] is '#' or '-')
                    continue;
                if (!MapLine(line)) {
                    // An item without a key: only the key check reads it, for the keys and strings in it.
                    if (found.Keys is not null) {
                        int at = 0, depth = path.Count;
                        bool any = false;
                        Value(line, ref at, path, found, ref any, range.Start.GetOffset(text.Length) + lead, yaml: true);
                        path.RemoveRange(depth, path.Count - depth);
                    }
                    continue;
                }
            }
            int lineOffset = range.Start.GetOffset(text.Length) + lead;
            int colon;
            string key;
            SourceSpan keySpan;
            if (line[0] is '"' or '\'') {
                int keyEnd = 0;
                if (!Scalar(line, ref keyEnd, true, out Range keyRange, true)) {
                    found.InvalidScalar(new(found.Span.Start + lineOffset, line.Length));
                    continue;
                }
                if (!Quoted(line[..keyEnd], true, out key)) {
                    found.InvalidScalar(new(found.Span.Start + lineOffset, keyEnd));
                    continue;
                }
                keySpan = new(found.Span.Start + lineOffset + keyRange.Start.Value, keyRange.End.Value - keyRange.Start.Value);
                Space(line, ref keyEnd);
                if (keyEnd >= line.Length || line[keyEnd] != ':')
                    continue;
                colon = keyEnd;
            }
            else {
                colon = line.IndexOf(':');
                if (colon < 1)
                    continue;
                key = CanonicalKey(line[..colon].Trim());
                keySpan = new(found.Span.Start + lineOffset, line[..colon].TrimEnd().Length);
            }
            int indent = lead;
            while (levels.Count > 0 && levels[^1] >= indent) {
                levels.RemoveAt(levels.Count - 1);
                path.RemoveAt(path.Count - 1);
            }
            if (levels.Count > MaxDepth)
                return;
            levels.Add(indent);
            path.Add(key);
            ReadOnlySpan<char> tail = line[(colon + 1)..];
            ReadOnlySpan<char> value = tail.Trim();
            int valueOffset = range.Start.GetOffset(text.Length) + lead
                + colon + 1 + (tail.Length - tail.TrimStart().Length);
            found.Keys?.Key(path, keySpan, value.IsEmpty || value[0] == '#' ? ConfigValueKind.Unresolved
                : value is "null" or "~" or "Null" or "NULL" ? ConfigValueKind.Null : ConfigValueKind.Value);
            Key option = Option(path);
            if (value.IsEmpty || (value[0] == '#' && ((value.Length > 1 && value[1] == ' ') || option is Key.JourneyActorColours or Key.JourneySectionColours))) {
                found.TreeViewMapObject(path);
                found.Opened(path, false);
                if (option == Key.C4BetaHideStereotypes && YamlPaletteBlock(text, Math.Min(text.Length, range.End.GetOffset(text.Length) + 1), indent, out SourceSpan hiddenBlock)) {
                    Found.MergeC4BetaHidden(numbers, text.Slice(hiddenBlock.Start, hiddenBlock.Length), new(found.Span.Start + hiddenBlock.Start, hiddenBlock.Length), true);
                    skipUntil = hiddenBlock.End;
                }
                if (found.JsonDiagram && path.Count == 2 && path[0] == "themeVariables" && path[1] is "borderColorArray" or "bkgColorArray" &&
                    YamlPaletteBlock(text, Math.Min(text.Length, range.End.GetOffset(text.Length) + 1), indent, out SourceSpan jsonBlock)) {
                    found.Take(path, text.Slice(jsonBlock.Start, jsonBlock.Length), valueSpan: new(found.Span.Start + jsonBlock.Start, jsonBlock.Length));
                    skipUntil = jsonBlock.End;
                }
                if ((option is Key.JourneyActorColours or Key.JourneySectionColours)
                    && YamlPaletteBlock(text, Math.Min(text.Length, range.End.GetOffset(text.Length) + 1), indent, out SourceSpan block)) {
                    found.JourneyPaletteBlock(option, new(found.Span.Start + block.Start, block.Length), numbers);
                    skipUntil = block.End;
                }
                if (Found.IsLineHops(path) || Found.IsCurve(path) || Found.IsFlowchartSize(path) || Found.IsFlowchartUseMaxWidth(path) || Found.IsWrap(path) || Found.IsMirrorActors(path) || Found.IsShowNumbers(path) || Found.IsSequenceSize(path) || Found.IsSankeyLinkColor(path) || Found.IsSankeySize(path) || Found.IsSankeyLabel(path) || Found.IsPieOption(path) || Found.IsCartesianDimension(path) || Found.IsCartesianOrientation(path) || Found.IsSvgWidth(path))
                    found.Take(path, string.Empty, false);
                continue;
            }
            // The key check pass reads every flow list, for the keys and strings of its items.
            if (value[0] == '{' || (value[0] == '[' && (GridConfig.Owns(path) || found.Keys is not null))) {
                int at = 0;
                bool any = false;
                int depth = path.Count;
                Value(value, ref at, path, found, ref any, valueOffset, yaml: true, numbers: numbers);
                path.RemoveRange(depth, path.Count - depth);
                continue;
            }
            if (value[0] is '"' or '\'') {
                int end = 0;
                bool complete = Scalar(value, ref end, false, out _, true);
                if (!complete && path.Count == 1 && path[0] == "themeCSS") {
                    int opaqueEnd = 0;
                    if (Scalar(text[valueOffset..], ref opaqueEnd, false, out _, true)) {
                        // Opaque unsupported CSS must not become YAML options on later lines.
                        skipUntil = valueOffset + opaqueEnd;
                        found.InvalidScalar(new(found.Span.Start + valueOffset, opaqueEnd));
                        continue;
                    }
                }
                if (!complete)
                    found.InvalidScalar(new(found.Span.Start + valueOffset, value.Length));
                else if (PlainQuoted(value[..end], true))
                    found.TakeScalar(path, value[1..(end - 1)], valueSpan: new SourceSpan(found.Span.Start + valueOffset, end), numbers: numbers);
                else if (Quoted(value[..end], true, out string decoded))
                    found.TakeScalar(path, decoded.AsSpan(), valueSpan: new SourceSpan(found.Span.Start + valueOffset, end), numbers: numbers, decodedReference: decoded);
                else
                    found.InvalidScalar(new(found.Span.Start + valueOffset, end));
                continue;
            }
            int comment = value.IndexOf(" #");
            ReadOnlySpan<char> scalar = (comment < 0 ? value : value[..comment]).Trim();
            var scalarSpan = new SourceSpan(found.Span.Start + valueOffset, scalar.Length);
            // A flow list is read whole by its key; its items are no scalars of their own here.
            if (scalar.Length > 0 && scalar[0] == '[')
                found.Take(path, scalar, IsString(scalar), scalarSpan, numbers);
            else
                found.TakeScalar(path, scalar, IsString(scalar), scalarSpan, numbers);
        }
    }

    /// <summary>Opens the item of a block list whose dash is at <paramref name="indent"/>: a level with no name, below the list's key.</summary>
    private static void ListItem(int indent, List<int> levels, List<string> path, Found found) {
        // A list may stand at its key's own indent, so a key there stays open; an item there is the one before.
        while (levels.Count > 0 && levels[^1] > indent) {
            levels.RemoveAt(levels.Count - 1);
            path.RemoveAt(path.Count - 1);
        }
        bool next = levels.Count > 0 && levels[^1] == indent && path[^1].Length == 0;
        if (!next) {
            levels.Add(indent);
            path.Add(string.Empty);
        }
        found.Keys?.BlockItem(path.Count - 1, next);
    }

    /// <summary>Whether an item's text is a map's first line: a key, a colon, and a blank or the line's end.</summary>
    private static bool MapLine(ReadOnlySpan<char> line) {
        if (line[0] is '{' or '[')
            return false;
        int end = 0;
        if (line[0] is '"' or '\'') {
            if (!Scalar(line, ref end, true, out _, true))
                return false;
            Space(line, ref end);
            return end < line.Length && line[end] == ':';
        }
        for (; end < line.Length; end++) {
            if (line[end] == ':' && (end + 1 == line.Length || line[end + 1] is ' ' or '\t'))
                return end == line.IndexOf(':');
        }

        return false;
    }

    /// <summary>
    /// A block list item under <c>grid.placements.id</c>, one placement of that id: <c>- { row: 1 }</c>, or <c>- row: 1</c>
    /// with the rest of its map on the deeper lines below. The id's first item makes it a list. False for an item of another list.
    /// </summary>
    private static bool GridListItem(ReadOnlySpan<char> raw, int start, List<int> levels, List<string> path, Found found) {
        int indent = raw.IndexOfAnyExcept(' ', '\t');
        int keep = levels.Count;
        while (keep > 0 && (levels[keep - 1] > indent || (levels[keep - 1] == indent && path[keep - 1].Length == 0)))
            keep--;
        if (keep != 3 || path[0] != "grid" || path[1] != "placements")
            return false;
        levels.RemoveRange(keep, levels.Count - keep);
        path.RemoveRange(keep, path.Count - keep);
        found.ListedGrid(path);
        levels.Add(indent);
        path.Add(string.Empty);
        ReadOnlySpan<char> tail = raw[(indent + 1)..];
        ReadOnlySpan<char> item = tail.TrimStart();
        int itemOffset = start + raw.Length - item.Length;
        if (!item.IsEmpty && item[0] == '{') {
            int at = 0;
            bool any = false;
            Value(item.TrimEnd(), ref at, path, found, ref any, itemOffset, yaml: true);
            path.RemoveRange(keep + 1, path.Count - keep - 1);
            return true;
        }
        found.Opened(path, false);
        int colon = item.IndexOf(':');
        if (colon < 1)
            return true;
        ReadOnlySpan<char> value = item[(colon + 1)..].Trim();
        int comment = value.IndexOf(" #");
        if (comment >= 0)
            value = value[..comment].TrimEnd();
        if (value.IsEmpty || value[0] == '#')
            return true;
        path.Add(CanonicalKey(item[..colon].Trim()));
        if (value[0] is '"' or '\'') {
            int end = 0;
            if (Scalar(value, ref end, false, out _, true) && Quoted(value[..end], true, out string decoded))
                found.Take(path, decoded.AsSpan(), true);
        }
        else {
            found.Take(path, value, IsString(value));
        }

        path.RemoveAt(path.Count - 1);
        return true;
    }

    private static bool YamlPaletteBlock(ReadOnlySpan<char> text, int start, int keyIndent, out SourceSpan block) {
        block = default;
        int indent = -1, end = start;
        foreach (Range range in text[start..].Split('\n')) {
            int begin = start + range.Start.GetOffset(text.Length - start);
            int stop = start + range.End.GetOffset(text.Length - start);
            ReadOnlySpan<char> raw = text[begin..stop], line = raw.Trim();
            if (line.IsEmpty || line[0] == '#') {
                end = stop;
                continue;
            }
            int current = raw.Length - raw.TrimStart().Length;
            bool entry = ConfigurationColorList.Dash(line);
            if (indent < 0) {
                if (!entry || current < keyIndent)
                    return false;
                indent = current;
            }
            else if (current < indent || (current == indent && !entry)) {
                break;
            }

            end = stop;
        }
        if (indent < 0)
            return false;
        block = new(start, end - start);
        return true;
    }
}
