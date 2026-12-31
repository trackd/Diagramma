using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A class diagram as C#: the classes in their namespaces with their members, then relations, notes and links.</summary>
internal sealed class CSharpClasses(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private const string Turned = "The builder writes some relations from the other end: they mean the same, but the two classes can change places.";
    private readonly Dictionary<string, List<SyntaxNode>> _members = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    private readonly HashSet<int> _related = Lines(model, SyntaxKind.ClassRelation);

    protected override string Factory => $"{CSharpNames.ClassDiagram}({Direction()})";

    protected override string Declare(List<string> names, Func<int, string> label) {
        ClassDiagramBuilder builder = MermaidDiagram.ClassDiagram();
        for (int i = 0; i < names.Count; i++)
            builder.Class(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override (string Before, string After) IdBetween => ("class ", "[\"");

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.ClassRelation) {
                Generic(node.As<ClassRelation>().FromSpan);
                Generic(node.As<ClassRelation>().ToSpan);
            }
            string owner = node.Kind switch {
                SyntaxKind.ClassMember => node.As<ClassMember>().Owner.Id.ToString(),
                SyntaxKind.ClassAnnotation => node.As<ClassAnnotation>().Owner.Id.ToString(),
                _ => "",
            };
            if (owner.Length > 0) {
                if (!_members.TryGetValue(owner, out List<SyntaxNode>? members))
                    _members[owner] = members = [];
                members.Add(node);
            }
            else if (node.Kind == SyntaxKind.ClassDeclaration && node.As<ClassDeclaration>() is var declared && (declared.HasLabel || declared.HasGenerics)) {
                string id = declared.Id.ToString();
                _labels[id] = declared.HasLabel ? Decode(declared.Label) : $"{id}<{Decode(declared.Generics)}>";
                if (declared.HasLabel && IsMarkup(declared.Label))
                    Code.Lost($"The tags, icon or formula in the label of {id}: the builder writes them as text.");
            }
        }
        Classes(Model.Diagram);
        foreach (SyntaxNode node in Model.Nodes)
            Statement(node);
    }

    /// <summary>The type that <c>~T~</c> behind a name gives a class nobody declares.</summary>
    private void Generic(SourceSpan name) {
        ReadOnlySpan<char> behind = Model.Document.Source.AsSpan(name.End);
        behind = behind[..(behind.IndexOfAny(" \t\r\n") is var blank and >= 0 ? blank : behind.Length)];
        string id = name.Of(Model.Document.Source).Trim('`').ToString();
        if (behind is ['~', .. var type, '~'])
            _labels.TryAdd(id, $"{id}<{Decode(type)}>");
    }

    private void Classes(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind == SyntaxKind.ClassNode) {
                if (!_related.Contains(node.Line))
                    Comments(node);
                Class(node.As<ClassNode>().Id.ToString());
            }
            else if (node.Kind == SyntaxKind.ClassNamespace) {
                ClassNamespace space = node.As<ClassNamespace>();
                // The builder has one level, and Mermaid reads a dot in a name as another: Raw puts the classes in their places.
                bool isNested = space.Name.Contains('.') || HasInner(node);
                if (isNested) {
                    ClassesUnder(node);
                }
                else {
                    Comments(node);
                    Code.Open(CSharpNames.Namespace, "space", Text(Decode(space.HasLabel ? space.Label : space.Name)));
                    Classes(node);
                    Code.Close();
                }
            }
        }
    }

    private static bool HasInner(SyntaxNode space) {
        foreach (SyntaxNode node in space.Children()) {
            if (node.Kind == SyntaxKind.ClassNamespace)
                return true;
        }
        return false;
    }

    private void ClassesUnder(SyntaxNode space) {
        foreach (SyntaxNode node in space.Children()) {
            if (node.Kind == SyntaxKind.ClassNode)
                Class(node.As<ClassNode>().Id.ToString());
            else if (node.Kind == SyntaxKind.ClassNamespace)
                ClassesUnder(node);
        }
    }

    private void RawNamespace(SyntaxNode node, string indent) {
        ClassNamespace space = node.As<ClassNamespace>();
        Raw($"{indent}namespace {space.Name}{(space.HasLabel ? $"[\"{space.Label}\"]" : "")} {{", "The builder has no namespaces in others, and a dot in a name stands for that: Raw has them.");
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.ClassNode)
                Raw($"{indent}  class {Id(child.As<ClassNode>().Id.ToString())}");
            else if (child.Kind == SyntaxKind.ClassNamespace)
                RawNamespace(child, indent + "  ");
        }
        Raw(indent + "}");
    }

    private void Class(string id) {
        if (IsKnown(id))
            return;
        AddName(id);
        string label = _labels.TryGetValue(id, out string? given) && given != id ? Text(given) : "";
        if (!_members.TryGetValue(id, out List<SyntaxNode>? members)) {
            Code.Call(CSharpNames.Class, Text(id), label);
            return;
        }
        // Interface and Enumeration write their annotation first and take no label.
        string first = label.Length == 0 && members[0].Kind == SyntaxKind.ClassAnnotation ? members[0].As<ClassAnnotation>().Name.ToString() : "";
        if (first == "enumeration" && Values(members) is { } values) {
            Code.Call(CSharpNames.Enumeration, [Text(id), .. values]);
            return;
        }
        bool isInterface = first == "interface";
        if (isInterface && members.Count == 1) {
            Code.Call(CSharpNames.Interface, Text(id));
            return;
        }
        Code.Open(isInterface ? CSharpNames.Interface : CSharpNames.Class, "type", Text(id), label);
        foreach (SyntaxNode node in members[(isInterface ? 1 : 0)..]) {
            Comments(node);
            if (node.Kind == SyntaxKind.ClassAnnotation)
                Code.Call(CSharpNames.Annotation, Text(Decode(node.As<ClassAnnotation>().Name)));
            else
                Member(node.As<ClassMember>());
        }
        Code.Close();
    }

    /// <summary>The members of an enumeration when all of them are plain words.</summary>
    private static List<string?>? Values(List<SyntaxNode> members) {
        var values = new List<string?>();
        foreach (SyntaxNode node in members[1..]) {
            if (node.Kind != SyntaxKind.ClassMember || node.As<ClassMember>() is not { Kind: ClassMemberKind.Attribute, Visibility: ClassMemberVisibility.None, Classifier: ClassMemberClassifier.None } value)
                return null;
            values.Add(Text(MemberText(value.Text)));
        }
        return values;
    }

    /// <summary>The text of a member, where <c>~T~</c> stands for <c>&lt;T&gt;</c>.</summary>
    private static string MemberText(ReadOnlySpan<char> text) {
        string decoded = Decode(text.Trim());
        int open = 0;
        var written = new System.Text.StringBuilder(decoded);
        for (int i = 0; i < written.Length && decoded.AsSpan().Count('~') > 1; i++) {
            if (written[i] != '~')
                continue;
            // A ~ with a letter behind it opens, any other closes what is open.
            bool opens = i + 1 < written.Length && char.IsLetter(written[i + 1]) && (open == 0 || (i > 0 && char.IsLetterOrDigit(written[i - 1]) && decoded.AsSpan(i + 1).Count('~') > open));
            if (!opens && open == 0)
                continue;
            written[i] = opens ? '<' : '>';
            open += opens ? 1 : -1;
        }
        return written.ToString();
    }

    private void Member(ClassMember member) {
        string text = MemberText(member.Text);
        if (member.Visibility != ClassMemberVisibility.None && text.Length > 0)
            text = text[1..].TrimStart();
        if (member.Classifier != ClassMemberClassifier.None && text.Length > 0 && text[^1] is '$' or '*')
            text = text[..^1].TrimEnd();
        string? visibility = member.Visibility == ClassMemberVisibility.Public ? null : Named(CSharpNames.VisibilityArgument, Of(member.Visibility));
        string? classifier = member.Classifier == ClassMemberClassifier.None ? null : Named(CSharpNames.ClassifierArgument, Of(member.Classifier));
        if (member.Kind == ClassMemberKind.Method) {
            string returns = MemberText(member.ReturnType.TrimEnd("$*")).TrimStart(':').TrimStart(), parameters = MemberText(member.Parameters);
            string? given = returns.Length == 0 ? null : Text(returns);
            Code.Call(CSharpNames.Method, Text(MemberText(member.Name)), given,
                parameters.Length == 0 ? null : given is null ? Named(CSharpNames.ParametersArgument, Text(parameters)) : Text(parameters), visibility, classifier);
            return;
        }
        int colon = text.IndexOf(" : ", StringComparison.Ordinal);
        if (colon > 0 && colon + 3 < text.Length)
            Code.Call(CSharpNames.Attribute, Text(text[..colon]), Text(text[(colon + 3)..]), visibility, classifier);
        else
            Code.Call(CSharpNames.Attribute, Text(text.Length == 0 ? " " : text), visibility, classifier);
    }

    private void Statement(SyntaxNode node) {
        if (node.Kind is SyntaxKind.ClassRelation or SyntaxKind.ClassNote)
            Comments(node);
        switch (node.Kind) {
            case SyntaxKind.ClassRelation:
                Relation(node.As<ClassRelation>());
                break;
            case SyntaxKind.ClassNamespace when node.Parent == Model.Diagram && (node.As<ClassNamespace>().Name.Contains('.') || HasInner(node)):
                RawNamespace(node, "");
                break;
            case SyntaxKind.ClassNote: {
                ClassNote note = node.As<ClassNote>();
                if (note.HasTarget && IsKnown(note.Target.ToString()) && !IsMarkup(note.Text))
                    Code.Call(CSharpNames.ClassNote, Text(note.Target.ToString()), Text(Decode(note.Text)));
                else
                    Raw(Rewrite(node.Span, note.TargetSpan), "Note needs a class and plain text: Raw has the other notes.");
                break;
            }
            case SyntaxKind.ClassDeclaration when ClassesOf(node.As<ClassDeclaration>().Id.ToString(), node) is { Length: > 0 } classes:
                Raw(classes, RawNote);
                break;
            default:
                TryShared(node);
                break;
        }
    }

    private void Relation(ClassRelation relation) {
        string from = relation.From.Id.ToString(), to = relation.To.Id.ToString();
        string fromCount = Count(relation.FromCardinality), toCount = Count(relation.ToCardinality);
        bool isDotted = relation.Line != ClassLineStyle.Solid;
        (ClassRelationKind Kind, bool IsTurned)? kind = (relation.FromEnd, relation.ToEnd, isDotted) switch {
            (ClassRelationEnd.None, ClassRelationEnd.None, false) => (ClassRelationKind.Link, false),
            (ClassRelationEnd.None, ClassRelationEnd.Arrow, false) => (ClassRelationKind.Association, false),
            (ClassRelationEnd.Arrow, ClassRelationEnd.None, false) => (ClassRelationKind.Association, true),
            (ClassRelationEnd.None, ClassRelationEnd.Arrow, true) => (ClassRelationKind.Dependency, false),
            (ClassRelationEnd.Arrow, ClassRelationEnd.None, true) => (ClassRelationKind.Dependency, true),
            // The builder names the one that inherits first and writes it last.
            (ClassRelationEnd.Inheritance, ClassRelationEnd.None, _) => (isDotted ? ClassRelationKind.Implementation : ClassRelationKind.Inheritance, true),
            (ClassRelationEnd.None, ClassRelationEnd.Inheritance, _) => (isDotted ? ClassRelationKind.Implementation : ClassRelationKind.Inheritance, false),
            (ClassRelationEnd.Composition, ClassRelationEnd.None, false) => (ClassRelationKind.Composition, false),
            (ClassRelationEnd.None, ClassRelationEnd.Composition, false) => (ClassRelationKind.Composition, true),
            (ClassRelationEnd.Aggregation, ClassRelationEnd.None, false) => (ClassRelationKind.Aggregation, false),
            (ClassRelationEnd.None, ClassRelationEnd.Aggregation, false) => (ClassRelationKind.Aggregation, true),
            _ => null,
        };
        if (kind is not { } known || IsMarkup(relation.Label)) {
            Raw(Rewrite(relation.Node.Span, relation.FromSpan, relation.ToSpan), "ClassRelationKind has not every arrow, such as a dashed line or one with two ends: Raw has those.");
            return;
        }
        if (known.Kind is ClassRelationKind.Inheritance or ClassRelationKind.Implementation ? !known.IsTurned : known.IsTurned)
            Code.Note(Turned);
        if (known.IsTurned)
            (from, to, fromCount, toCount) = (to, from, toCount, fromCount);
        string label = Decode(relation.Label);
        string? text = label.Length == 0 ? null : Text(label), first = Named(CSharpNames.FromCount, fromCount), last = Named(CSharpNames.ToCount, toCount);
        if (known.Kind is ClassRelationKind.Inheritance or ClassRelationKind.Implementation && text is null && first is null && last is null) {
            Code.Call(known.Kind == ClassRelationKind.Inheritance ? CSharpNames.Inherits : CSharpNames.Implements, Text(from), Text(to));
            return;
        }
        string? argument = known.Kind == ClassRelationKind.Association ? null : text is null ? Named(CSharpNames.KindArgument, Of(known.Kind)) : Of(known.Kind);
        Code.Call(CSharpNames.Relation, Text(from), Text(to), text, argument, first, last);

        static string Count(ReadOnlySpan<char> written) {
            return written.IsEmpty ? "" : Text(Decode(written.Trim('"')));
        }
    }
}
