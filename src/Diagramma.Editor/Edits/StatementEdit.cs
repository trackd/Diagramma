using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>Changes a class, state or entity relationship diagram: one statement for each link, and the tree knows them all.</summary>
internal class StatementEdit(SourceModel model) : SourceEdit(model) {
    /// <summary>What a statement does with the elements it names: a link and a declaration bring them into being, the rest is about one that is there.</summary>
    protected enum Role { Link, Declares, About }

    protected readonly record struct Statement(SyntaxNode Node, Role Role, string First, string Second);

    private List<Statement>? _statements;

    protected List<Statement> Statements => _statements ??= Read();

    private List<Statement> Read() {
        var read = new List<Statement>();
        foreach (Link link in Model.Links)
            read.Add(new(link.Node, Role.Link, link.From, link.To));
        foreach (SyntaxNode node in Model.Nodes) {
            (Role role, SourceSpan id) = node.Kind switch {
                SyntaxKind.ClassDeclaration => (Role.Declares, node.As<ClassDeclaration>().IdSpan),
                SyntaxKind.StateDeclaration => (Role.Declares, node.As<StateDeclaration>().IdSpan),
                SyntaxKind.StateDescription => (Role.Declares, node.As<StateDescription>().IdSpan),
                SyntaxKind.EntityDeclaration => (Role.Declares, node.As<EntityDeclaration>().NameSpan),
                SyntaxKind.SequenceParticipant when node.As<SequenceParticipant>() is { IsImplicit: false } declared => (Role.Declares, declared.IdSpan),
                SyntaxKind.ClassNote => (Role.About, node.As<ClassNote>().TargetSpan),
                SyntaxKind.StateNote => (Role.About, node.As<StateNote>().TargetSpan),
                SyntaxKind.SequenceActivation => (Role.About, node.As<SequenceActivation>().IdSpan),
                SyntaxKind.SequenceDestroy => (Role.About, node.As<SequenceDestroy>().IdSpan),
                _ => default,
            };
            string name = id.Of(Source).Trim("\"`").ToString();
            // Members and annotations stand in the class or name it.
            if (node.Kind == SyntaxKind.ClassMember && node.Parent.Kind != SyntaxKind.ClassDeclaration)
                (role, name) = (Role.About, node.As<ClassMember>().Owner.Id.ToString());
            else if (node.Kind == SyntaxKind.ClassAnnotation && node.Parent.Kind != SyntaxKind.ClassDeclaration)
                (role, name) = (Role.About, node.As<ClassAnnotation>().Owner.Id.ToString());
            else if (node.Kind == SyntaxKind.ClassReferenceStatement)
                (role, name) = (Role.About, node.Text.Trim().ToString());
            if (name.Length > 0)
                read.Add(new(node, role, name, name));
        }
        return read;
    }

    protected static bool IsMarker(string id) => id.StartsWith("[*]", StringComparison.Ordinal);

    protected static SourceSpan IdSpan(Element element) => element.Node.Kind switch {
        SyntaxKind.SequenceParticipant => element.Node.As<SequenceParticipant>().IdSpan,
        SyntaxKind.ClassNamespace => element.Node.As<ClassNamespace>().NameSpan,
        SyntaxKind.EntitySubgraph => element.Node.As<EntitySubgraph>().NameSpan,
        SyntaxKind.StateComposite => HeaderId(element),
        _ => element.Span,
    };

    // The tree gives the place where the state is first named, which may be a link before `state X {`.
    private static SourceSpan HeaderId(Element element) {
        SourceSpan span = element.Node.Span;
        int from = span.Start <= element.LabelSpan.Start && element.LabelSpan.End < span.End ? element.LabelSpan.End - span.Start : 0;
        ReadOnlySpan<char> text = element.Node.Text;
        int brace = from + Math.Max(0, text[from..].IndexOf('{'));
        int at = text[from..brace].LastIndexOf(element.Id);
        return at < 0 ? element.Node.As<StateComposite>().State.IdSpan : new(span.Start + from + at, element.Id.Length);
    }

    /// <summary>The id with the quotes or backticks the source writes it in.</summary>
    protected override string Written(string id) {
        if (IsMarker(id))
            return "[*]";
        if (IsPlainId(id) || !Model.TryFind(id, out Element element))
            return id;
        SourceSpan span = IdSpan(element);
        return span.Start > 0 && Source[span.Start - 1] is var quote and ('"' or '`') && span.Of(Source).SequenceEqual(id) ? $"{quote}{id}{quote}" : span.Of(Source).ToString();
    }

    protected override string End(string? id) =>
        Model.Type == "state" && id is not null && IsMarker(id) && Scope(id, out _) ? id : base.End(id);

    /// <summary>The composite of a start or an end; false when there is none of that name.</summary>
    private bool Scope(string marker, out Element? group) {
        group = null;
        if (Model.TryFind(marker, out Element known)) {
            if (known.Group is { } inside && Model.TryFindGroup(inside, out Element holds))
                group = holds;
            return true;
        }
        string name = marker.StartsWith("[*]start", StringComparison.Ordinal) ? marker[8..] : marker.StartsWith("[*]end", StringComparison.Ordinal) ? marker[6..] : "?";
        if (name.StartsWith('@') && Model.TryFindGroup(name[1..], out Element named))
            group = named;
        return name.Length == 0 || group is not null;
    }

    protected override void Add(string id, string? label, string? kind, Element? group) {
        string name = string.IsNullOrEmpty(label) ? id : label, written = Inside(name), quoted = name == id ? "" : $"[\"{written}\"]";
        bool isGroup = kind == "group";
        kind = isGroup ? kind! : KnownKind(kind, Kinds.Of(Model.Type).Elements[0].Id);
        string line = (Model.Type, isGroup) switch {
            ("class", true) => $"namespace {id}{quoted} {{{Eol}}}",
            ("class", false) => $"class {id}{quoted}" + (kind == "class" ? "" : $" {{{Eol}  <<{kind}>>{Eol}}}"),
            ("er", true) => $"subgraph {id}{(name == id ? "" : " " + quoted)}{Eol}end",
            ("er", false) => id + quoted,
            (_, true) => (name == id ? $"state {id}" : $"state \"{written}\" as {id}") + $" {{{Eol}}}",
            _ => kind != "state" ? $"state {id} <<{kind}>>" : name == id ? id : $"state \"{written}\" as {id}",
        };
        // What a start leads to is in the same state as the start.
        if (Beside is { } start && IsMarker(start))
            InsertBeside(start, line);
        else
            InsertLine(line, group);
        SelectLast(quoted.Length > 0 && line.Contains(written, StringComparison.Ordinal) ? written : id);
    }

    protected override void Connect(string from, string to, string? kind, string? label) {
        if (from.StartsWith("[*]end", StringComparison.Ordinal))
            throw new EditException("Nothing goes on from an end.");
        if (to.StartsWith("[*]start", StringComparison.Ordinal))
            throw new EditException("Nothing leads to a start.");
        string text = string.IsNullOrEmpty(label) ? Model.Type == "er" ? " : \"\"" : "" : " : " + LabelText.AfterColon(Model.Type, label);
        string line = $"{Written(from)} {KnownLink(kind)} {Written(to)}{text}";
        string marker = IsMarker(from) ? from : to;
        if (Model.Type != "state" || (!IsMarker(marker) && Group(from) != Group(to))) {
            InsertLine(line, null);
            return;
        }
        if (IsMarker(marker)) {
            _ = Scope(marker, out Element? inside);
            string other = marker == from ? to : from;
            if (inside is not null && !IsMarker(other) && Model.TryFind(other, out _) && Group(other) != inside.Value.Id)
                throw new EditException("A start or an end is for the states beside it.");
            InsertBeside(marker, line, Declaration(other));
            return;
        }
        // States whose first link this is belong to what it is written in.
        InsertLine(line, Group(from) is { } shared && Model.TryFindGroup(shared, out Element around) ? around : null);
    }

    /// <summary>A line in the state, and the region of it, that a start or an end belongs to.</summary>
    private void InsertBeside(string marker, string line, SyntaxNode? declared = null) {
        foreach (Link link in Model.Links) {
            if (link.From == marker || link.To == marker) {
                // The first statement that names a state settles its kind, so a declaration stays before the link.
                InsertAfter(declared is { } state && !state.As<StateDeclaration>().StereotypeSpan.IsEmpty && state.Parent == link.Node.Parent && state.Span.Start > link.Span.Start ? state.Span : link.Span, line);
                return;
            }
        }
        _ = Scope(marker, out Element? group);
        InsertLine(line, group);
    }

    private string? Group(string id) => Model.TryFind(id, out Element element) ? element.Group : null;

    /// <summary>A line of its own behind a statement, in the same block and as far in.</summary>
    protected void InsertAfter(SourceSpan statement, string line) {
        string indent = Eol + IndentAt(statement.Start);
        int rest = Rest(statement.End);
        if (rest < 0)
            Insert(statement.End, indent + line);
        else if (_parted == rest)
            Insert(rest, line + indent);
        else
            Replace(Source.AsSpan(0, rest).TrimEnd().Length, rest, indent + line + indent);
        _parted = rest;
    }

    // The statement that has got a line of its own, so that a second insertion before it does not take the blank again.
    private int _parted = -1;

    /// <summary>Where the next statement on the same line starts, or -1.</summary>
    private int Rest(int at) {
        while (at < Source.Length && Source[at] is ' ' or '\t' or ';' or '\r')
            at++;
        return at == Source.Length || Source[at] == '\n' ? -1 : at;
    }

    /// <summary>Text behind a colon goes on to the end of the line, so what else is there gets a line of its own.</summary>
    private void InsertText(SourceSpan statement, string text) {
        int rest = Model.Type is "class" or "state" ? Rest(statement.End) : -1;
        if (rest < 0)
            Insert(statement.End, text);
        else
            Replace(statement.End, rest, text + Eol + IndentAt(statement.Start));
    }

    protected override void Rename(Element element, string label) {
        if (IsMarker(element.Id) || element.Kind is "choice" or "fork" or "join")
            throw new EditException("This has no text.");
        if (label.Length == 0)
            label = element.Id;
        if (HasPlace(element.LabelSpan)) {
            SetText(element.LabelSpan, label, Model.Type);
            return;
        }
        string written = Inside(label);
        if (element.Kind == "group" && Model.Type == "state") {
            Insert(IdSpan(element).Start, $"\"{written}\" as ");
        }
        else if (element.Kind == "group") {
            Insert(NameEnd(IdSpan(element)), $"{(Model.Type == "er" ? " " : "")}[\"{written}\"]");
        }
        else if (Model.Type == "state") {
            written = LabelText.AfterColon("state", label);
            InsertAfter(Place(element), $"{Written(element.Id)} : {written}");
        }
        else if (Declaration(element.Id) is { } declared) {
            Insert(declared.Kind == SyntaxKind.ClassDeclaration && declared.As<ClassDeclaration>() is { HasGenerics: true } generic
                ? generic.GenericsSpan.End + 1 : NameEnd(declared.Kind == SyntaxKind.ClassDeclaration ? declared.As<ClassDeclaration>().IdSpan : declared.As<EntityDeclaration>().NameSpan), $"[\"{written}\"]");
        }
        else {
            InsertLine($"{(Model.Type == "class" ? "class " : "")}{Written(element.Id)}[\"{written}\"]", null);
        }

        SelectLast(written);
    }

    protected void SetText(SourceSpan old, string label, string type) {
        bool quoted = old.Start > 0 && Source[old.Start - 1] is '"' or '`';
        string written = quoted ? Inside(label, old.Of(Source)) : type is "sequence" or "state" || Source.AsSpan(0, old.Start).TrimEnd().EndsWith(":")
            ? LabelText.AfterColon(type, label, old.Of(Source)) : LabelText.Quoted(label, old.Of(Source));
        Replace(old, written);
        SelectLast(written.Trim('"'));
    }

    private string Inside(string label, ReadOnlySpan<char> old = default) => Model.Type == "er" ? LabelText.Entity(label, old) : LabelText.Inside(label, old);

    private int NameEnd(SourceSpan id) => id.End < Source.Length && Source[id.End] is '"' or '`' ? id.End + 1 : id.End;

    protected SyntaxNode? Declaration(string id) {
        SyntaxNode? found = null;
        foreach (Statement statement in Statements) {
            if (statement.Role == Role.Declares && statement.First == id && statement.Node.Kind != SyntaxKind.StateDescription)
                found ??= statement.Node;
        }
        return found;
    }

    /// <summary>The statement that first names an element.</summary>
    protected SourceSpan Place(Element element) {
        SourceSpan at = IdSpan(element);
        foreach (Statement statement in Statements) {
            if (statement.Node.Span.Start <= at.Start && at.End <= statement.Node.Span.End)
                return statement.Node.Span;
        }
        return at;
    }

    protected override void Change(Element element, string kind) {
        kind = KnownKind(kind, "");
        if (element.Kind == "group" || IsMarker(element.Id))
            throw new EditException("This has no other kind.");
        if (kind == element.Kind)
            return;
        SyntaxNode? declared = Declaration(element.Id);
        if (Model.Type == "state") {
            if (element.Kind != "state" && declared is { } state && state.As<StateDeclaration>() is { StereotypeSpan.IsEmpty: false } typed) {
                if (kind != "state")
                    Replace(typed.StereotypeSpan, $"<<{kind}>>");
                else
                    Replace(NameEnd(typed.IdSpan), typed.StereotypeSpan.End, "");
                return;
            }
            // The first statement that names a state settles its kind.
            SourceSpan place = Place(element);
            string line = $"state {Written(element.Id)} <<{kind}>>";
            bool replaced = false;
            foreach (Statement statement in Statements) {
                // It has no text now, and a text would make it a plain state again.
                if (statement.Role != Role.Declares || statement.First != element.Id)
                    continue;
                if (statement.Node.Span == place)
                    replaced = true;
                else
                    Remove(statement.Node.Span);
            }
            if (replaced)
                Replace(place, line);
            else
                Insert(place.Start, line + Eol + IndentAt(place.Start));
            SelectLast(line);
            return;
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.ClassAnnotation && node.As<ClassAnnotation>() is var written && written.Owner.Id.SequenceEqual(element.Id)) {
                if (kind == "class")
                    Remove(node.Span);
                else
                    Replace(written.NameSpan, kind);
                return;
            }
        }
        if (declared is not { } type) {
            InsertLine($"class {Written(element.Id)} {{{Eol}  <<{kind}>>{Eol}}}", null);
            return;
        }
        string indent = IndentAt(type.Span.Start);
        if (type.As<ClassDeclaration>().HasBody)
            Insert(Source.IndexOf('{', Math.Max(type.As<ClassDeclaration>().IdSpan.End, element.LabelSpan.End)) + 1, $"{Eol}{indent}  <<{kind}>>");
        else
            Insert(type.Span.End, $" {{{Eol}{indent}  <<{kind}>>{Eol}{indent}}}");
    }

    /// <summary>Whether there is a label, or empty quotes or a colon that wait for one.</summary>
    private bool HasPlace(SourceSpan label) => !label.IsEmpty || (label.Start > 0 && (Source[label.Start - 1] == '"' || Source.AsSpan(0, label.Start).TrimEnd().EndsWith(":")));

    protected override void Label(Link link, string label) {
        if (!HasPlace(link.LabelSpan)) {
            if (label.Length == 0)
                return;
            string written = LabelText.AfterColon(Model.Type, label);
            InsertText(link.Span, " : " + written);
            SelectLast(written);
        }
        else if (label.Length > 0) {
            SetText(link.LabelSpan, label, Model.Type);
        }
        else if (Model.Type == "er") {
            Replace(link.LabelSpan, Source[link.LabelSpan.Start - 1] == '"' ? "" : "\"\"");
        }
        else {
            int colon = Source.LastIndexOf(':', link.LabelSpan.Start);
            Replace(Source.AsSpan(0, colon).TrimEnd().Length, link.LabelSpan.End, "");
        }
    }

    protected override void Reverse(Link link) {
        if (IsMarker(link.From) || IsMarker(link.To))
            throw new EditException("Nothing leads to a start, or goes on from an end.");
        (SourceSpan from, SourceSpan to) = Ends(link.Node);
        if (link.Node.Kind == SyntaxKind.ClassRelation && link.Node.As<ClassRelation>() is var relation && (relation.HasFromCardinality || relation.HasToCardinality)) {
            // How many there are belongs to the class it stands at, so it goes with it.
            string gap = Source[from.End..link.OperatorSpan.Start].TrimEnd(), other = Source[link.OperatorSpan.End..to.Start].TrimStart();
            Replace(from.Start, to.End, $"{to.Of(Source)}{(other.Length > 0 ? " " + other.TrimEnd() : "")} {link.OperatorSpan.Of(Source)}{(gap.Length > 0 ? " " + gap.TrimStart() : "")} {from.Of(Source)}");
            return;
        }
        Replace(from, to.Of(Source).ToString());
        Replace(to, from.Of(Source).ToString());
    }

    /// <summary>The two names of a link, with the quotes or backticks round them.</summary>
    protected (SourceSpan From, SourceSpan To) Ends(SyntaxNode node) {
        (SourceSpan from, SourceSpan to) = node.Kind switch {
            SyntaxKind.ClassRelation when node.As<ClassRelation>() is var relation => (relation.FromSpan, relation.ToSpan),
            SyntaxKind.StateTransition when node.As<StateTransition>() is var transition => (transition.FromSpan, transition.ToSpan),
            SyntaxKind.EntityRelationship when node.As<EntityRelationship>() is var relation => (relation.FromSpan, relation.ToSpan),
            _ => (node.As<SequenceMessage>().FromSpan, node.As<SequenceMessage>().ToSpan),
        };
        return (Whole(from), Whole(to));

        SourceSpan Whole(SourceSpan span) {
            return span.Start > 0 && span.End < Source.Length && Source[span.Start - 1] is '"' or '`' && Source[span.End] == Source[span.Start - 1]
            ? new(span.Start - 1, span.Length + 2) : span;
        }
    }

    protected override void Move(Element element, Element? group) {
        if (element.Group == group?.Id)
            return;
        if (IsMarker(element.Id))
            throw new EditException("A start or an end stays with its links.");
        Element? old = element.Group is { } name && Model.TryFindGroup(name, out Element holds) ? holds : null;
        if (element.Kind == "group") {
            if (group is { } target && target.Span.Start >= element.Span.Start && target.Span.End <= element.Span.End)
                throw new EditException("A group cannot stand inside itself.");
            Remove(element.Span);
            InsertLine(element.Span.Of(Source).ToString(), group, IndentAt(element.Span.Start));
            SelectLast(Written(element.Id));
            return;
        }
        bool moved = false, named = false;
        var stay = new HashSet<string>(StringComparer.Ordinal);
        foreach (Statement statement in Statements) {
            if (statement.First != element.Id && statement.Second != element.Id)
                continue;
            SourceSpan span = statement.Node.Span;
            bool inside = old is { } from && from.Span.Start <= span.Start && span.End <= from.Span.End;
            if (statement.Role == Role.Link) {
                named = true;
                if (!inside)
                    continue;
                if (IsMarker(statement.First) || IsMarker(statement.Second))
                    throw new EditException("Its start or end belongs to the group it is in.");
                // A link names both, and would hold the element where it was.
                Remove(span);
                InsertLine(span.Of(Source).ToString(), null, IndentAt(span.Start));
                string other = statement.First == element.Id ? statement.Second : statement.First;
                if (other != element.Id && !Survives(other, gone => (gone.Role == Role.Link && gone.First == element.Id) || gone.Second == element.Id, old))
                    stay.Add(other);
            }
            else if (statement.Role == Role.Declares && statement.Node.Kind != SyntaxKind.StateDescription) {
                Remove(span);
                InsertLine(span.Of(Source).ToString(), group, IndentAt(span.Start));
                SelectLast(Written(element.Id));
                moved = true;
            }
            else if (inside || (group is not null && statement.Node.Kind == SyntaxKind.StateDescription)) {
                Remove(span);
                InsertLine(span.Of(Source).ToString(), group, IndentAt(span.Start));
            }
        }
        foreach (string other in stay)
            InsertLine(Alone(other), old);
        if (!moved && (group is not null || !named)) {
            InsertLine(Alone(element.Id), group);
            SelectLast(Written(element.Id));
        }
        RemoveEmptied(element);
    }

    /// <summary>A namespace cannot be empty, so the one that loses its last class goes, and one round it that has nothing else.</summary>
    private void RemoveEmptied(Element element) {
        while (Model.Type == "class" && element.Group is { } name && Model.TryFindGroup(name, out Element left)) {
            if (Model.Elements.Exists(other => other.Group == name && other.Id != element.Id) || Model.Groups.Exists(other => other.Group == name && other.Id != element.Id))
                return;
            // Mermaid takes no links inside one: what it cannot read stays for its author.
            foreach (Diagnostic diagnostic in Model.Document.Diagnostics) {
                if (diagnostic.Severity == DiagnosticSeverity.Error && left.Span.Start <= diagnostic.Span.Start && diagnostic.Span.Start < left.Span.End)
                    return;
            }
            Remove(left.Span);
            element = left;
        }
    }

    /// <summary>Whether a statement outside those that go still brings the element into being, inside <paramref name="scope"/> if there is one.</summary>
    protected bool Survives(string id, Func<Statement, bool> goes, Element? scope = null) {
        foreach (Statement statement in Statements) {
            if (statement.Role != Role.About && (statement.First == id || statement.Second == id) && !goes(statement)
                && (scope is not { } around || (around.Span.Start <= statement.Node.Span.Start && statement.Node.Span.End <= around.Span.End))) {
                return true;
            }
        }
        return false;
    }

    /// <summary>The statement that is only this element.</summary>
    protected virtual string Alone(string id) => Model.Type == "class" ? $"class {Written(id)}" : Written(id);

    protected override void Delete(Element element) {
        if (element.Kind == "group")
            RemoveFrame(element);
        else
            RemoveEmptied(element);
        Forget(element.Id);
        // Where a group starts and ends goes with it: outside, that would say it of the whole diagram.
        bool isState = Model.Type == "state" && element.Kind == "group";
        string scope = "@" + element.Id, region = scope + "#";
        Take(statement => statement.First == element.Id || statement.Second == element.Id || (isState && (IsOwn(statement.First) || IsOwn(statement.Second))), element.Id);

        bool IsOwn(string id) {
            return IsMarker(id) && (id.EndsWith(scope, StringComparison.Ordinal) || id.Contains(region, StringComparison.Ordinal));
        }
    }

    protected override void Delete(Link link) => Take(statement => statement.Node == link.Node, null);

    /// <summary>Takes statements out. An element that only they name stays, all but <paramref name="without"/>.</summary>
    protected virtual void Take(Func<Statement, bool> goes, string? without) {
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (Statement statement in Statements) {
            if (!goes(statement))
                continue;
            var left = new List<string>();
            if (statement.Role == Role.Link) {
                foreach (string end in (ReadOnlySpan<string>)[statement.First, statement.Second]) {
                    if (end != without && !IsMarker(end) && !Model.TryFindGroup(end, out _) && !kept.Contains(end) && !Survives(end, goes)) {
                        kept.Add(end);
                        left.Add(Alone(end));
                    }
                }
            }
            if (left.Count == 0)
                Remove(statement.Node.Span);
            else
                Replace(statement.Node.Span, string.Join(Eol + IndentAt(statement.Node.Span.Start), left));
        }
    }

    /// <summary>What stands in a group stays; its first and last line go, and what it says of itself.</summary>
    protected virtual void RemoveFrame(Element group) {
        SourceSpan span = group.Span;
        int open = Model.Type == "er" ? Source.IndexOf('\n', span.Start) : Source.IndexOf('{', Math.Max(IdSpan(group).End, group.LabelSpan.End)) + 1;
        int close = span.End - (Model.Type == "er" ? 3 : 1);
        if (open <= 0 || open > close)
            throw new EditException("This change cannot be made here.");
        if (Source.AsSpan(open, close - open).IsWhiteSpace()) {
            Remove(span);
            return;
        }
        Remove(new(span.Start, open - span.Start));
        Remove(new(close, span.End - close));
        int region = -1;
        foreach (SyntaxNode node in group.Node.Children()) {
            if (node.Kind == SyntaxKind.StateRegion) {
                // Outside a state there are no regions, so the `--` between them goes.
                int line = region < 0 ? -1 : Source.AsSpan(region, node.Span.End - region).IndexOf("--\n") is var plain and >= 0 ? plain : Source.AsSpan(region, node.Span.End - region).IndexOf("--\r\n");
                if (region >= 0 && (line < 0 || !Source.AsSpan(LineStart(region + line), region + line - LineStart(region + line)).IsWhiteSpace()))
                    throw new EditException("A state with regions goes with its text.");
                if (line >= 0)
                    Remove(new(region + line, 2));
                region = node.Span.End;
                foreach (SyntaxNode inside in node.Children()) {
                    if (inside.Kind == SyntaxKind.StateDirection)
                        Remove(inside.Span);
                }
            }
            if (node.Kind is SyntaxKind.StateDirection or SyntaxKind.EntityDirection or SyntaxKind.ClassDirection)
                Remove(node.Span);
        }
    }

    protected override void Turn(string direction) {
        SourceSpan header = default;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Parent != Model.Diagram)
                continue;
            SourceSpan value = node.Kind switch {
                SyntaxKind.ClassDirection => node.As<ClassDirection>().ValueSpan,
                SyntaxKind.StateDirection => node.As<StateDirection>().ValueSpan,
                SyntaxKind.EntityDirection => node.As<EntityDirection>().ValueSpan,
                _ => default,
            };
            if (!value.IsEmpty)
                header = value; // the last one counts
        }
        if (!header.IsEmpty) {
            Replace(header, direction);
            return;
        }
        int end = Model.Diagram.Span.Start;
        while (end < Source.Length && !char.IsWhiteSpace(Source[end]) && Source[end] != ';')
            end++;
        string indent = FirstChild(Model.Diagram) is { IsDefault: false } child ? IndentAt(child.Span.Start) : "  ";
        Insert(end, $"{Eol}{indent}direction {direction}");
    }
}
