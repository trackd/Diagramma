namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Reads indented YAML label text without replacing its source span.</summary>
internal static class AgentflowBlockScalar {
    internal static bool TryRead(ReadOnlySpan<char> source, ref int cursor, int end, int parentIndent, out string? value) {
        value = null;
        bool folded = source[cursor++] == '>';
        char chomp = '\0';
        int indent = -1;
        while (cursor < end && source[cursor] is not ('\r' or '\n')) {
            char character = source[cursor++];
            if (character is '+' or '-' && chomp == '\0') {
                chomp = character;
            }
            else if (character is >= '1' and <= '9' && indent < 0) {
                indent = parentIndent + character - '0';
            }
            else if (character == '#') {
                while (cursor < end && source[cursor] is not ('\r' or '\n'))
                    cursor++;
            }
            else if (character is not (' ' or '\t')) {
                return false;
            }
        }
        if (cursor >= end)
            return false;
        Newline(source, ref cursor, end);
        var lines = new List<string>();
        while (cursor < end) {
            int start = cursor;
            int stop = start;
            while (stop < end && source[stop] is not ('\r' or '\n'))
                stop++;
            int leading = 0;
            while (start + leading < stop && source[start + leading] == ' ')
                leading++;
            bool blank = source[start..stop].Trim().IsEmpty;
            if (!blank) {
                if (indent < 0) {
                    if (leading <= parentIndent)
                        break;
                    indent = leading;
                }
                if (leading < indent)
                    break;
            }
            lines.Add(blank ? "" : source[(start + indent)..stop].ToString());
            cursor = stop;
            Newline(source, ref cursor, end);
        }
        int trailing = 0;
        while (lines.Count > 0 && lines[^1].Length == 0) {
            lines.RemoveAt(lines.Count - 1);
            trailing++;
        }
        var text = new StringBuilder();
        for (int index = 0; index < lines.Count; index++) {
            string current = lines[index];
            if (index > 0) {
                string previous = lines[index - 1];
                if (!folded || current.Length == 0)
                    text.Append('\n');
                else if (previous.Length > 0)
                    text.Append(char.IsWhiteSpace(previous[0]) || char.IsWhiteSpace(current[0]) ? '\n' : ' ');
            }
            text.Append(current);
        }
        if (chomp == '+')
            text.Append('\n', trailing + (lines.Count > 0 ? 1 : 0));
        else if (chomp != '-' && lines.Count > 0)
            text.Append('\n');
        value = text.ToString();
        return true;
    }

    internal static int LineStart(ReadOnlySpan<char> source, int position) {
        while (position > 0 && source[position - 1] is not ('\r' or '\n'))
            position--;
        return position;
    }

    private static void Newline(ReadOnlySpan<char> source, ref int cursor, int end) {
        if (cursor < end && source[cursor] == '\r')
            cursor++;
        if (cursor < end && source[cursor] == '\n')
            cursor++;
    }
}
