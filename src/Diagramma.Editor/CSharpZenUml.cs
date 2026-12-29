using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A ZenUML diagram as C#: who takes part, then the calls, with what each leads to in its lambda.</summary>
internal sealed class CSharpZenUml(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private const string Marks = "The builder writes text as it is, so markdown and tags in a ZenUML label are not in this program.";

    protected override string Factory => $"{CSharpNames.ZenUml}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.ZenUmlGroup) {
                var group = node.As<ZenUmlGroup>();
                Comments(node.Span.Start);
                Code.Open(CSharpNames.Group, "group", Text(Shown(group.GetLabelText())));
                Participants(node);
                Code.Close(TryColor(group.Color, out int rgb, out byte alpha) && !group.Color.IsEmpty ? Ink(rgb, alpha) : "");
            }
        }
        Participants(Model.Diagram);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.ZenUmlStatement)
                Statement(node.As<ZenUmlStatement>());
            else if (node.Kind is not (SyntaxKind.ZenUmlGroup or SyntaxKind.ZenUmlParticipant))
                TryShared(node);
        }
    }

    protected override void RawStatement(string statement, string? note) {
        Code.Call(CSharpNames.Raw, Code.Source(statement));
        if (note is not null)
            Code.Note(note);
    }

    private void Participants(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind != SyntaxKind.ZenUmlParticipant)
                continue;
            var participant = node.As<ZenUmlParticipant>();
            string name = participant.GetNameText();
            if (!participant.IsDeclaration || IsKnown(name))
                continue;
            AddName(name);
            Comments(node.Span.Start);
            string label = Shown(participant.GetLabelText());
            if (!participant.ShortcodeSpan.IsEmpty)
                Code.Lost($"[{participant.Shortcode}] before {name}: the builder has no call for a sign.");
            if (participant.Width is { } width)
                Code.Lost(string.Create(CultureInfo.InvariantCulture, $"The width {width} of {name}, which the builder has no argument for."));
            string shown = label == name ? "" : Text(label), stereotype = participant.StereotypeSpan.IsEmpty ? "" : Named(CSharpNames.StereotypeArgument, Text(participant.Stereotype.ToString()))!;
            string fill = !participant.ColorSpan.IsEmpty && TryColor(participant.Color, out int rgb, out byte alpha) ? $"{CSharpNames.FillArgument}: {Ink(rgb, alpha)}" : "";
            string? call = participant.Kind switch {
                _ when stereotype.Length + fill.Length > 0 => null,
                ZenUmlParticipantKind.Participant => CSharpNames.Participant,
                ZenUmlParticipantKind.Actor => CSharpNames.Actor,
                ZenUmlParticipantKind.Database => CSharpNames.ParticipantDatabase,
                ZenUmlParticipantKind.Queue => CSharpNames.Queue,
                _ => null,
            };
            if (call == CSharpNames.Participant && shown.Length == 0)
                Code.Plain(CSharpNames.Participant, CSharpNames.Participants, name);
            else if (call is not null)
                Code.Call(call, Text(name), shown);
            else
                Code.Call(CSharpNames.Participant, Text(name), shown, participant.Kind == ZenUmlParticipantKind.Participant ? null : Named(CSharpNames.KindArgument, Of(participant.Kind)), stereotype, fill);
        }
    }

    private string Ink(int rgb, byte alpha) {
        Code.Using<Rendering.RgbaColor>();
        return $"new {CSharpNames.Ink}({CSharpText.Color(rgb)}{(alpha == 255 ? "" : string.Create(CultureInfo.InvariantCulture, $", {alpha}"))})";
    }

    /// <summary>A label as it is read. The builder's text is never markdown.</summary>
    private string Shown(string text) {
        if (text is ['`', .. var markdown, '`']) {
            Code.Note(Marks);
            return markdown;
        }
        if (IsMarkup(text))
            Code.Note(Marks);
        return Decode(text.Replace("\\n", "\n", StringComparison.Ordinal));
    }

    private void Statement(ZenUmlStatement statement) {
        Comments(statement.Node.Span.Start);
        if (!statement.CommentSpan.IsEmpty)
            Code.Call(CSharpNames.CommentCall, Text(statement.GetCommentText()));
        string from = statement.TryGetFrom(out ZenUmlParticipant sender) ? Text(sender.GetNameText()) : "null";
        string to = statement.TryGetTo(out ZenUmlParticipant receiver) ? Text(receiver.GetNameText()) : "";
        switch (statement.Kind) {
            case ZenUmlStatementKind.Sync when to.Length > 0:
                string called = statement.GetMethodText() + (statement.ArgumentsSpan.Start > 0 ? $"({statement.Arguments})" : "");
                string answer = statement.AssigneeSpan.IsEmpty ? "" : Text(statement.GetAssigneeText() + (statement.AssigneeTypeSpan.IsEmpty ? "" : ":" + statement.GetAssigneeTypeText()));
                Body(statement, CSharpNames.Call, to, Named(CSharpNames.ReturnsArgument, answer) ?? "", from, to, Text(Shown(called)));
                break;
            case ZenUmlStatementKind.Create:
                Body(statement, CSharpNames.Create, to, Named(CSharpNames.ArgumentsArgument, statement.Arguments.IsEmpty ? "" : Text(statement.Arguments.ToString())) ?? "", from, to);
                break;
            case ZenUmlStatementKind.Async when from != "null":
                Code.Call(CSharpNames.Send, from, to, Text(Shown(statement.GetLabelText())));
                break;
            case ZenUmlStatementKind.Return when statement.HasExplicitArrow:
                Code.Call(CSharpNames.Reply, from, to, Text(Shown(statement.GetLabelText())));
                break;
            case ZenUmlStatementKind.Return:
                Code.Call(CSharpNames.Return, Text(Shown(statement.GetLabelText())));
                break;
            case ZenUmlStatementKind.Divider:
                Code.Call(CSharpNames.Divider, Text(Shown(statement.GetLabelText())));
                break;
            case ZenUmlStatementKind.Reference:
                var arguments = new List<string?> { Text(Shown(statement.GetLabelText())) };
                foreach (ZenUmlReference reference in statement.References)
                    arguments.Add(reference.TryGetParticipant(out ZenUmlParticipant participant) ? Text(participant.GetNameText()) : Text(reference.Name.ToString()));
                Code.Call(CSharpNames.Reference, arguments.ToArray());
                break;
            case ZenUmlStatementKind.Fragment:
                Fragment(statement);
                break;
            default:
                RawStatement(statement.Node.Text.ToString(), "The builder's calls name who is called: Raw has a call without anybody.");
                break;
        }
    }

    private void Body(ZenUmlStatement statement, string call, string to, string last, params ReadOnlySpan<string?> arguments) {
        bool any = false;
        foreach (ZenUmlStatement _ in statement.Statements)
            any = true;
        if (!any) {
            Code.Call(call, [.. arguments, last]);
            return;
        }
        Code.OpenAs(call, CSharpText.Variable(to) ?? "call", arguments);
        Statements(statement.Statements);
        Code.Close(last);
    }

    private void Statements(SyntaxChildren<ZenUmlStatement> statements) {
        foreach (ZenUmlStatement statement in statements)
            Statement(statement);
    }

    private void Fragment(ZenUmlStatement fragment) {
        foreach (ZenUmlSection section in fragment.Sections) {
            string label = Text(Shown(section.GetLabelText()));
            (string call, string parameter, bool isLabelled) = section.Kind switch {
                ZenUmlSectionKind.If => (CSharpNames.If, "then", true),
                ZenUmlSectionKind.ElseIf => (CSharpNames.ElseIf, "then", true),
                ZenUmlSectionKind.Else => (CSharpNames.Else, "otherwise", false),
                ZenUmlSectionKind.Try => (CSharpNames.Try, "body", false),
                ZenUmlSectionKind.Catch => (CSharpNames.Catch, "failed", true),
                ZenUmlSectionKind.Finally => (CSharpNames.Finally, "last", false),
                ZenUmlSectionKind.While => (CSharpNames.While, "loop", true),
                ZenUmlSectionKind.For or ZenUmlSectionKind.ForEach => (CSharpNames.ForEach, "loop", true),
                ZenUmlSectionKind.Loop => (CSharpNames.Loop, "loop", true),
                ZenUmlSectionKind.Opt => (CSharpNames.Opt, "body", true),
                ZenUmlSectionKind.Par => (CSharpNames.Par, "body", true),
                ZenUmlSectionKind.Critical => (CSharpNames.Critical, "body", true),
                _ => (CSharpNames.Section, "body", true),
            };
            if (section.Kind == ZenUmlSectionKind.For)
                Code.Lost("The word for above a loop, which is foreach in the builder.");
            Code.OpenAs(call, parameter, isLabelled ? [label] : []);
            Statements(section.Statements);
            Code.Close();
        }
    }
}
