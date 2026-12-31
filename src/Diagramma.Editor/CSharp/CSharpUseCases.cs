using System.Globalization;
using System.Text;
using System.Text.Json;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A use case diagram as C#: actors, use cases and tables in the order they are met, then the lines, notes and colours.</summary>
internal sealed partial class CSharpUseCases(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    /// <summary>What all places in the source that name something say of it together.</summary>
    private sealed class Item {
        internal string Name = "", Parent = "", Label = "", Stereotype = "";
        internal UsecaseElementKind Kind;
        internal UsecaseJson? Json;
        internal readonly Dictionary<string, string> Metadata = new(StringComparer.Ordinal);
        internal readonly List<SyntaxNode> Parts = [];
    }

    private readonly Dictionary<string, Item> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Item> _boundaries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _edgeStyles = new(StringComparer.Ordinal);
    private readonly HashSet<string> _edges = new(StringComparer.Ordinal);

    protected override string Factory {
        get {
            string direction = "";
            foreach (SyntaxNode node in Model.Nodes) {
                if (node.Kind == SyntaxKind.UsecaseDirection) {
                    DiagramDirection given = node.As<UsecaseDirection>().Direction;
                    direction = given == DiagramDirection.LeftToRight ? "" : Of(given);
                }
            }
            return $"{CSharpNames.UseCase}({direction})";
        }
    }

    protected override (string Before, string After) IdBetween => ("", "(\"");

    protected override string Declare(List<string> names, Func<int, string> label) {
        UseCaseBuilder builder = MermaidDiagram.UseCase();
        for (int i = 0; i < names.Count; i++)
            builder.UseCase(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override string? ClassOwner(SyntaxNode node, SourceSpan name) {
        string id = node.Kind switch {
            SyntaxKind.UsecaseElement => IdOf(node.As<UsecaseElement>().Id, node.As<UsecaseElement>().IsQuoted),
            SyntaxKind.UsecaseBoundary => IdOf(node.As<UsecaseBoundary>().Id, node.As<UsecaseBoundary>().IsQuoted),
            SyntaxKind.UsecaseJson => node.As<UsecaseJson>().Id.ToString(),
            _ => "",
        };
        return Find(id)?.Name;
    }

    protected override string NameAt(SourceSpan span) {
        string id = base.NameAt(span);
        return Find(id)?.Name ?? id;
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes)
            Read(node);
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.UsecaseAssignment) {
                UsecaseAssignment assignment = node.As<UsecaseAssignment>();
                if (Find(assignment.Target.ToString()) is { } item)
                    ReadMetadata(item, assignment.Metadata);
                else if (_edges.Contains(assignment.Target.ToString()))
                    Code.Lost("A line has no animation in the builder.");
            }
            else if (node.Kind == SyntaxKind.StyleStatement && node.As<StyleStatement>() is var style) {
                foreach (SourceSpan target in style.Targets) {
                    string id = base.NameAt(target);
                    if (!_edges.Contains(id))
                        continue;
                    if (TryStyle(style.Declarations, out string? given) && !given.Contains(CSharpNames.Fill, StringComparison.Ordinal))
                        _edgeStyles[id] = given;
                    else
                        Code.Lost("The style of a line has more than MermaidStyle can say.");
                }
            }
        }
        foreach (SyntaxNode node in Model.Nodes) {
            switch (node.Kind) {
                case SyntaxKind.UsecaseElement:
                    UsecaseElement element = node.As<UsecaseElement>();
                    Add(IdOf(element.Id, element.IsQuoted), node.Span.Start);
                    break;
                case SyntaxKind.UsecaseBoundary:
                    UsecaseBoundary boundary = node.As<UsecaseBoundary>();
                    AddBoundary(IdOf(boundary.Id, boundary.IsQuoted), node.Span.Start);
                    break;
                case SyntaxKind.UsecaseJson:
                    Add(node.As<UsecaseJson>().Id.ToString(), node.Span.Start);
                    break;
            }
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.UsecaseRelation) {
                Relation(node.As<UsecaseRelation>());
            }
            else if (node.Kind == SyntaxKind.UsecaseNote && node.As<UsecaseNote>() is var note) {
                Comments(node.Span.Start);
                Code.Call(CSharpNames.Note, Text(NameAt(note.TargetSpan)), Shown(note.Text, note.TextForm));
            }
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind is SyntaxKind.UsecaseElement or SyntaxKind.UsecaseBoundary or SyntaxKind.UsecaseJson) {
                string id = node.Kind == SyntaxKind.UsecaseElement ? IdOf(node.As<UsecaseElement>().Id, node.As<UsecaseElement>().IsQuoted)
                    : node.Kind == SyntaxKind.UsecaseBoundary ? IdOf(node.As<UsecaseBoundary>().Id, node.As<UsecaseBoundary>().IsQuoted) : node.As<UsecaseJson>().Id.ToString();
                if (Find(id) is { } item && ClassesOf(item.Name, node) is { Length: > 0 } classes)
                    Raw(classes, RawNote);
            }
            else if (node.Kind is SyntaxKind.StyleStatement && Edge(node.As<StyleStatement>().Targets)) {
                continue; // with its line
            }
            else if (node.Kind == SyntaxKind.StyleClassAssignment && Edge(node.As<StyleClassAssignment>().Targets)) {
                Code.Lost("A line has no classes in the builder.");
            }
            else {
                TryShared(node);
            }
        }
    }

    private Item? Find(string id) => _items.TryGetValue(id, out Item? item) || _boundaries.TryGetValue(id, out item) ? item : null;

    private bool Edge(NameList targets) {
        foreach (SourceSpan target in targets) {
            if (_edges.Contains(base.NameAt(target)))
                return true;
        }
        return false;
    }

    /// <summary>Mermaid's id of a name; one in quotes has <c>_</c> for all that is no letter, digit or <c>_</c>.</summary>
    private static string IdOf(ReadOnlySpan<char> name, bool isQuoted) =>
        isQuoted ? string.Create(name.Length, name, static (id, name) => {
            for (int i = 0; i < id.Length; i++)
                id[i] = char.IsAsciiLetterOrDigit(name[i]) ? name[i] : '_';
        }) : name.ToString();

    private void Read(SyntaxNode node) {
        switch (node.Kind) {
            case SyntaxKind.UsecaseElement: {
                UsecaseElement element = node.As<UsecaseElement>();
                Item item = Named(_items, element.Id, element.IsQuoted);
                item.Parts.Add(node);
                if (item.Kind == UsecaseElementKind.Reference || element.Kind == UsecaseElementKind.Actor)
                    item.Kind = element.Kind;
                if (element.HasLabel)
                    item.Label = Shown(element.Label, element.LabelForm);
                else if (element.IsQuoted && IsMarkdown(element.LabelForm))
                    item.Label = Shown(element.Id, element.LabelForm);
                if (element.HasStereotype)
                    item.Stereotype = Text(Decode(element.Stereotype.Trim()).ReplaceLineEndings(" "));
                if (node.Parent.Kind == SyntaxKind.UsecaseBoundary && item.Parent.Length == 0)
                    item.Parent = IdOf(node.Parent.As<UsecaseBoundary>().Id, node.Parent.As<UsecaseBoundary>().IsQuoted);
                ReadMetadata(item, element.Metadata);
                break;
            }
            case SyntaxKind.UsecaseBoundary: {
                UsecaseBoundary boundary = node.As<UsecaseBoundary>();
                Item item = Named(_boundaries, boundary.Id, boundary.IsQuoted);
                item.Parts.Add(node);
                if (boundary.HasTitle)
                    item.Label = Shown(boundary.Title, boundary.TitleForm);
                else if (boundary.IsQuoted && IsMarkdown(boundary.TitleForm))
                    item.Label = Shown(boundary.Id, boundary.TitleForm);
                ReadMetadata(item, node.Children<UsecaseMetadata>());
                break;
            }
            case SyntaxKind.UsecaseJson:
                Named(_items, node.As<UsecaseJson>().Id, false).Json = node.As<UsecaseJson>();
                break;
            case SyntaxKind.UsecaseRelation when node.As<UsecaseRelation>() is { HasId: true } relation:
                _edges.Add(relation.Id.ToString());
                break;
        }
    }

    private static Item Named(Dictionary<string, Item> items, ReadOnlySpan<char> name, bool isQuoted) {
        string id = IdOf(name, isQuoted);
        if (!items.TryGetValue(id, out Item? item))
            items[id] = item = new Item { Name = isQuoted ? Decode(name) : id };
        return item;
    }

    private static void ReadMetadata(Item item, SyntaxChildren<UsecaseMetadata> metadata) {
        foreach (UsecaseMetadata part in metadata)
            item.Metadata[part.Key.ToString()] = part.Value.ToString();
    }

    /// <summary>The text with each code <c>#\w+;</c> decoded, and the rest as it is.</summary>
    private static string WithoutCodes(ReadOnlySpan<char> text) {
        var result = new StringBuilder(text.Length);
        while (text.IndexOf('#') is >= 0 and var start) {
            int end = start + 1;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || char.GetUnicodeCategory(text[end]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.ConnectorPunctuation))
                end++;
            bool isCode = end > start + 1 && end < text.Length && text[end] == ';';
            if (isCode)
                result.Append(text[..start]).Append(Decode(text[start..++end]));
            else
                result.Append(text[..end]);
            text = text[end..];
        }
        return result.Append(text).ToString();
    }

    /// <summary>A label as an argument. Mermaid reads the entity codes of this type before it looks for tags and breaks.</summary>
    private string Shown(ReadOnlySpan<char> written, TextForm form) {
        string label = WithoutCodes(written).Replace("#", "#35;", StringComparison.Ordinal).Replace("&#35;", "&#", StringComparison.Ordinal);
        if (IsMarkup(label))
            Code.Lost("A label has tags, an icon or a formula, which the builder writes as text.");
        return Label(label, form);
    }


    private void Add(string id, int at) {
        Item item = _items[id];
        if (IsKnown(item.Name))
            return;
        if (item.Parent.Length > 0) {
            AddBoundary(item.Parent, at);
            return;
        }
        Comments(at);
        if (item.Json is { } json)
            Table(json);
        else
            Write(item);
    }

    private void Write(Item item) {
        if (IsKnown(item.Name))
            return;
        AddName(item.Name);
        string label = item.Label == Text(item.Name) ? "" : item.Label;
        string? stereotype = Named(CSharpNames.StereotypeArgument, item.Stereotype), business = item.Metadata.GetValueOrDefault("business") == "true" ? $"{CSharpNames.BusinessArgument}: true" : null;
        if (item.Kind == UsecaseElementKind.Actor) {
            string icon = item.Metadata.GetValueOrDefault("icon", "");
            string? figure = icon.Length > 0 ? null : item.Metadata.GetValueOrDefault("type") switch {
                "hollow" => Of(UseCaseFigure.Hollow),
                "awesome" => Of(UseCaseFigure.Filled),
                _ => null,
            };
            if (label.Length == 0 && figure is null && icon.Length == 0 && stereotype is null && business is null) {
                Code.Plain(CSharpNames.Actor, CSharpNames.Actors, item.Name);
            }
            else {
                Code.Call(CSharpNames.Actor, Text(item.Name), label, label.Length == 0 && figure is not null ? $"{CSharpNames.FigureArgument}: {figure}" : figure,
                    icon.Length == 0 ? null : $"{CSharpNames.IconArgument}: {Text(icon)}", stereotype, business);
            }

            return;
        }
        bool isRectangle = item.Kind == UsecaseElementKind.Rectangle;
        if (label.Length == 0 && !isRectangle && stereotype is null && business is null)
            Code.Plain(CSharpNames.UseCase, CSharpNames.UseCases, item.Name);
        else
            Code.Call(CSharpNames.UseCase, Text(item.Name), label, stereotype, isRectangle ? $"{CSharpNames.RectangleArgument}: true" : null, business);
    }

    private void AddBoundary(string id, int at) {
        Item boundary = _boundaries[id];
        if (IsKnown(boundary.Name))
            return;
        Comments(at);
        AddName(boundary.Name);
        bool isPackage = boundary.Metadata.GetValueOrDefault("type") == "package";
        string label = boundary.Label == Text(boundary.Name) ? "" : boundary.Label;
        Code.Open(CSharpNames.Boundary, "boundary", Text(boundary.Name), label.Length == 0 && isPackage ? Text(boundary.Name) : label);
        foreach (SyntaxNode part in boundary.Parts) {
            foreach (UsecaseElement element in part.As<UsecaseBoundary>().Elements) {
                Comments(element.Node.Span.Start);
                Write(_items[IdOf(element.Id, element.IsQuoted)]);
            }
        }
        Code.Close(isPackage ? $"{CSharpNames.PackageArgument}: true" : "");
    }

    private void Relation(UsecaseRelation relation) {
        Comments(relation.Node.Span.Start);
        var ends = new List<string>();
        foreach (UsecaseElement end in relation.Ends)
            ends.Add(Text(_items[IdOf(end.Id, end.IsQuoted)].Name));
        if (ends.Count < 2)
            return;
        if (relation.Kind != UsecaseRelationKind.Association) {
            Code.Call(relation.Kind switch { UsecaseRelationKind.Include => CSharpNames.Include, UsecaseRelationKind.Extend => CSharpNames.Extend, _ => CSharpNames.Inherits }, ends[0], ends[1]);
            return;
        }
        string label = relation.HasLabel ? Shown(relation.Label, relation.LabelForm) : "";
        string arrow = Arrow(new FlowchartArrow { Start = relation.FromEnd, End = relation.ToEnd, Length = Math.Clamp(relation.Length, 1, 100) }, relation.HasId ? _edgeStyles.GetValueOrDefault(relation.Id.ToString()) : null);
        Code.Call(CSharpNames.Edge, ends[0], ends[1], label, label.Length == 0 ? Named(CSharpNames.ArrowArgument, arrow) : arrow);
    }

    private void Table(UsecaseJson json) {
        string name = json.Id.ToString();
        AddName(name);
        var arguments = new List<string?> { Text(name) };
        using var document = JsonDocument.Parse(json.Body.ToString());
        Rows(document.RootElement, "");
        Code.Call(CSharpNames.Table, arguments.ToArray());

        void Row(string key, string value) {
            arguments.Add($"({Text(key)}, {Text(value)})");
        }

        // The rows that Mermaid makes of nested values.
        void Rows(JsonElement value, string path) {
            if (value.ValueKind == JsonValueKind.Object) {
                var parts = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (JsonProperty property in value.EnumerateObject())
                    parts[property.Name] = property.Value;
                if (parts.Count == 0)
                    Row(path, "{}");
                foreach ((string part, JsonElement inner) in parts)
                    Rows(inner, path.Length == 0 ? part : $"{path}.{part}");
            }
            else if (value.ValueKind == JsonValueKind.Array) {
                bool isFlat = value.EnumerateArray().All(item => item.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object));
                int index = 0;
                if (value.GetArrayLength() == 0)
                    Row(path, "[]");
                foreach (JsonElement item in value.EnumerateArray())
                    Rows(item, isFlat ? path : string.Create(CultureInfo.InvariantCulture, $"{path}[{index++}]"));
            }
            else {
                Row(path, value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText());
            }
        }
    }
}
