namespace Diagramma.Mermaid.Parsing;

/// <summary>Portable Unicode equivalents for common diagram icons; no icon font is loaded.</summary>
internal static class Icons {
    internal static string? Find(ReadOnlySpan<char> name) => name switch {
        "fa-book" or "fa-book-open" => "📚",
        "fa-wallet" or "fa-money-bill" => "👛",
        "fa-person-hiking" or "fa-hiking" => "🥾",
        "fa-car" => "🚗",
        "fa-home" or "fa-house" => "⌂",
        "fa-user" or "fa-person" => "👤",
        "fa-users" => "👥",
        "fa-database" => "▤",
        "fa-server" => "▣",
        "fa-cloud" => "☁",
        "fa-code" or "fa-code-branch" => "⌘",
        "fa-check" or "fa-check-circle" => "✓",
        "fa-times" or "fa-xmark" => "✕",
        "fa-warning" or "fa-triangle-exclamation" => "⚠",
        "fa-lightbulb" => "💡",
        "fa-star" => "★",
        "fa-heart" => "♥",
        "fa-gear" or "fa-cog" => "⚙",
        "fa-clock" => "◷",
        "fa-envelope" => "✉",
        "fa-lock" => "🔒",
        "fa-key" => "🔑",
        "fa-globe" => "🌐",
        "fa-laptop" => "💻",
        "fa-rocket" => "🚀",
        "fa-file" => "▯",
        "fa-folder" => "📁",
        "fa-calendar" => "▦",
        _ => null
    };
}
