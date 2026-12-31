namespace Diagramma.PowerShell.Drawing;

/// <summary>Makes file names of names from data: usable on every system, and never a way out of the folder.</summary>
internal static class FileNames {
    private const int MaxLength = 100;
    private static readonly HashSet<string> s_reserved = new(StringComparer.OrdinalIgnoreCase) {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    internal static string Of(string? name, string otherwise) {
        if (string.IsNullOrWhiteSpace(name))
            return otherwise;
        if (name.Length > MaxLength)
            name = name[..(char.IsHighSurrogate(name[MaxLength - 1]) ? MaxLength - 1 : MaxLength)];
        // Windows' rules on every system, so that the files can be copied anywhere.
        string clean = string.Create(name.Length, name, static (span, source) => {
            for (int i = 0; i < span.Length; i++) {
                span[i] = source[i] < ' ' || source[i] is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' or '\u007f'
                    || char.IsControl(source[i]) || char.GetUnicodeCategory(source[i]) == System.Globalization.UnicodeCategory.Format ? '_' : source[i];
            }
        }).TrimStart(' ').TrimEnd(' ', '.');
        if (clean.Length == 0 || clean.Trim('.', ' ').Length == 0)
            return otherwise;
        int dot = clean.IndexOf('.', StringComparison.Ordinal);
        return s_reserved.Contains((dot < 0 ? clean : clean[..dot]).TrimEnd()) ? "_" + clean : clean;
    }
}
