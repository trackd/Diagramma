using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Packet;

namespace Diagramma.Editor.Edits;

/// <summary>Changes the values of a statement, each where it is written.</summary>
internal sealed partial class ItemEdit {
    private static (string Source, SourceSpan Select) Valued(SourceModel model, EditRequest request, Func<string, MermaidDocument> read, Func<MermaidDocument, int> errors) {
        List<Element> before = model.Elements;
        int at = before.FindIndex(element => element.Id == request.Id);
        if (at < 0)
            throw new EditException("The diagram has no such element.");
        var change = new ItemEdit(model);
        var wanted = new List<(string Name, double Number)>();
        foreach ((string name, string given) in request.Values ?? new Dictionary<string, string>()) {
            int its = before[at].Values?.FindIndex(value => value.Name == name) ?? -1;
            if (its < 0)
                throw new EditException("This has no such value.");
            ItemValue value = before[at].Values![its];
            string text = Suggestions.Values.Write(model, value, given);
            if (model.Type == "packet") {
                change.Resize(before, at, text);
            }
            else if (value is { Kind: DiagramValueKind.Text, Before.Length: 0 } && text.Length == 0) {
                int key = change.Source.AsSpan(0, value.Span.Start).LastIndexOf("tag");
                change.Replace(change.Source.AsSpan(0, key).TrimEnd().Length, value.Span.End + 1, "");
            }
            else if (!value.Span.IsEmpty || value is { Kind: DiagramValueKind.Text, Before.Length: 0 }) {
                change.Replace(value.Span, text);
            }
            else {
                change.Insert(change.Trimmed(before[at].Node.Span), text);
            }

            wanted.Add((name, value.Kind == DiagramValueKind.Number ? double.Parse(text.AsSpan(value.Before.Length), NumberStyles.Float, CultureInfo.InvariantCulture) : double.NaN));
        }
        if (wanted.Count == 0)
            throw new EditException("This needs a value.");
        int faults = errors(model.Document);
        SourceSpan select = before[at].Node.Span;
        string source = change.Finish().Source;
        MermaidDocument document = read(source);
        var after = new SourceModel(document);
        bool isRead = errors(document) <= faults && after.Type == model.Type && after.Elements.Count == before.Count;
        for (int i = 0; isRead && i < before.Count; i++)
            isRead = after.Elements[i].Kind == before[i].Kind && (after.Elements[i].Group is null) == (before[i].Group is null) && after.Elements[i].Values?.Count == before[i].Values?.Count;
        foreach ((string name, double number) in wanted) {
            // Without its first tag, a commit shows its next.
            // Mermaid takes a length that it cannot read for none.
            isRead = isRead && after.Elements[at].Values is { } values && values.FindIndex(value => value.Name == name && (double.IsNaN(number) || value.Number == number)
                && (value.Kind != DiagramValueKind.Text || (request.Values![name].Trim() is var tag && (tag.Length == 0 || value.Span.Of(source).SequenceEqual(tag))))
                && (value.Kind != DiagramValueKind.Duration || value.Number != 0 || char.IsAsciiDigit(value.Span.Of(source)[0]))) >= 0;
        }

        if (!isRead) {
            throw new EditException(before[at].Values![0].Kind switch {
                DiagramValueKind.Number => "Mermaid cannot read this number here.",
                DiagramValueKind.Text => "Mermaid cannot read this text here.",
                _ => "Mermaid cannot read this here: it needs a date as the others are written, or a length such as 3d.",
            });
        }

        return (source, new(select.Start, after.Elements[at].Node.Span.Length));
    }

    /// <summary>Bits that are written as places move all that follow.</summary>
    private void Resize(List<Element> elements, int at, string text) {
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int bits))
            throw new EditException("This needs a whole number.");
        PacketField field = elements[at].Node.As<PacketField>();
        int more = bits - field.Bits;
        for (int i = at; i < elements.Count; i++) {
            field = elements[i].Node.As<PacketField>();
            if (field.IsRelative && i == at) {
                Replace(field.BoundsSpan, $"+{text}");
            }
            else if (!field.IsRelative) {
                int start = field.Start + (i == at ? 0 : more), end = field.End + more;
                Replace(field.BoundsSpan, start == end ? start.ToString(CultureInfo.InvariantCulture) : string.Create(CultureInfo.InvariantCulture, $"{start}-{end}"));
            }
        }
    }
}
