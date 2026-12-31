using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>A statement that goes into another one, with what is in it: a card into a column, a branch to another place of its tree.</summary>
internal sealed partial class ItemEdit {
    private static (string Source, SourceSpan Select) Placed(SourceModel model, EditRequest request, Func<string, MermaidDocument> read, Func<MermaidDocument, int> errors) {
        List<Element> before = model.Elements;
        int at = Find(request.Id), parent = string.IsNullOrEmpty(request.Group) ? -1 : Find(request.Group), next = string.IsNullOrEmpty(request.Before) ? -1 : Find(request.Before);
        if ((before[at].Actions & DiagramElementActions.MoveInto) == 0 && before[at].Group != (parent < 0 ? null : before[parent].Id))
            throw new EditException("This has no other place to go to.");
        if (before[at].Group != (parent < 0 ? null : before[parent].Id) && !(parent < 0 ? Offers.Homes(model.Type, before[at].Kind).Contains("") : (before[parent].Actions & DiagramElementActions.AddInside) != 0 && Offers.Homes(model.Type, before[at].Kind).Contains(before[parent].Kind)))
            throw new EditException(parent < 0 ? "This has to stand in another." : "This cannot stand in that.");
        for (int around = parent; around >= 0; around = before[around].Group is { } id ? before.FindIndex(element => element.Id == id) : -1) {
            if (around == at)
                throw new EditException("This cannot go into itself.");
        }
        if (next >= 0 && (before[next].Group != (parent < 0 ? null : before[parent].Id) || next == at))
            throw new EditException("What it goes before stands somewhere else.");
        // Steps that a link makes share its line: the place is before them all.
        for (int first = next; first >= 0 && before[first].Kind == "step"; first = Sibling(before, first, -1)) {
            if (first != at && before[first].Kind == "step" && !model.Document.Source.AsSpan(before[first].Span.Start, before[next].Span.Start - before[first].Span.Start).Contains('\n'))
                next = first;
        }
        // Where it is already.
        if (before[at].Group == (parent < 0 ? null : before[parent].Id) && (model.Type == "architecture" || Behind(before, at) == next))
            return (model.Document.Source, before[at].Span);
        List<Element> wanted = [.. before];
        Element own = before[at];
        wanted[at] = wanted[at] with { Group = parent < 0 ? null : before[parent].Id };
        List<int> links = own.Kind == "step" && own.Group != wanted[at].Group ? LinksOf(before, at, parent, next) : [];
        foreach (int i in links)
            wanted[i] = wanted[i] with { Group = null };
        Dictionary<string, int> names = Names(wanted, null);
        string? within = parent < 0 ? null : before[parent].Label, behind = next < 0 ? null : before[next].Label;
        int faults = errors(model.Document);
        bool alone = model.Type == "c4" && before[at].Group is { } left && left != wanted[at].Group && before.FindAll(element => element.Group == left).Count == 1;
        Way way = model.Type == "architecture" ? InGroup(model, at, parent) : Carried(model, at, parent, next, links);
        MermaidDocument document = read(way.Source);
        if (errors(document) <= faults && new SourceModel(document) is var after && after.Type == model.Type && after.Elements.Count == before.Count && Has(after.Elements, names)) {
            foreach (Element element in after.Elements) {
                if (element.Kind != before[at].Kind || element.Label != before[at].Label || element.Span.End <= way.Select.Start || element.Span.Start >= Math.Max(way.Select.End, way.Select.Start + 1))
                    continue;
                string? around = element.Group is { } id ? after.Elements.Find(other => other.Id == id).Label : null;
                int follows = model.Type == "architecture" ? -1 : Behind(after.Elements, after.Elements.IndexOf(element));
                if (around == within && (follows < 0 ? null : after.Elements[follows].Label) == behind)
                    return (way.Source, element.Span);
            }
        }
        if (links.Count > 0)
            throw new EditException("Its links are the first to name other steps: write those on lines of their own first.");
        if (alone)
            throw new EditException("It is the last one in there, and Mermaid reads no empty boundary.");
        throw new EditException("Mermaid would read this as something else there.");

        int Find(string? id) {
            return before.FindIndex(element => element.Id == id) is >= 0 and var found ? found : throw new EditException("The diagram has no such element.");
        }
    }

    // Links stand behind what they join, whatever comes before them.
    private static int Behind(List<Element> elements, int at) {
        for (at = Sibling(elements, at, 1); at >= 0 && elements[at].Kind == "link";)
            at = Sibling(elements, at, 1);
        return at;
    }

    // A group is named behind what is in it, wherever that is written.
    private static Way InGroup(SourceModel model, int at, int parent) {
        var change = new ItemEdit(model);
        Element element = model.Elements[at];
        SourceSpan named = Items.References(element.Node).First;
        string id = parent < 0 ? "" : model.Elements[parent].Item.Id.Of(change.Source).ToString();
        if (parent >= 0 && model.Elements[parent].Span is var outer && outer.Start > element.Span.Start) {
            // A group is there before what names it.
            SourceSpan span = change.WithComments(element.Span);
            int start = element.Span.Start - span.Start;
            string text = span.Of(change.Source).ToString();
            text = named.IsEmpty ? $"{text} in {id}" : text[..(named.Start - span.Start)] + id + text[(named.End - span.Start)..];
            change.Insert(change.LineStop(outer.End), change.Eol + change.IndentAt(outer.Start) + text);
            change.SelectLast(text[start..]);
            change.TakeOut(span, element);
            return change.Done();
        }
        if (named.IsEmpty) {
            change.Insert(change.Trimmed(element.Span), " in " + id);
        }
        else if (parent >= 0) {
            change.Replace(named, id);
        }
        else {
            int word = change.Source.AsSpan(0, named.Start).TrimEnd().Length - 2;
            change.Replace(change.Source.AsSpan(0, word).TrimEnd().Length, named.End, "");
        }
        return change.Done() with { Select = element.Span };
    }

    // The text with its comments, taken out where it is and written as far in as those that it joins.
    private static Way Carried(SourceModel model, int at, int parent, int next, List<int> links) {
        var change = new ItemEdit(model);
        string source = change.Source;
        Element own = model.Elements[at];
        SourceSpan span = change.WithComments(own.Span);
        string text = span.Of(source).ToString(), from = change.IndentAt(span.Start);
        bool isEvent = own.Kind == "event";
        if (next >= 0) {
            Element before = model.Elements[next];
            int start = isEvent ? source.LastIndexOf(':', before.Span.Start - 1) : change.WithComments(before.Span).Start, line = change.LineStart(start);
            string to = change.IndentAt(start);
            bool starts = source.AsSpan(line, start - line).IsWhiteSpace();
            text = Indented(text, from, to);
            if (isEvent)
                change.Insert(start, starts ? $": {text}{change.Eol}{to}" : $": {text} ");
            else
                change.Insert(starts ? line : start, starts ? to + text + change.Eol : text + " ");
        }
        else {
            // Behind the last of those that are there, or below the first line of what it goes into.
            int last = -1;
            string? group = parent < 0 ? null : model.Elements[parent].Id;
            for (int i = model.Elements.Count - 1; i >= 0 && last < 0; i--)
                last = i != at && model.Elements[i].Group == group && !model.Elements[i].Item.IsImplied && model.Elements[i].Kind != "link" ? i : -1;
            if (isEvent) {
                int end = change.Trimmed(last < 0 ? model.Elements[parent].LabelSpan : model.Elements[last].Span), colon = last < 0 ? -1 : source.LastIndexOf(':', model.Elements[last].Span.Start - 1);
                bool starts = colon >= 0 && source.AsSpan(change.LineStart(colon), colon - change.LineStart(colon)).IsWhiteSpace();
                change.Insert(end, (starts ? change.Eol + change.IndentAt(colon) : " ") + ": " + text);
            }
            else if (last < 0 && parent < 0) {
                // Nothing but what it stands in: before the first of the diagram.
                SourceSpan first = change.WithComments(model.Elements[0].Span);
                string to = change.IndentAt(first.Start);
                change.Insert(change.LineStart(first.Start), to + Indented(text, from, to) + change.Eol);
            }
            else if (last >= 0 && model.Elements[last].Span is var outer && outer.Start < span.Start && change.Trimmed(outer) == span.End && source.AsSpan(change.LineStart(span.Start), from.Length).Length == span.Start - change.LineStart(span.Start)) {
                // It ends the last of them: it stays there, only less far in.
                string to = change.IndentAt(outer.Start);
                change.Replace(span.Start - from.Length, span.End, to + Indented(text, from, to));
                change.SelectLast(change.Written());
                return change.Done();
            }
            else {
                int place = last >= 0 ? change.Trimmed(model.Elements[last].Span) : HeadEnd(model.Elements[parent]);
                string to = last >= 0 ? change.IndentAt(model.Elements[last].Span.Start) : change.IndentAt(model.Elements[parent].Span.Start) + change.Step();
                change.Insert(change.LineStop(place), change.Eol + to + Indented(text, from, to));
            }
        }
        change.SelectLast(text.Length > 0 ? change.Written() : text);
        change.TakeOut(span, own);
        change.LinksOut(links);
        return change.Done();
    }

    // The links that name a step where it would then stand in their flow, or be read before its own statement, with those that share their lines.
    private static List<int> LinksOf(List<Element> elements, int step, int parent, int next) {
        int place = next >= 0 ? elements[next].Span.Start : parent >= 0 ? elements[parent].Span.End : int.MaxValue;
        var lines = new HashSet<int>();
        var links = new List<int>();
        string source = elements[step].Node.Document.Source;
        for (int pass = 0; pass < 2; pass++) {
            for (int i = 0; i < elements.Count; i++) {
                if (elements[i].Node.Kind != SyntaxKind.FlowchartEdge)
                    continue;
                FlowchartEdge edge = elements[i].Node.As<FlowchartEdge>();
                int line = source.LastIndexOf('\n', edge.OperatorSpan.Start) + 1;
                if (pass == 0 && (line < place || (elements[i].Group is { } flow && flow == elements[step].Group)) && (edge.From.Node == elements[step].Node || edge.To.Node == elements[step].Node))
                    lines.Add(line);
                else if (pass == 1 && lines.Contains(line))
                    links.Add(i);
            }
        }
        return links;
    }

    // Behind all flows they join the same steps and hold none.
    private void LinksOut(List<int> links) {
        int last = -1;
        bool ends = Source.EndsWith('\n');
        string indent = IndentAt(_model.Elements[0].Span.Start);
        foreach (int i in links) {
            int at = _model.Elements[i].Node.As<FlowchartEdge>().OperatorSpan.Start, line = LineStart(at), stop = LineStop(at);
            if (line == last)
                continue;
            last = line;
            Remove(new(line, stop - line));
            Insert(Source.Length, $"{(ends ? "" : Eol)}{indent}{Source.AsSpan(line, stop - line).Trim()}{(ends ? Eol : "")}");
        }
    }

    // What the source goes in by: that of the first element that stands in another on a line of its own.
    private string Step() {
        foreach (Element element in _model.Elements) {
            if (element.Group is null || _model.Elements.Find(other => other.Id == element.Group) is not { Id: not null } outer)
                continue;
            string around = IndentAt(outer.Span.Start), own = IndentAt(element.Span.Start);
            if (own.Length > around.Length && own.StartsWith(around, StringComparison.Ordinal))
                return own[around.Length..];
        }
        return "  ";
    }
}
