namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>Formats generic notation in each typed member field without pairing across a method's fields.</summary>
internal static class ClassMemberText {
    internal static bool NeedsFormatting(MermaidDocument document, in ClassMemberData member) =>
        document.Text(member.Name).Contains('~') || document.Text(member.Parameters).Contains('~') || document.Text(member.ReturnType).Contains('~');

    internal static string Read(MermaidDocument document, in ClassMemberData member) {
        int capacity = checked((member.Text.Length * 2) + 16);
        char[]? rented = null;
        Span<char> buffer = capacity <= 1024 ? stackalloc char[capacity] : (rented = ArrayPool<char>.Shared.Rent(capacity));
        try {
            int written = 0;
            char visibility = member.Visibility switch {
                ClassMemberVisibility.Public => '+',
                ClassMemberVisibility.Private => '-',
                ClassMemberVisibility.Protected => '#',
                ClassMemberVisibility.Package => '~',
                _ => '\0',
            };
            if (visibility != '\0') {
                buffer[written++] = visibility;
                if (member.Text.Length > 1 && document.Text(member.Text)[1] == ' ')
                    buffer[written++] = ' ';
            }
            ReadOnlySpan<char> name = document.Text(member.Name);
            if (member.Kind == ClassMemberKind.Attribute && visibility == '\0') {
                if (name.Length >= 2 && name[0] == '"' && name[^1] == '"')
                    name = name[1..^1];
                if (name.Length >= 2 && name[0] == '`' && name[^1] == '`')
                    name = SyntaxReader.WithoutMarkup(name[1..^1], markdown: true, preserveWhitespace: true).AsSpan();
            }
            GenericTypes.Write(name, buffer, ref written, decode: true);
            if (member.Kind == ClassMemberKind.Method) {
                buffer[written++] = '(';
                GenericTypes.Write(document.Text(member.Parameters).Trim(), buffer, ref written, decode: true);
                buffer[written++] = ')';
                ReadOnlySpan<char> result = document.Text(member.ReturnType).Trim();
                if (!result.IsEmpty) {
                    // Retain the existing explicit-colon compatibility form without adding a second colon.
                    if (result[0] == ':')
                        result = result[1..].TrimStart();
                    " : ".CopyTo(buffer[written..]);
                    written += 3;
                    GenericTypes.Write(result, buffer, ref written, decode: true);
                }
            }
            return buffer[..written].Trim().ToString();
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }
}
