using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A box, participant, class, state or entity of a diagram, or a group of them.</summary>
public sealed class DiagramElement {
    internal DiagramElement(in Element element, string source) {
        (Id, Label, Kind, Group, Span, LabelSpan, Actions) = (element.Id, element.Label, element.Kind, element.Group, element.Span, element.LabelSpan, element.Actions);
        Homes = element.Homes ?? [];
        (Form, Forms) = (element.Form, element.Forms ?? []);
        if (element.Values is { } values)
            Values = values.ConvertAll(value => new DiagramValue(value, source));
    }

    /// <summary>
    /// What edits name it by: its id in the source. What Mermaid gives no id has one here: <c>[*]start</c> and <c>[*]end</c> for the
    /// start and the end of a state diagram, with <c>@</c> and the state they are in, and <c>#2</c> and so on for a region after
    /// the first; <c>box@</c> and its place in the source for a box of a sequence diagram, which is good for this source only. In a
    /// type without links (<see cref="DiagramModel.HasLinks"/>) every id is of that form: its kind, <c>@</c> and its place.
    /// </summary>
    public string Id { get; }

    /// <summary>The text shown, decoded, with a line feed for each <c>&lt;br/></c>; the id when the source gives no label.</summary>
    public string Label { get; }

    /// <summary>A <see cref="DiagramKind.Id"/>; <c>group</c> for a group, and <c>start</c> or <c>end</c> for those of a state diagram.</summary>
    public string Kind { get; }

    /// <summary>The id of the group it is in, or null when it is in none.</summary>
    public string? Group { get; }

    /// <summary>Where the source names it first; of a group, a participant that is declared and a start or an end, the whole statement.</summary>
    public SourceSpan Span { get; }

    /// <summary>Where its label is written, without quotes; empty when it has none.</summary>
    public SourceSpan LabelSpan { get; }

    /// <summary>What edits it takes in a type without links (<see cref="DiagramModel.HasLinks"/>); none in the others, where the type says.</summary>
    public DiagramElementActions Actions { get; }

    /// <summary>The kinds of element that <see cref="DiagramEdit.MoveInto"/> can put it in, those with <see cref="DiagramElementActions.AddInside"/>; an empty text is for the diagram itself.</summary>
    public IReadOnlyList<string> Homes { get; }

    /// <summary>
    /// What it is besides its <see cref="Kind"/>, in a type without links (<see cref="DiagramModel.HasLinks"/>): a shape, an icon, a macro, a tag. One of
    /// <see cref="Forms"/>, or what the source says when that is none of them, such as the icon of a pack or two tags; null when there is no other.
    /// </summary>
    public string? Form { get; }

    /// <summary>What <see cref="DiagramEdit.ChangeKind"/> can make of it in a type without links; none for what is the only thing it can be.</summary>
    public IReadOnlyList<DiagramKind> Forms { get; }

    /// <summary>The numbers, dates, durations and tags that its statement has, which <see cref="DiagramEdit.SetValues"/> changes.</summary>
    public IReadOnlyList<DiagramValue> Values { get; } = [];
}
