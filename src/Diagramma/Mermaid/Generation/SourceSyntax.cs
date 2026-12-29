using System.Collections.Frozen;

namespace Diagramma.Mermaid;

/// <summary>What the source of a diagram type needs beyond its lines.</summary>
/// <param name="foot">The line that ends a container.</param>
/// <param name="namesAreIds">Whether names become ids. If not, each one is written as it is.</param>
/// <param name="ownFirst">Whether the diagram's own lines have to stand before all containers.</param>
/// <param name="words">Words, in any case, that only this type reads as syntax where an id stands.</param>
internal sealed class SourceSyntax(string foot = "", bool namesAreIds = true, bool ownFirst = false, params string[] words) {
    private readonly FrozenSet<string> _words = words.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    internal string Foot { get; } = foot;
    internal bool NamesAreIds { get; } = namesAreIds;
    internal bool OwnFirst { get; } = ownFirst;

    internal bool IsWord(ReadOnlySpan<char> id) => _words.Count > 0 && _words.GetAlternateLookup<ReadOnlySpan<char>>().Contains(id);
}
