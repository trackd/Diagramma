using Diagramma.Mermaid.Comparison;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid;

/// <summary>
/// What changed between two versions of a diagram, from <see cref="MermaidDiagram.Compare"/>. The title, the direction, settings, styles and click actions are not
/// compared: versions that differ only there have no <see cref="Changes"/>.
/// </summary>
public sealed class DiagramComparison {
    private readonly string _before, _after;
    private readonly VersionPart[] _old, _new;
    private readonly VersionMatcher _match;

    private DiagramComparison(DiagramType type, string before, VersionPart[] old, string after, VersionPart[] @new) {
        (Type, _before, _old, _after, _new) = (type, before, old, after, @new);
        _match = VersionMatcher.Match(old, before, @new, after);
        Changes = List();
    }

    /// <summary>The type of both diagrams.</summary>
    public DiagramType Type { get; }

    /// <summary>
    /// The changes in the order of the newer source, with each removed part behind the one it stood behind; empty when nothing changed. A part that was both
    /// changed and moved is there once, as <see cref="DiagramChangeKind.Changed"/>.
    /// </summary>
    public IReadOnlyList<DiagramChange> Changes { get; }

    internal static DiagramComparison Of(string before, string after, SecurityProfile? security) {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        (DiagramType oldType, VersionPart[] old) = Read(before, security);
        (DiagramType type, VersionPart[] @new) = Read(after, security);
        if (oldType != type)
            throw new ArgumentException($"The diagrams are of two types, {oldType} and {type}. Only two versions of one type can be compared.", nameof(after));
        return new(type, before, old, after, @new);
    }

    private static (DiagramType, VersionPart[]) Read(string source, SecurityProfile? security) {
        security?.Validate();
        if (SceneParser.RefusedForPixels(source.Length, security))
            throw MermaidException.From(source, [SceneParser.Refusal(DiagnosticCode.SourceOverSecurityLimit, source.Length, security)]);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        if (security is not null && SceneParser.RefusedAsParsed(document, security))
            throw MermaidException.From(source, document.Diagnostics);
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            // 3xx errors are about drawing in cells.
            if (diagnostic.Severity == DiagnosticSeverity.Error && (int)diagnostic.Code < 300)
                throw MermaidException.From(source, document.Diagnostics);
        }
        if (document.Unread || document.Type is not { } type)
            throw MermaidException.From(source, document.Diagnostics);
        try {
            return (type, VersionReader.Read(document));
        }
        catch (InsufficientExecutionStackException) {
            document.NestsTooDeeply();
            throw MermaidException.From(source, document.Diagnostics);
        }
    }

    private DiagramChange[] List() {
        var changes = new List<(int After, DiagramChange Change)>();
        int behind = -1;
        for (int i = 0; i < _old.Length; i++) {
            if (_match.ToNew[i] is >= 0 and var known)
                behind = known;
            else
                changes.Add((behind, new(DiagramChangeKind.Removed, _old[i].Kind, Name(_old, i, _before), _old[i].Span, null)));
        }
        int removed = changes.Count;
        for (int i = 0; i < _new.Length; i++) {
            if (_match.ToOld[i] is not (>= 0 and var old))
                changes.Add((i, new(DiagramChangeKind.Added, _new[i].Kind, Name(_new, i, _after), null, _new[i].Span)));
            else if (VersionMatcher.Differs(_old[old], _new[i]) || _match.Moved[i])
                changes.Add((i, new(VersionMatcher.Differs(_old[old], _new[i]) ? DiagramChangeKind.Changed : DiagramChangeKind.Moved, _new[i].Kind, Name(_new, i, _after), _old[old].Span, _new[i].Span)));
        }
        if (changes.Count == 0)
            return [];
        // A removed part stands behind the one at its place, and each list is in order already.
        var order = new (int After, int Number)[changes.Count];
        for (int i = 0; i < order.Length; i++)
            order[i] = (changes[i].After, i < removed ? changes.Count + i : i);
        Array.Sort(order);
        var sorted = new DiagramChange[order.Length];
        for (int i = 0; i < sorted.Length; i++)
            sorted[i] = changes[order[i].Number % changes.Count].Change;
        return sorted;
    }

    private static string Name(VersionPart[] parts, int at, string source) {
        ref readonly VersionPart part = ref parts[at];
        string label = Shown(part.Label, source);
        if (part.Kind == DiagramPartKind.Link && (part.FromPart >= 0 || part.ToPart >= 0 || !part.From.IsEmpty)) {
            string from = End(parts, part.FromPart, part.From, source), to = End(parts, part.ToPart, part.To, source);
            // The first caller of a ZenUML diagram has no name.
            string ends = from.Length > 0 && to.Length > 0 ? $"{from} --> {to}" : from + to;
            return label.Length > 0 ? $"{ends}: {label}" : ends;
        }
        if (label.Length > 0)
            return label;
        if (!part.Id.IsEmpty)
            return Shown(part.Id, source);
        // Neither: the word that its statement starts with, as in "commit" and "space".
        ReadOnlySpan<char> statement = part.Span.Of(source).Trim();
        int end = statement.IndexOfAny(MermaidText.WordEnds);
        return (end > 0 ? statement[..end] : statement).ToString();
    }

    private static string End(VersionPart[] parts, int at, SourceSpan name, string source) => at >= 0 ? Name(parts, at, source) : Shown(name, source);

    private static string Shown(SourceSpan text, string source) => text.IsEmpty ? "" : MermaidText.OneSpace(MermaidText.Decode(text.Of(source)).ReplaceLineEndings(" "));
}
