using System.Buffers;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

/// <summary>
/// Writes the source of one diagram that is both versions: the newer source as it is, with a sign and the older text in what was changed, and with
/// what was removed put back in, under ids of its own. It is then read and laid out as any other.
/// </summary>
internal sealed partial class UnionSource {
    private const string Added = "+ ", Removed = "\u2212 ", Changed = "~ ";
    private static readonly SearchValues<char> s_plain = SearchValues.Create(" ,./-_ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789");

    /// <summary>Text put in at a place of the newer source: into what is there, or as statements of removed parts (<paramref name="Removed"/>).</summary>
    private readonly record struct Insert(int At, int Number, string Text, bool Removed) : IComparable<Insert> {
        /// <summary>By place, and at one place first what belongs to the statement there, then the statements behind it.</summary>
        public int CompareTo(Insert other) =>
            At != other.At ? At.CompareTo(other.At) : IsStatement != other.IsStatement ? IsStatement.CompareTo(other.IsStatement) : Number.CompareTo(other.Number);

        private bool IsStatement => Removed || Text.StartsWith('\n');
    }

    private readonly DiagramType _type;
    private readonly DiagramVersion _old, _new;
    private readonly VersionMatcher _match;
    private readonly bool _signLinks;
    private readonly List<MemberChange> _members;
    /// <summary>The words behind members: each where it starts in the newer source, or so far into one of <see cref="_inserts"/>.</summary>
    private readonly List<(int At, int Insert, MemberNote Note)> _notes = [];
    private readonly List<Insert> _inserts = [];
    /// <summary>The removed parts in each removed one, linked in their order; the last place is for those in none.</summary>
    private readonly int[] _firstInside, _nextInside;
    /// <summary>The nearest part before each removed one that is still there and beside it, or -1.</summary>
    private readonly int[] _anchor;
    /// <summary>Whether there is a removed box in each removed group, however deep.</summary>
    private readonly bool[] _holds;
    private readonly string _fresh;
    /// <summary>The last part under each one of the newer version, itself included.</summary>
    private int[]? _lastUnder;
    /// <summary>The statements of the newer version's links, in their order.</summary>
    private SourceSpan[]? _links;

    /// <summary>Whether all that was removed has been put in.</summary>
    private bool _complete = true;

    /// <summary>
    /// Whether the texts of a type can have a sign: in the others they are names or values that other statements go by, or are drawn as what was written.
    /// </summary>
    public static bool CanSign(DiagramType type) => type is not (DiagramType.GitGraph or DiagramType.ZenUml or DiagramType.Json or DiagramType.Sankey or DiagramType.Wardley
        or DiagramType.EventModeling or DiagramType.Railroad);

    /// <summary>
    /// Whether removed parts can be put back into a type without the others meaning something else: a slice that is gone would take its share of
    /// a pie, and a task would move those that begin after it.
    /// </summary>
    public static bool CanPutBack(DiagramType type) => CanSign(type) && type is not (DiagramType.PieChart or DiagramType.Treemap or DiagramType.XyChart or DiagramType.Radar
        or DiagramType.Packet or DiagramType.Venn or DiagramType.Gantt);

    private UnionSource(DiagramType type, DiagramVersion old, DiagramVersion @new, VersionMatcher match, List<MemberChange> members, bool signLinks) {
        (_type, _old, _new, _match, _members, _signLinks) = (type, old, @new, match, members, signLinks);
        (_firstInside, _nextInside, _anchor) = (new int[old.Parts.Length], new int[old.Parts.Length], new int[old.Parts.Length]);
        _holds = new bool[old.Parts.Length];
        // No name of either version starts with it.
        _fresh = "was";
        while (old.Source.Contains(_fresh, StringComparison.OrdinalIgnoreCase) || @new.Source.Contains(_fresh, StringComparison.OrdinalIgnoreCase))
            _fresh += "x";
    }

    /// <summary>The source of the union.</summary>
    /// <param name="Source">The source.</param>
    /// <param name="Shifts">Where each text was put in, in the order of the source, and how much was put in before it.</param>
    /// <param name="Complete">Whether all removed parts are in it.</param>
    /// <param name="Notes">What to say behind members of classes and entities, by where each starts in the source; null for none.</param>
    internal sealed record Written(string Source, (int Start, int Length, bool Removed, int Before)[] Shifts, bool Complete, Dictionary<int, MemberNote>? Notes) {
        /// <summary>Whether a place is in the statement of a removed part; else <paramref name="place"/> is where it is in the newer source.</summary>
        public bool IsRemoved(int at, out int place) {
            int low = 0, high = Shifts.Length;
            while (low < high) {
                int middle = (low + high) / 2;
                if (Shifts[middle].Start <= at)
                    low = middle + 1;
                else
                    high = middle;
            }
            place = at;
            if (low == 0)
                return false;
            (int start, int length, bool removed, int before) = Shifts[low - 1];
            // What is put in at the start of a text is a part of it.
            place = at - before - Math.Min(length, at - start);
            return removed && at < start + length;
        }
    }

    /// <summary>Writes the source of both versions in one.</summary>
    /// <param name="type">The type of both.</param>
    /// <param name="old">The older version.</param>
    /// <param name="new">The newer version.</param>
    /// <param name="match">Which parts are the same.</param>
    /// <param name="members">What happened to the members of classes and entities.</param>
    /// <param name="signLinks">Whether a link without a text gets one for its sign, for an output with no other way to tell.</param>
    /// <param name="removed">Whether the removed parts are put in.</param>
    public static Written Write(DiagramType type, DiagramVersion old, DiagramVersion @new, VersionMatcher match, List<MemberChange> members, bool signLinks, bool removed) {
        var union = new UnionSource(type, old, @new, match, members, signLinks);
        union.SignMembers(removed);
        union.Sign();
        if (removed)
            union.PutBack();
        else
            union._complete = false;
        return union.Finish();
    }

    private Written Finish() {
        _inserts.Sort();
        var output = new StringBuilder(_new.Source.Length + 256);
        var shifts = new (int, int, bool, int)[_inserts.Count];
        int from = 0, before = 0;
        int[] starts = new int[_notes.Count > 0 ? shifts.Length : 0];
        for (int i = 0; i < shifts.Length; i++) {
            Insert insert = _inserts[i];
            output.Append(_new.Source, from, insert.At - from);
            from = insert.At;
            shifts[i] = (output.Length, insert.Text.Length, insert.Removed, before);
            if (starts.Length > 0)
                starts[insert.Number] = output.Length;
            before += insert.Text.Length;
            output.Append(insert.Text);
        }
        output.Append(_new.Source, from, _new.Source.Length - from);
        Dictionary<int, MemberNote>? notes = null;
        foreach ((int at, int number, MemberNote note) in _notes)
            (notes ??= new(_notes.Count))[number >= 0 ? starts[number] + at : at + Shift(at)] = note;
        return new(output.ToString(), shifts, _complete, notes);

        // How much was put in up to a place of the newer source.
        int Shift(int at) {
            int low = 0, high = _inserts.Count;
            while (low < high) {
                int middle = (low + high) / 2;
                if (_inserts[middle].At <= at)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low == 0 ? 0 : shifts[low - 1].Item4 + shifts[low - 1].Item2;
        }
    }

    private void Put(int at, string text, bool removed = false) => _inserts.Add(new(at, _inserts.Count, text, removed));

    // ----- What is in the newer version -----

    private void Sign() {
        VersionPart[] parts = _new.Parts;
        if (_type == DiagramType.Sequence)
            SignParticipants();
        // Links written as one, such as A & B --> C, have one text: it is theirs only when all of them changed alike.
        var shared = new Dictionary<int, string?>();
        for (int i = 0; i < parts.Length; i++) {
            if (parts[i].Kind != DiagramPartKind.Link || Place(parts[i]) is not (> 0 and var place))
                continue;
            string? sign = SignOf(i);
            shared[place] = !shared.TryGetValue(place, out string? other) || other == sign ? sign : "";
        }
        for (int i = 0; i < parts.Length; i++) {
            ref readonly VersionPart part = ref parts[i];
            // The name of a requirement is what it shows: it changes wherever it is written.
            if (_type == DiagramType.Requirements && part.Kind == DiagramPartKind.Link) {
                if (part.FromPart >= 0 && SignOf(part.FromPart) is { } first)
                    SignName(part.From, first);
                if (part.ToPart >= 0 && SignOf(part.ToPart) is { } second)
                    SignName(part.To, second);
            }
            if (SignOf(i) is not { } sign)
                continue;
            string was = Was(i);
            if (part.Kind == DiagramPartKind.Link) {
                if (Place(part) is > 0 and var place) {
                    if (shared[place] is not { Length: > 0 })
                        continue;
                    shared[place] = "";
                }
                SignLink(part, sign, was);
            }
            else
                SignBox(part, sign, was);
        }
    }

    private static int Place(in VersionPart link) => link.Label.IsEmpty ? link.Operator.Start : link.Label.Start;

    private string? SignOf(int at) => _match.ToOld[at] is not (>= 0 and var old) ? Added : VersionMatcher.Differs(_old.Parts[old], _new.Parts[at]) || _match.Moved[at] ? Changed : null;

    /// <summary>The line under a changed text: what it was, or the group it was in; empty when that says nothing new.</summary>
    private string Was(int at) {
        if (_match.ToOld[at] is not (>= 0 and var old))
            return "";
        ref readonly VersionPart before = ref _old.Parts[old], after = ref _new.Parts[at];
        string text = Shown(_old, before), value = Value(_old, before);
        if (value == Value(_new, after))
            value = "";
        // An axis without a title goes by its keyword.
        if (text == Shown(_new, after) || (_type == DiagramType.XyChart && before.Label.IsEmpty))
            text = "";
        if (text.Length + value.Length > 0)
            // A task has one line.
            return $"{(_type == DiagramType.Gantt && after.Kind == DiagramPartKind.Element ? " \u00b7 " : "<br/>")}was#58; {Encode(text)}{(text.Length > 0 && value.Length > 0 ? ", " : "")}{Encode(value)}";
        if (_match.Moved[at] && before.Group is >= 0 and var group && (_match.ToNew[group] < 0 || _match.ToNew[group] != after.Group) && Shown(_old, _old.Parts[group]) is { Length: > 0 } home)
            return "<br/>was in#58; " + Encode(home);
        return "";
    }

    /// <summary>What a part of a chart says beside its text, such as the share of a slice; empty for the types where that is not a value.</summary>
    private string Value(DiagramVersion version, in VersionPart part) {
        SourceSpan name = part.Label.IsEmpty ? part.Id : part.Label;
        if (part.Kind == DiagramPartKind.Link || name.IsEmpty || _type is not (DiagramType.PieChart or DiagramType.Treemap or DiagramType.XyChart or DiagramType.Radar or DiagramType.Packet
            or DiagramType.Venn or DiagramType.Gantt or DiagramType.Journey or DiagramType.Quadrant) || (part.Kind == DiagramPartKind.Group && _type != DiagramType.XyChart))
            return "";
        ReadOnlySpan<char> statement = version.Text(part.Statement);
        int end = statement.IndexOfAny('\r', '\n');
        if (end >= 0)
            statement = statement[..end];
        int from = name.Start - part.Statement.Start, to = name.End - part.Statement.Start;
        if (from < 0 || to > statement.Length)
            return "";
        // A packet says its bits first.
        return (_type == DiagramType.Packet ? statement[..from].TrimEnd(" :\"") : statement[to..].TrimStart(" :\"]").Trim(" {}")).ToString();
    }

    private static string Shown(DiagramVersion version, in VersionPart part) =>
        MermaidText.Decode(version.Text(part.Label.IsEmpty && part.Kind != DiagramPartKind.Link ? part.Id : part.Label));

    /// <summary>A text that is safe in any label of any type: all but letters, digits and a few signs as codes, and lines apart by a tag.</summary>
    private static string Encode(string text) {
        text = MermaidText.OneSpace(text);
        if (!text.AsSpan().ContainsAnyExcept(s_plain))
            return text;
        var output = new StringBuilder(text.Length + 16);
        foreach (Rune rune in text.EnumerateRunes()) {
            if (rune.Value == '\n')
                output.Append("<br/>");
            else if (rune.IsAscii ? s_plain.Contains((char)rune.Value) : Rune.IsLetterOrDigit(rune))
                output.Append(rune);
            else
                output.Append(CultureInfo.InvariantCulture, $"#{rune.Value};");
        }
        return output.ToString();
    }

    /// <summary>Whether a text without quotes has to be plain here.</summary>
    private bool NeedsQuotes => _type is DiagramType.Architecture or DiagramType.TreeView or DiagramType.UseCase or DiagramType.Block or DiagramType.EntityDiagram
        or DiagramType.Quadrant or DiagramType.XyChart;

    /// <summary>Whether a text is that of a <c>label:</c> in <c>@{ }</c>.</summary>
    private bool IsValue(SourceSpan text) => _type is DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Agentflow && _new.Source.AsSpan(0, text.Start).TrimEnd() is [.., ':'];

    /// <summary>The end of a name, with the slash of a folder, which stays inside the quotes.</summary>
    private int BehindSlash(DiagramVersion version, SourceSpan name) => _type == DiagramType.TreeView && version.Source.AsSpan(name.End).StartsWith("/") ? name.End + 1 : name.End;

    private static bool IsQuoted(DiagramVersion version, SourceSpan text) => text.Start > 0 && (version.Source[text.Start - 1] is '"' or '`' or '\'');

    private void SignText(in VersionPart part, string sign, string was) {
        bool quote = (NeedsQuotes || IsValue(part.Label) || (part.Syntax == SyntaxKind.FlowchartNode && part.Form == (byte)FlowchartNodeShape.Asymmetric)) && !IsQuoted(_new, part.Label);
        Put(part.Label.Start, quote ? "\"" + sign : sign);
        if (was.Length > 0)
            Put(part.Label.End, was);
        if (quote)
            Put(BehindSlash(_new, part.Label), "\"");
    }

    private void SignLink(in VersionPart link, string sign, string was) {
        if (!link.Label.IsEmpty) {
            if (_type != DiagramType.Requirements)
                SignText(link, sign, was);
            return;
        }
        if (was.Length == 0 && !_signLinks)
            return;
        string text = "\"" + (sign + was).Replace("  ", " ", StringComparison.Ordinal).TrimEnd() + "\"";
        switch (_type) {
            case DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Agentflow:
                Put(link.Operator.End, $"|{text}|");
                break;
            case DiagramType.EntityDiagram:
                Put(link.Statement.End, " : " + text);
                break;
            case DiagramType.ClassDiagram or DiagramType.StateDiagram:
                Put(link.Statement.End, " : " + text.Trim('"'));
                break;
            case DiagramType.Sequence:
                Put(TrimmedEnd(_new, link.Statement), (_new.Text(link.Statement).TrimEnd().EndsWith(":") ? " " : ": ") + text.Trim('"'));
                break;
        }
    }

    private void SignBox(in VersionPart part, string sign, string was) {
        if (_type == DiagramType.StateDiagram && part.Kind == DiagramPartKind.Element && part.Form != (byte)StateNodeKind.State && part.Syntax == SyntaxKind.StateNode)
            return;
        if (_type == DiagramType.Requirements) {
            SignName(part.Id, sign);
            return;
        }
        if (!part.Label.IsEmpty) {
            SignText(part, sign, was);
            return;
        }
        if (part.Id.IsEmpty)
            return;
        string text = "\"" + sign + Encode(Shown(_new, part)) + was + "\"", id = Name(_new, part.Id);
        int behind = Raw(_new, part.Id).End;
        switch (part.Syntax) {
            case SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph or SyntaxKind.ClassNamespace or SyntaxKind.EntitySubgraph or SyntaxKind.BlockNode or SyntaxKind.BlockComposite
                or SyntaxKind.VennArea or SyntaxKind.RadarAxis or SyntaxKind.RadarCurve:
                Put(behind, $"[{text}]");
                break;
            case SyntaxKind.ClassNode:
                Put(_new.Source.Length, $"\nclass {id}[{text}]");
                break;
            case SyntaxKind.StateNode or SyntaxKind.StateComposite:
                Put(_new.Source.Length, $"\nstate {text} as {id}");
                break;
            case SyntaxKind.EntityNode:
                Put(_new.Source.Length, $"\n{id}[{text}]");
                break;
            case SyntaxKind.UsecaseElement:
                Put(behind, $"({text})");
                break;
            case SyntaxKind.ArchitectureGroup or SyntaxKind.ArchitectureService:
                Put(BehindIcon(_new, part), $"[{text}]");
                break;
        }
    }

    private void SignName(SourceSpan name, string sign) {
        bool quoted = IsQuoted(_new, name);
        Put(name.Start, quoted ? sign : "\"" + sign);
        if (!quoted)
            Put(name.End, "\"");
    }

    private static int BehindIcon(DiagramVersion version, in VersionPart part) {
        int at = Raw(version, part.Id).End;
        return at < version.Source.Length && version.Source[at] == '(' && version.Source.IndexOf(')', at) is > 0 and var end ? end + 1 : at;
    }

    // ----- What is only in the older version -----

    private void PutBack() {
        VersionPart[] parts = _old.Parts;
        _firstInside.AsSpan().Fill(-1);
        var last = new int[parts.Length];
        var beside = new Dictionary<(int, int), int>();
        for (int i = 0; i < parts.Length; i++) {
            (int, int) row = (parts[i].Group, Row(parts[i]));
            _anchor[i] = beside.GetValueOrDefault(row, -1);
            if (_match.ToNew[i] >= 0) {
                beside[row] = i;
                continue;
            }
            _nextInside[i] = -1;
            // Only the place of a state's transition says where its start and end are, and that of a message when it is sent.
            if (parts[i].Group is not (>= 0 and var group) || _match.ToNew[group] >= 0 || (parts[i].Kind == DiagramPartKind.Link && !LinksAreInside))
                continue;
            if (_firstInside[group] < 0)
                _firstInside[group] = i;
            else
                _nextInside[last[group]] = i;
            last[group] = i;
        }
        for (int i = parts.Length - 1; i >= 0; i--) {
            if (_match.ToNew[i] < 0 && parts[i].Group >= 0 && (parts[i].Kind == DiagramPartKind.Element || _holds[i]))
                _holds[parts[i].Group] = true;
        }
        // The boxes first, so that a link has its ends.
        for (int pass = 0; pass < 2; pass++) {
            for (int i = 0; i < parts.Length; i++) {
                bool link = parts[i].Kind == DiagramPartKind.Link;
                if (_match.ToNew[i] >= 0 || IsSecond(parts[i]) != (pass == 1) || (parts[i].Group is >= 0 and var group && _match.ToNew[group] < 0 && (!link || LinksAreInside)))
                    continue;
                if (IsTree) {
                    PutInTree(i);
                    continue;
                }
                var output = new StringBuilder();
                WriteOld(output, i);
                if (output.Length > 0)
                    PutStatement(i, output.ToString());
            }
        }
    }

    private bool IsTree => _type is DiagramType.Mindmap or DiagramType.TreeView or DiagramType.Ishikawa or DiagramType.Kanban;

    private bool LinksAreInside => _type is DiagramType.StateDiagram or DiagramType.Sequence;

    /// <summary>Whether a part goes back only once those it can name are there. The notes and blocks of a sequence diagram are in one order with its messages.</summary>
    private bool IsSecond(in VersionPart part) =>
        _type == DiagramType.Sequence ? part.Syntax is not (SyntaxKind.SequenceParticipant or SyntaxKind.SequenceBox) : part.Kind == DiagramPartKind.Link;

    /// <summary>The parts of one group that are in one order have one number.</summary>
    private int Row(in VersionPart part) => _type == DiagramType.Sequence && IsSecond(part) ? 1 : IsList && part.Kind == DiagramPartKind.Group ? 2 : part.Kind == DiagramPartKind.Link ? 1 : 0;

    private void PutStatement(int old, string text) {
        ref readonly VersionPart part = ref _old.Parts[old];
        if (_type == DiagramType.Sequence) {
            PutInSequence(old, text);
            return;
        }
        if (IsList) {
            PutInList(old, text);
            return;
        }
        // Where the order lays them out, behind the one it stood behind.
        if ((_type is DiagramType.Block or DiagramType.C4) && part.Kind != DiagramPartKind.Link && _anchor[old] is >= 0 and var before && _new.Parts[_match.ToNew[before]] is var anchor
            && anchor.Group == (part.Group < 0 ? -1 : _match.ToNew[part.Group])) {
            // A block can be written where a link names it, which nothing may come between.
            int behind = anchor.Statement.End, link = BehindLink(behind);
            Put(link, (_type == DiagramType.Block && link == behind ? " " : "\n") + text, removed: true);
            return;
        }
        if (part.Group is >= 0 and var group && _match.ToNew[group] is >= 0 and var home && (part.Kind != DiagramPartKind.Link || _type == DiagramType.StateDiagram) && _type != DiagramType.Architecture) {
            SourceSpan around = _new.Parts[home].Statement;
            ReadOnlySpan<char> inside = _new.Text(around);
            int end = inside.EndsWith("end", StringComparison.OrdinalIgnoreCase) ? 3 : inside.EndsWith('}') ? 1 : 0;
            if (end > 0) {
                // The regions of a state have starts of their own, so a transition goes back beside the one it stood behind.
                if (_type == DiagramType.StateDiagram && Behind(old, home, around) is >= 0 and var place) {
                    Put(place, $"\n{text}\n", removed: true);
                    return;
                }
                Put(around.End - end, $"\n{text}\n", removed: true);
                return;
            }
        }
        Put(_new.Source.Length, "\n" + text, removed: true);
    }

    /// <summary>A place in a state behind the part that a removed one stood behind, or where the state begins; -1 without a line for it.</summary>
    private int Behind(int old, int home, SourceSpan around) {
        int at = _anchor[old] is >= 0 and var before && _new.Parts[_match.ToNew[before]] is var anchor && anchor.Group == home ? anchor.Statement.End : around.Start;
        at = LineEnd(at);
        return at < around.End ? at : -1;
    }

    /// <summary>A line of a tree, with the removed lines under it, behind the branch it stood behind or first under its parent.</summary>
    private void PutInTree(int old) {
        ref readonly VersionPart part = ref _old.Parts[old];
        int parent = part.Group < 0 ? -1 : _match.ToNew[part.Group], at, indent;
        VersionPart[] parts = _new.Parts;
        if (_anchor[old] is >= 0 and var before && _match.ToNew[before] is var beside && parts[beside].Group == parent) {
            (at, indent) = (LineEnd(parts[LastUnder(beside)].Statement.Start), Indent(_new, parts[beside]));
        }
        else if (parent >= 0) {
            at = LineEnd(parts[parent].Statement.Start);
            indent = parent + 1 < parts.Length && parts[parent + 1].Group == parent ? Indent(_new, parts[parent + 1]) : Indent(_new, parts[parent]) + 2;
        }
        else
            (at, indent) = (_new.Source.Length, parts.Length > 0 ? Indent(_new, parts[0]) : 0);
        var output = new StringBuilder();
        WriteBranch(output, old, indent);
        Put(at, output.ToString(), removed: true);
    }

    /// <summary>The end of the link that a place is in, or the place itself.</summary>
    private int BehindLink(int at) {
        _links ??= [.. _new.Parts.Where(static part => part.Kind == DiagramPartKind.Link).Select(static part => part.Statement).OrderBy(static span => span.Start)];
        int low = 0, high = _links.Length;
        while (low < high) {
            int middle = (low + high) / 2;
            if (_links[middle].Start <= at)
                low = middle + 1;
            else
                high = middle;
        }
        return low > 0 ? Math.Max(at, _links[low - 1].End) : at;
    }

    private int LastUnder(int branch) {
        if (_lastUnder is null) {
            _lastUnder = new int[_new.Parts.Length];
            for (int i = _lastUnder.Length - 1; i >= 0; i--) {
                _lastUnder[i] = Math.Max(i, _lastUnder[i]);
                if (_new.Parts[i].Group is >= 0 and var above)
                    _lastUnder[above] = Math.Max(_lastUnder[above], _lastUnder[i]);
            }
        }
        return _lastUnder[branch];
    }

    private void WriteBranch(StringBuilder output, int old, int indent) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        output.Append('\n').Append(' ', indent);
        VersionPart part = _old.Parts[old];
        int line = part.Statement.Start + _old.Text(part.Statement).IndexOfAny('\r', '\n') is var end && end < part.Statement.Start ? part.Statement.End : end;
        Copy(output, old, SourceSpan.FromBounds(part.Statement.Start, line));
        for (int inside = _firstInside[old]; inside >= 0; inside = _nextInside[inside])
            WriteBranch(output, inside, indent + 2);
    }

    private int LineEnd(int at) => _new.Source.AsSpan(at).IndexOfAny('\r', '\n') is >= 0 and var end ? at + end : _new.Source.Length;

    private static int Indent(DiagramVersion version, in VersionPart part) {
        int at = part.Statement.Start;
        return at - (at == 0 ? 0 : version.Source.LastIndexOf('\n', at - 1) + 1);
    }

    private void WriteOld(StringBuilder output, int old) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        VersionPart part = _old.Parts[old];
        if (IsLeftOut(old) || (part.Kind == DiagramPartKind.Link && (IsLeftOut(part.FromPart) || IsLeftOut(part.ToPart)))) {
            _complete = false;
            return;
        }
        if (_type == DiagramType.Sequence ? WriteInSequence(output, old) : IsList && WriteInList(output, old))
            return;
        string id = Fresh(old), text = "\"" + Removed + Encode(Shown(_old, part)) + "\"";
        switch (part.Syntax) {
            case SyntaxKind.FlowchartNode: {
                var shape = (FlowchartNodeShape)part.Form;
                (string open, string close) = FlowchartBuilder.Brackets(shape);
                output.Append(CultureInfo.InvariantCulture, $"{id}{open}{text}{close}");
                if (FlowchartBuilder.ShapeName(shape) is { } name)
                    output.Append(CultureInfo.InvariantCulture, $"@{{ shape: {name} }}");
                break;
            }
            case SyntaxKind.FlowchartSubgraph:
                output.Append(CultureInfo.InvariantCulture, $"{(_type == DiagramType.Agentflow ? "flow" : "subgraph")} {id}[{text}]\n");
                WriteInside(output, old);
                output.Append("end");
                break;
            case SyntaxKind.FlowchartEdge:
                output.Append(CultureInfo.InvariantCulture, $"{EndName(part.FromPart, part.From)} {Arrow(part.Content)}");
                if (!part.Label.IsEmpty || _signLinks)
                    output.Append(CultureInfo.InvariantCulture, $"|{text.Replace(" \"", "\"", StringComparison.Ordinal)}|");
                output.Append(CultureInfo.InvariantCulture, $" {EndName(part.ToPart, part.To)}");
                break;
            case SyntaxKind.ClassNode:
                output.Append(CultureInfo.InvariantCulture, $"class {id}[{text}]");
                WriteMembers(output, old);
                break;
            case SyntaxKind.ClassNamespace:
                output.Append(CultureInfo.InvariantCulture, $"namespace {id}[{text}] {{\n");
                WriteInside(output, old);
                output.Append('}');
                break;
            case SyntaxKind.StateNode:
                output.Append((StateNodeKind)part.Form switch {
                    StateNodeKind.State => $"state {text} as {id}",
                    StateNodeKind.Choice => $"state {id} <<choice>>",
                    StateNodeKind.Fork => $"state {id} <<fork>>",
                    StateNodeKind.Join => $"state {id} <<join>>",
                    // A start or an end is where a transition names it.
                    _ => "",
                });
                break;
            case SyntaxKind.StateComposite:
                output.Append(CultureInfo.InvariantCulture, $"state {id} {{\n");
                WriteInside(output, old);
                output.Append(CultureInfo.InvariantCulture, $"}}\nstate {text} as {id}");
                break;
            case SyntaxKind.EntityNode:
                output.Append(CultureInfo.InvariantCulture, $"{id}[{text}]");
                WriteMembers(output, old);
                break;
            case SyntaxKind.EntitySubgraph:
                output.Append(CultureInfo.InvariantCulture, $"subgraph {id}[{text}]\n");
                WriteInside(output, old);
                output.Append("end");
                break;
            case SyntaxKind.UsecaseElement:
                output.Append(CultureInfo.InvariantCulture, $"{((UsecaseElementKind)part.Form == UsecaseElementKind.Actor ? "actor " : "")}{id}{((UsecaseElementKind)part.Form == UsecaseElementKind.Rectangle ? $"[{text}]" : $"({text})")}");
                break;
            default: {
                if (part.Kind != DiagramPartKind.Group) {
                    Copy(output, old, part.Statement);
                    break;
                }
                ReadOnlySpan<char> statement = _old.Text(part.Statement);
                int head = statement.IndexOfAny('\r', '\n');
                bool braces = statement.EndsWith('}');
                if (braces && statement.IndexOf('{') is >= 0 and var brace && (head < 0 || brace < head))
                    head = brace;
                Copy(output, old, new(part.Statement.Start, head < 0 ? statement.Length : head));
                if (_type == DiagramType.Architecture) {
                    output.Append('\n');
                    WriteInside(output, old);
                    break;
                }
                output.Append(braces ? " {\n" : "\n");
                WriteInside(output, old);
                output.Append(braces ? "}" : "end");
                break;
            }
        }
    }

    /// <summary>Whether a removed group has nothing left to hold, in a type where that is an error.</summary>
    private bool IsLeftOut(int old) => old >= 0 && (_type is DiagramType.C4 or DiagramType.ClassDiagram) && _old.Parts[old].Kind == DiagramPartKind.Group && _match.ToNew[old] < 0 && !_holds[old];

    private void WriteInside(StringBuilder output, int old) {
        // The boxes first, so that a transition has its ends.
        for (int pass = 0; pass < 2; pass++) {
            for (int inside = _firstInside[old]; inside >= 0; inside = _nextInside[inside]) {
                if (IsSecond(_old.Parts[inside]) != (pass == 1))
                    continue;
                WriteOld(output, inside);
                if (_old.Parts[inside].Syntax != SyntaxKind.TimelineEvent)
                    output.Append('\n');
            }
        }
    }

    private void WriteMembers(StringBuilder output, int old) {
        // They are few, and in the order of their parts only within each.
        _membersOf ??= _old.Members.ToLookup(static member => member.Part);
        bool any = false;
        foreach ((_, _, SourceSpan text, SyntaxKind syntax) in _membersOf[old]) {
            output.Append(any ? "" : " {\n");
            any = true;
            output.Append(syntax == SyntaxKind.ClassAnnotation ? "<<" : "").Append(_old.Text(text)).Append(syntax == SyntaxKind.ClassAnnotation ? ">>\n" : "\n");
        }
        output.Append(any ? "}" : "");
    }

    private ILookup<int, VersionMember>? _membersOf;

    /// <summary>A statement of the older source with the names that the union has, and the sign in its text.</summary>
    private void Copy(StringBuilder output, int old, SourceSpan span) {
        ref readonly VersionPart part = ref _old.Parts[old];
        bool link = part.Kind == DiagramPartKind.Link, requirement = _type == DiagramType.Requirements;
        var changes = new List<(SourceSpan Span, string Text)>(4);
        if (!part.Id.IsEmpty) {
            bool labelled = !part.Label.IsEmpty || requirement || part.Syntax is SyntaxKind.ArchitectureJunction;
            string id = requirement ? $"\"{Removed}{_old.Text(part.Id)}\"" : Fresh(old);
            changes.Add((Raw(_old, part.Id), labelled || part.Syntax == SyntaxKind.ArchitectureService ? id : $"{id}[\"{Removed}{Encode(Shown(_old, part))}\"]"));
            if (!labelled && part.Syntax == SyntaxKind.ArchitectureService)
                changes.Add((new(BehindIcon(_old, part), 0), $"[\"{Removed}{Encode(Shown(_old, part))}\"]"));
        }
        if (!part.Label.IsEmpty && !(link && requirement)) {
            string text = Removed + _old.Text(part.Label).ToString();
            if (NeedsQuotes && !IsQuoted(_old, part.Label)) {
                SourceSpan name = SourceSpan.FromBounds(part.Label.Start, BehindSlash(_old, part.Label));
                changes.Add((name, $"\"{text}{_old.Text(name)[part.Label.Length..]}\""));
            }
            else
                changes.Add((part.Label, text));
        }
        if (link || !part.From.IsEmpty)
            changes.Add((WithLabel(part.From), EndName(part.FromPart, part.From)));
        if (link || !part.To.IsEmpty)
            changes.Add((WithLabel(part.To), EndName(part.ToPart, part.To)));
        changes.Sort(static (a, b) => a.Span.Start.CompareTo(b.Span.Start));
        int from = span.Start;
        foreach ((SourceSpan place, string text) in changes) {
            if ((place.IsEmpty && text.Length == 0) || place.Start < from || place.End > span.End)
                continue;
            output.Append(_old.Text(SourceSpan.FromBounds(from, place.Start))).Append(text);
            from = place.End;
        }
        output.Append(_old.Text(SourceSpan.FromBounds(from, span.End)));
        if (link && part.Label.IsEmpty && _signLinks && (_type is DiagramType.ClassDiagram or DiagramType.StateDiagram))
            output.Append(" : ").Append(Removed.AsSpan().TrimEnd());
    }

    // A use case can be written with its text where a relation names it.
    private SourceSpan WithLabel(SourceSpan name) {
        SourceSpan raw = Raw(_old, name);
        return _type == DiagramType.UseCase && raw.End < _old.Source.Length && (_old.Source[raw.End] is '(' or '[')
            && _old.Source.AsSpan(raw.End).IndexOfAny(")]\n") is > 0 and var end && _old.Source[raw.End + end] != '\n' ? SourceSpan.FromBounds(raw.Start, raw.End + end + 1) : raw;
    }

    private string EndName(int part, SourceSpan written) {
        if (part < 0)
            return _old.Text(Raw(_old, written)).ToString();
        if (_match.ToNew[part] is >= 0 and var known)
            return _new.Parts[known].Id.IsEmpty ? Nameless(written)
                : _type == DiagramType.Requirements && SignOf(known) is { } sign ? $"\"{sign}{_new.Text(_new.Parts[known].Id)}\"" : Name(_new, _new.Parts[known].Id);
        return _old.Parts[part].Id.IsEmpty && _old.Parts[part].Kind != DiagramPartKind.Group ? Nameless(written) : _type == DiagramType.Requirements ? $"\"{Removed}{_old.Text(_old.Parts[part].Id)}\"" : Fresh(part);
    }

    // A start or an end of a state diagram, or a subgraph with a name that Mermaid gives it.
    private string Nameless(SourceSpan written) => _type == DiagramType.StateDiagram ? "[*]" : _old.Text(written).ToString();

    private string Fresh(int old) => _type == DiagramType.Cynefin ? _old.Text(_old.Parts[old].Id).ToString() : string.Create(CultureInfo.InvariantCulture, $"{_fresh}{old + 1}");

    /// <summary>A name with the quotes around it, as another statement has to write it.</summary>
    private static string Name(DiagramVersion version, SourceSpan name) => version.Text(Raw(version, name)).ToString();

    private static SourceSpan Raw(DiagramVersion version, SourceSpan name) =>
        !name.IsEmpty && name.End < version.Source.Length && IsQuoted(version, name) && version.Source[name.End] == version.Source[name.Start - 1]
            ? new(name.Start - 1, name.Length + 2) : name;

    private static string Arrow(ulong content) {
        content--;
        var line = (FlowchartEdgeStroke)(byte)content;
        var start = (FlowchartArrowHead)(byte)(content >> 8);
        var end = (FlowchartArrowHead)(byte)(content >> 16);
        // An invisible one is drawn: that it was there is what the picture says.
        string middle = line switch {
            FlowchartEdgeStroke.Dotted => "-.-",
            FlowchartEdgeStroke.Thick => end == FlowchartArrowHead.None ? "===" : "==",
            _ => end == FlowchartArrowHead.None ? "---" : "--",
        };
        return Head(start, "<") + middle + Head(end, ">");

        static string Head(FlowchartArrowHead head, string arrow) => head switch {
            FlowchartArrowHead.Arrow => arrow,
            FlowchartArrowHead.Circle => "o",
            FlowchartArrowHead.Cross => "x",
            _ => "",
        };
    }
}
