using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Packet;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>
/// Changes the statements of the types without an edit class of their own. Each type reads a text in its own way, so an edit is written
/// in every way that may do, and the first is taken that reads back as what was asked with all else as it was.
/// </summary>
internal sealed partial class ItemEdit : TextChange {
    /// <summary>One way to write an edit.</summary>
    private readonly record struct Way(string Source, SourceSpan Select) {
        /// <summary>What a text reads as when the place takes no more than a name.</summary>
        public string? Label { get; init; }
        /// <summary>The elements that have to be there still after a delete; all others may go.</summary>
        public Dictionary<string, int>? Kept { get; init; }
    }

    private readonly SourceModel _model;

    private ItemEdit(SourceModel model) : base(model.Document.Source) {
        _model = model;
    }

    /// <param name="model">The source; the reader's next text ends it.</param>
    /// <param name="request">The edit.</param>
    /// <param name="read">Reads a text.</param>
    /// <param name="errors">Counts the mistakes of a document.</param>
    public static (string Source, SourceSpan Select) Run(SourceModel model, EditRequest request, Func<string, MermaidDocument> read, Func<MermaidDocument, int> errors) {
        if (request.Op is "add" or "connect" or "linkKind" or "linkLabel" or "reverse" or "deleteLink")
            return Offered(model, request, read, errors);
        if (request.Op == "values")
            return Valued(model, request, read, errors);
        if (request.Op == "kind")
            return Formed(model, request, read, errors);
        if (request.Op == "moveInto")
            return Placed(model, request, read, errors);
        int at = model.Elements.FindIndex(element => element.Id == request.Id);
        if (request.Op is not ("rename" or "delete" or "addAfter" or "moveUp" or "moveDown"))
            throw new EditException("This type of diagram has no such edit.");
        if (at < 0)
            throw new EditException("The diagram has no such element.");
        DiagramElementActions wanted = request.Op switch {
            "rename" => DiagramElementActions.Rename,
            "delete" => DiagramElementActions.Delete,
            "addAfter" => DiagramElementActions.AddAfter,
            "moveUp" => DiagramElementActions.MoveUp,
            _ => DiagramElementActions.MoveDown,
        };
        List<Element> before = model.Elements;
        if (request.Op == "rename" && before[at] is { Kind: "link", LabelSpan.IsEmpty: true } bare && model.Links.FindIndex(link => link.Node == bare.Node) is >= 0 and var line)
            return Offered(model, new("linkLabel") { Index = line, Label = request.Label }, read, errors);
        if ((before[at].Actions & wanted) == 0) {
            throw new EditException(wanted switch {
                DiagramElementActions.Rename => "This has no text.",
                DiagramElementActions.Delete => "This cannot go by itself.",
                DiagramElementActions.AddAfter => "Nothing can be added here.",
                _ => "There is nothing there that it can change places with.",
            });
        }
        string label = Clean(request.Label);
        if (wanted is DiagramElementActions.Rename or DiagramElementActions.AddAfter && label.Length == 0)
            throw new EditException("This needs a text.");
        int faults = errors(model.Document);
        string refusal = Refusal(model, at, wanted, label);
        // The nodes are gone with the next text, so every way is written before the first is read.
        List<Way> ways = wanted switch {
            DiagramElementActions.Rename => Renamed(model, at, label),
            DiagramElementActions.Delete => Deleted(model, at),
            DiagramElementActions.AddAfter => Added(model, at, label),
            DiagramElementActions.MoveUp => [Moved(model, model.Neighbour(at, -1), at, second: true)],
            _ => [Moved(model, at, model.Neighbour(at, 1), second: false)],
        };
        foreach (Way way in ways) {
            MermaidDocument document = read(way.Source);
            if (errors(document) > faults)
                continue;
            var after = new SourceModel(document);
            if (after.Type != model.Type)
                continue;
            switch (wanted) {
                case DiagramElementActions.Rename when IsRenamed(before, after.Elements, at, way.Label ?? label):
                    return (way.Source, after.Elements[at].LabelSpan);
                case DiagramElementActions.Delete when after.Elements.Count < before.Count && Has(after.Elements, way.Kept!):
                    return (way.Source, way.Select);
                case DiagramElementActions.AddAfter when Newest(before, after.Elements, way.Label ?? label) is { } added:
                    return (way.Source, added.LabelSpan.IsEmpty ? added.Span : added.LabelSpan);
                case DiagramElementActions.MoveUp or DiagramElementActions.MoveDown when IsSame(before, after.Elements):
                    return (way.Source, way.Select);
            }
        }
        throw new EditException(refusal);
    }

    /// <summary>What to say when no way does: what is in the way, for a person who has not read the grammar.</summary>
    private static string Refusal(SourceModel model, int at, DiagramElementActions wanted, string label) {
        Element element = model.Elements[at];
        if (wanted is DiagramElementActions.Rename or DiagramElementActions.AddAfter) {
            if (wanted == DiagramElementActions.Rename && IsNumber(model.Type, element.Kind))
                return "This needs a number.";
            if (model.Type is "railroad" or "eventmodeling" && element.Kind is "rule" or "frame")
                return Identifier(label, model.Type).Length == 0 ? "A name here takes the letters a to z, digits and _." : "Mermaid cannot read this name here, or another has it.";
            return "Mermaid would read this text as something else here.";
        }
        if (wanted != DiagramElementActions.Delete)
            return "One of the two needs the other before it.";
        int alike = 0;
        foreach (Element other in model.Elements)
            alike += other.Group == element.Group && (other.Kind == element.Kind || model.Type == "c4") ? 1 : 0;
        return (model.Type, element.Kind) switch {
            ("git", "commit" or "merge" or "cherry-pick") => "A branch, a merge or a cherry-pick further down needs this one.",
            ("git", _) => "A cherry-pick on another branch takes a commit of this one.",
            ("c4", _) when alike == 1 && element.Group is not null => "Its boundary would be empty, which Mermaid does not read: delete the boundary.",
            ("json", _) when element.Node.Text.Contains('&') => "Something further down takes its value (*).",
            ("json", _) when alike == 1 => "This is all there is here: delete what it stands in.",
            ("agentflow", _) => "Another flow uses a step of it.",
            _ when alike == 1 => "Mermaid does not draw the diagram without one of these.",
            _ => "Mermaid cannot read the diagram without this.",
        };
    }

    public static bool IsNumber(string type, string kind) => (type is "xychart" or "radar" && kind == "value") || (type == "sankey" && kind == "link");

    /// <summary>The nearest element before (-1) or behind (1) in the same parent, or -1.</summary>
    public static int Sibling(List<Element> elements, int at, int step) {
        for (int i = at + step; (uint)i < (uint)elements.Count; i += step) {
            if (elements[i].Group == elements[at].Group)
                return i;
        }
        return -1;
    }

    private static string Clean(string? label) => (label ?? "").ReplaceLineEndings("\n").Trim();

    private static bool IsRenamed(List<Element> before, List<Element> after, int at, string label) {
        if (after.Count != before.Count || Clean(after[at].Label) != label)
            return false;
        for (int i = 0; i < after.Count; i++) {
            // Whatever says the same name goes with it.
            bool follows = i == at || (before[at].Item.IsName && before[i].Label == before[at].Label);
            if (after[i].Kind != before[i].Kind || (after[i].Label != before[i].Label && !follows))
                return false;
        }
        return true;
    }

    private static bool IsSame(List<Element> before, List<Element> after) => before.Count == after.Count && Has(after, Names(before, null));

    /// <summary>How often each kind, text and parent is there.</summary>
    private static Dictionary<string, int> Names(List<Element> elements, HashSet<int>? without) {
        var labels = new Dictionary<string, string>(elements.Count, StringComparer.Ordinal);
        foreach (Element element in elements)
            labels.TryAdd(element.Id, element.Label);
        var names = new Dictionary<string, int>(elements.Count, StringComparer.Ordinal);
        for (int i = 0; i < elements.Count; i++) {
            if (without?.Contains(i) == true)
                continue;
            Element element = elements[i];
            string name = $"{element.Kind} {element.Label}\n{(element.Group is null ? "" : labels.GetValueOrDefault(element.Group))}";
            names[name] = names.GetValueOrDefault(name) + 1;
        }
        return names;
    }

    private static bool Has(List<Element> elements, Dictionary<string, int> wanted) {
        Dictionary<string, int> names = Names(elements, null);
        foreach ((string name, int count) in wanted) {
            if (names.GetValueOrDefault(name) < count)
                return false;
        }
        return true;
    }

    /// <summary>The element that is new, when all others are what and where they were.</summary>
    private static Element? Newest(List<Element> before, List<Element> after, string label) {
        if (after.Count <= before.Count || !Has(after, Names(before, null)))
            return null;
        // The first place where the two lists part.
        for (int i = 0; i < after.Count; i++) {
            if ((i >= before.Count || after[i].Label != before[i].Label || after[i].Kind != before[i].Kind || after[i].Span.Start != before[i].Span.Start) && Clean(after[i].Label) == label)
                return after[i];
        }
        return after.FindLast(element => Clean(element.Label) == label) is { Id: not null } last ? last : null;
    }

    // ---- Texts ----

    /// <summary>The letters of a text that a name takes, with <c>_</c> for what is between them.</summary>
    private static string Identifier(string label, string type) {
        var name = new System.Text.StringBuilder(label.Length + 1);
        foreach (char c in label) {
            if (char.IsAsciiLetterOrDigit(c) || c == '_' || (c == '.' && type == "eventmodeling"))
                name.Append(c);
            else if (name.Length > 0 && name[^1] != '_')
                name.Append('_');
        }
        string text = name.ToString().Trim('_', '.');
        return text.Length > 0 && char.IsAsciiDigit(text[0]) ? "_" + text : text;
    }

    private static string Quoted(string text) => ConfigEdit.Json(text);

    /// <summary>The ways a type may write a text, the plainest first.</summary>
    private static List<string> Forms(string label, string type) {
        string line = label.Replace("\n", "<br/>", StringComparison.Ordinal);
        var forms = new List<string>(4);
        forms.Add(line);
        if (type == "sankey")
            forms.Add(line.Replace("\"", "\"\"", StringComparison.Ordinal));
        forms.Add(LabelText.Inside(label));
        forms.Add(LabelText.Entity(label));
        var coded = new System.Text.StringBuilder();
        foreach (char c in label) {
            if (c == '\n')
                coded.Append("<br/>");
            else if (char.IsAscii(c) && !char.IsAsciiLetterOrDigit(c) && c != ' ')
                coded.Append(System.Globalization.CultureInfo.InvariantCulture, $"#{(int)c};");
            else
                coded.Append(c);
        }
        forms.Add(coded.ToString());
        return [.. forms.Distinct()];
    }

    private bool IsQuoted(SourceSpan span) => span.Start > 0 && Source[span.Start - 1] is '"' or '\'';

    private static List<Way> Renamed(SourceModel model, int at, string label) {
        Element element = model.Elements[at];
        var ways = new List<Way>();
        if (model.Type == "json") {
            // A string stays one, whatever is written in it.
            SourceSpan written = element.Item.Text;
            foreach (string form in written.Of(model.Document.Source) is ['"' or '\'' or '|' or '>', ..] ? (string[])[Quoted(label)] : [label, Quoted(label)]) {
                var change = new ItemEdit(model);
                change.Replace(new(written.Start, change.Trimmed(written) - written.Start), form);
                ways.Add(change.Done());
            }
            return ways;
        }
        List<string> forms = Forms(label, model.Type);
        if (IsNumber(model.Type, element.Kind))
            forms = [label];
        string? name = model.Type is "railroad" or "eventmodeling" && element.Kind is "rule" or "frame" ? Identifier(label, model.Type) : null;
        if (name is { Length: > 0 })
            forms.Add(name);
        if (element.Kind == "flow" && element.LabelSpan.IsEmpty && element.Item.Id.IsEmpty) {
            // Links know it by the id it has without one.
            foreach (string form in forms) {
                var change = new ItemEdit(model);
                change.Insert(element.Span.Start + 4, $" {element.Node.As<FlowchartSubgraph>().AsNode.Id}[\"{form}\"]");
                ways.Add(change.Done());
            }
            return ways;
        }
        if (element.LabelSpan.IsEmpty) {
            foreach (string form in forms) {
                foreach ((string open, string close) in ((string, string)[])[("[\"", "\"]"), ("(\"", "\")"), ("[", "]"), (", \"", "\""), (" \"", "\"")]) {
                    var change = new ItemEdit(model);
                    change.Insert(change.BehindId(element.Item.Id), open + form + close);
                    ways.Add(change.Done());
                }
            }
            return ways;
        }
        string old = element.LabelSpan.Of(model.Document.Source).ToString();
        foreach (bool quote in (bool[])[false, true]) {
            foreach (string form in forms) {
                var change = new ItemEdit(model);
                if (quote && change.IsQuoted(element.LabelSpan))
                    continue;
                change.Write(element.LabelSpan, form, quote);
                if (element.Item.IsName) {
                    foreach (SyntaxNode node in model.Nodes) {
                        (SourceSpan first, SourceSpan second) = Items.References(node);
                        foreach (SourceSpan named in (SourceSpan[])[first, second]) {
                            if (named != element.LabelSpan && !named.IsEmpty && SourceModel.Bare(change.Source, named) is var bare && bare != element.LabelSpan && bare.Of(change.Source).SequenceEqual(old))
                                change.Write(bare, form, quote);
                        }
                    }
                }
                ways.Add(change.Done() with { Label = form == name ? name : null });
            }
        }
        return ways;
    }

    private readonly HashSet<int> _written = [];

    // A node that is there because a link names it has the place of that name.
    private void Write(SourceSpan span, string form, bool quote) {
        if (_written.Add(span.Start))
            Replace(span, quote && !IsQuoted(span) ? $"\"{form}\"" : form);
    }

    private Way Done() {
        (string source, SourceSpan select) = Finish();
        return new Way(source, select);
    }

    /// <summary>Behind an id, its closing quote and an icon in brackets.</summary>
    private int BehindId(SourceSpan id) {
        int at = id.End;
        if (at < Source.Length && Source[at] is '"' or '\'')
            at++;
        if (at < Source.Length && Source[at] == '(' && Source.IndexOf(')', at) is > 0 and var close && Source.IndexOf('\n', at) is var line && (line < 0 || line > close))
            at = close + 1;
        return at;
    }

    // ---- Taking out ----

    private static List<Way> Deleted(SourceModel model, int at) {
        if (model.Type == "git" && model.Elements[at].Kind == "branch")
            return [BranchGone(model, at)];
        var change = new ItemEdit(model);
        var gone = new HashSet<int>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        Element target = model.Elements[at];
        for (int i = at; i < model.Elements.Count; i++) {
            Element element = model.Elements[i];
            if (i > at && (element.Item.IsImplied || !IsIn(element.Node, target.Node)))
                continue;
            gone.Add(i);
            if (element.Kind is "union" or "link" or "checkout" or "merge" or "cherry-pick" || (element.Kind == "name" && target.Kind == "union"))
                continue;
            if (model.Type == "eventmodeling")
                names.Add(element.Node.As<EventModelingFrame>().Id.ToString());
            else if (!element.Item.Id.IsEmpty)
                names.Add(element.Item.Id.Of(change.Source).ToString());
            else if (element.Item.IsName)
                names.Add(element.LabelSpan.Of(change.Source).ToString());
            else if (element.Kind == "participant")
                names.Add(element.Node.As<ZenUmlParticipant>().Name.ToString());
            else if (element.Kind == "flow")
                names.Add(element.Node.As<FlowchartSubgraph>().AsNode.Id.ToString());
        }
        // What names it goes too, but for those that only stand in it, and what Mermaid reads without it.
        var with = new HashSet<SyntaxNode>();
        if ((model.Type, target.Kind) is ("usecase", "link") or ("zenuml", "message"))
            with.Add(target.Node);
        var cut = new HashSet<SyntaxNode>();
        var chains = new HashSet<int>();
        if (target.Kind == "flow") {
            var lines = new HashSet<int>();
            foreach (SyntaxNode node in model.Nodes) {
                if (node.Kind == SyntaxKind.FlowchartEdge && change.LineStart(node.As<FlowchartEdge>().OperatorSpan.Start) is var line && !lines.Add(line))
                    chains.Add(line);
            }
        }
        if (names.Count > 0) {
            foreach (SyntaxNode node in model.Nodes) {
                switch (node.Kind) {
                    case SyntaxKind.RailroadElement or SyntaxKind.GanttReference or SyntaxKind.ZenUmlReference or SyntaxKind.ZenUmlParticipant or SyntaxKind.GitCheckout or SyntaxKind.GitMerge
                        or SyntaxKind.GitCherryPick or SyntaxKind.ArchitectureGroup or SyntaxKind.ArchitectureService or SyntaxKind.ArchitectureJunction:
                        continue;
                    case SyntaxKind.ZenUmlStatement when target.Kind == "participant":
                        if (IsPart(node.As<ZenUmlStatement>(), target.Node))
                            with.Add(node);
                        continue;
                    case SyntaxKind.EventModelingSource when names.Contains(node.As<EventModelingSource>().Id.ToString()) && !IsIn(node, target.Node):
                        int arrow = change.Source.LastIndexOf("->>", node.As<EventModelingSource>().IdSpan.Start, StringComparison.Ordinal);
                        change.Replace(change.Source.AsSpan(0, arrow).TrimEnd().Length, node.As<EventModelingSource>().IdSpan.End, "");
                        continue;
                    case SyntaxKind.EventModelingNote when names.Contains(node.As<EventModelingNote>().Frame.ToString()):
                    case SyntaxKind.EventModelingScenario when names.Contains(node.As<EventModelingScenario>().Frame.ToString()):
                        with.Add(node);
                        continue;
                    case SyntaxKind.FlowchartEdge when target.Kind == "flow" && !IsIn(node, target.Node):
                        if (change.Unlink(node.As<FlowchartEdge>(), names, chains.Contains(change.LineStart(node.As<FlowchartEdge>().OperatorSpan.Start))))
                            cut.Add(node);
                        continue;
                }
                (SourceSpan first, SourceSpan second) = Items.References(node);
                SyntaxNode whole = node.Kind == SyntaxKind.VennMember ? node.Parent : node;
                if (whole != target.Node && (Says(first) || Says(second)))
                    with.Add(whole);
            }
        }
        if (with.Count > 0) {
            for (int i = 0; i < model.Elements.Count; i++) {
                Element element = model.Elements[i];
                for (SyntaxNode around = element.Node; !around.IsDefault && !gone.Contains(i); around = Items.Around(around)) {
                    if (!with.Contains(around))
                        continue;
                    // A message inside a message of another two is theirs.
                    if (element.Kind == "message" && target.Kind == "participant" && !with.Contains(element.Node))
                        throw new EditException("The messages inside its messages would go with it: move or delete those first.");
                    if (!element.Item.IsImplied)
                        gone.Add(i);
                }
            }
            if (model.Type is "usecase" or "zenuml")
                change.KeepNamed(with, gone);
        }
        for (int i = 0; cut.Count > 0 && i < model.Elements.Count; i++) {
            if (cut.Contains(model.Elements[i].Node))
                gone.Add(i);
        }
        if (model.Type == "sankey") {
            // A node is there by its links alone.
            var left = new HashSet<string>(StringComparer.Ordinal);
            foreach (Element link in model.Elements.Where((_, i) => !gone.Contains(i)).Where(element => element.Kind == "link" && !with.Contains(element.Node))) {
                (SourceSpan from, SourceSpan to) = Items.References(link.Node);
                left.Add(SourceModel.Bare(change.Source, from).Of(change.Source).ToString());
                left.Add(SourceModel.Bare(change.Source, to).Of(change.Source).ToString());
            }
            for (int i = 0; i < model.Elements.Count; i++) {
                if (model.Elements[i].Kind == "node" && !left.Contains(model.Elements[i].LabelSpan.Of(change.Source).ToString()))
                    gone.Add(i);
            }
        }
        foreach (int i in gone) {
            Element element = model.Elements[i];
            // A service names its group, and stands elsewhere in the text.
            if (!element.Item.IsImplied && !cut.Contains(element.Node) && element.Kind is not ("node" or "name") && (i == at || !(target.Span.Start <= element.Span.Start && element.Span.End <= target.Span.End)) && !with.Contains(element.Node))
                change.TakeOut(element.Span, element);
        }
        foreach (SyntaxNode node in with)
            change.TakeOut(node.Span, null);
        Dictionary<string, int> kept = Names(model.Elements, gone);
        var ways = new List<Way>(2) { change.Done() with { Kept = kept } };
        if (model.Type == "packet") {
            // The bits behind it close the gap.
            var closed = new ItemEdit(model);
            closed.TakeOut(target.Span, target);
            closed.Shift(at + 1, -target.Node.As<PacketField>().Bits);
            ways.Add(closed.Done() with { Kept = kept });
        }
        return ways;

        bool Says(SourceSpan span) {
            return !span.IsEmpty && names.Contains(SourceModel.Bare(change.Source, span).Of(change.Source).ToString());
        }
    }

    private static bool IsPart(ZenUmlStatement message, SyntaxNode participant) {
        string? name = SourceModel.Identity(participant);
        return message.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Async or ZenUmlStatementKind.Create or ZenUmlStatementKind.Return
            && ((message.TryGetFrom(out ZenUmlParticipant from) && SourceModel.Identity(from.Node) == name) || (message.TryGetTo(out ZenUmlParticipant to) && SourceModel.Identity(to.Node) == name));
    }

    /// <summary>Writes those by themselves that only the statements in <paramref name="with"/> name, but for those in <paramref name="gone"/>.</summary>
    private void KeepNamed(HashSet<SyntaxNode> with, HashSet<int> gone) {
        // Who is named by a statement that stays needs nothing.
        var named = new HashSet<string>(StringComparer.Ordinal);
        // By place: the tree has a name before a message beside it, not in it.
        List<SourceSpan> places = [.. with.Select(node => node.Span).OrderBy(span => span.Start).ThenByDescending(span => span.Length)];
        for (int i = places.Count - 1; i > 0; i--) {
            if (places[i].End <= places[i - 1].End)
                places.RemoveAt(i);
        }
        foreach (SyntaxNode node in _model.Nodes) {
            if (SourceModel.Identity(node) is { } id && !IsWithin(node.Span))
                named.Add(id);
        }
        int first = -1;
        foreach (SyntaxNode node in _model.Nodes) {
            if (node.Kind == SyntaxKind.ZenUmlStatement) {
                first = LineStart(node.Span.Start);
                break;
            }
        }
        for (int i = 0; i < _model.Elements.Count; i++) {
            Element element = _model.Elements[i];
            if (!element.Item.IsImplied || gone.Contains(i) || !IsWithin(element.Span))
                continue;
            if (_model.Type == "usecase" && (element.Item.Text.Length > 0 || !named.Contains(SourceModel.Identity(element.Node)!)))
                Insert(LineStart(element.Span.Start), IndentAt(element.Node.Parent.Span.Start) + (element.Node.As<UsecaseElement>().Kind == UsecaseElementKind.Actor ? "actor " : "") + element.Span.Of(Source).ToString() + Eol);
            else if (_model.Type == "zenuml" && !named.Contains(SourceModel.Identity(element.Node)!))
                Insert(first, IndentAt(_model.Elements[0].Span.Start) + element.Span.Of(Source).ToString() + Eol);
        }

        bool IsWithin(SourceSpan name) {
            int low = 0, high = places.Count;
            while (low < high) {
                int middle = (low + high) / 2;
                if (places[middle].Start <= name.Start)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low > 0 && name.End <= places[low - 1].End;
        }
    }

    /// <summary>Leaves of a link with a line of its own the end that stays.</summary>
    private bool Unlink(FlowchartEdge edge, HashSet<string> names, bool chained) {
        if (!names.Contains(edge.From.Id.ToString()) && !names.Contains(edge.To.Id.ToString()))
            return false;
        SourceSpan arrow = edge.OperatorSpan;
        if (edge.HasLabel && edge.LabelSpan.Start >= arrow.End && Source.IndexOf('|', edge.LabelSpan.End) is >= 0 and var bar)
            arrow = SourceSpan.FromBounds(arrow.Start, bar + 1);
        int start = LineStart(arrow.Start), end = Source.IndexOf('\n', arrow.End);
        end = end < 0 ? Source.Length : end;
        if (chained)
            throw new EditException("A chain of links leads through it: write it as single links first.");
        if (names.Contains(edge.From.Id.ToString()) && names.Contains(edge.To.Id.ToString()))
            Remove(SourceSpan.FromBounds(start, end));
        else if (names.Contains(edge.From.Id.ToString()))
            Replace(start + IndentAt(arrow.Start).Length, arrow.End + Source.AsSpan(arrow.End).Length - Source.AsSpan(arrow.End).TrimStart(" \t").Length, "");
        else
            Replace(Source.AsSpan(0, arrow.Start).TrimEnd().Length, end > 0 && end < Source.Length && Source[end - 1] == '\r' ? end - 1 : end, "");
        return true;
    }

    /// <summary>A branch goes with what is on it, and with the merges of it; what follows another branch stays.</summary>
    private static Way BranchGone(SourceModel model, int at) {
        var change = new ItemEdit(model);
        string name = Name(at), current = "";
        var gone = new HashSet<int>();
        for (int i = 0; i < model.Elements.Count; i++) {
            Element element = model.Elements[i];
            if (element.Kind == "branch") {
                if (current == name)
                    throw new EditException("Another branch starts from this one: delete that one first.");
                current = Name(i);
            }
            else if (element.Kind == "checkout") {
                current = Name(i);
            }

            if (current == name || (element.Kind == "merge" && Name(i) == name)) {
                gone.Add(i);
                change.TakeOut(element.Span, element);
            }
        }
        return change.Done() with { Kept = Names(model.Elements, gone) };

        string Name(int i) {
            return (model.Elements[i].LabelSpan.IsEmpty ? SourceModel.Bare(change.Source, model.Elements[i].Item.Id) : model.Elements[i].LabelSpan).Of(change.Source).ToString();
        }
    }

    /// <summary>Moves the bits of the fields from <paramref name="from"/> on that are written as places.</summary>
    private void Shift(int from, int bits) {
        for (int i = from; i < _model.Elements.Count; i++) {
            PacketField field = _model.Elements[i].Node.As<PacketField>();
            if (field.IsRelative)
                continue;
            int start = field.Start + bits, end = start + field.Bits - 1;
            string written = _model.Elements[i].Span.Of(Source).ToString();
            Replace(_model.Elements[i].Span.Start, _model.Elements[i].Span.Start + written.AsSpan(0, written.IndexOf(':', StringComparison.Ordinal)).TrimEnd().Length, Range(start, end));
        }
    }

    private static string Range(int start, int end) =>
        start == end ? start.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{start}-{end}");

    private static bool IsIn(SyntaxNode node, SyntaxNode branch) {
        for (; !node.IsDefault; node = Items.Around(node)) {
            if (node == branch)
                return true;
        }
        return false;
    }

    /// <summary>Whether a key or a value stands in a YAML list or mapping without brackets.</summary>
    private static bool IsBlock(SyntaxNode node) => node.Kind is SyntaxKind.JsonMember or SyntaxKind.JsonDatum && node.Parent.Kind == SyntaxKind.JsonDatum && node.Parent.Text is not (['{' or '[', ..]);

    private void TakeOut(SourceSpan span, Element? element) {
        (int start, int end) = (span.Start, Trimmed(span));
        string? kind = element?.Kind;
        bool block = element is { } data && IsBlock(data.Node);
        if (block) {
            ReadOnlySpan<char> margin = Source.AsSpan(LineStart(start), start - LineStart(start));
            if (kind == "value" && margin.TrimEnd() is [.., '-']) {
                start = LineStart(start) + margin.LastIndexOf('-');
            }
            else if (!margin.IsWhiteSpace() && _model.Elements.FindIndex(other => other.Group == element!.Value.Group && other.Span.Start > span.Start) is >= 0 and var next) {
                // `- a: 1` with `b: 2` below it: the next key takes the place behind the dash.
                Replace(start, _model.Elements[next].Span.Start, "");
                return;
            }
        }
        bool lists = (_model.Type is "json" && !block) || _model.Type is "xychart" or "radar" || (_model.Type == "usecase" && kind == "element");
        int after = end;
        while (after < Source.Length && Source[after] is ' ' or '\t')
            after++;
        if (lists && after < Source.Length && Source[after] == ',') {
            end = after + 1;
            if (Source.AsSpan(LineStart(start), start - LineStart(start)).IsWhiteSpace() && Source.IndexOf('\n', end) is > 0 and var line && Source.AsSpan(end, line - end).IsWhiteSpace()) {
                Remove(new(start, end - start));
            }
            else {
                while (end < Source.Length && Source[end] is ' ' or '\t')
                    end++;
                Replace(start, end, "");
            }
            return;
        }
        int before = Source.AsSpan(0, start).TrimEnd().Length - 1;
        if (before >= 0 && ((lists && Source[before] == ',') || (kind == "event" && Source[before] == ':'))) {
            start = before;
            if (kind == "event") {
                // An event alone on its line takes the line with it.
                if (Source.AsSpan(LineStart(start), start - LineStart(start)).IsWhiteSpace()) {
                    Remove(new(start, end - start));
                    return;
                }
                start = Source.AsSpan(0, start).TrimEnd().Length;
            }
            Replace(start, end, "");
            return;
        }
        Remove(new(start, end - start));
    }

    private int Trimmed(SourceSpan span) => span.Start + span.Of(Source).TrimEnd().Length;

    // ---- Moving ----

    /// <summary>Changes the places of two branches, each with the comments right above it; what is between them stays.</summary>
    private static Way Moved(SourceModel model, int first, int next, bool second) {
        var change = new ItemEdit(model);
        if (first < 0 || next < 0)
            throw new EditException("There is nothing there that it can change places with.");
        SourceSpan a = change.WithComments(model.Elements[first].Span), b = change.WithComments(model.Elements[next].Span);
        if (a.End > b.Start)
            throw new EditException("These two share a line.");
        string from = change.IndentAt(a.Start), to = change.IndentAt(b.Start);
        string up = Indented(b.Of(change.Source).ToString(), to, from), down = Indented(a.Of(change.Source).ToString(), from, to);
        change.Replace(a, up);
        change.Replace(b, down);
        change.Selection = second ? (0, 0, up.Length) : (1, 0, down.Length);
        return change.Done();
    }

    private SourceSpan WithComments(SourceSpan span) {
        int start = span.Start, end = Trimmed(span);
        int line = LineStart(start);
        if (Source.AsSpan(line, start - line).IsWhiteSpace()) {
            while (line > 0 && LineStart(line - 1) is var above && Source.AsSpan(above, line - above).TrimStart() is ['%', '%', not '{', ..]) {
                line = above;
                start = above + IndentAt(Source.IndexOf('%', above)).Length;
            }
        }
        return new(start, end - start);
    }

    private static string Indented(string text, string from, string to) =>
        from == to || !text.Contains('\n', StringComparison.Ordinal) ? text : text.Replace("\n" + from, "\n" + to, StringComparison.Ordinal);

    // ---- Adding ----

    private static List<Way> Added(SourceModel model, int at, string label) {
        Element anchor = model.Elements[at];
        var ways = new List<Way>();
        string id = new ItemEdit(model).FreshId(label);
        List<string> forms = model.Type == "json" ? IsBlock(anchor.Node) ? [label, Quoted(label)] : [Quoted(label)] : Forms(label, model.Type);
        string? name = model.Type is "railroad" or "eventmodeling" ? Identifier(label, model.Type) : null;
        if (name is { Length: > 0 })
            forms.Add(name);
        foreach (string form in forms) {
            foreach (string line in Lines(model, at, form, id)) {
                var change = new ItemEdit(model);
                change.Put(at, line);
                if (model.Type == "packet")
                    change.Shift(at + 1, 8);
                ways.Add(change.Done() with { Label = form == name ? name : null });
            }
        }
        return ways;
    }

    /// <summary>A rule that says no more than its own name, written as the rule before it is.</summary>
    private static string[] Rule(string own, SourceSpan span, SourceSpan name, string text) {
        string open = own[..(name.Start - span.Start)], rest = own[(name.End - span.Start)..];
        int sign = rest.IndexOf('=', StringComparison.Ordinal), stop = sign < 0 ? -1 : sign + 1;
        if (sign < 0 && rest.IndexOf("<-", StringComparison.Ordinal) is >= 0 and var arrow)
            stop = arrow + 2;
        string end = own.TrimEnd() is [.., ';' or '.'] ended ? $" {ended[^1]}" : "";
        return stop < 0 ? [open + text + rest] : [$"{open}{text}{rest[..stop]} \"{text}\"{end}", $"{open}{text}{rest[..stop]} '{text}'{end}", open + text + rest];
    }

    /// <summary>The statements that may show a text, for a place behind another one.</summary>
    private static string[] Lines(SourceModel model, int at, string text, string id) {
        Element anchor = model.Elements[at];
        string source = model.Document.Source, own = anchor.Span.Of(source).ToString(), quoted = $"\"{text}\"";
        string within = own[..Math.Max(0, own.IndexOf('(', StringComparison.Ordinal))];
        string parent = "";
        if (model.Type == "architecture" && Items.References(anchor.Node).First is { IsEmpty: false } inside)
            parent = " in " + inside.Of(source).ToString();
        return (model.Type, anchor.Kind) switch {
            (_, "section") => ["section " + text],
            ("architecture", "group") => [$"group {id}(cloud)[{text}]{parent}", $"group {id}(cloud)[{quoted}]{parent}"],
            ("architecture", _) => [$"service {id}(server)[{text}]{parent}", $"service {id}(server)[{quoted}]{parent}"],
            ("agentflow", _) => [$"flow {id}[{quoted}]{Same(model)}end"],
            ("block", _) => [$"{id}[{quoted}]"],
            ("c4", _) => anchor.Kind != "boundary" ? [$"{within}({id}, {quoted})"]
                // Mermaid reads no empty one, so it starts with something in it.
                : [$"{within}({id}, {quoted}) {{{Same(model)}{Indent(source, anchor.Span.Start)}  System({id}System, \"New system\"){Same(model)}{Indent(source, anchor.Span.Start)}}}"],
            ("xychart", _) => [$"{(own.StartsWith("bar", StringComparison.Ordinal) ? "bar" : "line")} {quoted} {own[Math.Max(0, own.IndexOf('[', StringComparison.Ordinal))..]}"],
            ("cynefin", _) => [quoted],
            ("eventmodeling", _) => [$"tf {NextFrame(model)} ui {text}"],
            ("gantt", _) => [$"{text} :1d"],
            ("git", _) => [$"commit id: {quoted}"],
            ("journey", _) => [$"{text}: 3"],
            ("json", "member") => [$"{text}: \"\""],
            ("json", _) => [IsBlock(anchor.Node) ? "- " + text : text],
            ("kanban" or "mindmap", _) => [$"{id}[{text}]", $"{id}[{quoted}]"],
            ("packet", _) => [anchor.Node.As<PacketField>() is { IsRelative: false } field ? $"{Range(field.Start + field.Bits, field.Start + field.Bits + 7)}: {quoted}" : $"+8: {quoted}"],
            ("pie", _) => [$"{quoted} : {Tail(own, ':')}"],
            ("quadrant", _) => [$"{text}: [0.5, 0.5]", $"{quoted}: [0.5, 0.5]"],
            ("radar", _) => [$"curve {id}[{quoted}]{own[Math.Max(0, own.IndexOf('{', StringComparison.Ordinal))..]}", $"{id}[{quoted}]{own[Math.Max(0, own.IndexOf('{', StringComparison.Ordinal))..]}"],
            ("railroad", _) => Rule(own, anchor.Span, anchor.LabelSpan, text),
            ("requirement", _) => [$"requirement {text} {{{Same(model)}}}", $"requirement {quoted} {{{Same(model)}}}"],
            ("sankey", _) => [$"{Csv(source, anchor.LabelSpan)},{text},1", $"{Csv(source, anchor.LabelSpan)},{quoted},1"],
            ("timeline", "event") => [": " + text],
            ("treemap", _) => [own.Contains('\n', StringComparison.Ordinal) || !own.Contains(':', StringComparison.Ordinal) ? quoted : $"{quoted}: {Value(source, anchor)}"],
            ("treeview", _) => [text, quoted],
            ("usecase", _) => anchor.Node.Is<UsecaseElement>() && anchor.Node.As<UsecaseElement>().Kind == UsecaseElementKind.Actor ? [$"actor {id}({quoted})", $"{id}({quoted})"]
                : anchor.Kind == "boundary" ? [$"systemBoundary {id}[{quoted}]{Same(model)}{Indent(source, anchor.Span.Start)}end"] : [$"{id}({quoted})"],
            ("venn", _) => [$"set {id}[{quoted}]"],
            ("wardley", _) => [$"component {text} [0.5, 0.5]", $"component {quoted} [0.5, 0.5]"],
            ("zenuml", _) => [text, quoted],
            _ => [text, quoted],
        };

        static string Same(SourceModel model) {
            return model.Document.Source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        }

        static string Indent(string source, int at) {
            int start = at == 0 ? 0 : source.LastIndexOf('\n', at - 1) + 1;
            return source.AsSpan(start, at - start).IsWhiteSpace() ? source[start..at] : "";
        }
        static string Csv(string source, SourceSpan name) {
            return name.Start > 0 && source[name.Start - 1] == '"' ? $"\"{name.Of(source)}\"" : name.Of(source).ToString();
        }

        static string Value(string source, Element part) {
            string rest = source[part.LabelSpan.End..part.Span.End].TrimStart('"', '\'', ' ', '\t', ':');
            return rest.IndexOf(':', StringComparison.Ordinal) is >= 0 and var styled ? rest[..styled].Trim() : rest.Trim();
        }
        static string Tail(string text, char mark) {
            return text[(text.LastIndexOf(mark) + 1)..].Trim() is { Length: > 0 } value ? value : "1";
        }
    }

    private static string NextFrame(SourceModel model) {
        int last = 0;
        foreach (SyntaxNode node in model.Nodes) {
            if (node.Kind == SyntaxKind.EventModelingFrame && int.TryParse(node.As<EventModelingFrame>().IdSpan.Of(model.Document.Source), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number))
                last = Math.Max(last, number);
        }
        return (last + 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Writes a statement behind another one, as far in; behind the root of a tree, or a domain, as the last in it.</summary>
    private void Put(int at, string line) {
        Element anchor = _model.Elements[at];
        SourceSpan span = anchor.Span;
        if (anchor.Item.IsImplied) {
            // It is named in a statement: behind the outermost of those.
            for (SyntaxNode around = anchor.Node.Parent; !around.IsDefault && around != _model.Diagram; around = around.Parent)
                span = around.Kind is SyntaxKind.UsecaseRelation or SyntaxKind.ZenUmlStatement ? around.Span : span;
        }
        int end = Trimmed(span);
        string indent = IndentAt(span.Start);
        bool within = anchor.Kind == "domain" || (anchor.Group is null && _model.Type is "mindmap" or "ishikawa" && anchor.Id == _model.Elements[0].Id);
        if (within) {
            int child = _model.Elements.FindIndex(element => element.Group == anchor.Id);
            indent = child >= 0 ? IndentAt(_model.Elements[child].Span.Start) : indent + "  ";
        }
        if (_model.Type == "zenuml" && anchor.Item.IsImplied) {
            // Mermaid reads who takes part before the first message.
            int first = LineStart(_model.Nodes.Find(node => node.Kind == SyntaxKind.ZenUmlStatement).Span.Start);
            Insert(first, indent + line + Eol);
            SelectLast(line);
            return;
        }
        bool starts = Source.AsSpan(LineStart(span.Start), span.Start - LineStart(span.Start)).IsWhiteSpace();
        int rest = end;
        while (rest < Source.Length && Source[rest] is ' ' or '\t')
            rest++;
        if (anchor.Kind == "node") {
            int stop = Source.IndexOf('\n', end);
            stop = stop < 0 ? Source.Length : stop > 0 && Source[stop - 1] == '\r' ? stop - 1 : stop;
            Insert(stop, Eol + indent + line);
        }
        else if (_model.Type == "json" && IsBlock(anchor.Node)) {
            // `- a: 1`: the next key stands under this one, not under the dash.
            int from = LineStart(span.Start), dash = anchor.Kind == "value" ? Source.LastIndexOf('-', span.Start) : span.Start;
            indent += new string(' ', Math.Max(0, dash - from - indent.Length));
            int stop = Source.IndexOf('\n', end);
            stop = stop < 0 ? Source.Length : stop > 0 && Source[stop - 1] == '\r' ? stop - 1 : stop;
            Insert(stop, Eol + indent + line);
        }
        else if (_model.Type == "json") {
            Insert(end, starts ? "," + Eol + indent + line : ", " + line);
        }
        else if (anchor.Kind == "event") {
            Insert(end, starts ? Eol + indent + line : " " + line);
        }
        else if (rest == Source.Length || Source[rest] is '\r' or '\n') {
            Insert(end, Eol + indent + line);
        }
        else if (Source[rest] == ',') {
            Insert(end, ", " + (line.StartsWith("actor ", StringComparison.Ordinal) ? line[6..] : line));
        }
        else if (Source[rest] is ';' or '%') {
            Insert(Source.IndexOf('\n', rest) is > 0 and var stop && Source[rest] == '%' ? stop - (Source[stop - 1] == '\r' ? 1 : 0) : rest, Eol + indent + line);
        }
        else {
            Replace(end, rest, Eol + indent + line + Eol + indent);
        }

        SelectLast(line.StartsWith("actor ", StringComparison.Ordinal) ? line[6..] : line);
    }

    /// <summary>An id from the letters of a label that the source does not use yet; small first, for some types read a large letter as a word.</summary>
    private string FreshId(string label) {
        string name = string.Concat(label.Where(char.IsAsciiLetterOrDigit).SkipWhile(char.IsAsciiDigit).Take(24));
        name = name.Length == 0 ? "new" : char.ToLowerInvariant(name[0]) + name[1..];
        int last = 0;
        for (int at = 0; (at = Source.IndexOf(name, at, StringComparison.OrdinalIgnoreCase)) >= 0;) {
            at += name.Length;
            int end = at;
            while (end < Source.Length && end - at < 9 && char.IsAsciiDigit(Source[end]))
                end++;
            if (end > at)
                last = Math.Max(last, int.Parse(Source.AsSpan(at, end - at), System.Globalization.CultureInfo.InvariantCulture));
        }
        return name + (last + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
