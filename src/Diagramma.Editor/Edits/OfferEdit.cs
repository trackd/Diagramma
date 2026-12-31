using Diagramma.Mermaid;
using System.Globalization;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>What is added from the table of <see cref="Offers"/>, and the links between elements of those types.</summary>
internal sealed partial class ItemEdit {
    private const string UseCaseRule = "'Includes' and 'extends' join two use cases, and 'is a kind of' joins two actors or two use cases.";

    private static (string Source, SourceSpan Select) Offered(SourceModel model, EditRequest request, Func<string, MermaidDocument> read, Func<MermaidDocument, int> errors) {
        int faults = errors(model.Document);
        string label = Clean(request.Label);
        List<Element> before = model.Elements;
        List<Link> links = model.Links;
        Offers.Set offers = model.Offers;
        if (request.Op == "add") {
            Offer? offer = Array.Find(offers.Elements, known => known.Id == request.Kind) ?? (string.IsNullOrEmpty(request.Kind) && offers.Elements.Length > 0
                ? before.FindIndex(element => element.Id == request.Group) is >= 0 and var inside && Editor.Suggestions.Offers.Fitting(offers, before[inside].Kind) is { } fitting ? fitting : offers.Elements[0] : null);
            if (offer is null)
                throw new EditException("This type of diagram has no such element.");
            if (label.Length == 0)
                throw new EditException("This needs a text.");
            foreach (Way way in Places(model, offer, request.Group, label)) {
                if (Read(way) is { } after && Newest(before, after.Elements, way.Label ?? label) is { } added && added.Kind == offer.Kind)
                    return (way.Source, added.LabelSpan.IsEmpty ? added.Span : added.LabelSpan);
            }
            throw new EditException(offer.Kind == "domain" ? "The diagram has this domain already." : offer.Names == "branch" ? "Another branch with a commit of its own has to be there for this."
                : offer.Names == "set" ? "This needs two sets that do not overlap yet." : "Mermaid would read this as something else here.");
        }
        if (request.Op == "connect") {
            Element from = End(request.From), to = End(request.To);
            LinkOffer? wanted = string.IsNullOrEmpty(request.Kind) ? offers.Links[0] : Array.Find(offers.Links, known => known.Id == request.Kind);
            if (wanted is null)
                throw new EditException("There is no such kind of link.");
            foreach (Way way in Connected(model, wanted, from, to, label, Sides(request.Sides))) {
                if (Read(way) is not { } after || after.Links.Count != links.Count + 1 || !Has(after.Elements, Names(before, null)))
                    continue;
                // The new one is where the two lists part.
                int at = 0;
                while (at < links.Count && links[at].From == after.Links[at].From && links[at].To == after.Links[at].To && links[at].Kind == after.Links[at].Kind && links[at].Span.Start == after.Links[at].Span.Start)
                    at++;
                Link made = after.Links[at];
                if (Name(before, made.From, after.Elements) == from.Label && Name(before, made.To, after.Elements) == to.Label && made.Kind == wanted.Id)
                    return (way.Source, made.Span);
            }
            throw new EditException(model.Type == "sankey" ? "A flow cannot lead back to where it came from." : model.Type == "usecase" ? UseCaseRule : from.Id == to.Id ? "Mermaid draws no link from this to itself." : "Mermaid cannot read this link here.");
        }
        int index = request.Index;
        if ((uint)index >= (uint)links.Count)
            throw new EditException("The diagram has no such link.");
        Link link = links[index];
        // An item of its own goes, and gets another text, as every other does.
        int item = before.FindIndex(element => element.Kind is "link" or "message" && element.Node == link.Node);
        if (item >= 0 && request.Op == "deleteLink" && (before[item].Actions & DiagramElementActions.Delete) != 0)
            return Run(model, new("delete") { Id = before[item].Id }, read, errors);
        if (item >= 0 && request.Op == "linkLabel" && label.Length > 0 && !before[item].LabelSpan.IsEmpty)
            return Run(model, new("rename") { Id = before[item].Id, Label = label }, read, errors);
        if (request.Op == "linkKind" && request.Kind == link.Kind)
            return (model.Document.Source, link.Span);
        string kind = request.Op == "linkKind" ? request.Kind ?? "" : link.Kind;
        if (request.Op == "linkKind" && !Kinds.Has(offers.LinkKinds, kind))
            throw new EditException("There is no such kind of link.");
        string text = request.Op == "linkLabel" ? label : Clean(link.Label);
        bool turned = request.Op == "reverse", gone = request.Op == "deleteLink";
        foreach (Way way in Relinked(model, link, request.Op, kind, text)) {
            if (Read(way) is not { } after || after.Links.Count != links.Count - (gone ? 1 : 0))
                continue;
            if (gone)
                return (way.Source, way.Select);
            // A longer name before it moves the ids behind it, not their names.
            Link now = after.Links[index];
            string start = Name(after.Elements, now.From, after.Elements), stop = Name(after.Elements, now.To, after.Elements);
            string wasFrom = Name(before, link.From, before), wasTo = Name(before, link.To, before);
            if ((turned ? start == wasTo && stop == wasFrom : start == wasFrom && stop == wasTo) && now.Kind == kind && Clean(now.Label) == text)
                return (way.Source, now.LabelSpan.IsEmpty ? now.Span : now.LabelSpan);
        }
        throw new EditException(gone ? "Other links are written with this one: write them as single links first."
            : model.Type == "sankey" ? "A flow cannot lead back to where it came from." : model.Type == "usecase" && request.Op == "linkKind" ? UseCaseRule
            : model.Type == "agentflow" && request.Op == "reverse" ? "Other links are written with this one: write them as single links first."
            : request.Op == "linkLabel" ? "This kind of link takes no such text." : "Mermaid cannot read the link this way.");

        SourceModel? Read(Way way) {
            MermaidDocument document = read(way.Source);
            if (errors(document) > faults)
                return null;
            var after = new SourceModel(document);
            return after.Type == model.Type ? after : null;
        }
        Element End(string? id) {
            int at = before.FindIndex(element => element.Id == id);
            if (at < 0 || (before[at].Actions & DiagramElementActions.Connect) == 0)
                throw new EditException(offers.Links.Length == 0 ? "This type of diagram has no such edit." : "This cannot be linked.");
            return before[at];
        }
    }

    private static string Name(List<Element> elements, string id, List<Element> now) {
        int at = now.FindIndex(element => element.Id == id);
        if (at < 0)
            at = (now = elements).FindIndex(element => element.Id == id);
        return at < 0 ? id : now[at].Label;
    }

    // ---- Adding ----

    private static List<Way> Places(SourceModel model, Offer offer, string? near, string label) {
        List<Element> all = model.Elements;
        int at = string.IsNullOrEmpty(near) ? -1 : all.FindIndex(element => element.Id == near);
        // What it goes into: what is selected, or the nearest around it that takes one.
        int parent = at, beside = -1;
        while (parent >= 0 && !offer.FitsIn(all[parent].Kind)) {
            beside = parent;
            parent = all[parent].Group is { } around ? all.FindIndex(element => element.Id == around) : -1;
        }
        // A tree goes on beside what is selected, which its own kind could hold as well: only what is dropped or asked for goes in.
        if (parent < 0 && offer.NeedsParent) {
            (parent, beside) = (all.FindLastIndex(element => offer.FitsIn(element.Kind) && (element.Group is null || element.Kind != offer.Kind)), -1);
            if (parent < 0)
                throw new EditException($"Add a {Array.Find(model.Offers.Elements, other => offer.FitsIn(other.Kind))?.Name.ToLowerInvariant() ?? "group"} first.");
        }
        var ways = new List<Way>();
        string id = new ItemEdit(model).FreshId(label), group = "";
        if (offer.ShowsId && Identifier(label, model.Type) is { Length: > 0 } called && !all.Exists(element => element.Label.Equals(called, StringComparison.OrdinalIgnoreCase)))
            id = called;
        if (parent >= 0 && model.Type == "architecture")
            (group, beside, parent) = (" in " + all[parent].Item.Id.Of(model.Document.Source).ToString(), parent, -1);
        List<string> names = offer.Names.Length == 0 ? [""] : [.. all.Where(element => element.Kind == offer.Names).Select(element => Written(model, element)).Reverse()];
        if (names.Count == 0)
            names.Add("");
        List<string> forms = Forms(label, model.Type);
        if (Identifier(label, model.Type) is { Length: > 0 } plain && model.Type is "eventmodeling")
            forms.Add(plain);
        // The first task needs a date to stand at: a length alone goes on from the task before.
        string[] written = model.Type == "gantt" && !all.Exists(element => element.Kind == "task") ? [.. offer.Lines.Reverse()] : offer.Lines;
        foreach (string form in forms) {
            foreach (string line in written) {
                for (int first = 0; first < names.Count; first++) {
                    for (int second = first + 1; second < (line.Contains("{two}", StringComparison.Ordinal) ? names.Count : first + 2); second++) {
                        if (ways.Count > 200)
                            return ways;
                        if (names[first].Length == 0 && line.Contains("{one}", StringComparison.Ordinal))
                            continue;
                        string own = line.Replace("{one}", names[first], StringComparison.Ordinal).Replace("{two}", second < names.Count ? names[second] : "", StringComparison.Ordinal)
                            .Replace("{in}", group, StringComparison.Ordinal).Replace("{frame}", NextFrame(model), StringComparison.Ordinal)
                            .Replace("{values}", Values(model), StringComparison.Ordinal).Replace("{id}", id, StringComparison.Ordinal).Replace("{text}", form, StringComparison.Ordinal);
                        var change = new ItemEdit(model);
                        change.PutOffer(own, parent, beside);
                        ways.Add(change.Done() with {
                            Label = offer.ShowsId ? id : !line.Contains("{text}", StringComparison.Ordinal) ? offer.Kind == "space" ? "" : offer.Kind == "domain" ? line : offer.Names.Length > 0 ? line.Contains("{one}", StringComparison.Ordinal) ? SourceModel.Bare(names[first], new(0, names[first].Length)).Of(names[first]).ToString() : line[(line.LastIndexOf(' ') + 1)..] : id
                                : model.Type == "eventmodeling" && form == Identifier(label, model.Type) ? form : null,
                        });
                    }
                }
            }
        }
        return ways;
    }

    /// <summary>As many numbers as the axis has places.</summary>
    private static string Values(SourceModel model) {
        int count = model.Elements.Count(element => element.Kind is "category" || (model.Type == "radar" && element.Kind == "axis"));
        if (count == 0 && model.Elements.Find(element => element.Kind == "series") is { Id: not null } series)
            count = model.Elements.Count(element => element.Group == series.Id && element.Kind == "value");
        return string.Join(", ", Enumerable.Repeat("3", count is 0 or > 1000 ? 3 : count));
    }

    /// <summary>Writes statements as the last in a parent, behind an element, or at the end.</summary>
    private void PutOffer(string text, int parent, int beside) {
        string[] lines = text.Split('\n');
        string indent;
        int at;
        if (beside >= 0) {
            (indent, at) = (IndentAt(_model.Elements[beside].Span.Start), LineStop(Trimmed(_model.Elements[beside].Span)));
        }
        else if (parent >= 0) {
            Element outer = _model.Elements[parent];
            int last = _model.Elements.FindLastIndex(element => element.Group == outer.Id && !element.Item.IsImplied);
            indent = last < 0 ? IndentAt(outer.Span.Start) + "  " : IndentAt(_model.Elements[last].Span.Start);
            at = LineStop(last < 0 ? HeadEnd(outer) : Trimmed(_model.Elements[last].Span));
        }
        else {
            int first = _model.Elements.FindIndex(element => element.Group is null && !element.Item.IsImplied);
            // A space before a quote is a part of the name in a table.
            indent = first < 0 ? _model.Type == "sankey" ? "" : IndentAt(_model.Diagram.Span.Start) + "  " : IndentAt(_model.Elements[first].Span.Start);
            at = Source.AsSpan().TrimEnd().Length;
            int message = _model.Type == "zenuml" ? _model.Nodes.FindIndex(node => node.Kind == SyntaxKind.ZenUmlStatement) : -1;
            if (message >= 0) {
                // Mermaid reads who takes part before the first message.
                Insert(LineStart(_model.Nodes[message].Span.Start), string.Concat(lines.Select(line => indent + line + Eol)));
                return;
            }
        }
        Insert(at, string.Concat(lines.Select(line => Eol + indent + line)));
    }

    private static int HeadEnd(Element outer) => outer.LabelSpan.IsEmpty ? outer.Item.Id.IsEmpty ? outer.Span.Start : outer.Item.Id.End : Math.Max(outer.LabelSpan.End, outer.Item.Id.End);

    private int LineStop(int at) {
        int stop = Source.IndexOf('\n', at);
        return stop < 0 ? Source.Length : stop > at && Source[stop - 1] == '\r' ? stop - 1 : stop;
    }

    // ---- Links ----

    /// <summary>How another statement names an element.</summary>
    internal static string Written(SourceModel model, Element element) {
        string source = model.Document.Source;
        SourceSpan name = element.Node.Kind switch {
            SyntaxKind.EventModelingFrame => element.Node.As<EventModelingFrame>().IdSpan,
            SyntaxKind.FlowchartNode => element.Node.As<FlowchartNode>().IdSpan,
            SyntaxKind.ZenUmlParticipant => element.Node.As<ZenUmlParticipant>().NameSpan,
            SyntaxKind.VennArea => Member(element.Node),
            SyntaxKind.WardleyComponent => element.Node.As<WardleyComponent>().NameSpan,
            _ => element.Item.Id.IsEmpty ? element.LabelSpan : element.Item.Id,
        };
        static SourceSpan Member(SyntaxNode area) {
            foreach (SyntaxNode child in area.Children()) {
                if (child.Kind == SyntaxKind.VennMember)
                    return child.As<Mermaid.Diagrams.Venn.VennMember>().NameSpan;
            }
            return default;
        }
        bool quoted = name.Start > 0 && name.End < source.Length && source[name.Start - 1] is '"' or '\'' && source[name.End] == source[name.Start - 1];
        return quoted ? source[(name.Start - 1)..(name.End + 1)] : name.Of(source).ToString();
    }

    private static string Sides(string? sides) => sides is null or "" ? "RL" : sides is ['L' or 'R' or 'T' or 'B', 'L' or 'R' or 'T' or 'B'] ? sides
        : throw new EditException("The sides are two of L, R, T and B.");

    private static List<Way> Connected(SourceModel model, LinkOffer offer, Element from, Element to, string label, string sides) {
        var ways = new List<Way>();
        string start = Written(model, from), stop = Written(model, to);
        foreach (string form in label.Length == 0 ? [""] : Forms(label, model.Type)) {
            string line = label.Length == 0 || offer.Labelled.Length == 0 ? offer.Plain : offer.Labelled;
            if (model.Type == "architecture")
                line = line.Replace(":R ", $":{sides[0]} ", StringComparison.Ordinal).Replace(" L:", $" {sides[1]}:", StringComparison.Ordinal);
            line = line.Replace("{from}", start, StringComparison.Ordinal).Replace("{to}", stop, StringComparison.Ordinal).Replace("{text}", form, StringComparison.Ordinal);
            if (model.Type == "eventmodeling") {
                var source = new ItemEdit(model);
                source.Insert(to.Node.As<EventModelingFrame>().NameSpan.End, " ->> " + start);
                ways.Add(source.Done());
                continue;
            }
            // Links stand together: behind the last one, else at the end; in their flow when both are in one.
            foreach (bool inside in (bool[])[from.Group is not null && from.Group == to.Group && model.Type is "agentflow" or "c4" or "block", false]) {
                var change = new ItemEdit(model);
                int parent = inside ? model.Elements.FindIndex(element => element.Id == from.Group) : -1;
                change.PutOffer(line, parent, parent < 0 ? model.Elements.FindLastIndex(element => element.Kind == "link" && element.Group is null) : -1);
                ways.Add(change.Done());
                if (parent < 0)
                    break;
            }
        }
        return ways;
    }

    private static List<Way> Relinked(SourceModel model, Link link, string op, string kind, string label) {
        var ways = new List<Way>();
        string source = model.Document.Source;
        if (op == "deleteLink") {
            var change = new ItemEdit(model);
            if (link.Node.Kind == SyntaxKind.EventModelingSource)
                change.Replace(source.AsSpan(0, link.Span.Start).TrimEnd().Length, link.Span.End, "");
            else
                change.Remove(link.Span);
            ways.Add(change.Done());
            return ways;
        }
        (SourceSpan first, SourceSpan second) = Offers.Ends(link.Node);
        if (op == "reverse") {
            var change = new ItemEdit(model);
            (first, second) = (Around(first), Around(second));
            if (link.Node.Kind == SyntaxKind.FlowchartEdge) {
                // The shape and text of a step stand behind its name: they go with it.
                SourceSpan arrow = link.OperatorSpan;
                int start = change.LineStart(arrow.Start);
                first = SourceSpan.FromBounds(start + change.IndentAt(arrow.Start).Length, arrow.Start);
                second = SourceSpan.FromBounds(arrow.End, change.Trimmed(SourceSpan.FromBounds(arrow.End, change.LineStop(arrow.End))));
            }
            change.Replace(first, second.Of(source).ToString());
            change.Replace(second, first.Of(source).ToString());
            ways.Add(change.Done());
            return ways;
        }
        LinkOffer offer = Array.Find(model.Offers.Links, known => known.Id == kind) ?? model.Offers.Links[0];
        foreach (string form in label.Length == 0 ? [""] : op == "linkKind" ? [link.LabelSpan.Of(source).ToString(), .. Forms(label, model.Type)] : Forms(label, model.Type)) {
            var change = new ItemEdit(model);
            string line = (label.Length == 0 || offer.Labelled.Length == 0 ? offer.Plain : offer.Labelled).Replace("{text}", form, StringComparison.Ordinal);
            if (model.Type == "c4") {
                if (op == "linkKind")
                    change.Replace(new(link.Span.Start, source.AsSpan(link.Span.Start).IndexOf('(')), kind);
                else if (!link.LabelSpan.IsEmpty)
                    change.Replace(link.LabelSpan, form);
                else
                    change.Replace(Around(link.LabelSpan), $"\"{form}\"");
            }
            else {
                int a = line.IndexOf("{from}", StringComparison.Ordinal), b = line.IndexOf("{to}", StringComparison.Ordinal);
                // A link that is written without its two ends has no such form.
                if (a < 0 || b < a)
                    continue;
                // The sides of an architecture stay.
                int side = model.Type == "architecture" ? 2 : 0;
                change.Replace(link.OperatorSpan, line[(a + 6 + side)..(b - side)]);
                string rest = line[(b + 4)..];
                if (op == "linkLabel" && offer.Labelled.Length > 0 && !offer.Labelled.EndsWith("{to}", StringComparison.Ordinal))
                    change.Replace(second.End + (Around(second).End - second.End), change.Trimmed(link.Span), rest);
            }
            ways.Add(change.Done());
        }
        return ways;

        // With the quotes it stands in.
        SourceSpan Around(SourceSpan name) => name.Start > 0 && name.End < source.Length && source[name.Start - 1] is '"' or '\'' && source[name.End] == source[name.Start - 1] ? new(name.Start - 1, name.Length + 2) : name;
    }
}
