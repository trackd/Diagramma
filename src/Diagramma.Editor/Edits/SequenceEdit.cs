using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>Changes a sequence diagram, where the order of the lines is the order in time.</summary>
internal sealed class SequenceEdit(SourceModel model) : StatementEdit(model) {
    protected override void Add(string id, string? label, string? kind, Element? group) {
        string name = string.IsNullOrEmpty(label) ? id : label;
        string written = LabelText.AfterColon("sequence", name);
        if (kind == "group") {
            if (group is not null)
                throw new EditException("A box cannot stand in another.");
            WriteDeclaration($"box {written}{Eol}end", null);
            SelectLast(written);
            return;
        }
        WriteDeclaration(Declared(id, KnownKind(kind, "participant")) + (name == id ? "" : " as " + written), group);
        SelectLast(name == id ? id : written);
    }

    private static string Declared(string id, string kind) => kind is "participant" or "actor" ? $"{kind} {id}" : $"participant {id}@{{ \"type\": \"{kind}\" }}";

    /// <summary>Writes a declaration behind the last one at the top, or at the end when messages brought in others that stand before it.</summary>
    private void WriteDeclaration(string line, Element? group) {
        if (group is not null) {
            InsertLine(line, group);
            return;
        }
        if (After is not null) {
            Send(line);
            return;
        }
        SourceSpan last = default;
        bool plain = true;
        foreach (Element element in Model.Elements) {
            SequenceParticipant participant = element.Node.As<SequenceParticipant>();
            plain &= !participant.IsImplicit && !participant.IsCreated;
        }
        foreach (Statement statement in Statements) {
            if (statement.Role == Role.Declares && statement.Node.Parent == Model.Diagram)
                last = statement.Node.Span;
        }
        foreach (Element box in Model.Groups)
            last = box.Span.Start > last.Start ? box.Span : last;
        if (!plain || last.IsEmpty || (Model.Links.Count > 0 && last.Start > Model.Links[0].Span.Start))
            InsertLine(line, null);
        else
            Insert(last.End, Eol + IndentAt(last.Start) + line.Replace("\n", "\n" + IndentAt(last.Start), StringComparison.Ordinal));
    }

    protected override void Connect(string from, string to, string? kind, string? label) {
        if (Model.TryFindGroup(from, out _) || Model.TryFindGroup(to, out _))
            throw new EditException("A message goes to a participant, not to a box.");
        string text = string.IsNullOrEmpty(label) ? "" : " " + LabelText.AfterColon("sequence", label);
        Send($"{Written(from)}{KnownLink(kind)}{Written(to)}:{text}");
        if (text.Length > 0)
            SelectLast(text[1..]);
    }

    /// <summary>Writes a line behind the message that <see cref="SourceEdit.After"/> says, in the same block, or at the end.</summary>
    private void Send(string line) {
        if (After is not { } after || Model.Links.Count == 0) {
            InsertLine(line, null);
            return;
        }
        if (after >= Model.Links.Count || after < -1)
            throw new EditException("The diagram has no such message.");
        if (after >= 0) {
            // What says that this message creates or destroys someone stands before the next one, so behind it is safe.
            InsertAfter(Model.Links[after].Span, line);
            return;
        }
        int start = Model.Links[0].Span.Start;
        foreach (Statement statement in Statements) {
            SourceSpan span = statement.Node.Span;
            if (Pending(statement.Node) && span.Start < start && Next(span.End) == 0)
                start = span.Start;
        }
        Insert(start, line + Eol + IndentAt(start));
    }

    /// <summary>A <c>create</c> or a <c>destroy</c> takes effect with the next message.</summary>
    private static bool Pending(SyntaxNode node) => node.Kind == SyntaxKind.SequenceDestroy || (node.Kind == SyntaxKind.SequenceParticipant && node.As<SequenceParticipant>().IsCreated);

    private int Next(int at) => Model.Links.FindIndex(link => link.Span.Start >= at);

    protected override void Rename(Element element, string label) {
        if (element.Kind == "group") {
            SequenceBox box = element.Node.As<SequenceBox>();
            if (!box.LabelSpan.IsEmpty) {
                SetText(box.LabelSpan, label, "sequence");
            }
            else {
                Insert(box.ColorSpan.IsEmpty ? box.Node.Span.Start + 3 : box.ColorSpan.End, " " + LabelText.AfterColon("sequence", label));
                SelectLast(LabelText.AfterColon("sequence", label));
            }
            return;
        }
        if (label.Length == 0)
            label = element.Id;
        if (!element.LabelSpan.IsEmpty) {
            SetText(element.LabelSpan, label, "sequence");
            return;
        }
        string written = LabelText.AfterColon("sequence", label);
        if (Declaration(element.Id) is { } declared)
            Insert(declared.Span.End, " as " + written);
        else
            InsertAfter(Place(element), $"participant {Written(element.Id)} as {written}"); // behind its first message, so that the order stays
        SelectLast(written);
    }

    protected override void Change(Element element, string kind) {
        kind = KnownKind(kind, "");
        if (element.Kind == "group")
            throw new EditException("A box has no other kind.");
        if (kind == element.Kind)
            return;
        bool word = kind is "participant" or "actor";
        if (Declaration(element.Id) is not { } declared) {
            // Mermaid takes the kind of someone who is there already only together with a name.
            InsertAfter(Place(element), $"{Declared(Written(element.Id), kind)} as {LabelText.AfterColon("sequence", element.Label)}");
            return;
        }
        SourceSpan id = declared.As<SequenceParticipant>().IdSpan;
        int close = Source.AsSpan(id.End).StartsWith("@{") ? Source.IndexOf('}', id.End) : -1;
        string settings = close > 0 ? Source[id.End..close] : "";
        int type = settings.IndexOf("\"type\"", StringComparison.Ordinal);
        if (type >= 0) {
            int open = settings.IndexOf('"', type + 6);
            int end = open < 0 ? -1 : settings.IndexOf('"', open + 1);
            if (end < 0)
                throw new EditException("This change cannot be made here.");
            Replace(id.End + open + 1, id.End + end, kind);
        }
        else if (!word) {
            Insert(settings.Length > 0 ? id.End + 2 : id.End, settings.Length > 0 ? $" \"type\": \"{kind}\"," : $"@{{ \"type\": \"{kind}\" }}");
        }
        // The word before the id, with its blanks left as they are.
        int stop = Source.AsSpan(0, id.Start).TrimEnd().Length;
        int start = stop;
        while (start > 0 && char.IsAsciiLetter(Source[start - 1]))
            start--;
        string wanted = word && type < 0 ? kind : "participant";
        if (!Source.AsSpan(start, stop - start).SequenceEqual(wanted))
            Replace(start, stop, wanted);
    }

    protected override void Label(Link link, string label) {
        string written = label.Length == 0 ? "" : LabelText.AfterColon("sequence", label, link.LabelSpan.Of(Source));
        if (!link.LabelSpan.IsEmpty)
            Replace(link.LabelSpan, written);
        else if (written.Length > 0)
            Insert(link.Span.End, " " + written);
        else
            return;
        if (written.Length > 0)
            SelectLast(written);
    }

    protected override void Reverse(Link link) {
        if (Statements.Exists(statement => statement.Node.Kind == SyntaxKind.SequenceParticipant && Pending(statement.Node) && Next(statement.Node.Span.End) == link.Index))
            throw new EditException("This message creates the participant it goes to.");
        (string who, string word) = Activation(link.Node, link.From, link.To);
        (SourceSpan from, SourceSpan to) = Ends(link.Node);
        if (who.Length > 0) {
            // The + or - is about one participant, who now stands at the other side.
            int sign = Source.AsSpan(link.OperatorSpan.End, to.Start - link.OperatorSpan.End).IndexOfAny('+', '-');
            if (sign >= 0)
                Replace(link.OperatorSpan.End + sign, link.OperatorSpan.End + sign + 1, "");
            InsertAfter(link.Span, $"{word} {Written(who)}");
        }
        Replace(from, to.Of(Source).ToString());
        Replace(to, from.Of(Source).ToString());
    }

    /// <summary>Whom a message activates or ends the activation of, and the statement that says so on its own.</summary>
    private static (string Who, string Word) Activation(SyntaxNode message, string from, string to) => message.As<SequenceMessage>().Activation switch {
        SequenceActivationChange.Activate => (to, "activate"),
        SequenceActivationChange.Deactivate => (from, "deactivate"),
        _ => ("", ""),
    };

    protected override void Move(Element element, Element? group) {
        if (element.Kind == "group")
            throw new EditException("A box cannot stand in another.");
        if (element.Group == group?.Id)
            return;
        if (Declaration(element.Id) is not { } declared) {
            InsertLine($"participant {Written(element.Id)}", group);
        }
        else if (declared.As<SequenceParticipant>().IsCreated) {
            throw new EditException("A participant that a message creates stands in no box.");
        }
        else {
            Remove(declared.Span);
            if (group is not null)
                InsertLine(declared.Text.ToString(), group);
            else if (element.Group is { } name && Model.TryFindGroup(name, out Element old))
                InsertAfter(old.Span, declared.Text.ToString());
        }
        SelectLast(Written(element.Id));
    }

    protected override string Alone(string id) => "participant " + Written(id);

    protected override void Take(Func<Statement, bool> goes, string? without) {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        int next = -1;
        foreach (Statement statement in Statements) {
            if (statement.Role != Role.Link || !goes(statement)) {
                if (Pending(statement.Node))
                    next = Next(statement.Node.Span.End);
                if (goes(statement) || (next >= 0 && Pending(statement.Node) && statement.Node.Kind == SyntaxKind.SequenceDestroy && goes(Statements[next])))
                    Remove(statement.Node.Span);
                else if (next >= 0 && Pending(statement.Node) && goes(Statements[next]))
                    Replace(statement.Node.Span.Start, statement.Node.Span.Start + Source.AsSpan(statement.Node.Span.Start).IndexOf("create") + 6 + 1, ""); // it is there from the start
                continue;
            }
            var left = new List<string>();
            foreach (string end in (ReadOnlySpan<string>)[statement.First, statement.Second]) {
                if (end != without && !Survives(end, goes) && kept.Add(end))
                    left.Add(Alone(end));
            }
            // An activation that the message starts or ends holds for the messages that stay.
            (string who, string word) = Activation(statement.Node, statement.First, statement.Second);
            if (who.Length > 0 && who != without)
                left.Add($"{word} {Written(who)}");
            if (left.Count == 0)
                Remove(statement.Node.Span);
            else
                Replace(statement.Node.Span, string.Join(Eol + IndentAt(statement.Node.Span.Start), left));
        }
        if (without is null)
            return;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.SequenceNote) {
                SequenceNote note = node.As<SequenceNote>();
                bool first = note.FirstSpan.Of(Source).SequenceEqual(without);
                bool two = !note.SecondSpan.IsEmpty && note.SecondSpan != note.FirstSpan;
                bool second = two && note.SecondSpan.Of(Source).SequenceEqual(without);
                if (first && (second || !two))
                    Remove(node.Span);
                else if (first || second)
                    Replace(note.FirstSpan.Start, note.SecondSpan.End, (first ? note.SecondSpan : note.FirstSpan).Of(Source).ToString());
            }
            else if (node.Kind == SyntaxKind.Setting) {
                // `link A: …`, `links A: …`, `properties A: …`, `details A: …`
                ReadOnlySpan<char> rest = node.Text[(node.Text.IndexOf(' ') + 1)..];
                if (rest.IndexOf(':') is var colon and > 0 && rest[..colon].Trim().SequenceEqual(without))
                    Remove(node.Span);
            }
        }
    }

    protected override void RemoveFrame(Element group) {
        SourceSpan span = group.Span;
        int line = Source.IndexOf('\n', span.Start);
        if (line < 0 || line > span.End - 3)
            throw new EditException("This change cannot be made here.");
        if (Source.AsSpan(line, span.End - 3 - line).IsWhiteSpace()) {
            Remove(span);
        }
        else {
            Remove(new(span.Start, line - span.Start));
            Remove(new(span.End - 3, 3));
        }
    }

    protected override void Turn(string direction) => throw new EditException("A sequence diagram has no direction.");
}
