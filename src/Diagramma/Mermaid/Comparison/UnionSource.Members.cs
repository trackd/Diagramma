using System.Text;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

/// <summary>The members of classes and the fields of entities: the removed ones where they stood, and words behind all that changed.</summary>
internal sealed partial class UnionSource {
    private void SignMembers(bool removed) {
        // Those of a class that has none left, which go into a body of their own.
        StringBuilder? body = null;
        var places = new List<(int At, MemberNote Note)>();
        for (int i = 0; i < _members.Count; i++) {
            MemberChange change = _members[i];
            string words = change.Kind switch {
                DiagramChangeKind.Added => " (added)",
                DiagramChangeKind.Removed => " (removed)",
                _ => $" (was: {OldText(change.Before)})",
            };
            var note = new MemberNote(words, MemberNote.Of(change.Kind));
            if (change.Kind != DiagramChangeKind.Removed) {
                _notes.Add((change.After.Text.Start, -1, note));
                continue;
            }
            if (!removed)
                continue;
            ReadOnlySpan<char> text = _old.Text(change.Before.Text);
            if (change.Behind is { } behind) {
                string before = "\n" + Owner(behind, change.Part);
                PutMember(behind.Text.End, before, text, "", note);
            }
            else if (change.First is { } first) {
                string owner = Owner(first, change.Part);
                PutMember(owner.Length > 0 ? LineStart(first.Text.Start) : first.Text.Start, owner, text, "\n", note);
            }
            else {
                body ??= new StringBuilder(_type == DiagramType.ClassDiagram ? "\nclass " : "\n").Append(Name(_new, _new.Parts[change.Part].Id)).Append(" {");
                places.Add((body.Append('\n').Length, note));
                body.Append(text);
                if (i + 1 < _members.Count && _members[i + 1].Part == change.Part)
                    continue;
                foreach ((int at, MemberNote words2) in places)
                    _notes.Add((at, _inserts.Count, words2));
                Put(_new.Source.Length, body.Append("\n}").ToString());
                body = null;
                places.Clear();
            }
        }
    }

    private void PutMember(int at, string before, ReadOnlySpan<char> text, string after, in MemberNote note) {
        _notes.Add((before.Length, _inserts.Count, note));
        Put(at, string.Concat(before, text, after));
    }

    /// <summary>What a member needs before it beside one that is a statement of its own, <c>Order : +int id</c>; nothing in the body of its class.</summary>
    private string Owner(in VersionMember beside, int part) {
        ReadOnlySpan<char> line = _new.Source.AsSpan(LineStart(beside.Text.Start)..beside.Text.Start).TrimEnd();
        return beside.Syntax == SyntaxKind.ClassMember && line.EndsWith(':') ? Name(_new, _new.Parts[part].Id) + " : " : "";
    }

    /// <summary>What a member was, as the drawing would show it: <c>List~int~</c> is <c>List&lt;int&gt;</c>.</summary>
    private string OldText(in VersionMember member) {
        string text = MermaidText.OneSpace(MermaidText.Decode(_old.Text(member.Text)).ReplaceLineEndings(" "));
        // The first may be the visibility of a package.
        return text.Length < 2 ? text : text[..1] + Parsing.Labels.GenericTypes.Format(text[1..]);
    }
}
