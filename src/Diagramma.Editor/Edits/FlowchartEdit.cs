using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>
/// Changes a flowchart. The tree has each node once and each link's operator; every other place a node is named is found
/// here, between the operators of a statement: <c>A[Text]:::c &amp; B --> C</c>.
/// </summary>
internal sealed class FlowchartEdit : SourceEdit {
    /// <summary>One naming of a node: its id, its brackets if any, and all of it with classes and <c>@{}</c>.</summary>
    private readonly record struct Mention(string Id, int Start, int IdEnd, int ShapeEnd, int End);

    /// <summary>Groups of nodes with the operators between them; one group and no operator is a node on its own.</summary>
    private sealed record Chain(int Start, List<List<Mention>> Groups, List<SourceSpan> Operators) {
        public int End => Groups[^1][^1].End;
    }

    private readonly List<Chain> _chains = [];
    // The links of each operator, by its place: `A & B --> C & D` has four.
    private readonly Dictionary<int, List<Link>> _linksAt = [];
    // The tree tells a subgraph's direction, but not where it is written.
    private readonly List<SourceSpan> _directions = [];
    // How often the group a node belongs to names it: without a mention there it would leave the group.
    private readonly Dictionary<string, int> _mentions = new(StringComparer.Ordinal);

    public FlowchartEdit(SourceModel model) : base(model) {
        ReadChains();
    }

    protected override void Add(string id, string? label, string? kind, Element? group) {
        string written = LabelText.Inside(string.IsNullOrEmpty(label) ? id : label);
        if (kind == "group") {
            InsertLine($"subgraph {id} [\"{written}\"]{Eol}end", group);
        }
        else {
            Shape shape = ShapeOf(KnownKind(kind, "rect"));
            InsertLine(shape.Open.Length > 0
                ? $"{id}{shape.Open}\"{written}\"{shape.Close}"
                : $"{id}@{{ shape: {shape.Id}, label: \"{written}\" }}", group);
        }
        SelectLast(written);
    }

    protected override void Connect(string from, string to, string? kind, string? label) =>
        InsertLine($"{from} {KnownLink(kind)}{(string.IsNullOrEmpty(label) ? "" : $"|{LabelText.Quoted(label)}|")} {to}", null);

    protected override void Rename(Element element, string label) {
        SourceSpan old = element.LabelSpan;
        if (!old.IsEmpty) {
            string written = LabelText.Inside(label, old.Of(Source));
            bool quoted = old.Start > 0 && Source[old.Start - 1] is '"' or '`' or '\'';
            Replace(old, quoted ? written : $"\"{written}\"");
            SelectLast(written);
            return;
        }
        FlowchartNode node = element.Node.As<FlowchartNode>();
        if (element.Kind == "group")
            Insert(element.Node.As<FlowchartSubgraph>().AsNode.IdSpan.End, $" [{LabelText.Quoted(label)}]");
        else if (LastProperty(node.Node) is { } property)
            Insert(ValueEnd(property), $", label: {LabelText.Quoted(label)}");
        else
            Insert(node.IdSpan.End, $"[{LabelText.Quoted(label)}]");
        SelectLast(LabelText.Inside(label));
    }

    protected override void Change(Element element, string kind) {
        if (element.Kind == "group")
            throw new EditException("A group has no other shape.");
        Shape shape = ShapeOf(KnownKind(kind, "rect"));
        FlowchartNode node = element.Node.As<FlowchartNode>();
        foreach (SyntaxNode child in node.Node.Children()) {
            if (child.Kind == SyntaxKind.FlowchartNodeProperty && child.As<FlowchartNodeProperty>() is var written && written.GetKeyText() == "shape") {
                Replace(written.ValueSpan, shape.Id);
                return;
            }
        }
        // The mention that has the label, or else the first one.
        Mention place = default;
        foreach (Mention mention in Mentions(element.Id)) {
            if (place.Id is null || (mention.Start <= element.LabelSpan.Start && element.LabelSpan.End <= mention.End && !element.LabelSpan.IsEmpty))
                place = mention;
        }
        if (place.Id is null)
            throw new EditException("This change cannot be made here.");
        if (shape.Open.Length == 0) {
            Insert(place.ShapeEnd, $"@{{ shape: {shape.Id} }}");
            return;
        }
        string label = place.ShapeEnd > place.IdEnd && !element.LabelSpan.IsEmpty ? RawLabel(element.LabelSpan) : LabelText.Quoted(element.Label);
        Replace(place.IdEnd, place.ShapeEnd, $"{shape.Open}{label}{shape.Close}");
    }

    protected override void Label(Link link, string label) {
        if (link.Label == label)
            return;
        if (LinksOf(link.OperatorSpan).Count > 1) {
            Alone(link, link.Kind + (label.Length > 0 ? $"|{LabelText.Quoted(label, link.LabelSpan.Of(Source))}|" : ""));
            if (label.Length > 0)
                SelectLast(LabelText.Inside(label, link.LabelSpan.Of(Source)));
            return;
        }
        if (link.LabelSpan.IsEmpty) {
            if (label.Length > 0) {
                Insert(link.OperatorSpan.End, $"|{LabelText.Quoted(label)}|");
                SelectLast(LabelText.Inside(label));
            }
            return;
        }
        int bar = PipeEnd(link.OperatorSpan.End);
        if (label.Length == 0) {
            if (bar > link.OperatorSpan.End)
                Replace(link.OperatorSpan.End, bar, "");
            else
                Replace(link.OperatorSpan, link.Kind);
            return;
        }
        string written = LabelText.Inside(label, link.LabelSpan.Of(Source));
        bool quoted = Source[link.LabelSpan.Start - 1] is '"' or '`';
        Replace(link.LabelSpan, quoted ? written : $"\"{written}\"");
        SelectLast(written);
    }

    protected override void Change(Link link, string kind) {
        if (LinksOf(link.OperatorSpan).Count > 1) {
            Alone(link, kind + (link.LabelSpan.IsEmpty ? "" : $"|{RawLabel(link.LabelSpan)}|"));
            return;
        }
        // An operator with its text inside, `-- text -->`, gets the text behind it.
        bool inside = !link.LabelSpan.IsEmpty && link.LabelSpan.Start < link.OperatorSpan.End;
        kind = Apart(link.OperatorSpan, kind);
        Replace(link.OperatorSpan, inside ? $"{kind}|{RawLabel(link.LabelSpan)}|" : kind);
    }

    /// <summary>With blanks where the <c>o</c> or <c>x</c> of an end would become part of a name, or a name's first letter an end.</summary>
    private string Apart(SourceSpan written, string kind) {
        if (kind[0] is 'o' or 'x' && written.Start > 0 && !char.IsWhiteSpace(Source[written.Start - 1]) && Source[written.Start - 1] != '@')
            kind = " " + kind;
        return kind[^1] is '-' or '=' or '.' && written.End < Source.Length && Source[written.End] is 'o' or 'x' ? kind + " " : kind;
    }

    protected override void Reverse(Link link) {
        (Chain chain, int at) = ChainOf(link);
        if (chain.Operators.Count > 1 || chain.Groups[0].Count > 1 || chain.Groups[1].Count > 1) {
            // Only this one link turns, so it leaves the statement.
            string line = $"{link.To} {EdgeId(chain, at, link)}{OperatorText(chain, at)} {link.From}";
            Split(chain, other => other.Index != link.Index, null, (link.Index, line));
            return;
        }
        Mention from = chain.Groups[0][0], to = chain.Groups[1][0];
        Replace(from.Start, from.End, Source[to.Start..to.End]);
        Replace(to.Start, to.End, Source[from.Start..from.End]);
    }

    protected override void Move(Element element, Element? group) {
        if (element.Group == group?.Id)
            return;
        if (element.Kind == "group") {
            if (group is { } target && target.Span.Start >= element.Span.Start && target.Span.End <= element.Span.End)
                throw new EditException("A group cannot stand inside itself.");
            Remove(element.Span);
            InsertLine(element.Span.Of(Source).ToString(), group, IndentAt(element.Span.Start));
            SelectLast(element.Id);
            return;
        }
        // A node belongs to the first group that names it, so what else that group says of it has to leave as well.
        bool written = false, moved = false;
        foreach (Mention mention in Mentions(element.Id))
            written |= GroupAt(mention.Start) is null;
        foreach (Chain chain in _chains) {
            if (chain.Operators.Count > 0 && GroupAt(chain.Start) is { } around && Names(chain, element.Id)) {
                Remove(new SourceSpan(chain.Start, chain.End - chain.Start));
                InsertLine(Source[chain.Start..chain.End], null);
                written = true;
                foreach (List<Mention> nodes in chain.Groups) {
                    foreach (Mention node in nodes) {
                        // The others stay where they were.
                        if (node.Id != element.Id && Model.TryFind(node.Id, out Element other) && other.Group == around.Id)
                            InsertLine(node.Id, around);
                    }
                }
            }
            else if (chain.Operators.Count == 0 && Names(chain, element.Id) && chain.Groups[0] is [{ } only]) {
                Remove(new SourceSpan(only.Start, only.End - only.Start));
                if (only.End > only.IdEnd || (group is null && !written)) {
                    InsertLine(Source[only.Start..only.End], group);
                    SelectLast(element.Id);
                    written = moved = true;
                }
            }
        }
        if (group is not null && !moved) {
            InsertLine(element.Id, group);
            SelectLast(element.Id);
        }
    }

    protected override void Delete(Element element) {
        if (element.Kind == "group") {
            // The boxes stay; the frame goes, with the links to it.
            Remove(new SourceSpan(element.Span.Start, HeaderEnd(element) - element.Span.Start));
            Remove(new SourceSpan(element.Span.End - 3, 3));
            foreach (SourceSpan direction in _directions) {
                if (GroupAt(direction.Start) is { } around && around.Id == element.Id)
                    Remove(direction);
            }
        }
        Forget(element.Id);
        foreach (Chain chain in _chains) {
            if (Names(chain, element.Id))
                Split(chain, link => link.From != element.Id && link.To != element.Id, element.Id, null);
        }
        Renumber(link => link.From != element.Id && link.To != element.Id);
    }

    protected override void Delete(Link link) {
        Split(ChainOf(link).Chain, other => other.Index != link.Index, null, null);
        Renumber(other => other.Index != link.Index);
    }

    protected override void Turn(string direction) {
        FlowchartDiagram diagram = Model.Diagram.As<FlowchartDiagram>();
        if (diagram.DirectionSpan.IsEmpty)
            Insert(diagram.KeywordSpan.End, $" {direction}");
        else
            Replace(diagram.DirectionSpan, direction);
    }

    /// <summary>Gives one of the links of <c>A --> B &amp; C</c> a line of its own, with another operator.</summary>
    private void Alone(Link link, string written) {
        (Chain chain, int at) = ChainOf(link);
        Split(chain, other => other.Index != link.Index, null, (link.Index, $"{link.From} {EdgeId(chain, at, link)}{written} {link.To}"));
    }

    /// <summary>The <c>e1@</c> of an operator, which names the first of its links.</summary>
    private string EdgeId(Chain chain, int at, Link link) =>
        LinksOf(chain.Operators[at])[0].Index == link.Index ? Source[chain.Groups[at][^1].End..chain.Operators[at].Start].Trim() : "";

    /// <summary>Writes a statement again without some of its links: runs of whole operators stay as they are written.</summary>
    private void Split(Chain chain, Func<Link, bool> keeps, string? without, (int Index, string Line)? turned) {
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (List<Mention> nodes in chain.Groups) {
            foreach (Mention node in nodes)
                _mentions[node.Id] = _mentions.GetValueOrDefault(node.Id) - (Holds(chain, node.Id) ? 1 : 0); // from here on, how often the other statements name it
        }
        foreach (SourceSpan written in chain.Operators) {
            foreach (Link link in LinksOf(written)) {
                if (keeps(link) || turned?.Index == link.Index) {
                    named.Add(link.From);
                    named.Add(link.To);
                }
            }
        }
        var pieces = new List<string>();
        var run = new StringBuilder(Text(chain.Groups[0], without));
        bool linked = false;
        for (int at = 0; at < chain.Operators.Count; at++) {
            List<Link> links = LinksOf(chain.Operators[at]);
            // Links of a node that goes are no loss of a run that has others.
            bool whole = links.TrueForAll(link => keeps(link) || (without is not null && (link.From == without || link.To == without)));
            string next = Text(chain.Groups[at + 1], without);
            if (whole && run.Length > 0 && next.Length > 0) {
                int gap = chain.Groups[at][^1].End;
                run.Append(Source, gap, chain.Groups[at + 1][0].Start - gap).Append(next);
                linked = true;
                continue;
            }
            // Without its `e1@` the `e1@{ … }` elsewhere would be a new box.
            if (links.Count > 0 && !keeps(links[0]) && turned?.Index != links[0].Index && EdgeId(chain, at, links[0]) is { Length: > 1 } edge) {
                string id = edge[..^1];
                Forget(id);
                foreach (Chain other in _chains) {
                    if (other.Operators.Count == 0 && other.Groups[0] is [{ } only] && only.Id == id)
                        Remove(new SourceSpan(only.Start, only.End - only.Start));
                }
            }
            Take(run, linked, chain.Groups[at]);
            foreach (Link link in links) {
                if (keeps(link))
                    pieces.Add($"{link.From} {EdgeId(chain, at, link)}{OperatorText(chain, at)} {link.To}");
                else if (turned is { } other && other.Index == link.Index)
                    pieces.Add(other.Line);
            }
            run.Clear().Append(next);
            linked = false;
        }
        Take(run, linked, chain.Groups[^1]);
        SourceSpan span = new(chain.Start, chain.End - chain.Start);
        if (pieces.Count == 0)
            Remove(span);
        else
            Replace(span, string.Join(Eol + IndentAt(chain.Start), pieces));
        foreach (string id in named)
            _mentions[id] = _mentions.GetValueOrDefault(id) + (Holds(chain, id) ? 1 : 0);

        void Take(StringBuilder text, bool isLinked, List<Mention> nodes) {
            if (text.Length == 0)
                return;
            if (isLinked) {
                pieces.Add(text.ToString());
                return;
            }
            // On its own a node stays for what is written with it, or when nothing else names it.
            var alone = new StringBuilder();
            foreach (Mention node in nodes) {
                if (node.Id != without && (node.End > node.IdEnd || (_mentions[node.Id] == 0 && named.Add(node.Id))))
                    alone.Append(alone.Length > 0 ? " & " : "").Append(Source, node.Start, node.End - node.Start);
            }
            if (alone.Length > 0)
                pieces.Add(alone.ToString());
        }
    }

    private bool Holds(Chain chain, string id) => Model.TryFind(id, out Element element) && GroupAt(chain.Start)?.Id == element.Group;

    private string Text(List<Mention> nodes, string? without) {
        if (without is null || !nodes.Exists(node => node.Id == without))
            return Source[nodes[0].Start..nodes[^1].End];
        var text = new StringBuilder();
        foreach (Mention node in nodes) {
            if (node.Id != without)
                text.Append(text.Length > 0 ? " & " : "").Append(Source, node.Start, node.End - node.Start);
        }
        return text.ToString();
    }

    /// <summary>Counts the links in <c>linkStyle</c> again once some have gone.</summary>
    private void Renumber(Func<Link, bool> keeps) {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.LinkStyle)
                continue;
            LinkStyle style = node.As<LinkStyle>();
            if (style.Targets.Trim().SequenceEqual("default"))
                continue;
            var kept = new StringBuilder();
            foreach (string target in style.Targets.ToString().Split(',')) {
                if (!int.TryParse(target, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int index) || index >= Model.Links.Count || !keeps(Model.Links[index]))
                    continue;
                int before = 0;
                for (int i = 0; i < index; i++)
                    before += keeps(Model.Links[i]) ? 1 : 0;
                kept.Append(kept.Length > 0 ? "," : "").Append(before);
            }
            if (kept.Length == 0)
                Remove(node.Span);
            else if (!style.Targets.SequenceEqual(kept.ToString()))
                Replace(style.TargetsSpan, kept.ToString());
        }
    }

    private List<Link> LinksOf(SourceSpan written) => _linksAt.TryGetValue(written.Start, out List<Link>? links) ? links : [];

    private (Chain Chain, int At) ChainOf(Link link) {
        foreach (Chain chain in _chains) {
            if (chain.Operators.IndexOf(link.OperatorSpan) is var at and >= 0)
                return (chain, at);
        }
        throw new EditException("This change cannot be made here.");
    }

    private IEnumerable<Mention> Mentions(string id) {
        foreach (Chain chain in _chains) {
            foreach (List<Mention> nodes in chain.Groups) {
                foreach (Mention node in nodes) {
                    if (node.Id == id)
                        yield return node;
                }
            }
        }
    }

    private static bool Names(Chain chain, string id) => chain.Groups.Exists(nodes => nodes.Exists(node => node.Id == id));

    private Element? GroupAt(int at) {
        Element? inner = null;
        foreach (Element group in Model.Groups) {
            if (group.Span.Start <= at && at < group.Span.End)
                inner = group; // the groups are in the order of the source, so a later one lies deeper
        }
        return inner;
    }

    private string OperatorText(Chain chain, int at) => Source[chain.Operators[at].Start..PipeEnd(chain.Operators[at].End)];

    private string RawLabel(SourceSpan label) {
        (int start, int end) = (label.Start, label.End);
        while (start > 0 && end < Source.Length && Source[start - 1] is '"' or '`' && Source[end] == Source[start - 1])
            (start, end) = (start - 1, end + 1);
        return Source[start..end];
    }

    private static Shape ShapeOf(string kind) => Array.Find(Kinds.Shapes, shape => shape.Id == kind);

    private static FlowchartNodeProperty? LastProperty(SyntaxNode node) {
        FlowchartNodeProperty? last = null;
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.FlowchartNodeProperty)
                last = child.As<FlowchartNodeProperty>();
        }
        return last;
    }

    private int ValueEnd(FlowchartNodeProperty property) =>
        property.ValueSpan.End is var end && end < Source.Length && property.HasQuotedValue && Source[end] is '"' or '\'' ? end + 1 : end;

    private int HeaderEnd(Element group) {
        int end = Source.IndexOfAny(['\n', ';'], Math.Max(group.LabelSpan.End, group.Node.As<FlowchartSubgraph>().AsNode.IdSpan.End));
        return end < 0 ? group.Span.End : end > 0 && Source[end - 1] == '\r' ? end - 1 : end;
    }

    /// <summary>Where the <c>|text|</c> behind an operator ends, or <paramref name="at"/> without one.</summary>
    private int PipeEnd(int at) {
        int open = at;
        while (open < Source.Length && Source[open] is ' ' or '\t')
            open++;
        if (open == Source.Length || Source[open] != '|')
            return at;
        bool quoted = false;
        for (int i = open + 1; i < Source.Length; i++) {
            if (Source[i] == '"')
                quoted = !quoted;
            else if (Source[i] == '|' && !quoted)
                return i + 1;
        }
        return at;
    }

    private void ReadChains() {
        FlowchartDiagram diagram = Model.Diagram.As<FlowchartDiagram>();
        int at = Math.Max(diagram.KeywordSpan.End, diagram.DirectionSpan.End);
        var operators = new List<SourceSpan>();
        foreach (Link link in Model.Links) {
            if (!_linksAt.TryGetValue(link.OperatorSpan.Start, out List<Link>? links)) {
                _linksAt.Add(link.OperatorSpan.Start, links = []);
                operators.Add(link.OperatorSpan);
            }
            links.Add(link);
        }
        operators.Sort((a, b) => a.Start.CompareTo(b.Start));
        // Lines the tree knows as something else than nodes and links.
        var others = new List<SourceSpan>();
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind is not (SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph or SyntaxKind.FlowchartEdge or SyntaxKind.FlowchartNodeProperty) && !node.Span.IsEmpty && node.Parent.Kind is SyntaxKind.FlowchartDiagram or SyntaxKind.FlowchartSubgraph)
                others.Add(node.Span);
        }
        others.Sort((a, b) => a.Start.CompareTo(b.Start));
        int nextOperator = 0, nextOther = 0;
        while (at < Source.Length) {
            if (char.IsWhiteSpace(Source[at]) || Source[at] == ';') {
                at++;
                continue;
            }
            while (nextOther < others.Count && others[nextOther].End <= at)
                nextOther++;
            if (nextOther < others.Count && others[nextOther].Start <= at) {
                at = others[nextOther].End;
                continue;
            }
            ReadOnlySpan<char> rest = Source.AsSpan(at);
            int word = 0;
            while (word < rest.Length && char.IsAsciiLetter(rest[word]))
                word++;
            bool alone = word == rest.Length || char.IsWhiteSpace(rest[word]) || rest[word] == ';';
            if (rest.StartsWith("%%") || (alone && rest[..word] is "subgraph" or "end" or "direction" or "style" or "linkStyle" or "classDef" or "class" or "click" or "accTitle" or "accDescr")) {
                int line = rest.IndexOf('\n');
                int stop = rest.StartsWith("end") || !rest.StartsWith("%%") ? rest.IndexOf(';') : -1;
                int length = stop >= 0 && (line < 0 || stop < line) ? stop : line < 0 ? rest.Length : line;
                if (rest.StartsWith("direction"))
                    _directions.Add(new(at, rest[..length].TrimEnd().Length));
                at += length;
                continue;
            }
            while (nextOperator < operators.Count && operators[nextOperator].Start < at)
                nextOperator++;
            at = ReadChain(at, operators, ref nextOperator);
        }
    }

    private int ReadChain(int start, List<SourceSpan> operators, ref int next) {
        var chain = new Chain(start, [[]], []);
        int at = start;
        while (at < Source.Length) {
            int nodeStart = at;
            Mention node = ReadMention(ref at);
            if (at == nodeStart)
                return at + 1; // not a node: go on behind it
            chain.Groups[^1].Add(node);
            int after = at;
            while (after < Source.Length && char.IsWhiteSpace(Source[after]))
                after++;
            if (next < operators.Count && operators[next].Start >= at && Source.AsSpan(at, operators[next].Start - at) is var between
                && (between.IsWhiteSpace() || new FlowchartEdgeId(between).IsId)) {
                chain.Operators.Add(operators[next]);
                chain.Groups.Add([]);
                at = SkipBlanks(PipeEnd(operators[next++].End));
            }
            else if (after < Source.Length && Source[after] == '&' && !Source.AsSpan(at, after - at).Contains('\n')) {
                at = SkipBlanks(after + 1);
            }
            else {
                break;
            }
        }
        if (chain.Groups[^1].Count > 0)
            _chains.Add(chain);
        foreach (List<Mention> nodes in chain.Groups) {
            foreach (Mention node in nodes)
                _mentions[node.Id] = _mentions.GetValueOrDefault(node.Id) + (Holds(chain, node.Id) ? 1 : 0);
        }
        return at;
    }

    private int SkipBlanks(int at) {
        while (at < Source.Length && char.IsWhiteSpace(Source[at]))
            at++;
        return at;
    }

    private Mention ReadMention(ref int at) {
        int start = at;
        while (at < Source.Length && !char.IsWhiteSpace(Source[at]) && Source[at] is not ('[' or '(' or '{' or '>' or '&' or ';' or '|' or '"')
            && !Source.AsSpan(at).StartsWith(":::") && !Source.AsSpan(at).StartsWith("@{") && !IsOperator(at)) {
            at++;
        }

        int idEnd = at;
        if (at < Source.Length && at > start && Source[at] is '[' or '(' or '{' or '>')
            at = Closed(at);
        int shapeEnd = at;
        while (at < Source.Length && at > start) {
            if (Source.AsSpan(at).StartsWith("@{")) {
                at = Closed(at + 1);
            }
            else if (Source.AsSpan(at).StartsWith(":::")) {
                at += 3;
                while (at < Source.Length && (char.IsLetterOrDigit(Source[at]) || Source[at] is '_' or '-' or ','))
                    at++;
            }
            else {
                break;
            }
        }
        return new(Source[start..idEnd], start, idEnd, shapeEnd, at);
    }

    private bool IsOperator(int at) => _linksAt.ContainsKey(at);

    /// <summary>Behind the bracket that closes the one at <paramref name="at"/>; quoted text does not count.</summary>
    private int Closed(int at) {
        int depth = 0;
        bool quoted = false, flag = Source[at] == '>';
        for (int i = at; i < Source.Length; i++) {
            char value = Source[i];
            if (value == '"')
                quoted = !quoted;
            else if (quoted)
                continue;
            else if (value is '[' or '(' or '{' || (flag && i == at))
                depth++;
            else if (value is ']' or ')' or '}' && --depth == 0)
                return i + 1;
        }
        return Source.Length;
    }

    /// <summary>The <c>e1@</c> before an operator.</summary>
    private readonly ref struct FlowchartEdgeId(ReadOnlySpan<char> text) {
        public bool IsId { get; } = text.TrimEnd().EndsWith("@") && !text.Trim().ContainsAny(" \t\n;&");
    }
}
