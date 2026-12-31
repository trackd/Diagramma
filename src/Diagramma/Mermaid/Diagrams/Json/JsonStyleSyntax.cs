namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Style statement boundaries, preserving quoted keys and source spans.</summary>
internal static class JsonStyleSyntax {
    internal static int Boundary(ReadOnlySpan<char> text, bool comma) {
        bool quoted = false;
        for (int i = 0; i < text.Length; i++) {
            if (quoted && text[i] == '\\')
                i++;
            else if (text[i] == '"')
                quoted = !quoted;
            else if (!quoted && (comma ? text[i] == ',' : text[i] is ' ' or '\t'))
                return i;
        }
        return text.Length;
    }

    internal static bool Name(ReadOnlySpan<char> name) {
        if (name.IsEmpty || !(char.IsAsciiLetter(name[0]) || name[0] == '_'))
            return false;
        for (int i = 1; i < name.Length; i++) {
            if (!(char.IsAsciiLetterOrDigit(name[i]) || name[i] is '_' or '-'))
                return false;
        }

        return true;
    }

    internal static bool Parse(ReadOnlySpan<char> text, JsonStatementKind kind, out int end) {
        end = Boundary(text, false);
        if (end == text.Length || end == 0 || text[end..].Trim().IsEmpty)
            return false;
        ReadOnlySpan<char> targets = text[..end];
        if (kind == JsonStatementKind.Style)
            return JsonPath.Valid(targets);
        if (kind == JsonStatementKind.ClassAssignment && !Name(text[end..].Trim()))
            return false;
        while (true) {
            int comma = Boundary(targets, true);
            ReadOnlySpan<char> target = targets[..comma];
            if (!(kind == JsonStatementKind.ClassDefinition ? Name(target) : JsonPath.Valid(target)))
                return false;
            if (comma == targets.Length)
                return true;
            targets = targets[(comma + 1)..];
        }
    }
}
