using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A sequence diagram as C#: who takes part, then the script. Its <c>Raw</c> stands where the source has the statement.</summary>
internal sealed class CSharpSequence(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private const string Wraps = "Messages and notes have no line wrapping (wrap:, nowrap:) in the builder: Raw has them.";
    private const string Tags = "A builder writes a label as text: Raw has those with tags, icons and formulas.";
    private readonly Dictionary<string, int> _active = new(StringComparer.Ordinal);
    // A participant that no line of its own adds stands on one of these, whose comment is about something else.
    private readonly HashSet<int> _said = [.. Lines(model, SyntaxKind.SequenceMessage), .. Lines(model, SyntaxKind.SequenceNote), .. Lines(model, SyntaxKind.SequenceActivation)];

    protected override string Factory => $"{CSharpNames.Sequence}()";

    protected override (string Before, string After) IdBetween => ("participant ", " as ");

    protected override string Declare(List<string> names, Func<int, string> label) {
        SequenceBuilder builder = MermaidDiagram.Sequence();
        for (int i = 0; i < names.Count; i++)
            builder.Participant(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void RawStatement(string statement, string? note) {
        Code.Call(CSharpNames.Raw, Code.Source(statement));
        if (note is not null)
            Code.Note(note);
    }

    protected override void Write() {
        foreach (Element element in Model.Elements) {
            if (!element.Node.As<SequenceParticipant>().IsCreated)
                AddName(element.Id);
        }
        foreach (Element element in Model.Elements) {
            if (element.Node.As<SequenceParticipant>().IsCreated)
                AddName(element.Id);
        }
        string? open = null;
        foreach (Element element in Model.Elements) {
            SequenceParticipant participant = element.Node.As<SequenceParticipant>();
            if (participant.IsCreated || (element.Group is not null && element.Group == open))
                continue;
            if (element.Group is null) {
                Participant(element, participant);
                continue;
            }
            open = element.Group;
            Box(element.Group);
        }
        foreach (Element box in Model.Groups) {
            if (!Model.Elements.Exists(element => element.Group == box.Id))
                Box(box.Id);
        }
        Steps(Model.Diagram);
    }

    private void Box(string id) {
        if (!Model.TryFindGroup(id, out Element group))
            return;
        ReadOnlySpan<char> color = group.Node.As<SequenceBox>().Color;
        string fill = "";
        if (!color.IsEmpty && !color.Equals("transparent", StringComparison.OrdinalIgnoreCase)) {
            if (TryColor(color, out int rgb, out byte alpha))
                fill = Ink(rgb, alpha);
            else
                Code.Lost($"The colour {color} of a box: the builder takes red, green and blue.");
        }
        Comments(group.Node);
        Code.Open(CSharpNames.Box, "box", Text(group.Label));
        foreach (Element element in Model.Elements) {
            if (element.Group == id && element.Node.As<SequenceParticipant>() is { IsCreated: false } participant)
                Participant(element, participant);
        }
        Code.Close(fill);
    }

    private void Participant(Element element, SequenceParticipant participant) {
        string label = element.Label == element.Id ? "" : Text(element.Label);
        if (!_said.Contains(participant.Node.Line))
            Comments(participant.Node);
        switch (participant.Kind) {
            case SequenceParticipantKind.Participant when label.Length == 0:
                Code.Plain(CSharpNames.Participant, CSharpNames.Participants, element.Id);
                break;
            case SequenceParticipantKind.Participant:
                Code.Call(CSharpNames.Participant, Text(element.Id), label);
                break;
            case SequenceParticipantKind.Actor:
                Code.Call(CSharpNames.Actor, Text(element.Id), label);
                break;
            case SequenceParticipantKind.Database:
                Code.Call(CSharpNames.ParticipantDatabase, Text(element.Id), label);
                break;
            case SequenceParticipantKind.Queue:
                Code.Call(CSharpNames.Queue, Text(element.Id), label);
                break;
            default:
                Code.Call(CSharpNames.Participant, Text(element.Id), label, KindArgument(participant.Kind, label));
                break;
        }
        if (participant.HasAlias && IsMarkup(participant.Label))
            Code.Lost($"The tags, icon or formula in the name of {element.Id}: the builder writes them as text.");
        if (participant.Wrap != SequenceTextWrap.Default)
            Code.Lost($"The line wrapping (wrap:, nowrap:) of the name of {element.Id}.");
    }

    private static string KindArgument(SequenceParticipantKind kind, string label) => label.Length == 0 ? $"{CSharpNames.KindArgument}: {Of(kind)}" : Of(kind);

    private void Steps(SyntaxNode parent) {
        SequenceParticipant created = default;
        SyntaxNode destroyed = default;
        foreach (SyntaxNode node in parent.Children()) {
            // A branch has those above it inside, because nothing can stand between Alt and Else.
            if (node.Kind is not (SyntaxKind.SequenceParticipant or SyntaxKind.SequenceBox or SyntaxKind.SequenceBranch))
                Comments(node.Span.Start);
            switch (node.Kind) {
                case SyntaxKind.SequenceParticipant:
                    if (node.As<SequenceParticipant>() is { IsCreated: true } made)
                        created = made;
                    break;
                case SyntaxKind.SequenceBox:
                    break;
                case SyntaxKind.SequenceDestroy:
                    destroyed = node;
                    break;
                case SyntaxKind.SequenceMessage:
                    Message(node.As<SequenceMessage>(), created, destroyed);
                    (created, destroyed) = (default, default);
                    break;
                case SyntaxKind.SequenceActivation: {
                    SequenceActivation activation = node.As<SequenceActivation>();
                    Activate(activation.Id.ToString(), activation.IsActivate);
                    break;
                }
                case SyntaxKind.SequenceNote:
                    Note(node.As<SequenceNote>());
                    break;
                case SyntaxKind.SequenceBlock:
                    Block(node.As<SequenceBlock>());
                    break;
                case SyntaxKind.SequenceBranch:
                    break;
                case SyntaxKind.SequenceAutonumber:
                    Number(node.As<SequenceAutonumber>());
                    break;
                case SyntaxKind.Setting:
                    RawStatement(node.Text.ToString(), null);
                    break;
                default:
                    TryShared(node);
                    break;
            }
        }
    }

    private void Number(SequenceAutonumber number) {
        if (number is { IsOff: false, Start: null })
            Code.Call(CSharpNames.AutoNumber);
        else if (!number.IsOff && number.Start is { } start && double.IsInteger(start) && (number.Step ?? 1) is var step && double.IsInteger(step) && step >= 1)
            Code.Call(CSharpNames.AutoNumber, CSharpText.Number(start), step == 1 ? null : CSharpText.Number(step));
        else
            RawStatement(number.Node.Text.ToString(), "AutoNumber takes whole numbers, and nothing turns it off: Raw has the others.");
    }

    private void Activate(string name, bool isActive) {
        int count = _active.GetValueOrDefault(name) + (isActive ? 1 : -1);
        if (count < 0 || !IsKnown(name)) {
            RawStatement($"{(isActive ? "activate" : "deactivate")} {Id(name)}", null);
            return;
        }
        _active[name] = count;
        Code.Call(isActive ? CSharpNames.Activate : CSharpNames.Deactivate, Text(name));
    }

    private void Message(SequenceMessage message, SequenceParticipant created, SyntaxNode destroyed) {
        string from = message.From.Id.ToString(), to = message.To.Id.ToString(), text = Decode(message.Text);
        SequenceArrow arrow = new() {
            Line = message.Line,
            Head = message.Head,
            TwoWay = message.IsBidirectional,
            AtSender = message.IsReverse,
            CircleAtSender = message.IsFromCentral,
            CircleAtReceiver = message.IsToCentral,
        };
        bool isRaw = message.Wrap != SequenceTextWrap.Default || IsMarkup(message.Text);
        if (!created.Node.IsDefault) {
            // The builder has to know the name, so this message cannot go through Raw.
            string label = created.HasAlias ? Decode(created.GetLabelText()) : "";
            Code.Call(CSharpNames.Create, Text(from), Text(created.Id.ToString()), Text(text), label.Length == 0 ? null : Text(label),
                created.Kind == SequenceParticipantKind.Participant ? null : KindArgument(created.Kind, label));
            if (arrow != default || isRaw || !message.To.Id.SequenceEqual(created.Id))
                Code.Lost($"The arrow {message.Operator} that creates {created.Id}: the builder has only ->>.");
        }
        else if (!destroyed.IsDefault && !isRaw && destroyed.As<SequenceDestroy>().Id.SequenceEqual(to) && arrow == new SequenceArrow { Head = SequenceArrowHead.Cross }) {
            Code.Call(CSharpNames.Destroy, Text(from), Text(to), Text(text));
        }
        else if (!destroyed.IsDefault && !isRaw && destroyed.As<SequenceDestroy>().Id.SequenceEqual(from) && arrow == default) {
            Code.Call(CSharpNames.DestroySelf, Text(from), Text(to), Text(text));
        }
        else if (!destroyed.IsDefault || isRaw) {
            string before = destroyed.IsDefault ? "" : $"destroy {Id(destroyed.As<SequenceDestroy>().Id.ToString())}\n";
            RawStatement(before + Rewrite(message.Node.Span, message.FromSpan, message.ToSpan),
                !destroyed.IsDefault ? "Destroy is for the arrows -x and ->> only: Raw has the others." : message.Wrap != SequenceTextWrap.Default ? Wraps : Tags);
            return; // it has its own + or -
        }
        else {
            string call = arrow == default ? CSharpNames.Call : arrow == new SequenceArrow { Line = SequenceLineStyle.Dotted } ? CSharpNames.Reply
                : arrow == new SequenceArrow { Head = SequenceArrowHead.Async } ? CSharpNames.Send : CSharpNames.Message;
            Code.Call(call, Text(from), Text(to), Text(text), call == CSharpNames.Message ? Arrow(arrow) : null);
        }
        if (message.Activation != SequenceActivationChange.None)
            Activate(message.Activation == SequenceActivationChange.Activate ? to : from, message.Activation == SequenceActivationChange.Activate);
    }

    private static string Arrow(SequenceArrow arrow) {
        var parts = new List<string>();
        if (arrow.Line != SequenceLineStyle.Solid)
            parts.Add($"{CSharpNames.MessageLine} = {Of(arrow.Line)}");
        if (arrow.Head != SequenceArrowHead.Filled)
            parts.Add($"{CSharpNames.MessageHead} = {Of(arrow.Head)}");
        foreach ((bool isSet, string name) in ((bool, string)[])[(arrow.TwoWay, CSharpNames.TwoWay), (arrow.AtSender, CSharpNames.AtSender),
            (arrow.CircleAtSender, CSharpNames.CircleAtSender), (arrow.CircleAtReceiver, CSharpNames.CircleAtReceiver)]) {
            if (isSet)
                parts.Add($"{name} = true");
        }
        return $"new {CSharpNames.MessageArrow} {{ {string.Join(", ", parts)} }}";
    }

    private void Note(SequenceNote note) {
        if (note.Wrap != SequenceTextWrap.Default || IsMarkup(note.Text)) {
            RawStatement(Rewrite(note.Node.Span, note.FirstSpan, note.SecondSpan), note.Wrap != SequenceTextWrap.Default ? Wraps : Tags);
            return;
        }
        string first = note.First.Id.ToString(), text = Text(Decode(note.Text));
        if (note.Placement != SequenceNotePlacement.Over)
            Code.Call(note.Placement == SequenceNotePlacement.LeftOf ? CSharpNames.NoteLeft : CSharpNames.NoteRight, Text(first), text);
        else
            Code.Call(CSharpNames.NoteOver, Text(first), note.SecondSpan.IsEmpty ? null : Text(note.Second.Id.ToString()), text);
    }

    private void Block(SequenceBlock block) {
        bool isRect = block.Kind == SequenceBlockKind.Rect;
        int rgb = 0;
        byte alpha = 255;
        if (isRect ? !TryColor(block.Label.Trim(), out rgb, out alpha) : IsMarkup(block.Label) || block.Keyword.Contains('_')) {
            // Its two ends are each a statement; what stands in it is as everywhere.
            RawStatement($"{block.Keyword} {block.Header}".TrimEnd(), isRect ? "Rect takes red, green and blue: Raw has the other colours." : "A block of this kind, or with tags in its text, has no call: Raw has it.");
            Steps(block.Node);
            foreach (SyntaxNode node in block.Node.Children()) {
                if (node.Kind != SyntaxKind.SequenceBranch)
                    continue;
                SequenceBranch branch = node.As<SequenceBranch>();
                RawStatement($"{branch.Keyword} {branch.Header}".TrimEnd(), null);
                Steps(node);
            }
            RawStatement("end", null);
            return;
        }
        (string call, string parameter, string next) = block.Kind switch {
            SequenceBlockKind.Alt => (CSharpNames.Alt, "alt", CSharpNames.Else),
            SequenceBlockKind.Opt => (CSharpNames.Opt, "opt", ""),
            SequenceBlockKind.Par => (CSharpNames.Par, "par", CSharpNames.And),
            SequenceBlockKind.Critical => (CSharpNames.Critical, "critical", CSharpNames.Option),
            SequenceBlockKind.Break => (CSharpNames.Break, "exit", ""),
            SequenceBlockKind.Rect => (CSharpNames.Rect, "rect", ""),
            _ => (CSharpNames.Loop, "loop", ""),
        };
        Code.Open(call, parameter, isRect ? Ink(rgb, alpha) : Text(Decode(block.Label)));
        Steps(block.Node);
        Code.Close();
        foreach (SyntaxNode node in block.Node.Children()) {
            if (node.Kind != SyntaxKind.SequenceBranch || next.Length == 0)
                continue;
            Code.Open(next, parameter, Text(Decode(node.As<SequenceBranch>().Label)));
            Steps(node);
            Code.Close();
        }
    }
}
