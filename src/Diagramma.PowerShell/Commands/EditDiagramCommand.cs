using System.Collections;
using System.Globalization;
using Diagramma.Editor;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Takes a DiagramElement for its id.</summary>
internal sealed class ElementIdAttribute : ArgumentTransformationAttribute {
    public override object? Transform(EngineIntrinsics engineIntrinsics, object? inputData) => inputData switch {
        PSObject { BaseObject: DiagramElement element } => element.Id,
        DiagramElement element => element.Id,
        PSObject { BaseObject: object[] list } => Array.ConvertAll(list, item => Transform(engineIntrinsics, item)),
        object[] list => Array.ConvertAll(list, item => Transform(engineIntrinsics, item)),
        _ => inputData,
    };
}

/// <summary>Takes a DiagramLink for its index.</summary>
internal sealed class LinkIndexAttribute : ArgumentTransformationAttribute {
    public override object? Transform(EngineIntrinsics engineIntrinsics, object? inputData) => inputData switch {
        PSObject { BaseObject: DiagramLink link } => link.Index,
        DiagramLink link => link.Index,
        PSObject { BaseObject: object[] list } => Array.ConvertAll(list, item => Transform(engineIntrinsics, item)),
        object[] list => Array.ConvertAll(list, item => Transform(engineIntrinsics, item)),
        _ => inputData,
    };
}

/// <summary>Where an element goes among those beside it.</summary>
public enum DiagramMove {
    /// <summary>Before the one before it.</summary>
    Up,
    /// <summary>Behind the next one.</summary>
    Down,
}

/// <summary>Outputs a changed copy of a diagram; the diagram that comes in, and the file it is from, stay as they are.</summary>
[Cmdlet(VerbsData.Edit, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/edit-diagram/", DefaultParameterSetName = DiagramSet)]
[OutputType(typeof(Diagram))]
public sealed class EditDiagramCommand : DiagramCommand {
    private const string DiagramSet = "Diagram", AddSet = "Add", ElementSet = "Element", ConnectSet = "Connect", LinkSet = "Link", RemoveElementSet = "RemoveElement", RemoveLinkSet = "RemoveLink";
    private const string GroupKind = "group";
    private readonly DiagramEditor _editor = new();

    /// <summary>A diagram, Mermaid text or a builder.</summary>
    [Parameter(Mandatory = true, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>Where the diagram flows.</summary>
    [Parameter(ParameterSetName = DiagramSet)]
    public DiagramDirection Direction { get; set; }

    /// <summary>The theme that the diagram's own text names.</summary>
    [Parameter(ParameterSetName = DiagramSet)]
    public MermaidTheme Theme { get; set; }

    /// <summary>Settings of the diagram's own configuration; a value of $null takes one out.</summary>
    [Parameter(ParameterSetName = DiagramSet)]
    [ValidateNotNull]
    public IDictionary? Config { get; set; }

    /// <summary>Adds an element with this label, or a group with <c>-Kind group</c>.</summary>
    [Parameter(Mandatory = true, ParameterSetName = AddSet)]
    [ValidateNotNullOrEmpty]
    public string Add { get; set; } = "";

    /// <summary>The element to add the new one behind, in a type without links such as a pie chart or a timeline.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [ElementId]
    [ValidateNotNullOrEmpty]
    public string? Behind { get; set; }

    /// <summary>The new element's name in the Mermaid text; without it, one is made of the label.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [ValidateNotNullOrEmpty]
    public string? Id { get; set; }

    /// <summary>The elements or groups to change, by their id or their label.</summary>
    [Parameter(Mandatory = true, ParameterSetName = ElementSet)]
    [Parameter(Mandatory = true, ParameterSetName = RemoveElementSet)]
    [ElementId]
    [ValidateNotNullOrEmpty]
    public string[] Element { get; set; } = [];

    /// <summary>Changes places with the element before or behind it, in a type without links.</summary>
    [Parameter(ParameterSetName = ElementSet)]
    public DiagramMove Move { get; set; }

    /// <summary>The numbers, dates and durations to change, by the names that Get-DiagramElement shows in Values.</summary>
    [Parameter(ParameterSetName = ElementSet)]
    [ValidateNotNullOrEmpty]
    public IDictionary? Value { get; set; }

    /// <summary>The element that a new link starts at.</summary>
    [Parameter(Mandatory = true, ParameterSetName = ConnectSet)]
    [ElementId]
    [ValidateNotNullOrEmpty]
    public string Connect { get; set; } = "";

    /// <summary>The element that a new link ends at.</summary>
    [Parameter(Mandatory = true, ParameterSetName = ConnectSet)]
    [ElementId]
    [ValidateNotNullOrEmpty]
    public string To { get; set; } = "";

    /// <summary>The links to change, by their index or as Get-DiagramElement gives them.</summary>
    [Parameter(Mandatory = true, ParameterSetName = LinkSet)]
    [Parameter(Mandatory = true, ParameterSetName = RemoveLinkSet)]
    [LinkIndex]
    [ValidateRange(0, int.MaxValue)]
    public int[] Link { get; set; } = [];

    /// <summary>The new text.</summary>
    [Parameter(ParameterSetName = ElementSet)]
    [Parameter(ParameterSetName = ConnectSet)]
    [Parameter(ParameterSetName = LinkSet)]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? Label { get; set; }

    /// <summary>The kind: a shape or an arrow, as the diagram's model names it.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ElementSet)]
    [Parameter(ParameterSetName = ConnectSet)]
    [Parameter(ParameterSetName = LinkSet)]
    [ValidateNotNullOrEmpty]
    public string? Kind { get; set; }

    /// <summary>The group to put it in; one that is not there is made, and an empty text takes it out.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ElementSet)]
    [ElementId]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? Group { get; set; }

    /// <summary>In a sequence diagram, the message to write it behind; -1 is before the first.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ConnectSet)]
    [LinkIndex]
    [ValidateRange(-1, int.MaxValue)]
    public int After { get; set; }

    /// <summary>The colour inside.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ElementSet)]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? Fill { get; set; }

    /// <summary>The colour of the outline.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ElementSet)]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? Stroke { get; set; }

    /// <summary>The colour of the text.</summary>
    [Parameter(ParameterSetName = AddSet)]
    [Parameter(ParameterSetName = ElementSet)]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? TextColor { get; set; }

    /// <summary>Turns the links round.</summary>
    [Parameter(ParameterSetName = LinkSet)]
    public SwitchParameter Reverse { get; set; }

    /// <summary>Takes the elements or links out of the copy.</summary>
    [Parameter(Mandatory = true, ParameterSetName = RemoveElementSet)]
    [Parameter(Mandatory = true, ParameterSetName = RemoveLinkSet)]
    public SwitchParameter Remove { get; set; }

    private bool HasColors => Fill is not null || Stroke is not null || TextColor is not null;

    private int? BehindLink => Has(nameof(After)) ? After : null;

    private bool Has(string name) => MyInvocation.BoundParameters.ContainsKey(name);

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => {
        bool hasEdit = ParameterSetName switch {
            DiagramSet => Has(nameof(Direction)) || Has(nameof(Theme)) || Config is { Count: > 0 },
            ElementSet => Label is not null || Kind is not null || Group is not null || HasColors || Value is not null || Has(nameof(Move)),
            LinkSet => Label is not null || Kind is not null || Reverse,
            RemoveElementSet or RemoveLinkSet => Remove,
            _ => true,
        };
        if (!hasEdit)
            throw new SettingException("NoEdit", "Say what to change, for example -Direction, -Add, or -Element with -Label.");
        // Where the others are depends on what was moved before.
        if (Has(nameof(Move)) && Element.Length > 1)
            throw new SettingException("OneAtATime", "-Move takes one element at a time.");
        if (Behind is not null && (Id is not null || Kind is not null || Group is not null || Has(nameof(After)) || HasColors))
            throw new SettingException("BehindAlone", "-Behind makes an element like the one before it: it goes with -Add alone.");
    });

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Read(InputObject) is not { } diagram)
            return;
        Try(diagram, () => WriteObject(diagram.With(Change(diagram.Source))));
    }

    private protected override void Release() => _editor.Dispose();

    private string Change(string source) {
        switch (ParameterSetName) {
            case AddSet:
                return Behind is null ? AddTo(source) : Apply(source, DiagramEdit.AddAfter(Known(source, Behind), Add));
            case ElementSet:
                foreach (string id in Known(source, Element))
                    source = ChangeElement(source, id);
                return source;
            case ConnectSet:
                return Apply(source, DiagramEdit.Connect(Known(source, Connect), Known(source, To), KindOf(source, isLink: true), Label, BehindLink));
            case LinkSet:
                foreach (int index in Link)
                    source = ChangeLink(source, index);
                return source;
            case RemoveElementSet:
                foreach (string id in Known(source, Element))
                    source = Apply(source, DiagramEdit.Delete(id));
                return source;
            case RemoveLinkSet:
                // From the last one, so that the others keep their index.
                foreach (int index in Link.Distinct().OrderDescending()) {
                    KnownLink(source, index);
                    source = Apply(source, DiagramEdit.DeleteLink(index));
                }
                return source;
            default:
                if (Has(nameof(Direction)))
                    source = Apply(source, DiagramEdit.SetDirection(Direction));
                if (Has(nameof(Theme)))
                    source = Apply(source, DiagramEdit.SetSettingUnchecked("theme", ThemeArgument.MermaidName(Theme)));
                return Config is null ? source : Configure(source, Config, "");
        }
    }

    private string AddTo(string source) {
        HashSet<string> before = [.. Ids(source)];
        string? group = null;
        if (Group is { Length: > 0 }) {
            group = GroupId(source, Group);
            if (group is null) {
                source = Apply(source, DiagramEdit.Add(Group, GroupKind, IsPlain(Group) ? Group : null));
                group = Ids(source).First(before.Add);
            }
        }
        string added = Apply(source, DiagramEdit.Add(Add, KindOf(source, isLink: false), Id, group, after: BehindLink));
        if (!HasColors)
            return added;
        string id = Id ?? Ids(added).First(id => !before.Contains(id));
        return Apply(added, DiagramEdit.SetColors(id, Fill, Stroke, TextColor));
    }

    /// <summary>A group is found by its id, and else by its label, since one that is made here can get another id.</summary>
    private string? GroupId(string source, string name) {
        IReadOnlyList<DiagramElement> groups = _editor.Read(source).Groups;
        return (groups.FirstOrDefault(group => group.Id == name) ?? groups.FirstOrDefault(group => group.Label == name))?.Id;
    }

    private static bool IsPlain(string id) => id.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_');

    private IEnumerable<string> Ids(string source) {
        DiagramModel model = _editor.Read(source);
        return model.Elements.Concat(model.Groups).Select(element => element.Id);
    }

    private string ChangeElement(string source, string id) {
        if (Label is not null)
            source = Apply(source, DiagramEdit.Rename(id, Label));
        if (Kind is not null)
            source = Apply(source, DiagramEdit.ChangeKind(id, KindOf(source, isLink: false)!));
        // In a type without links an element goes into another one, which is its group there.
        bool isInside = Group is not null && _editor.Read(source).FindElement(id) is { } element && (element.Actions & DiagramElementActions.MoveInto) != 0;
        if (isInside && (Element.Length > 1 || Has(nameof(Move))))
            throw new SettingException("OneAtATime", "In this type of diagram, -Group takes one element at a time and does not go with -Move.");
        if (Group is not null && !isInside) {
            source = Apply(source, Group.Length == 0 ? DiagramEdit.MoveToGroup(id, null)
                : GroupId(source, Group) is { } known ? DiagramEdit.MoveToGroup(id, known) : DiagramEdit.MoveToGroup(id, Group, Group));
        }

        if (HasColors)
            source = Apply(source, DiagramEdit.SetColors(id, Fill, Stroke, TextColor));
        if (Value is not null)
            source = Apply(source, DiagramEdit.SetValues(id, Values(source, id, Value)));
        if (isInside)
            source = Apply(source, DiagramEdit.MoveInto(id, Group!.Length == 0 ? null : Known(source, Group)));
        // The last one: an element without a name of its own can have another id behind it.
        return !Has(nameof(Move)) ? source : Apply(source, Move == DiagramMove.Up ? DiagramEdit.MoveUp(id) : DiagramEdit.MoveDown(id));
    }

    /// <summary>The values as the source writes them, with their names as the element has them.</summary>
    private Dictionary<string, string> Values(string source, string id, IDictionary table) {
        string[] names = [.. _editor.Read(source).FindElement(id)?.Values.Select(static value => value.Name) ?? []];
        if (names.Length == 0)
            throw new SettingException("NoValues", $"The element '{Names.Clean(id)}' has no values to change.");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in table) {
            string asked = LanguagePrimitives.ConvertTo<string>(entry.Key);
            string name = Array.Find(names, known => known.Equals(asked, StringComparison.OrdinalIgnoreCase))
                ?? throw new SettingException("UnknownValueKey", Names.Unknown("-Value", asked, names), entry.Key);
            values[name] = (entry.Value is null ? null : Records.Unwrap(entry.Value)) switch {
                DateTime { TimeOfDay.Ticks: 0 } day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DateTime time => time.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                TimeSpan span => string.Create(CultureInfo.InvariantCulture, $"{(long)span.TotalSeconds}s"),
                var other => Records.Text(other) ?? "",
            };
        }
        return values;
    }

    private string ChangeLink(string source, int index) {
        KnownLink(source, index);
        if (Label is not null)
            source = Apply(source, DiagramEdit.RenameLink(index, Label));
        if (Kind is not null)
            source = Apply(source, DiagramEdit.ChangeLinkKind(index, KindOf(source, isLink: true)!));
        return Reverse ? Apply(source, DiagramEdit.ReverseLink(index)) : source;
    }

    private string Configure(string source, IDictionary table, string prefix) {
        foreach (DictionaryEntry entry in table) {
            string key = prefix + entry.Key;
            object? value = entry.Value is null ? null : Records.Unwrap(entry.Value);
            source = value is IDictionary inner ? Configure(source, inner, key + ".")
                : Apply(source, DiagramEdit.SetSettingUnchecked(key, value is IEnumerable list and not string ? $"[{string.Join(", ", list.Cast<object?>().Select(Records.Text))}]" : Records.Text(value)));
        }
        return source;
    }

    private string Apply(string source, DiagramEdit edit) {
        EditResult result = _editor.Apply(source, edit);
        return result.IsApplied ? result.Source : throw new SettingException("NotEdited", result.Error);
    }

    private string Known(string source, string name) => Known(source, [name])[0];

    /// <summary>The ids of these elements, from the last one in the text: an element without a name of its own has its place as its id, which a change before it moves.</summary>
    private string[] Known(string source, string[] names) {
        DiagramModel model = _editor.Read(source);
        return !model.IsEditable ? names : [.. names.Select(name => Find(model, name)).DistinctBy(static element => element.Id).OrderByDescending(static element => element.Span.Start).Select(static element => element.Id)];
    }

    /// <summary>An element by its id, and else the only one with this label.</summary>
    private static DiagramElement Find(DiagramModel model, string id) {
        if (model.FindElement(id) is { } known)
            return known;
        IEnumerable<DiagramElement> all = model.Elements.Concat(model.Groups);
        DiagramElement[] labelled = [.. all.Where(element => element.Label == id).Take(2)];
        return labelled.Length == 1 ? labelled[0]
            : labelled.Length == 2 ? throw new SettingException("ElementNotFound", $"There are several elements with the text '{Names.Clean(id)}'. Give the id of one: Get-DiagramElement lists them.")
            : throw new SettingException("ElementNotFound", $"There is no element '{Names.Clean(id)}'.{(Names.Nearest(id, [.. all.Select(static element => element.Id), .. all.Select(static element => element.Label)]) is { } near ? $" Did you mean '{Names.Clean(near)}'?" : "")} Get-DiagramElement lists them.");
    }

    private void KnownLink(string source, int index) {
        DiagramModel model = _editor.Read(source);
        if (model.IsEditable && index >= model.Links.Count)
            throw new SettingException("LinkNotFound", $"There is no link {index}: the diagram has {model.Links.Count}, and the first is 0. Get-DiagramElement -Link lists them.");
    }

    /// <summary>The kind as the model names it; it is found without its case, and by the name that people read.</summary>
    private string? KindOf(string source, bool isLink) {
        if (Kind is null || (!isLink && Kind.Equals(GroupKind, StringComparison.OrdinalIgnoreCase)))
            return Kind is null ? null : GroupKind;
        DiagramModel model = _editor.Read(source);
        IReadOnlyList<DiagramKind> kinds = isLink ? model.LinkKinds : model.ElementKinds;
        if (kinds.Count == 0)
            return Kind;
        DiagramKind? found = kinds.FirstOrDefault(kind => kind.Id == Kind) ?? kinds.FirstOrDefault(kind => kind.Id.Equals(Kind, StringComparison.OrdinalIgnoreCase))
            ?? kinds.FirstOrDefault(kind => kind.Name.Equals(Kind, StringComparison.OrdinalIgnoreCase));
        return found?.Id ?? throw new SettingException("UnknownKind", Names.Unknown($"-Kind for {(isLink ? "a link" : "an element")} of a diagram of the type {model.Type}", Kind, [.. kinds.Select(kind => kind.Id)]));
    }
}
