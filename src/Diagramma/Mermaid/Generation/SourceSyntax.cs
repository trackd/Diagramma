using System.Collections.Frozen;

namespace Diagramma.Mermaid.Generation;

/// <summary>What the source of a diagram type needs beyond its lines.</summary>
/// <param name="foot">The line that ends a container.</param>
/// <param name="namesAreIds">Whether names become ids. If not, each one is written as it is.</param>
/// <param name="ownFirst">Whether the diagram's own lines have to stand before all containers.</param>
/// <param name="depth">How deep the diagram's own lines stand; one where a line of the diagram itself is the root of a tree.</param>
/// <param name="indentNests">Whether the indentation says what stands in what, so that each level needs more of it.</param>
/// <param name="starts">What no id of this type may even start with: words in any case, and capitals and marks as they are here.</param>
/// <param name="words">Words, in any case, that only this type reads as syntax where an id stands.</param>
internal sealed class SourceSyntax(string foot = "", bool namesAreIds = true, bool ownFirst = false, int depth = 0, bool indentNests = false, string[]? starts = null, params string[] words) {
    private readonly FrozenSet<string> _words = words.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    internal static SourceSyntax Plain { get; } = new();
    internal string Foot { get; } = foot;
    internal bool NamesAreIds { get; } = namesAreIds;
    internal bool OwnFirst { get; } = ownFirst;
    internal int Depth { get; } = depth;
    internal bool IndentNests { get; } = indentNests;

    internal bool StartsWithWord(ReadOnlySpan<char> id) {
        foreach (string word in starts ?? []) {
            if (id.StartsWith(word, char.IsAsciiLetterLower(word[0]) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    internal bool IsWord(ReadOnlySpan<char> id) => _words.Count > 0 && _words.GetAlternateLookup<ReadOnlySpan<char>>().Contains(id);
}
