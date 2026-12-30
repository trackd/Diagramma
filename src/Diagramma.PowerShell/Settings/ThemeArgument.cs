using System.Collections;
using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell.Settings;

/// <summary>What <c>-Theme</c> means: a name, a hashtable of Mermaid's variables over a theme (<c>Base</c>), or a theme.</summary>
/// <param name="Theme">The colours; null for none.</param>
/// <param name="Name">Mermaid's name for it, when it has one.</param>
/// <param name="Variables">What is changed in it.</param>
internal sealed record ThemeArgument(DiagramTheme? Theme, string? Name = null, IReadOnlyDictionary<string, string>? Variables = null) {
    /// <summary>The name for a drawing without a theme: light lines on nothing, for a terminal's own background.</summary>
    internal const string None = "None";

    private static readonly Lazy<HashSet<string>> s_variables = new(static () => [.. DiagramTheme.VariableNames]);

    internal static IEnumerable<string> KnownNames => Enum.GetNames<MermaidTheme>().Where(name => name != nameof(MermaidTheme.Auto)).Append(None);

    private static bool IsKnown(string variable) => s_variables.Value.Contains(variable) || s_variables.Value.Contains(variable.TrimEnd([.. "0123456789"]) + "#");

    internal static ThemeArgument Read(object argument, Action<string> warn) {
        object value = Records.Unwrap(argument);
        switch (value) {
            case DiagramTheme theme:
                return new(Records.Copy(theme));
            case MermaidTheme named:
                return Named(named.ToString(), null);
            case IDictionary table:
                string basis = nameof(MermaidTheme.Default);
                var variables = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in table) {
                    string key = entry.Key.ToString() ?? "";
                    if (key.Equals("Base", StringComparison.OrdinalIgnoreCase)) {
                        basis = Records.Text(entry.Value) ?? "";
                        continue;
                    }
                    if (!IsKnown(key)) {
                        string? near = Names.Nearest(key, s_variables.Value.Where(name => !name.EndsWith('#')));
                        warn($"Mermaid's themes have no variable '{Names.Clean(key)}', so it changes nothing.{(near is null ? "" : $" Did you mean '{near}'? Names are read with their case.")}");
                    }
                    variables[key] = Records.Text(entry.Value) ?? "";
                }
                return Named(basis, variables);
            default:
                return Named(LanguagePrimitives.ConvertTo<string>(value), null);
        }
    }

    internal static string MermaidName(MermaidTheme theme) => MermaidName(theme.ToString());

    // As Mermaid 13 names it: ReduxDarkColor is redux-dark-color.
    private static string MermaidName(string name) =>
        string.Concat(name.Select((letter, i) => i > 0 && char.IsAsciiLetterUpper(letter) ? $"-{char.ToLowerInvariant(letter)}" : $"{char.ToLowerInvariant(letter)}"));

    private static ThemeArgument Named(string text, Dictionary<string, string>? variables) {
        string plain = text.Replace("-", "", StringComparison.Ordinal);
        if (plain.Equals(None, StringComparison.OrdinalIgnoreCase)) {
            return variables is not { Count: > 0 } ? new(Theme: null)
                : throw new SettingException("InvalidTheme", $"-Theme: '{None}' has no colours to change. Name another theme as Base.", text);
        }
        if (KnownNames.FirstOrDefault(name => name.Equals(plain, StringComparison.OrdinalIgnoreCase)) is not { } known) {
            string? near = Names.Nearest(plain, KnownNames);
            throw new SettingException("InvalidTheme", $"There is no theme '{Names.Clean(text)}'. {(near is null ? "" : $"Did you mean '{near}'? ")}There are: {string.Join(", ", KnownNames)}.", text);
        }
        string mermaid = MermaidName(known);
        return new(DiagramTheme.FromMermaid(mermaid, variables)!, mermaid, variables);
    }
}
