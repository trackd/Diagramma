using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.Shared;

/// <summary>Mermaid's themes by the names that Mermaid gives them.</summary>
internal static class Themes {
    /// <summary>The theme, or null and what to say.</summary>
    internal static DiagramTheme? Named(string name, out string? error) {
        string[] known = [.. Enum.GetNames<MermaidTheme>().Where(static name => name != nameof(MermaidTheme.Auto)).Select(MermaidName)];
        error = null;
        if (known.FirstOrDefault(theme => theme.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found)
            return DiagramTheme.FromMermaid(found);
        error = $"There is no theme '{Names.Clean(name)}'. {(Names.Nearest(name, known) is { } near ? $"Did you mean '{near}'? " : "")}There are: {string.Join(", ", known)}.";
        return null;

        // As Mermaid 13 names it: ReduxDarkColor is redux-dark-color.
        static string MermaidName(string name) =>
            string.Concat(name.Select(static (letter, i) => i > 0 && char.IsAsciiLetterUpper(letter) ? $"-{char.ToLowerInvariant(letter)}" : $"{char.ToLowerInvariant(letter)}"));
    }
}
