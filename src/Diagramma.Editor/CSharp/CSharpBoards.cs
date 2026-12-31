using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Journey;
using Diagramma.Mermaid.Diagrams.Kanban;
using Diagramma.Mermaid.Diagrams.Timeline;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A timeline or a journey as C#: what stands in its sections.</summary>
internal abstract class CSharpSections(SourceModel model, CSharpCode code, SyntaxKind section, SyntaxKind item) : CSharpDiagram(model, code) {
    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        var sections = new HashSet<string>(StringComparer.Ordinal);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == section) {
                string name = SectionName(node);
                if (!sections.Add(name))
                    Code.Note($"There are two sections {name}: the builder draws them as one.");
                Comments(node.Span.Start);
                Code.Open(CSharpNames.Section, "section", Text(name));
                foreach (SyntaxNode child in node.Children())
                    WriteItem(child);
                Code.Close();
            }
            else if (node.Kind == item) {
                WriteItem(node);
            }
            else {
                TryShared(node);
            }
        }
    }

    /// <summary>A text with its quotes, which these types draw.</summary>
    protected ReadOnlySpan<char> InQuotes(SourceSpan text, TextForm form) =>
        Model.Document.Source.AsSpan(form == TextForm.Plain ? text.Start : text.Start - 1, form == TextForm.Plain ? text.Length : text.Length + 2);

    /// <summary>A text as an argument: only a markdown string stands without its quotes.</summary>
    protected string Written(SourceSpan text, TextForm form) => InQuotes(text, form) is ['"', '`', .. var markdown, '`', '"'] ? Label(markdown, TextForm.Markdown) : Text(Decode(InQuotes(text, form)));

    protected abstract string SectionName(SyntaxNode node);

    protected abstract void Item(SyntaxNode node);

    private void WriteItem(SyntaxNode node) {
        if (node.Kind != item)
            return;
        Comments(node.Span.Start);
        Item(node);
    }
}

/// <summary>A timeline as C#.</summary>
internal sealed class CSharpTimeline(SourceModel model, CSharpCode code) : CSharpSections(model, code, SyntaxKind.TimelineSection, SyntaxKind.TimelinePeriod) {
    protected override string Factory =>
        $"{CSharpNames.Timeline}({(Model.Diagram.As<TimelineDiagram>().Direction == DiagramDirection.TopToBottom ? Of(DiagramDirection.TopToBottom) : "")})";

    protected override string SectionName(SyntaxNode node) => Decode(InQuotes(node.As<TimelineSection>().NameSpan, node.As<TimelineSection>().NameForm));

    protected override void Item(SyntaxNode node) {
        TimelinePeriod period = node.As<TimelinePeriod>();
        var arguments = new List<string?> { Written(period.TextSpan, period.TextForm) };
        foreach (TimelineEvent happened in period.Events)
            arguments.Add(Written(happened.TextSpan, happened.TextForm));
        Code.Call(CSharpNames.Period, arguments.ToArray());
    }
}

/// <summary>A user journey as C#.</summary>
internal sealed class CSharpJourney(SourceModel model, CSharpCode code) : CSharpSections(model, code, SyntaxKind.JourneySection, SyntaxKind.JourneyTask) {
    protected override string Factory => $"{CSharpNames.Journey}()";

    protected override string SectionName(SyntaxNode node) => Decode(node.As<JourneySection>().Name);

    protected override void Item(SyntaxNode node) {
        JourneyTask task = node.As<JourneyTask>();
        double score = task.Score;
        if (score is not (>= 0 and <= 5)) {
            Code.Note("The builder takes a score from 0 to 5: the program has the nearest one.");
            score = double.IsNaN(score) ? 0 : Math.Clamp(score, 0, 5);
        }
        var arguments = new List<string?> { Written(task.NameSpan, TextForm.Plain), CSharpText.Number(score) };
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.JourneyActor)
                arguments.Add(Text(Decode(child.As<JourneyActor>().Name)));
        }
        Code.Call(CSharpNames.Task, arguments.ToArray());
    }
}

/// <summary>A Kanban board as C#: its columns with their cards.</summary>
internal sealed class CSharpKanban(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Kanban}()";

    protected override (string Before, string After) IdBetween => ("", "[\"");

    protected override string Declare(List<string> names, Func<int, string> label) {
        KanbanBuilder builder = MermaidDiagram.Kanban();
        for (int i = 0; i < names.Count; i++)
            builder.InColumn(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind != SyntaxKind.KanbanColumn) {
                TryShared(node);
                continue;
            }
            KanbanColumn column = node.As<KanbanColumn>();
            Comments(node.Span.Start);
            (string name, string shown) = Names(node, column.Id, column.Label, column.HasBrackets, isColumn: true);
            Code.Open(CSharpNames.Column, "column", Text(name), shown);
            foreach (KanbanCard card in column.Cards) {
                Comments(card.Node.Span.Start);
                Card(card);
            }
            Code.Close();
        }
    }

    private void Card(KanbanCard card) {
        (string name, string shown) = Names(card.Node, card.Id, card.Label, card.HasBrackets, isColumn: false);
        string assigned = "", ticket = "", priority = "";
        foreach (KanbanMetadata detail in card.Node.Children<KanbanMetadata>()) {
            string value = Decode(detail.Value);
            switch (detail.Kind) {
                case KanbanMetadataKind.Assigned:
                    assigned = Named(CSharpNames.AssignedArgument, Text(value))!;
                    break;
                case KanbanMetadataKind.Ticket:
                    ticket = Named(CSharpNames.TicketArgument, Text(value))!;
                    break;
                case KanbanMetadataKind.Priority when Enum.TryParse(value.Replace(" ", "", StringComparison.Ordinal), out KanbanPriority known) && char.IsAsciiLetter(value[0]):
                    priority = Named(CSharpNames.PriorityArgument, Of(known))!;
                    break;
                case KanbanMetadataKind.Label:
                    break;
                default:
                    Code.Lost($"{detail.Key}: {value}, which the builder has no argument for.");
                    break;
            }
        }
        if (shown.Length + assigned.Length + ticket.Length + priority.Length == 0)
            Code.Plain(CSharpNames.Card, CSharpNames.Cards, name);
        else
            Code.Call(CSharpNames.Card, Text(name), shown, assigned, ticket, priority);
    }

    /// <summary>The name of a column or card, and what it shows if that is something else.</summary>
    private (string Name, string Shown) Names(SyntaxNode node, ReadOnlySpan<char> id, ReadOnlySpan<char> label, bool hasBrackets, bool isColumn) {
        TextForm form = TextForm.Plain;
        if (label is ['"', '`', .. var markdown, '`', '"']) {
            label = markdown;
            form = TextForm.Markdown;
        }
        else if (label is ['"', .. var quoted, '"']) {
            label = quoted;
        }

        foreach (KanbanMetadata detail in node.Children<KanbanMetadata>()) {
            if (detail.Kind == KanbanMetadataKind.Label)
                label = detail.Value;
        }
        string shown = Label(label, form, readsMarkdown: true), text = Decode(label), first = id.IsEmpty ? text : id.ToString(), name = first;
        for (int i = 2; IsKnown(name) && !isColumn; i++) // a card without an id has only its text, which others can have too
            name = string.Create(CultureInfo.InvariantCulture, $"{first} {i}");
        AddName(name);
        return (name, shown == Text(name) ? "" : shown);
    }
}
