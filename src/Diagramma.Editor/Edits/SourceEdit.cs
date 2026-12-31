using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>Why an edit cannot be made, in words for the reader.</summary>
internal sealed class EditException(string message) : Exception(message);

/// <summary>What the page asks for; what an edit does not need is null.</summary>
internal sealed record EditRequest(string Op) {
    public string? Id { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public string? Label { get; init; }
    public string? Kind { get; init; }
    public string? Group { get; init; }
    public string? Before { get; init; }
    public string? Fill { get; init; }
    public string? Stroke { get; init; }
    public string? Color { get; init; }
    public string? Direction { get; init; }
    public string? Key { get; init; }
    public string? Value { get; init; }
    public string? Sides { get; init; }
    public IReadOnlyDictionary<string, string>? Values { get; init; }
    public int Index { get; init; } = -1;
    /// <summary>In a sequence diagram: the message to write behind, or -1 for before the first.</summary>
    public int? After { get; init; }
}

/// <summary>
/// One change of the elements and links of a diagram. A class for each type knows where they are written.
/// </summary>
internal abstract class SourceEdit : TextChange {
    protected SourceEdit(SourceModel model) : base(model.Document.Source) {
        Model = model;
    }

    protected SourceModel Model { get; }

    public static SourceEdit For(SourceModel model) => model.Type switch {
        "flowchart" or "swimlane" => new FlowchartEdit(model),
        "sequence" => new SequenceEdit(model),
        "class" or "state" or "er" => new StatementEdit(model),
        _ => throw new EditException("This type of diagram is changed in its text."),
    };

    protected int? After { get; private set; }

    /// <summary>What a new element is linked from.</summary>
    protected string? Beside => _beside;
    private string? _beside;

    public void Run(EditRequest request) {
        After = request.After;
        switch (request.Op) {
            case "add": {
                string id = FreshId(request);
                _beside = request is { From: { Length: > 0 } from, Group: null or "" } ? End(from) : null;
                Add(id, request.Label, request.Kind, Group(request.Group));
                _beside = null;
                if (!string.IsNullOrEmpty(request.From)) {
                    (int Change, int Offset, int Length)? added = Selection;
                    Connect(End(request.From), id, null, null);
                    Selection = added;
                }
                break;
            }
            case "connect":
                Connect(End(request.From), End(request.To), request.Kind, request.Label);
                break;
            case "rename":
                Rename(Find(request.Id), request.Label ?? "");
                break;
            case "kind":
                Change(Find(request.Id), request.Kind ?? "");
                break;
            case "linkLabel":
                Label(FindLink(request), request.Label ?? "");
                break;
            case "linkKind":
                Change(FindLink(request), KnownLink(request.Kind));
                break;
            case "reverse":
                Reverse(FindLink(request));
                break;
            case "group":
                Move(Find(request.Id), Group(request.Group));
                break;
            case "color":
                Paint(Find(request.Id), request);
                break;
            case "delete":
                Delete(Find(request.Id));
                break;
            case "deleteLink":
                Delete(FindLink(request));
                break;
            case "direction":
                Turn(request.Direction is "TB" or "TD" or "LR" or "RL" or "BT" ? request.Direction : throw new EditException("There is no such direction."));
                break;
            default:
                throw new EditException("There is no such edit.");
        }
    }

    protected abstract void Add(string id, string? label, string? kind, Element? group);
    protected abstract void Connect(string from, string to, string? kind, string? label);
    protected abstract void Rename(Element element, string label);
    protected abstract void Change(Element element, string kind);
    protected abstract void Label(Link link, string label);
    protected abstract void Reverse(Link link);
    protected abstract void Move(Element element, Element? group);
    protected abstract void Delete(Element element);
    protected abstract void Delete(Link link);
    protected abstract void Turn(string direction);

    protected virtual void Change(Link link, string kind) => Replace(link.OperatorSpan, kind);

    /// <summary>Writes a statement at the end of the diagram or of a group; its lines after the first move from <paramref name="from"/> to where it goes.</summary>
    protected void InsertLine(string line, Element? group, string from = "") {
        if (group is not { } around) {
            // What blank lines the source ends with stay at its end.
            int end = Source.AsSpan().TrimEnd().Length;
            string indent = Model.Links.Count + Model.Elements.Count > 0 && FirstChild(Model.Diagram) is { IsDefault: false } child ? IndentAt(child.Span.Start) : "    ";
            Insert(end, Eol + indent + Indented(line, from, indent));
            return;
        }
        SourceSpan span = Body(around);
        int closer = Source[span.End - 1] == '}' ? span.End - 1 : span.End - 3;
        int start = LineStart(closer);
        string outer = IndentAt(span.Start);
        string inner = FirstChild(around.Node) is { IsDefault: false } inside && LineStart(inside.Span.Start) > span.Start ? IndentAt(inside.Span.Start) : outer + "  ";
        if (inner.Length <= outer.Length)
            inner = outer + "  ";
        line = Indented(line, from, inner);
        if (start > span.Start && Source.AsSpan(start, closer - start).IsWhiteSpace())
            Insert(start, inner + line + Eol);
        else
            Insert(closer, Eol + inner + line + Eol + outer);
    }

    private static string Indented(string line, string from, string to) => line.Contains('\n', StringComparison.Ordinal) ? line.Replace("\n" + from, "\n" + to, StringComparison.Ordinal) : line;

    /// <summary>From the group's first word to what closes it.</summary>
    protected static SourceSpan Body(Element group) => group.Span;

    protected string KnownKind(string? kind, string fallback) =>
        string.IsNullOrEmpty(kind) ? fallback : Kinds.Has(Kinds.Of(Model.Type).Elements, kind) ? kind : throw new EditException("This type has no such kind of element.");

    protected string KnownLink(string? kind) {
        DiagramKind[] known = Kinds.Of(Model.Type).Links;
        return string.IsNullOrEmpty(kind) ? known[0].Id : Kinds.Has(known, kind) ? kind : throw new EditException("This type has no such kind of link.");
    }

    protected Element Find(string? id) => id is not null && Model.TryFind(id, out Element element) ? element : throw new EditException("The diagram has no such element.");

    /// <summary>What a link can go from and to: also a start or an end that is not there yet.</summary>
    protected virtual string End(string? id) => Find(id).Id;

    private Element? Group(string? id) => string.IsNullOrEmpty(id) ? null : Model.TryFindGroup(id, out Element group) ? group : throw new EditException("The diagram has no such group.");

    private Link FindLink(EditRequest request) =>
        (uint)request.Index < (uint)Model.Links.Count ? Model.Links[request.Index] : throw new EditException("The diagram has no such link.");

    /// <summary>The id asked for, or a new one from the label that nothing in the source uses as a word.</summary>
    private string FreshId(EditRequest request) {
        if (request.Id is { Length: > 0 } wanted)
            return IsPlainId(wanted) && !Model.TryFind(wanted, out _) ? wanted : throw new EditException("This id is taken, or is no id.");
        var id = new StringBuilder();
        foreach (char value in request.Label ?? "") {
            if (id.Length < 24 && char.IsAsciiLetterOrDigit(value) && (id.Length > 0 || char.IsAsciiLetter(value)))
                id.Append(value);
        }
        // `end`, `class` and the like are words of Mermaid, so a short or lower-case name gets a number.
        bool counted = id.Length == 0 || !char.IsAsciiLetterUpper(id[0]);
        if (id.Length == 0)
            id.Append(request.Kind == "group" ? 'G' : 'N');
        string name = id.ToString();
        for (int number = 1; ; number++) {
            string candidate = counted || number > 1 ? name + number.ToString(System.Globalization.CultureInfo.InvariantCulture) : name;
            if (!Model.TryFind(candidate, out _) && !HasWord(candidate))
                return candidate;
        }
    }

    /// <summary>Whether the source has the word anywhere, so also as what the tree does not know.</summary>
    private bool HasWord(string word) {
        for (int at = 0; (at = Source.IndexOf(word, at, StringComparison.OrdinalIgnoreCase)) >= 0; at++) {
            int end = at + word.Length;
            if ((at == 0 || !char.IsLetterOrDigit(Source[at - 1])) && (end == Source.Length || !char.IsLetterOrDigit(Source[end])))
                return true;
        }
        return false;
    }

    /// <summary>Writes the colours into the element's own <c>style</c> line, or a new one. An empty colour takes one out.</summary>
    private void Paint(Element element, EditRequest request) {
        if (Model.Type == "sequence")
            throw new EditException("A sequence diagram has no colours for its participants.");
        if (element.Id.StartsWith("[*]", StringComparison.Ordinal))
            throw new EditException("A start or an end has no colours.");
        (string Name, string? Value)[] wanted = [("fill", request.Fill), ("stroke", request.Stroke), ("color", request.Color)];
        foreach ((_, string? value) in wanted) {
            if (value is { Length: > 0 } && !IsColor(value))
                throw new EditException("This is no colour.");
        }
        if (Written(element.Id) is ['"' or '`', ..])
            throw new EditException("Mermaid has no colours for a name in quotes.");
        StyleStatement? own = null;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.StyleStatement && node.As<StyleStatement>() is var style && style.TargetsSpan.Of(Source).Trim("\"`").SequenceEqual(element.Id))
                own = style;
        }
        if (own is not { } line) {
            var added = new StringBuilder();
            foreach ((string name, string? value) in wanted) {
                if (value is { Length: > 0 })
                    added.Append(added.Length > 0 ? "," : "").Append(name).Append(':').Append(value);
            }
            if (added.Length > 0)
                InsertLine($"style {Written(element.Id)} {added}", null);
            return;
        }
        var kept = new StringBuilder();
        foreach (SyntaxNode node in line.Node.Children()) {
            if (node.Kind != SyntaxKind.StyleDeclaration)
                continue;
            StyleDeclaration declaration = node.As<StyleDeclaration>();
            string property = declaration.Property.ToString();
            int asked = Array.FindIndex(wanted, item => item.Value is not null && item.Name == property);
            if (asked < 0)
                kept.Append(kept.Length > 0 ? "," : "").Append(declaration.Node.Text);
        }
        foreach ((string name, string? value) in wanted) {
            if (value is { Length: > 0 })
                kept.Append(kept.Length > 0 ? "," : "").Append(name).Append(':').Append(value);
        }
        if (kept.Length == 0)
            Remove(line.Node.Span);
        else
            Replace(line.ValueSpan, kept.ToString());
    }

    private static bool IsColor(string value) {
        ReadOnlySpan<char> name = value.StartsWith('#') ? value.AsSpan(1) : value;
        if (name.Length is 0 or > 32)
            return false;
        foreach (char c in name) {
            if (!(value[0] == '#' ? char.IsAsciiHexDigit(c) : char.IsAsciiLetter(c)))
                return false;
        }
        return true;
    }

    /// <summary>An id as a statement names it.</summary>
    protected virtual string Written(string id) => id;

    /// <summary>Takes a name out of the <c>style</c>, <c>class</c>, <c>cssClass</c> and <c>click</c> lines, and a line that is left without one.</summary>
    protected void Forget(string id) {
        foreach (SyntaxNode node in Model.Nodes) {
            SourceSpan targets = node.Kind switch {
                SyntaxKind.StyleStatement => node.As<StyleStatement>().TargetsSpan,
                SyntaxKind.StyleClassAssignment => node.As<StyleClassAssignment>().TargetsSpan,
                SyntaxKind.Click => node.As<Click>().TargetSpan,
                _ => default,
            };
            if (targets.IsEmpty)
                continue;
            string written = targets.Of(Source).ToString();
            string[] names = written.Split(',');
            int left = 0;
            foreach (string name in names) {
                if (name.AsSpan().Trim().Trim("\"`").SequenceEqual(id))
                    continue;
                names[left++] = name;
            }
            if (left == names.Length)
                continue;
            if (left == 0)
                Remove(node.Span);
            else
                Replace(targets, string.Join(',', names, 0, left).Trim());
        }
    }

    protected static SyntaxNode FirstChild(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (!node.Span.IsEmpty)
                return node;
        }
        return default;
    }
}
