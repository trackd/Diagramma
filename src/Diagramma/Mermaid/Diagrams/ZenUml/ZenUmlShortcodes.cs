namespace Diagramma.Mermaid.Diagrams.ZenUml;

internal static class ZenUmlShortcodes {
    internal static int End(ReadOnlySpan<char> source, int start) {
        int at = start + 1;
        for (; at < source.Length && source[at] != ']'; at++)
            if (source[at] is '[' or '\r' or '\n')
                return -1;
        if (at == source.Length || at == start + 1)
            return -1;
        int end = ++at;
        while (at < source.Length && source[at] is ' ' or '\t')
            at++;
        return at < source.Length && (char.IsLetter(source[at]) || source[at] is '_' or '$' or '"') ? end : -1;
    }

    internal static SourceSpan Before(MermaidDocument document, SourceSpan value) {
        ReadOnlySpan<char> source = document.SourceText;
        int end = value.Start;
        if (end > 0 && source[end - 1] == '"')
            end--;
        while (end > 0 && source[end - 1] is ' ' or '\t')
            end--;
        if (end == 0 || source[end - 1] != ']')
            return default;
        int start = end - 2;
        while (start >= 0 && source[start] is not ('[' or ']' or '\r' or '\n'))
            start--;
        return start >= 0 && source[start] == '[' && End(source, start) == end
            ? SourceSpan.FromBounds(start, end) : default;
    }

    /// <summary>
    /// <paramref name="text"/> with each <c>[name]</c> or <c>[a, b]</c> whose names include a known shortcode (or a <c>:name:</c> one)
    /// replaced by the glyphs, as Mermaid 13's ZenUML draws them (diagram-zenuml's emoji.ts <c>resolveEmoji</c>); any other bracket
    /// text stays as written, and so does one with a glyph that <paramref name="picture"/>, the font of a picture, has not.
    /// </summary>
    internal static string Resolve(string text, LabelFont? picture = null) {
        int open = text.IndexOf('[');
        if (open < 0)
            return text;
        System.Text.StringBuilder? built = null;
        int copied = 0;
        ReadOnlySpan<char> all = text;
        while (open >= 0) {
            // As the lexer reads one: no '[' inside, so each scan stops at the next '[' and the whole stays linear.
            int length = all[(open + 1)..].IndexOfAny('[', ']', '\n'), close = open + 1 + length;
            if (length > 0 && all[close] == ']') {
                ReadOnlySpan<char> inner = all[(open + 1)..close];
                bool any = false;
                int before = built?.Length ?? 0;
                foreach (Range part in inner.Split(',')) {
                    ReadOnlySpan<char> value = inner[part].Trim();
                    // :name: is any name, an unknown one written as itself; red is the only bare name that is a Core text style.
                    bool named = value.Length > 2 && value[0] == ':' && value[^1] == ':';
                    string? emoji = named ? Glyph(value[1..^1]) : value is "red" ? null : Glyph(value), glyph = emoji ?? (named ? value[1..^1].ToString() : null);
                    if (glyph is null)
                        continue;
                    if (!any) {
                        (built ??= new System.Text.StringBuilder(text.Length)).Append(all[copied..open]);
                        any = true;
                    }
                    built!.Append(glyph);
                    if (emoji is not null && picture is { } font && !Draws(font, emoji)) {
                        built.Length = before;
                        any = false;
                        break;
                    }
                }
                if (any)
                    copied = close + 1;
            }
            else
                close = open;
            int next = all[(close + 1)..].IndexOf('[');
            open = next < 0 ? -1 : close + 1 + next;
        }
        return built is null ? text : built.Append(all[copied..]).ToString();
    }

    /// <summary>
    /// A participant's name behind its shortcode's glyph, or behind the shortcode's word when no emoji has it (emoji.ts
    /// <c>emojiGlyph</c>); in a picture whose font lacks the glyph, behind the shortcode as written.
    /// </summary>
    internal static string Head(ReadOnlySpan<char> shortcode, string name, LabelFont? picture = null) {
        string? glyph = Glyph(shortcode[1..^1]);
        return glyph is null ? string.Concat(shortcode[1..^1], " ", name)
            : picture is { } font && !Draws(font, glyph) ? string.Concat(shortcode, " ", name) : string.Concat(glyph, " ", name);
    }

    private static bool Draws(in LabelFont font, string glyph) =>
        font.Face is { } face ? face.HasGlyph(glyph) : Rendering.Painting.OutlineFont.Sans.FindCluster(glyph) >= 0;

    /// <summary>ZenUML's built-in shortcode table (<c>@zenuml/core</c> 4.17.0, as Mermaid 13 ships it in emoji.ts).</summary>
    private static string? Glyph(ReadOnlySpan<char> name) => name switch {
        "check" => "✅",
        "x" => "❌",
        "warning" => "⚠️",
        "exclamation" => "❗",
        "question" => "❓",
        "bulb" => "💡",
        "eyes" => "👀",
        "rocket" => "🚀",
        "fire" => "🔥",
        "zap" => "⚡",
        "boom" => "💥",
        "sparkles" => "✨",
        "tada" => "🎉",
        "confetti_ball" => "🎊",
        "lock" => "🔒",
        "unlock" => "🔓",
        "key" => "🔑",
        "gear" => "⚙️",
        "hammer" => "🔨",
        "wrench" => "🔧",
        "package" => "📦",
        "email" => "📧",
        "link" => "🔗",
        "clipboard" => "📋",
        "bookmark" => "🔖",
        "speech_balloon" => "💬",
        "thought_balloon" => "💭",
        "bell" => "🔔",
        "megaphone" => "📣",
        "cloud" => "☁️",
        "sun" => "☀️",
        "star" => "⭐",
        "globe" => "🌐",
        "arrow_right" => "➡️",
        "arrow_left" => "⬅️",
        "arrow_up" => "⬆️",
        "arrow_down" => "⬇️",
        "wave" => "👋",
        "thumbsup" => "👍",
        "thumbsdown" => "👎",
        "computer" => "💻",
        "iphone" => "📱",
        "robot" => "🤖",
        "bug" => "🐛",
        "database" => "🗄️",
        "server" => "🖥️",
        "api" => "🔌",
        "gateway" => "🚪",
        "queue" => "📬",
        "cache" => "⚡",
        "service" => "⚙️",
        "processor" => "🔄",
        "store" => "🏪",
        "worker" => "👷",
        "container" => "📦",
        "network" => "🌐",
        "chart" => "📊",
        "chart_with_upwards_trend" => "📈",
        "chart_with_downwards_trend" => "📉",
        "inbox_tray" => "📥",
        "outbox_tray" => "📤",
        "file_folder" => "📁",
        "hourglass" => "⏳",
        "clock" => "🕐",
        "stopwatch" => "⏱️",
        "heavy_check_mark" => "✔️",
        "heavy_multiplication_x" => "✖️",
        "red" => "🔴",
        "red_circle" => "🔴",
        "green_circle" => "🟢",
        "blue_circle" => "🔵",
        "white_circle" => "⚪",
        "black_circle" => "⚫",
        "heart" => "❤️",
        "shield" => "🛡️",
        "coffee" => "☕",
        "pizza" => "🍕",
        "car" => "🚗",
        "bus" => "🚌",
        "airplane" => "✈️",
        "ship" => "🚢",
        "floppy_disk" => "💾",
        "cd" => "💿",
        "satellite" => "🛰️",
        "factory" => "🏭",
        "hospital" => "🏥",
        "bank" => "🏦",
        "construction" => "🚧",
        "recycle" => "♻️",
        "receipt" => "🧾",
        "cart" => "🛒",
        "cylinder" => "🪨",
        "dollar" => "💵",
        _ => null,
    };
}
