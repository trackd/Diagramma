namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>Portable Unicode equivalents for common diagram icons; no icon font is loaded.</summary>
internal static class Icons {
    private static readonly (string Name, string Glyph)[] s_known = [
        ("fa-book", "📚"), ("fa-book-open", "📚"), ("fa-wallet", "👛"), ("fa-money-bill", "👛"), ("fa-person-hiking", "🥾"), ("fa-hiking", "🥾"),
        ("fa-car", "🚗"), ("fa-home", "⌂"), ("fa-house", "⌂"), ("fa-user", "👤"), ("fa-person", "👤"), ("fa-users", "👥"), ("fa-database", "▤"),
        ("fa-server", "▣"), ("fa-cloud", "☁"), ("fa-code", "⌘"), ("fa-code-branch", "⌘"), ("fa-check", "✓"), ("fa-check-circle", "✓"),
        ("fa-times", "✕"), ("fa-xmark", "✕"), ("fa-warning", "⚠"), ("fa-triangle-exclamation", "⚠"), ("fa-lightbulb", "💡"), ("fa-star", "★"),
        ("fa-heart", "♥"), ("fa-gear", "⚙"), ("fa-cog", "⚙"), ("fa-clock", "◷"), ("fa-envelope", "✉"), ("fa-lock", "🔒"), ("fa-key", "🔑"),
        ("fa-globe", "🌐"), ("fa-laptop", "💻"), ("fa-rocket", "🚀"), ("fa-file", "▯"), ("fa-folder", "📁"), ("fa-calendar", "▦"),
    ];

    /// <summary>The names that <see cref="Find"/> knows.</summary>
    internal static string[] Names => Array.ConvertAll(s_known, static icon => icon.Name);

    internal static string? Find(ReadOnlySpan<char> name) {
        if (!name.StartsWith("fa-"))
            return null;
        foreach ((string known, string glyph) in s_known) {
            if (name.SequenceEqual(known))
                return glyph;
        }
        return null;
    }
}
