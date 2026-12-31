using System.Collections.ObjectModel;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Suggestions;

/// <summary>
/// Something that can be added to a type whose elements are its statements. A line may have <c>{text}</c>, <c>{id}</c> for a new id,
/// <c>{in}</c> for the group of an architecture, <c>{frame}</c> for the next number, <c>{values}</c> for as many numbers as the others
/// have, <c>{one}</c> and <c>{two}</c> for elements that are there, and a line feed. The first line that reads back as asked is taken.
/// </summary>
/// <param name="Id">What an edit names it by.</param>
/// <param name="Name">Its name for people.</param>
/// <param name="Kind">The <see cref="Element.Kind"/> it becomes.</param>
/// <param name="In">The kinds it can stand in, with a space between; <c>!</c> before them when it has to stand in one.</param>
/// <param name="Lines">The ways to write it.</param>
internal sealed record Offer(string Id, string Name, string Kind, string In, params string[] Lines) {
    public bool NeedsParent => In is ['!', ..];
    public bool FitsIn(string kind) => Array.IndexOf(_in, kind) >= 0;
    private readonly string[] _in = In.TrimStart('!').Split(' ', StringSplitOptions.RemoveEmptyEntries);
    /// <summary>What <c>{one}</c> and <c>{two}</c> are.</summary>
    public string Names { get; init; } = "";
    /// <summary>Whether its id is what it is called, so that the id is made of the text.</summary>
    public bool ShowsId { get; init; }
}

/// <summary>A kind of link: the whole statement, without a text and with one. An empty <paramref name="Labelled"/> takes no text.</summary>
internal sealed record LinkOffer(string Id, string Name, string Plain, string Labelled = "");

/// <summary>The one table of what the types without an edit class of their own offer to add, and how their elements are linked.</summary>
internal static class Offers {
    /// <param name="Elements">What can be added.</param>
    /// <param name="Links">How two elements are linked; none for a type without links.</param>
    /// <param name="Ends">The kinds of element that a link joins, with a space between.</param>
    internal sealed record Set(Offer[] Elements, LinkOffer[] Links, string Ends = "") {
        public DiagramKind[] Kinds { get; } = Array.ConvertAll(Elements, offer => new DiagramKind(offer.Id, offer.Name));
        public DiagramKind[] LinkKinds { get; } = Array.ConvertAll(Links, offer => new DiagramKind(offer.Id, offer.Name));
        private readonly string[] _ends = Ends.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        public bool IsEnd(string kind) => Array.IndexOf(_ends, kind) >= 0;
    }

    private static readonly Set None = new([], []);

    /// <summary>The kinds that an element can be moved into: where it says the same thing there; an empty one is the diagram itself.</summary>
    public static ReadOnlyCollection<string> Homes(string type, string kind) => (type, kind) switch {
        ("mindmap", "topic") => s_topic,
        ("ishikawa", "cause") => s_cause,
        ("treeview", "entry") => s_entry,
        ("treemap", "part") => s_part,
        ("kanban", "card") => s_column,
        ("timeline", "event") => s_period,
        ("timeline", "period") or ("journey" or "gantt", "task") => s_section,
        ("cynefin", "item") => s_domain,
        ("agentflow", "step") => s_flow,
        ("c4", "element" or "boundary") or ("usecase", "element") => s_boundary,
        ("architecture", "service" or "junction" or "group") or ("block", "block" or "group" or "space") => s_group,
        _ => ReadOnlyCollection<string>.Empty,
    };

    private static readonly ReadOnlyCollection<string> s_topic = ["topic"], s_cause = ["cause"], s_entry = ["entry", ""], s_part = ["part", ""], s_column = ["column"], s_period = ["period"], s_section = ["section"],
        s_domain = ["domain"], s_flow = ["flow", ""], s_boundary = ["boundary", ""], s_group = ["group", ""];

    /// <summary>Whether something can be added in an element: a part of a treemap has a value or parts.</summary>
    public static bool Holds(Set offers, in Element element) => !(element.Kind == "part" && element.Values is not null) && Fitting(offers, element.Kind) is not null;

    /// <summary>What is added in an element when nothing else is said.</summary>
    public static Offer? Fitting(Set offers, string kind) {
        foreach (Offer offer in offers.Elements) {
            if (offer.FitsIn(kind))
                return offer;
        }
        return null;
    }

    public static Set Of(string type) => s_types.GetValueOrDefault(type, None);

    private static Offer Macro(string macro, string name) => new(macro, name, "element", "boundary", macro + "({id}, \"{text}\")");
    private static Offer Boundary(string macro, string name) =>
        // Mermaid reads no empty one, so it starts with something in it.
        new(macro, name, "boundary", "boundary", macro + "({id}, \"{text}\") {\n  System({id}System, \"New system\")\n}");
    private static Offer Requirement(string keyword, string name) => new(keyword, name, "requirement", "", keyword + " {text} {\n}", keyword + " \"{text}\" {\n}");
    private static Offer Step(string shape, string name) => new(shape, name, "step", "flow", "{id}[\"{text}\"]@{ shape: " + shape + " }");
    private static Offer Frame(string keyword, string name) => new(keyword, name, "frame", "", "tf {frame} " + keyword + " {text}");
    private static Offer Domain(string name) => new(name, char.ToUpperInvariant(name[0]) + name[1..], "domain", "", name);
    private static LinkOffer Relation(string word, string name) => new(word, name, "{from} - " + word + " -> {to}");
    private static LinkOffer Edge(string arrow, string name) => new(arrow, name, "{from} " + arrow + " {to}", "{from} " + arrow + "|\"{text}\"| {to}");

    private static readonly Dictionary<string, Set> s_types = new(StringComparer.Ordinal) {
        ["architecture"] = new([
            new("service", "Service", "service", "group", "service {id}(server)[{text}]{in}", "service {id}(server)[\"{text}\"]{in}"),
            new("database", "Database", "service", "group", "service {id}(database)[{text}]{in}", "service {id}(database)[\"{text}\"]{in}"),
            new("disk", "Disk", "service", "group", "service {id}(disk)[{text}]{in}", "service {id}(disk)[\"{text}\"]{in}"),
            new("internet", "Internet", "service", "group", "service {id}(internet)[{text}]{in}", "service {id}(internet)[\"{text}\"]{in}"),
            new("junction", "Junction", "junction", "group", "junction {id}{in}"),
            new("group", "Group", "group", "group", "group {id}(cloud)[{text}]{in}", "group {id}(cloud)[\"{text}\"]{in}"),
        ], [
            new("-->", "Arrow", "{from}:R --> L:{to}", "{from}:R -[{text}]-> L:{to}"),
            new("--", "Line", "{from}:R -- L:{to}", "{from}:R -[{text}]- L:{to}"),
            new("<-->", "Arrow both ways", "{from}:R <--> L:{to}", "{from}:R <-[{text}]-> L:{to}"),
            new("<--", "Arrow back", "{from}:R <-- L:{to}", "{from}:R <-[{text}]- L:{to}"),
        ], "service junction"),
        ["block"] = new([
            new("block", "Block", "block", "group", "{id}[\"{text}\"]"),
            new("rounded", "Rounded block", "block", "group", "{id}(\"{text}\")"),
            new("circle", "Circle", "block", "group", "{id}((\"{text}\"))"),
            new("diam", "Decision", "block", "group", "{id}{\"{text}\"}"),
            new("cyl", "Database", "block", "group", "{id}[(\"{text}\")]"),
            new("group", "Group", "group", "group", "block:{id}\n  {id}Block[\"{text}\"]\nend") { ShowsId = true },
            new("space", "Empty place", "space", "group", "space"),
        ], [
            new("-->", "Arrow", "{from} --> {to}", "{from} -- \"{text}\" --> {to}"),
            new("---", "Line", "{from} --- {to}", "{from} -- \"{text}\" --- {to}"),
            new("-.->", "Dotted arrow", "{from} -.-> {to}", "{from} -. \"{text}\" .-> {to}"),
            new("==>", "Thick arrow", "{from} ==> {to}", "{from} == \"{text}\" ==> {to}"),
            new("--o", "Circle", "{from} --o {to}", "{from} -- \"{text}\" --o {to}"),
            new("--x", "Cross", "{from} --x {to}", "{from} -- \"{text}\" --x {to}"),
        ], "block"),
        ["requirement"] = new([
            Requirement("requirement", "Requirement"), Requirement("functionalRequirement", "Functional requirement"), Requirement("interfaceRequirement", "Interface requirement"),
            Requirement("performanceRequirement", "Performance requirement"), Requirement("physicalRequirement", "Physical requirement"), Requirement("designConstraint", "Design constraint"),
            Requirement("element", "Element"),
        ], [
            Relation("satisfies", "Satisfies"), Relation("contains", "Contains"), Relation("copies", "Copies"), Relation("derives", "Derives"), Relation("verifies", "Verifies"),
            Relation("refines", "Refines"), Relation("traces", "Traces"),
        ], "requirement"),
        ["c4"] = new([
            Macro("Person", "Person"), Macro("System", "System"), Macro("Container", "Container"), Macro("Component", "Component"),
            Boundary("Boundary", "Boundary"), Macro("SystemDb", "Database system"), Macro("ContainerDb", "Database"), Macro("Person_Ext", "Person from outside"),
            Macro("System_Ext", "System from outside"), Macro("SystemQueue", "Queue system"), Macro("ContainerQueue", "Queue"), Boundary("System_Boundary", "System boundary"),
            Boundary("Enterprise_Boundary", "Enterprise boundary"),
        ], [
            new("Rel", "Arrow", "Rel({from}, {to}, \"\")", "Rel({from}, {to}, \"{text}\")"),
            new("BiRel", "Arrow both ways", "BiRel({from}, {to}, \"\")", "BiRel({from}, {to}, \"{text}\")"),
            new("Rel_U", "Arrow up", "Rel_U({from}, {to}, \"\")", "Rel_U({from}, {to}, \"{text}\")"),
            new("Rel_D", "Arrow down", "Rel_D({from}, {to}, \"\")", "Rel_D({from}, {to}, \"{text}\")"),
            new("Rel_L", "Arrow left", "Rel_L({from}, {to}, \"\")", "Rel_L({from}, {to}, \"{text}\")"),
            new("Rel_R", "Arrow right", "Rel_R({from}, {to}, \"\")", "Rel_R({from}, {to}, \"{text}\")"),
        ], "element"),
        ["usecase"] = new([
            new("actor", "Actor", "element", "", "actor {id}(\"{text}\")", "actor \"{text}\""),
            new("usecase", "Use case", "element", "boundary", "{id}(\"{text}\")"),
            new("boundary", "System", "boundary", "", "systemBoundary {id}[\"{text}\"]\nend"),
        ], [
            new("-->", "Arrow", "{from} --> {to}", "{from} -- \"{text}\" --> {to}"),
            new("--", "Line", "{from} -- {to}", "{from} -- \"{text}\" -- {to}"),
            new("include", "Includes", "{from} ..> : include {to}"),
            new("extend", "Extends", "{from} ..> : extend {to}"),
            new("--|>", "Is a kind of", "{from} --|> {to}"),
        ], "element"),
        ["agentflow"] = new([
            Step("input", "Input"), Step("action", "Action"), Step("tool", "Tool"), Step("decision", "Decision"),
            new("flow", "Flow", "flow", "flow", "flow {id}[\"{text}\"]\nend"),
        ], [
            // Mermaid reads no other arrow here.
            Edge("-->", "Arrow"),
        ], "step"),
        ["eventmodeling"] = new([Frame("ui", "Screen"), Frame("cmd", "Command"), Frame("evt", "Event"), Frame("rmo", "Read model"), Frame("pcr", "Processor")],
            [new("->>", "Comes from", "{to} ->> {from}")], "frame"),
        ["wardley"] = new([
            new("component", "Component", "component", "", "component {text} [0.5, 0.5]", "component \"{text}\" [0.5, 0.5]"),
            new("anchor", "Anchor", "component", "", "anchor {text} [0.95, 0.5]", "anchor \"{text}\" [0.95, 0.5]"),
            new("note", "Note", "note", "", "note \"{text}\" [0.1, 0.1]"),
        ], [
            new("->", "Link", "{from} -> {to}", "{from} -> {to}; {text}"),
            new("-.->", "Dotted link", "{from} -.-> {to}", "{from} -.-> {to}; {text}"),
        ], "component"),
        ["sankey"] = new([new("node", "Node", "node", "", "{one},{text},1", "{one},\"{text}\",1", "{text},{text} 2,1", "\"{text}\",\"{text} 2\",1") { Names = "node" }],
            [new("flow", "Flow", "{from},{to},1", "{from},{to},{text}")], "node"),
        ["cynefin"] = new([
            new("item", "Item", "item", "!domain", "\"{text}\""), Domain("complex"), Domain("complicated"), Domain("clear"), Domain("chaotic"), Domain("confusion"),
        ], [new("-->", "Moves to", "{from} --> {to}", "{from} --> {to} : \"{text}\"")], "domain"),
        ["git"] = new([
            new("commit", "Commit", "commit", "", "commit id: \"{text}\""),
            new("branch", "Branch", "branch", "", "branch {id}") { ShowsId = true },
            new("checkout", "Go to a branch", "checkout", "", "checkout {one}", "checkout main") { Names = "branch" },
            new("merge", "Merge", "merge", "", "merge {one}", "merge main") { Names = "branch" },
        ], []),
        ["gantt"] = new([
            new("task", "Task", "task", "section", "{text} :1d", "{text} :2026-01-01, 1d"),
            new("milestone", "Milestone", "task", "section", "{text} :milestone, 0d", "{text} :milestone, 2026-01-01, 0d"),
            new("section", "Section", "section", "", "section {text}"),
        ], []),
        ["zenuml"] = new([new("participant", "Participant", "participant", "", "{id}", "@Actor {id}") { ShowsId = true }], [
            new("->", "Message", "{from}->{to}: message", "{from}->{to}: {text}"),
        ], "participant"),
        ["mindmap"] = new([
            new("topic", "Topic", "topic", "!topic", "{id}[{text}]", "{id}[\"{text}\"]"), new("rounded", "Rounded topic", "topic", "!topic", "{id}(\"{text}\")"),
            new("circle", "Circle", "topic", "!topic", "{id}((\"{text}\"))"), new("cloud", "Cloud", "topic", "!topic", "{id})\"{text}\"("), new("root", "Middle", "topic", "", "{id}((\"{text}\"))"),
        ], []),
        ["kanban"] = new([new("card", "Card", "card", "!column", "{id}[{text}]", "{id}[\"{text}\"]"), new("column", "Column", "column", "", "{id}[{text}]", "{id}[\"{text}\"]")], []),
        ["timeline"] = new([
            new("period", "Period", "period", "section", "{text} : New event"), new("event", "Event", "event", "!period", ": {text}"), new("section", "Section", "section", "", "section {text}"),
        ], []),
        ["journey"] = new([new("task", "Task", "task", "section", "{text}: 3: Me"), new("section", "Section", "section", "", "section {text}")], []),
        ["ishikawa"] = new([new("cause", "Cause", "cause", "!cause", "{text}"), new("problem", "Problem", "cause", "", "{text}")], []),
        ["treeview"] = new([new("entry", "Entry", "entry", "entry", "{text}", "\"{text}\"")], []),
        ["treemap"] = new([new("part", "Part", "part", "part", "\"{text}\": 10"), new("section", "Section", "part", "part", "\"{text}\"\n  \"Part\": 10", "\"{text}\"")], []),
        ["pie"] = new([new("slice", "Slice", "slice", "", "\"{text}\" : 10")], []),
        ["quadrant"] = new([new("point", "Point", "point", "", "{text}: [0.5, 0.5]", "\"{text}\": [0.5, 0.5]")], []),
        ["xychart"] = new([new("bar", "Bars", "series", "", "bar \"{text}\" [{values}]"), new("line", "Line", "series", "", "line \"{text}\" [{values}]")], []),
        ["radar"] = new([new("curve", "Curve", "curve", "", "curve {id}[\"{text}\"]{{values}}", "axis {id}A[\"One\"], {id}B[\"Two\"], {id}C[\"Three\"]\ncurve {id}[\"{text}\"]{{values}}")], []),
        ["packet"] = new([new("field", "Field", "field", "", "+8: \"{text}\"")], []),
        ["venn"] = new([new("set", "Set", "set", "", "set {id}[\"{text}\"]"), new("union", "Overlap", "union", "", "union {one},{two}[\"{text}\"]") { Names = "set" }], []),
        ["railroad"] = new([new("rule", "Rule", "rule", "", "{id} = \"{text}\" ;", "<{id}> ::= \"{text}\"", "{id} <- \"{text}\"", "{id} = \"{text}\"", "{id} = terminal(\"{text}\") ;") { ShowsId = true }], []),
        ["json"] = new([new("member", "Key", "member", "member", "\"{text}\": \"\"", "{text}: \"\"")], []),
    };

    /// <summary>The names of the two that a link joins, in the order of its direction; empty for what is no link here.</summary>
    public static (SourceSpan From, SourceSpan To) Ends(SyntaxNode node) => node.Kind switch {
        SyntaxKind.FlowchartEdge => (node.As<FlowchartEdge>().From.IdSpan, node.As<FlowchartEdge>().To.IdSpan),
        SyntaxKind.EventModelingSource => (node.As<EventModelingSource>().IdSpan, node.Parent.As<EventModelingFrame>().IdSpan),
        SyntaxKind.ZenUmlStatement when node.As<ZenUmlStatement>() is var message && message.TryGetFrom(out ZenUmlParticipant from) && message.TryGetTo(out ZenUmlParticipant to) => (from.NameSpan, to.NameSpan),
        SyntaxKind.ArchitectureEdge or SyntaxKind.BlockEdge or SyntaxKind.C4Relationship or SyntaxKind.RequirementRelationship or SyntaxKind.UsecaseRelation or SyntaxKind.WardleyLink
            or SyntaxKind.SankeyLink => Items.References(node),
        SyntaxKind.CynefinTransition => (node.As<Mermaid.Diagrams.Cynefin.CynefinTransition>().FromSpan, node.As<Mermaid.Diagrams.Cynefin.CynefinTransition>().ToSpan),
        _ => default,
    };

    /// <summary>Finds the links between the elements of a model.</summary>
    public static void ReadLinks(SourceModel model) {
        string source = model.Document.Source;
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        var lines = new Dictionary<SyntaxNode, int>();
        for (int i = 0; i < model.Elements.Count; i++) {
            Element element = model.Elements[i];
            if ((element.Actions & DiagramElementActions.Connect) != 0)
                known.TryAdd(Bare(ItemEdit.Written(model, element)), element.Id);
            if (element.Kind == "link")
                lines.TryAdd(element.Node, i);
        }
        foreach (SyntaxNode node in model.Nodes) {
            (SourceSpan from, SourceSpan to) = Ends(node);
            if (from.IsEmpty || to.IsEmpty || !known.TryGetValue(Bare(from.Of(source).ToString()), out string? first) || !known.TryGetValue(Bare(to.Of(source).ToString()), out string? second))
                continue;
            Items.TryRead(node, out Item item);
            SourceSpan label = SourceModel.Bare(source, item.Text), line = Between(source, node, from, to), span = node.Span;
            if (node.Kind == SyntaxKind.EventModelingSource && source.LastIndexOf("->>", from.Start, StringComparison.Ordinal) is >= 0 and var arrow)
                span = SourceSpan.FromBounds(arrow, from.End);
            // A text can be given to a link that has none.
            if (label.IsEmpty && lines.TryGetValue(node, out int at) && Kind(model, node, line, label) is var kind
                && Array.Exists(model.Offers.Links, offer => offer.Id == kind && offer.Labelled.Length > 0)) {
                model.Elements[at] = model.Elements[at] with { Actions = model.Elements[at].Actions | DiagramElementActions.Rename };
            }

            model.Links.Add(new(model.Links.Count, first, second, label.IsEmpty ? "" : SourceModel.Decode(label.Of(source)), Kind(model, node, line, label), span, line, label, node));
        }

        static string Bare(string name) {
            return SourceModel.Bare(name, new(0, name.Length)).Of(name).ToString();
        }
    }

    /// <summary>What is written between the two names, without the quotes around those.</summary>
    private static SourceSpan Between(string source, SyntaxNode node, SourceSpan from, SourceSpan to) {
        if (node.Kind == SyntaxKind.FlowchartEdge) {
            FlowchartEdge edge = node.As<FlowchartEdge>();
            int stop = edge.HasLabel && edge.LabelSpan.Start >= edge.OperatorSpan.End && source.IndexOf('|', edge.LabelSpan.End) is >= 0 and var bar ? bar + 1 : edge.OperatorSpan.End;
            int start = edge.OperatorSpan.Start;
            while (start > 0 && source[start - 1] is ' ' or '\t')
                start--;
            while (stop < source.Length && source[stop] is ' ' or '\t')
                stop++;
            return SourceSpan.FromBounds(start, stop);
        }
        if (node.Kind == SyntaxKind.ArchitectureEdge && source.IndexOf(':', from.End) is >= 0 and var side && source.LastIndexOf(':', to.Start) is var other && other > side + 2)
            return SourceSpan.FromBounds(side + 2, other - 1);
        (SourceSpan first, SourceSpan second) = from.Start <= to.Start ? (from, to) : (to, from);
        int a = first.End, b = second.Start;
        if (a < b && first.Start > 0 && source[first.Start - 1] is '"' or '\'' && source[a] == source[first.Start - 1])
            a++;
        if (b > a && source[b - 1] is '"' or '\'')
            b--;
        return a <= b ? SourceSpan.FromBounds(a, b) : default;
    }

    // The kind whose line, without the text on it, is the one that is written; what no kind here is shows as it is written.
    private static string Kind(SourceModel model, SyntaxNode node, SourceSpan line, SourceSpan label) {
        string source = model.Document.Source;
        if (model.Offers.Links.Length == 1)
            return model.Offers.Links[0].Id;
        if (model.Type == "c4")
            return node.Text[..Math.Max(0, node.Text.IndexOf('('))].Trim().ToString();
        string written = Signs(label.IsEmpty || label.Start < line.Start || label.End > line.End ? line.Of(source) : $"{source.AsSpan(line.Start, label.Start - line.Start)}{source.AsSpan(label.End, line.End - label.End)}");
        foreach (LinkOffer offer in model.Offers.Links) {
            foreach (string form in (string[])[offer.Plain, offer.Labelled]) {
                if (form.Length > 0 && Signs(form[(form.IndexOf("{from}", StringComparison.Ordinal) + 6)..form.IndexOf("{to}", StringComparison.Ordinal)].Replace("{text}", "", StringComparison.Ordinal)) == written)
                    return offer.Id;
            }
        }
        return written;
    }

    // Without spaces, quotes and the sides of an architecture.
    private static string Signs(ReadOnlySpan<char> line) {
        line = line.Trim();
        if (line is [':', 'L' or 'R' or 'T' or 'B' or 'l' or 'r' or 't' or 'b', ..])
            line = line[2..];
        if (line is [.., 'L' or 'R' or 'T' or 'B' or 'l' or 'r' or 't' or 'b', ':'])
            line = line[..^2];
        var signs = new System.Text.StringBuilder(line.Length);
        foreach (char c in line) {
            if (c is not (' ' or '\t' or '"' or '\''))
                signs.Append(c);
        }
        return signs.ToString();
    }
}
