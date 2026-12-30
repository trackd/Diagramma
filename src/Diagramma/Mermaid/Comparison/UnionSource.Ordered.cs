using System.Globalization;
using System.Linq;
using System.Text;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

// The types whose statements are drawn in their order: a sequence diagram, and the lists under headings.
internal sealed partial class UnionSource {
    private bool IsList => _type is DiagramType.Journey or DiagramType.Timeline or DiagramType.Quadrant or DiagramType.Cynefin;

    private static int TrimmedEnd(DiagramVersion version, SourceSpan span) => span.Start + version.Text(span).TrimEnd().Length;

    // ----- Sequence diagrams -----

    /// <summary>
    /// Gives the participants with a sign an alias. One that no statement declares gets a declaration before the first statement that names it, with those
    /// named there before it, for they stand in the order of their first mention.
    /// </summary>
    private void SignParticipants() {
        VersionPart[] parts = _new.Parts;
        int[] named = [.. Enumerable.Range(0, parts.Length).Where(i => parts[i].Syntax == SyntaxKind.SequenceParticipant && !IsDeclared(parts[i])).OrderBy(i => parts[i].Span.Start)];
        for (int i = 0; i < parts.Length; i++) {
            ref readonly VersionPart part = ref parts[i];
            if (part.Syntax == SyntaxKind.SequenceParticipant && part.Label.IsEmpty && IsDeclared(part) && SignOf(i) is { } sign)
                Put(TrimmedEnd(_new, part.Statement), $" as {sign}{Encode(Shown(_new, part))}{Was(i)}");
        }
        for (int i = 0; i < named.Length;) {
            int line = LineStart(parts[named[i]].Span.Start), next = i;
            bool any = false;
            for (; next < named.Length && LineStart(parts[named[next]].Span.Start) == line; next++)
                any |= SignOf(named[next]) is not null;
            for (; i < next; i++) {
                if (!any)
                    continue;
                string id = Name(_new, parts[named[i]].Id);
                // A name that is a text already takes no other.
                if (id.StartsWith('`'))
                    continue;
                Put(line, SignOf(named[i]) is { } sign ? $"participant {id} as {sign}{Encode(Shown(_new, parts[named[i]]))}{Was(named[i])}\n" : $"participant {id}\n");
            }
        }
    }

    private static bool IsDeclared(in VersionPart part) => part.Statement.Length > part.Id.Length + 2;

    private int LineStart(int at) => at == 0 ? 0 : _new.Source.AsSpan(0, at).LastIndexOfAny('\r', '\n') + 1;

    /// <summary>Where the first part of the newer version is.</summary>
    private int? _first;

    private void PutInSequence(int old, string text) {
        ref readonly VersionPart part = ref _old.Parts[old];
        int home = part.Group < 0 ? -1 : _match.ToNew[part.Group], at;
        if (home >= 0 && (part.Syntax == SyntaxKind.SequenceBranch || (part.Syntax == SyntaxKind.SequenceParticipant && _anchor[old] < 0))) {
            Put(LineStart(TrimmedEnd(_new, _new.Parts[home].Statement)), text + "\n", removed: true);
            return;
        }
        if (_anchor[old] is >= 0 and var before && _new.Parts[_match.ToNew[before]] is var anchor && anchor.Group == home)
            at = LineEnd(TrimmedEnd(_new, anchor.Statement));
        else if (home >= 0)
            at = LineEnd(_new.Parts[home].Statement.Start);
        else {
            // Before all others of the diagram, but behind its header.
            int first = _first ??= _new.Parts.Select(static other => other.Statement.Start).DefaultIfEmpty(_new.Source.Length).Min();
            if (first < _new.Source.Length) {
                Put(LineStart(first), text + "\n", removed: true);
                return;
            }
            at = first;
        }
        // One that is created or destroyed is so by the very next message.
        while (at < _new.Source.Length && _new.Source.AsSpan(LineStart(at), at - LineStart(at)).TrimStart() is var line
            && (line.StartsWith("create ", StringComparison.OrdinalIgnoreCase) || line.StartsWith("destroy ", StringComparison.OrdinalIgnoreCase)))
            at = LineEnd(Math.Min(at + (_new.Source[at] == '\r' ? 2 : 1), _new.Source.Length));
        Put(at, "\n" + text, removed: true);
    }

    /// <summary>Writes a removed part of a sequence diagram; false for one that is only copied.</summary>
    private bool WriteInSequence(StringBuilder output, int old) {
        VersionPart part = _old.Parts[old];
        switch (part.Syntax) {
            case SyntaxKind.SequenceParticipant: {
                var kind = (SequenceParticipantKind)part.Form;
                output.Append(kind == SequenceParticipantKind.Actor ? "actor " : "participant ").Append(Fresh(old));
                if (kind is not (SequenceParticipantKind.Actor or SequenceParticipantKind.Participant))
                    output.Append(CultureInfo.InvariantCulture, $"@{{ \"type\": \"{kind.ToString().ToLowerInvariant()}\" }}");
                output.Append(CultureInfo.InvariantCulture, $" as {Removed}{Encode(Shown(_old, part))}");
                return true;
            }
            case SyntaxKind.SequenceMessage:
                // Without the bar it began or ended: what is left can have another there.
                output.Append(CultureInfo.InvariantCulture, $"{EndName(part.FromPart, part.From)}{_old.Text(part.Operator)}{EndName(part.ToPart, part.To)}: {(Removed + Encode(MermaidText.Decode(_old.Text(part.Label)))).TrimEnd()}");
                return true;
            case SyntaxKind.SequenceBox or SyntaxKind.SequenceBlock or SyntaxKind.SequenceBranch: {
                int end = _old.Text(part.Statement).IndexOfAny('\r', '\n');
                Copy(output, old, new(part.Statement.Start, end < 0 ? part.Statement.Length : end));
                output.Append('\n');
                WriteInside(output, old);
                if (part.Syntax != SyntaxKind.SequenceBranch)
                    output.Append("end");
                return true;
            }
            default:
                return false;
        }
    }

    // ----- Lists under headings -----

    private void PutInList(int old, string text) {
        ref readonly VersionPart part = ref _old.Parts[old];
        int home = part.Group < 0 ? -1 : _match.ToNew[part.Group];
        int beside = _anchor[old] is >= 0 and var before && _match.ToNew[before] is var known && _new.Parts[known].Group == home ? known : -1;
        if (part.Syntax == SyntaxKind.TimelineEvent) {
            Put(beside >= 0 ? TrimmedEnd(_new, _new.Parts[beside].Statement) : _new.Parts[home].Label.End, text, removed: true);
            return;
        }
        if (_type != DiagramType.Quadrant && part.Kind != DiagramPartKind.Link) {
            if (beside >= 0) {
                Put(LineEnd(TrimmedEnd(_new, _new.Parts[beside].Statement)), "\n" + text, removed: true);
                return;
            }
            if (home >= 0) {
                Put(LineEnd(_new.Parts[home].Statement.Start), "\n" + text, removed: true);
                return;
            }
            foreach (ref readonly VersionPart other in _new.Parts.AsSpan()) {
                if (other.Kind != DiagramPartKind.Group && part.Kind == DiagramPartKind.Group)
                    continue;
                Put(LineStart(other.Statement.Start), text + "\n", removed: true);
                return;
            }
        }
        Put(_new.Source.Length, "\n" + text, removed: true);
    }

    /// <summary>Writes a removed part of a list; false for one that is only copied.</summary>
    private bool WriteInList(StringBuilder output, int old) {
        VersionPart part = _old.Parts[old];
        switch (part.Syntax) {
            case SyntaxKind.QuadrantAxis or SyntaxKind.QuadrantLabel:
                // There is one text for each.
                _complete = false;
                return true;
            case SyntaxKind.CynefinDomain:
                // The five are always there, by their names.
                output.Append(_old.Text(part.Id)).Append('\n');
                WriteInside(output, old);
                return true;
            case SyntaxKind.TimelineEvent:
                output.Append(" : ").Append(Removed).Append(_old.Text(part.Label));
                return true;
            case SyntaxKind.TimelinePeriod:
                output.Append(Removed).Append(_old.Text(part.Label));
                WriteInside(output, old);
                return true;
            case SyntaxKind.JourneySection or SyntaxKind.TimelineSection:
                // A journey draws no section without a task.
                _complete &= _type != DiagramType.Journey || _holds[old];
                output.Append("section ").Append(Removed).Append(_old.Text(part.Label)).Append('\n');
                WriteInside(output, old);
                return true;
            default:
                return false;
        }
    }
}
