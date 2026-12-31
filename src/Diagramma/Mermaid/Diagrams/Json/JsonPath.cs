namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Source-span paths resolved directly against ordered values, without decoded path strings.</summary>
internal static class JsonPath {
    internal static int ViewMarker(ReadOnlySpan<char> text) {
        bool quoted = false;
        for (int i = 0; i + 1 < text.Length; i++) {
            if (quoted && text[i] == '\\')
                i++;
            else if (text[i] == '"')
                quoted = !quoted;
            else if (!quoted && text[i] == '@' && text[i + 1] == '{')
                return i;
        }
        return -1;
    }

    internal static bool Valid(ReadOnlySpan<char> path) => Read(default, path, false, out _);

    internal static bool Resolve(JsonDatum root, ReadOnlySpan<char> path, out JsonDatum value) => Read(root, path, true, out value);

    private static bool Read(JsonDatum root, ReadOnlySpan<char> path, bool resolve, out JsonDatum value) {
        value = root;
        if (path.IsEmpty)
            return false;
        int at = 0;
        bool found = true, first = true;
        if (path[0] == '$' && (path.Length == 1 || path[1] is '.' or '[')) {
            at++;
            first = false;
        }
        while (at < path.Length) {
            bool quoted = false, index = false;
            int number = 0, start;
            if (path[at] == '[') {
                at++;
                start = at;
                if (at < path.Length && path[at] == '"') {
                    quoted = true;
                    at++;
                    bool closed = false;
                    while (at < path.Length) {
                        char unit = path[at++];
                        if (unit == '"') {
                            closed = true;
                            break;
                        }
                        if (unit < ' ')
                            return false;
                        if (unit != '\\')
                            continue;
                        if (at == path.Length)
                            return false;
                        char escape = path[at++];
                        if (escape == 'u') {
                            for (int i = 0; i < 4; i++) {
                                if (at == path.Length || JsonText.Hex(path[at++]) < 0)
                                    return false;
                            }
                        }
                        else if (escape is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't')) {
                            return false;
                        }
                    }
                    if (!closed)
                        return false;
                }
                else {
                    index = true;
                    while (at < path.Length && char.IsAsciiDigit(path[at])) {
                        int digit = path[at++] - '0';
                        // Syntactically valid large indexes simply name no array item.
                        number = number > (int.MaxValue - digit) / 10 ? int.MaxValue : (number * 10) + digit;
                    }
                    if (at == start || (at - start > 1 && path[start] == '0'))
                        return false;
                }
                if (at == path.Length || path[at] != ']')
                    return false;
            }
            else {
                if (!first && path[at++] != '.')
                    return false;
                start = at;
                if (at == path.Length || !(char.IsAsciiLetter(path[at]) || path[at] is '_' or '$'))
                    return false;
                at++;
                while (at < path.Length && (char.IsAsciiLetterOrDigit(path[at]) || path[at] is '_' or '$'))
                    at++;
            }
            ReadOnlySpan<char> key = path[start..at];
            if (resolve && found) {
                found = false;
                if (index && value.Kind == JsonDatumKind.Array) {
                    int item = 0;
                    foreach (JsonDatum child in value.Items) {
                        if (item++ == number) {
                            value = child;
                            found = true;
                            break;
                        }
                    }
                }
                else if (!index && value.Kind == JsonDatumKind.Object) {
                    foreach (JsonMember member in value.Members) {
                        bool same = member.KeyEquals(key, quoted ? DataEncoding.Json : DataEncoding.Plain);
                        if (same) {
                            found = member.TryGetValue(out value);
                            break;
                        }
                    }
                }
            }
            if (quoted || index)
                at++;
            first = false;
        }
        return !resolve || found;
    }

}
