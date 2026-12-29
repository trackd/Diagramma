namespace Diagramma.Cli;

/// <summary>An option of a command.</summary>
/// <param name="Name">Its long name, without the dashes.</param>
/// <param name="Letter">Its short name.</param>
/// <param name="IsFlag">Whether it takes no value.</param>
/// <param name="Refusal">For an option of mmdc that Diagramma has not: why.</param>
internal sealed record Option(string Name, char Letter = '\0', bool IsFlag = false, string? Refusal = null) {
    internal static readonly Option Help = new("help", 'h', IsFlag: true), Quiet = new("quiet", 'q', IsFlag: true), Security = new("security");

    public override string ToString() => $"--{Name}";
}

/// <summary>The words of a command line, read as mmdc reads its own: <c>--name value</c>, <c>--name=value</c>, <c>-n value</c> and <c>-nvalue</c>.</summary>
internal sealed class Arguments {
    private readonly Dictionary<Option, string> _values = [];

    /// <summary>The words that are no options.</summary>
    internal List<string> Operands { get; } = [];

    internal string? this[Option option] => _values.GetValueOrDefault(option);

    internal bool Has(Option option) => _values.ContainsKey(option);

    internal static Arguments Read(ReadOnlySpan<string> words, IReadOnlyList<Option> known) {
        var read = new Arguments();
        for (int i = 0; i < words.Length; i++) {
            string word = words[i];
            if (word == "--") {
                read.Operands.AddRange(words[(i + 1)..]);
                break;
            }
            if (word.Length < 2 || word[0] != '-') {
                read.Operands.Add(word);
                continue;
            }
            if (word[1] == '-') {
                int equals = word.IndexOf('=', StringComparison.Ordinal);
                string name = equals < 0 ? word[2..] : word[2..equals];
                Option option = known.FirstOrDefault(option => Plain(option.Name).Equals(Plain(name), StringComparison.OrdinalIgnoreCase)) ?? throw Unknown(word, name, known);
                if (option.IsFlag && equals >= 0)
                    throw new ToolException($"{option} takes no value.");
                read.Set(option, option.IsFlag ? "" : equals >= 0 ? word[(equals + 1)..] : Next(words, ref i, option));
                continue;
            }
            for (int at = 1; at < word.Length; at++) {
                char letter = word[at];
                Option option = known.FirstOrDefault(option => option.Letter == letter) ?? throw Unknown(word, "", known);
                if (option.IsFlag) {
                    read.Set(option, "");
                    continue;
                }
                read.Set(option, at + 1 < word.Length ? word[(at + 1)..] : Next(words, ref i, option));
                break;
            }
        }
        return read;
    }

    /// <summary>A whole number.</summary>
    internal int? Number(Option option, int least, int most) => this[option] is not { } text ? null
        : int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) && number >= least && number <= most ? number
        : throw new ToolException($"{option} is a whole number from {least} to {most}, not '{Names.Clean(text)}'.");

    /// <summary>One of some names, in any case.</summary>
    internal string? OneOf(Option option, params string[] names) => this[option] is not { } text ? null
        : names.FirstOrDefault(name => name.Equals(text, StringComparison.OrdinalIgnoreCase)) ?? throw new ToolException(
            $"{option} cannot be '{Names.Clean(text)}'. {(Names.Nearest(text, names) is { } near ? $"Did you mean '{near}'? " : "")}It is one of: {string.Join(", ", names)}.");

    private void Set(Option option, string value) {
        if (option.Refusal is { } refusal)
            throw new ToolException($"{option}: {refusal}");
        _values[option] = value;
    }

    private static string Next(ReadOnlySpan<string> words, ref int i, Option option) =>
        i + 1 < words.Length && (words[i + 1] is "-" || !words[i + 1].StartsWith('-')) ? words[++i] : option.Refusal is null ? throw new ToolException($"{option} needs a value.") : "";

    // --output-format is --outputFormat.
    private static string Plain(string name) => name.Replace("-", "", StringComparison.Ordinal);

    private static ToolException Unknown(string word, string name, IReadOnlyList<Option> known) =>
        new($"There is no option '{Names.Clean(word)}'.{(Names.Nearest(name, known.Where(static option => option.Refusal is null).Select(static option => option.Name)) is { } near ? $" Did you mean --{near}?" : "")} diagramma --help lists them.");
}
