using Diagramma.Mermaid;

namespace Diagramma.Editor;

/// <summary>
/// One change of a source, for <see cref="DiagramEditor.Apply"/>. Labels are taken literally: characters that Mermaid would read as
/// syntax are written so that they show, and a line feed becomes a <c>&lt;br/></c>.
/// </summary>
public sealed class DiagramEdit {
    private DiagramEdit(EditRequest request) {
        Request = request;
    }

    internal EditRequest Request { get; }

    /// <summary>Adds an element, or a group.</summary>
    /// <param name="label">Its text; without one it shows its id.</param>
    /// <param name="kind">One of <see cref="DiagramModel.ElementKinds"/>, or <c>group</c>; null for the type's usual one.</param>
    /// <param name="id">A new id of ASCII letters, digits and <c>_</c>; null makes one from the label.</param>
    /// <param name="group">The id of the group to put it in. In a type without <see cref="DiagramModel.HasLinks"/>: any element, to put it in that, or behind it when it takes none.</param>
    /// <param name="from">The id of an element to link it from.</param>
    /// <param name="after">In a sequence diagram: the index of the message to write that link behind, or -1 for before the first.</param>
    public static DiagramEdit Add(string? label = null, string? kind = null, string? id = null, string? group = null, string? from = null, int? after = null) =>
        new(new("add") { Label = label, Kind = kind, Id = id, Group = group, From = from, After = after });

    /// <summary>Links two elements. In a state diagram either can be a start or an end that is not there yet.</summary>
    /// <param name="from">The id it starts at.</param>
    /// <param name="to">The id it ends at.</param>
    /// <param name="kind">One of <see cref="DiagramModel.LinkKinds"/>; null for the type's usual one.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="after">In a sequence diagram: the index of the message to write it behind, or -1 for before the first; null for the end.</param>
    /// <param name="sides">In an architecture: the side it leaves and the side it enters, each <c>L</c>, <c>R</c>, <c>T</c> or <c>B</c>; null for <c>RL</c>.</param>
    public static DiagramEdit Connect(string from, string to, string? kind = null, string? label = null, int? after = null, string? sides = null) {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return new(new("connect") { From = from, To = to, Kind = kind, Label = label, After = after, Sides = sides });
    }

    /// <summary>
    /// Changes the label of an element or a group; its id stays. In a type without links (<see cref="DiagramModel.HasLinks"/>) a name that is
    /// the text itself changes wherever it is used, and a place that takes only a name gets one: <c>_</c> for each space of a railroad rule.
    /// </summary>
    /// <param name="id">The element or group.</param>
    /// <param name="label">The new text.</param>
    public static DiagramEdit Rename(string id, string label) {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(label);
        return new(new("rename") { Id = id, Label = label });
    }

    /// <summary>
    /// Gives an element another id wherever the source names it; what it shows stays, unless that is the id itself. Refused for an id that another element has, and
    /// when Mermaid would read another diagram.
    /// </summary>
    /// <param name="position">A place in the source at one of its uses (<see cref="DiagramEditor.FindId"/>).</param>
    /// <param name="id">The new id.</param>
    public static DiagramEdit RenameId(int position, string id) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("renameId") { Index = position, Id = id });
    }

    /// <summary>Changes the shape or kind of an element.</summary>
    /// <param name="id">The element.</param>
    /// <param name="kind">One of <see cref="DiagramModel.ElementKinds"/>, or in a type without links (<see cref="DiagramModel.HasLinks"/>) one of its <see cref="DiagramElement.Forms"/>.</param>
    public static DiagramEdit ChangeKind(string id, string kind) {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(kind);
        return new(new("kind") { Id = id, Kind = kind });
    }

    /// <summary>Moves an element into a group, or out of every group.</summary>
    /// <param name="id">The element.</param>
    /// <param name="group">The group; null or empty for none.</param>
    /// <param name="newGroupLabel">When it is not null and there is no such group, one with this label is made first.</param>
    public static DiagramEdit MoveToGroup(string id, string? group, string? newGroupLabel = null) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("group") { Id = id, Group = group, Label = newGroupLabel });
    }

    /// <summary>Colours an element with a <c>style</c> statement. A colour is <c>#rrggbb</c> or a name; null keeps the one there is, and an empty text takes it out.</summary>
    /// <param name="id">The element.</param>
    /// <param name="fill">The colour inside.</param>
    /// <param name="stroke">The colour of the outline.</param>
    /// <param name="text">The colour of the label.</param>
    public static DiagramEdit SetColors(string id, string? fill = null, string? stroke = null, string? text = null) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("color") { Id = id, Fill = fill, Stroke = stroke, Color = text });
    }

    /// <summary>Deletes an element with its links, or a group. What is in a group stays, but the starts and ends of a state go with it. In a type
    /// without links (<see cref="DiagramModel.HasLinks"/>) what is in it goes too, as do the lines that name it.</summary>
    /// <param name="id">The element or group.</param>
    public static DiagramEdit Delete(string id) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("delete") { Id = id });
    }

    /// <summary>Writes a new statement of the same kind behind an element, or in it when it is the root of a tree. For a type without links (<see cref="DiagramModel.HasLinks"/>).</summary>
    /// <param name="id">The element, whose <see cref="DiagramElement.Actions"/> has <see cref="DiagramElementActions.AddAfter"/>.</param>
    /// <param name="label">Its text. A value it needs is that of the element before it, or one in the middle.</param>
    public static DiagramEdit AddAfter(string id, string label) {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(label);
        return new(new("addAfter") { Id = id, Label = label });
    }

    /// <summary>Changes places with the one before it, with what is in it and the comments right above it. For a type without links.</summary>
    /// <param name="id">The element, whose <see cref="DiagramElement.Actions"/> has <see cref="DiagramElementActions.MoveUp"/>.</param>
    public static DiagramEdit MoveUp(string id) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("moveUp") { Id = id });
    }

    /// <summary>Changes places with the one behind it, with what is in it and the comments right above it. For a type without links.</summary>
    /// <param name="id">The element, whose <see cref="DiagramElement.Actions"/> has <see cref="DiagramElementActions.MoveDown"/>.</param>
    public static DiagramEdit MoveDown(string id) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("moveDown") { Id = id });
    }

    /// <summary>Puts it in another element, with what is in it and the comments right above it, or elsewhere in the one that it is in. For a type without links.</summary>
    /// <param name="id">The element, whose <see cref="DiagramElement.Actions"/> has <see cref="DiagramElementActions.MoveInto"/>.</param>
    /// <param name="parent">The element to put it in, whose kind is one of the <see cref="DiagramElement.Homes"/>; null for the diagram itself.</param>
    /// <param name="before">The one in there that it goes before; null for the last place.</param>
    public static DiagramEdit MoveInto(string id, string? parent, string? before = null) {
        ArgumentNullException.ThrowIfNull(id);
        return new(new("moveInto") { Id = id, Group = parent, Before = before });
    }

    /// <summary>Gives some of the values of an element, and leaves the others as they are written.</summary>
    /// <param name="id">The element.</param>
    /// <param name="values">
    /// By <see cref="DiagramValue.Name"/>, as the source writes them. A date can also be ISO 8601 (<c>2026-01-31</c>, <c>2026-01-31T08:30</c>) whatever
    /// the form of the chart is, and a duration a number of seconds (<c>86400s</c>), which is written in the unit that it had.
    /// </param>
    public static DiagramEdit SetValues(string id, IReadOnlyDictionary<string, string> values) {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(values);
        return new(new("values") { Id = id, Values = values });
    }

    /// <summary>Changes the text on a link.</summary>
    /// <param name="index">A <see cref="DiagramLink.Index"/>.</param>
    /// <param name="label">The new text; empty for none.</param>
    public static DiagramEdit RenameLink(int index, string label) {
        ArgumentNullException.ThrowIfNull(label);
        return new(new("linkLabel") { Index = index, Label = label });
    }

    /// <summary>Changes the line and the ends of a link.</summary>
    /// <param name="index">A <see cref="DiagramLink.Index"/>.</param>
    /// <param name="kind">One of <see cref="DiagramModel.LinkKinds"/>.</param>
    public static DiagramEdit ChangeLinkKind(int index, string kind) {
        ArgumentNullException.ThrowIfNull(kind);
        return new(new("linkKind") { Index = index, Kind = kind });
    }

    /// <summary>Turns a link round.</summary>
    /// <param name="index">A <see cref="DiagramLink.Index"/>.</param>
    public static DiagramEdit ReverseLink(int index) => new(new("reverse") { Index = index });

    /// <summary>Deletes a link; its two elements stay.</summary>
    /// <param name="index">A <see cref="DiagramLink.Index"/>.</param>
    public static DiagramEdit DeleteLink(int index) => new(new("deleteLink") { Index = index });

    /// <summary>Changes where the diagram flows.</summary>
    /// <param name="direction">The direction.</param>
    public static DiagramEdit SetDirection(DiagramDirection direction) => Enum.IsDefined(direction)
        ? new(new("direction") { Direction = SourceModel.Name(direction) }) : throw new ArgumentOutOfRangeException(nameof(direction));

    /// <summary>Changes a setting in the directive that has it, or else in the front matter, whatever the name and the value are. It works for every type of diagram.</summary>
    /// <remarks><see cref="SetSetting"/> refuses a value that the setting does not take.</remarks>
    /// <param name="key">A key of <c>config:</c>, with dots for a nested one (<c>flowchart.curve</c>), or <c>title</c> or <c>displayMode</c>.</param>
    /// <param name="value">The value, on one line; null or empty takes the setting out.</param>
    public static DiagramEdit SetSettingUnchecked(string key, string? value) {
        ArgumentNullException.ThrowIfNull(key);
        return new(new("config") { Key = key, Value = value });
    }

    /// <summary>Changes one of the settings of <see cref="DiagramEditor.GetSettings"/>, as <see cref="SetSettingUnchecked"/> does, but only to a value that it takes.</summary>
    /// <param name="key">The setting's key.</param>
    /// <param name="value">The value; null or empty takes the setting out, so that it has its default again.</param>
    public static DiagramEdit SetSetting(string key, string? value) {
        ArgumentNullException.ThrowIfNull(key);
        return new(new("setting") { Key = key, Value = value });
    }

    /// <summary>
    /// Adds the settings that the diagram does not have itself; its own stay, as a site or a tool gives them to every diagram. They go into the front matter,
    /// whose <c>config:</c> is then one line. It works for every type of diagram.
    /// </summary>
    /// <param name="json">Mermaid's configuration as a JSON object, such as the file that Mermaid's own command line takes.</param>
    public static DiagramEdit MergeSettings(string json) {
        ArgumentNullException.ThrowIfNull(json);
        return new(new("configs") { Value = json });
    }
}
