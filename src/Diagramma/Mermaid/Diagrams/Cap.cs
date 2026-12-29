using System.Globalization;

namespace Diagramma.Mermaid.Diagrams;

/// <summary>
/// The limit a diagram is over, for the message: how many of what, the <see cref="Layout.PixelLayoutOptions"/> property that raises it where
/// a host can, and how many there are where that is known. Made where a diagram is refused, and turned into text only when
/// <see cref="MermaidDocument"/> adds the diagnostic, so drawing pays nothing for it. The default value leaves the code's own text.
/// </summary>
internal readonly record struct Cap {
    private readonly long _most, _count;
    private readonly string? _what, _option, _unit;

    /// <param name="most">The limit in force, a host's lower one included.</param>
    /// <param name="what">What is counted, in the plural.</param>
    /// <param name="option">The option that raises it, or null where it is fixed.</param>
    /// <param name="count">How many the diagram has, or 0 where counting stopped at the limit.</param>
    internal Cap(long most, string what, string? option = null, long count = 0) => (_most, _what, _option, _count) = (most, what, option, count);

    private Cap(long most, string what, string? option, long count, string unit) : this(most, what, option, count) => _unit = unit;

    internal static Cap Nodes(long most, string what, bool host, long count = 0) => new(most, what, host ? nameof(Layout.LayoutSettings.MaxNodes) : null, count);
    internal static Cap Edges(long most, string what, bool host, long count = 0) => new(most, what, host ? nameof(Layout.LayoutSettings.MaxEdges) : null, count);

    /// <summary>The lower of the host's limit, which it can raise, and the type's own, which it can't pass.</summary>
    internal static Cap Nodes(int host, int type, string what) => Nodes(Math.Min(host, type), what, host < type);

    /// <summary>As <see cref="Nodes(int, int, string)"/>, for links.</summary>
    internal static Cap Edges(int host, int type, string what) => Edges(Math.Min(host, type), what, host < type);

    /// <summary>How many styles, or boxes with one; <paramref name="host"/> where the option counts them.</summary>
    internal static Cap Styles(long most, string what, bool host) => new(most, what, host ? nameof(Layout.LayoutSettings.MaxStyleEntries) : null);

    /// <summary>How deep <paramref name="what"/> (plural) may nest.</summary>
    internal static Cap Depth(long most, string what, bool host) => new(most, what, host ? nameof(Layout.LayoutSettings.MaxDepth) : null, 0, "levels");

    /// <summary>How long <paramref name="what"/> (with its article) may be.</summary>
    internal static Cap Length(long most, string what, bool host, long count = 0, string unit = "characters") =>
        new(most, what, host ? nameof(Layout.LayoutSettings.MaxLabelLength) : null, count, unit);

    /// <summary>As <see cref="Length(long, string, bool, long, string)"/>, for a limit that another option sets.</summary>
    internal static Cap Length(long most, string what, string option, long count) => new(most, what, option, count, "characters");

    /// <summary>The message, or null for the code's own: no limit was named, or <paramref name="code"/> is about something else.</summary>
    internal string? Message(DiagnosticCode code) {
        if (_what is null || !code.IsLimit())
            return null;
        CultureInfo invariant = CultureInfo.InvariantCulture;
        string option = _option is null ? "" : $" ({_option})";
        if (code is DiagnosticCode.NestingTooDeep or DiagnosticCode.SubgraphTooDeep)
            return string.Create(invariant, $"{_what} nest at most {_most:N0} {(_most == 1 ? "level" : "levels")} deep{option}.");
        if (_unit is not null)
            return string.Create(invariant, $"{_what} has at most {_most:N0} {(_most == 1 ? Singular(_unit) : _unit)}{option}{(_count > _most ? string.Create(invariant, $"; this one has {_count:N0}") : "")}.");
        string what = _most == 1 ? Singular(_what) : _what;
        if (code == DiagnosticCode.TooManyArguments)
            return string.Create(invariant, $"A call takes at most {_most:N0} {what}{(_count > _most ? string.Create(invariant, $"; this one has {_count:N0}") : "")}.");
        return string.Create(invariant, $"At most {_most:N0} {what} {(_most == 1 ? "is" : "are")} drawn{option}{(_count > _most ? string.Create(invariant, $"; this diagram has {_count:N0}") : "")}.");
    }

    /// <summary>"services, groups and junctions" as "service, group or junction", by the endings used here; "links between commits" keeps its end.</summary>
    private static string Singular(string plural) {
        string[] words = plural.Split(' ');
        for (int i = 0; i < words.Length; i++) {
            if (words[i] is "between" or "of" or "with" or "on")
                break;
            string word = words[i].TrimEnd(','), comma = words[i][word.Length..];
            words[i] = (word == "and" ? "or"
                : word == "axes" ? "axis" : word == "series" ? word
                : word.EndsWith("ies", StringComparison.Ordinal) ? $"{word[..^3]}y"
                : word.EndsWith("xes", StringComparison.Ordinal) || word.EndsWith("ches", StringComparison.Ordinal) || word.EndsWith("sses", StringComparison.Ordinal) ? word[..^2]
                : word.EndsWith('s') && word is not "class" ? word[..^1] : word) + comma;
        }
        return string.Join(' ', words);
    }
}
