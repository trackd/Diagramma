using System.Linq;
using System.Runtime.InteropServices;
using Diagramma.Mermaid.Comparison;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid;

/// <summary>
/// What changed between two versions of a diagram, from <see cref="MermaidDiagram.Compare"/>. The title, the direction, settings, styles and click actions are not
/// compared: versions that differ only there have no <see cref="Changes"/>.
/// </summary>
public sealed partial class DiagramComparison {
    private readonly DiagramVersion _old, _new;
    private readonly VersionMatcher _match;
    /// <summary>What happened to each part of the newer version.</summary>
    private readonly DiagramChangeKind?[] _kinds;
    private readonly SecurityProfile? _security;

    private DiagramComparison(DiagramType type, DiagramVersion old, DiagramVersion @new, SecurityProfile? security) {
        (Type, _old, _new, _security) = (type, old, @new, security);
        _match = VersionMatcher.Match(old, @new);
        _kinds = new DiagramChangeKind?[@new.Parts.Length];
        Changes = List();
    }

    /// <summary>The type of both diagrams.</summary>
    public DiagramType Type { get; }

    /// <summary>
    /// The changes in the order of the newer source, with each removed part behind the one it stood behind; empty when nothing changed. A part that was both
    /// changed and moved is there once, as <see cref="DiagramChangeKind.Changed"/>. A class or an entity that changed is followed by its members that did.
    /// </summary>
    /// <remarks>
    /// Empty does not say that the two texts are the same: they can still differ in what is not compared, which is the title, the direction, settings, styles,
    /// classes and click actions, and in comments and white space. The drawing is then the newer diagram as it is.
    /// </remarks>
    public IReadOnlyList<DiagramChange> Changes { get; }

    internal static DiagramComparison Of(string before, string after, SecurityProfile? security) {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        (DiagramType oldType, DiagramVersion old) = Read(before, security);
        (DiagramType type, DiagramVersion @new) = Read(after, security);
        if (oldType != type)
            throw new ArgumentException($"The diagrams are of two types, {oldType} and {type}. Only two versions of one type can be compared.", nameof(after));
        return new(type, old, @new, security);
    }

    private static (DiagramType, DiagramVersion) Read(string source, SecurityProfile? security) {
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
            return (type, VersionReader.Read(document, source));
        }
        catch (InsufficientExecutionStackException) {
            document.NestsTooDeeply();
            throw MermaidException.From(source, document.Diagnostics);
        }
    }

    private DiagramChange[] List() {
        var changes = new List<(int After, DiagramChange Change)>();
        VersionPart[] old = _old.Parts, @new = _new.Parts;
        int behind = -1;
        for (int i = 0; i < old.Length; i++) {
            if (_match.ToNew[i] is >= 0 and var known)
                behind = known;
            else
                changes.Add((behind, new(DiagramChangeKind.Removed, old[i].Kind, Name(_old, i), old[i].Span, null)));
        }
        ILookup<int, VersionMember>? oldMembers = null, newMembers = null;
        int removed = changes.Count;
        for (int i = 0; i < @new.Length; i++) {
            if (_match.ToOld[i] is not (>= 0 and var before))
                _kinds[i] = DiagramChangeKind.Added;
            else if (VersionMatcher.Differs(old[before], @new[i]))
                _kinds[i] = DiagramChangeKind.Changed;
            else if (_match.Moved[i])
                _kinds[i] = DiagramChangeKind.Moved;
            if (_kinds[i] is { } kind)
                changes.Add((i, new(kind, @new[i].Kind, Name(_new, i), kind == DiagramChangeKind.Added ? null : old[_match.ToOld[i]].Span, @new[i].Span)));
            if (_kinds[i] == DiagramChangeKind.Changed && (@new[i].Syntax is SyntaxKind.ClassNode or SyntaxKind.EntityNode)) {
                oldMembers ??= _old.Members.ToLookup(static member => member.Part);
                newMembers ??= _new.Members.ToLookup(static member => member.Part);
                ListMembers(changes, i, oldMembers[_match.ToOld[i]], newMembers[i]);
            }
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

    /// <summary>The members of a class or an entity behind it: those of one name are the same one, and of several, first those that are written alike.</summary>
    private void ListMembers(List<(int After, DiagramChange Change)> changes, int part, IEnumerable<VersionMember> before, IEnumerable<VersionMember> after) {
        var known = new Dictionary<(ulong Name, ulong Text), Queue<VersionMember>>();
        var named = new Dictionary<ulong, List<VersionMember>>();
        string owner = Name(_new, part);
        foreach (VersionMember member in before.Where(static member => !member.Name.IsEmpty)) {
            ulong name = TextHash.Of(_old.Text(member.Name));
            (CollectionsMarshal.GetValueRefOrAddDefault(known, (name, TextHash.Of(_old.Text(member.Text))), out _) ??= new()).Enqueue(member);
        }
        var rest = new List<VersionMember>();
        foreach (VersionMember member in after.Where(static member => !member.Name.IsEmpty)) {
            if (!known.TryGetValue((TextHash.Of(_new.Text(member.Name)), TextHash.Of(_new.Text(member.Text))), out Queue<VersionMember>? alike) || !alike.TryDequeue(out _))
                rest.Add(member);
        }
        foreach (((ulong name, _), Queue<VersionMember> left) in known)
            (CollectionsMarshal.GetValueRefOrAddDefault(named, name, out _) ??= []).AddRange(left);
        foreach (List<VersionMember> left in named.Values)
            left.Sort(static (a, b) => b.Text.Start.CompareTo(a.Text.Start));
        foreach (VersionMember member in rest) {
            VersionMember? old = null;
            if (named.TryGetValue(TextHash.Of(_new.Text(member.Name)), out List<VersionMember>? same) && same.Count > 0) {
                old = same[^1];
                same.RemoveAt(same.Count - 1);
            }
            changes.Add((part, new(old is null ? DiagramChangeKind.Added : DiagramChangeKind.Changed, DiagramPartKind.Member, $"{owner}.{Shown(_new, member.Name)}", old?.Text, member.Text)));
        }
        foreach (VersionMember member in named.Values.SelectMany(static left => left).OrderBy(static member => member.Text.Start))
            changes.Add((part, new(DiagramChangeKind.Removed, DiagramPartKind.Member, $"{owner}.{Shown(_old, member.Name)}", member.Text, null)));
    }

    private static string Name(DiagramVersion version, int at) {
        ref readonly VersionPart part = ref version.Parts[at];
        string label = Shown(version, part.Label);
        if (part.Kind == DiagramPartKind.Link && (part.FromPart >= 0 || part.ToPart >= 0 || !part.From.IsEmpty)) {
            string from = End(version, part.FromPart, part.From), to = End(version, part.ToPart, part.To);
            // The first caller of a ZenUML diagram has no name.
            string ends = from.Length > 0 && to.Length > 0 ? $"{from} --> {to}" : from + to;
            return label.Length > 0 ? $"{ends}: {label}" : ends;
        }
        if (label.Length > 0)
            return label;
        if (!part.Id.IsEmpty)
            return Shown(version, part.Id);
        // Neither: the word that its statement starts with, as in "commit" and "space".
        ReadOnlySpan<char> statement = version.Text(part.Span).Trim();
        int end = statement.IndexOfAny(MermaidText.WordEnds);
        return (end > 0 ? statement[..end] : statement).ToString();
    }

    private static string End(DiagramVersion version, int at, SourceSpan name) => at >= 0 ? Name(version, at) : Shown(version, name);

    private static string Shown(DiagramVersion version, SourceSpan text) => text.IsEmpty ? "" : MermaidText.OneSpace(MermaidText.Decode(version.Text(text)).ReplaceLineEndings(" "));
}
