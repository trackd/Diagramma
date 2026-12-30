using Diagramma.Mermaid.Diagrams.Class;

namespace Diagramma.Mermaid;

/// <summary>What a line between two classes says.</summary>
public enum ClassRelationKind : byte {
    /// <summary>The first uses or knows the other: a solid line with an arrowhead.</summary>
    Association,
    /// <summary>The first needs the other: a dashed line with an arrowhead.</summary>
    Dependency,
    /// <summary>The first is a kind of the other: a solid line with a hollow triangle at the other.</summary>
    Inheritance,
    /// <summary>The first implements the other, an interface: a dashed line with a hollow triangle at the interface.</summary>
    Implementation,
    /// <summary>The first has the other as a part that cannot be without it: a filled diamond at the first.</summary>
    Composition,
    /// <summary>The first has the other as a part that can be without it: a hollow diamond at the first.</summary>
    Aggregation,
    /// <summary>They have to do with each other: a plain line.</summary>
    Link,
}

/// <summary>Builds a class diagram: classes with their members, and how they relate. Start with <see cref="MermaidDiagram.ClassDiagram"/>.</summary>
/// <remarks>
/// Classes are known by their name. A relation may come before the classes it names, but each of them has to be added before the
/// diagram is written. Each namespace has a builder of its own, and the one a class is added with decides where it stands.
/// </remarks>
/// <example><code>
/// var types = MermaidDiagram.ClassDiagram()
///     .Class("Order", order =&gt; order.Attribute("Id", "int"))
///     .Class("Line")
///     .Relation("Order", "Line", "has");
/// Console.WriteLine(types.ToMermaid());
/// </code></example>
public sealed partial class ClassDiagramBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "}\n", words: ["namespace", "callback", "cssClass", "link", "o"]);
    private readonly ClassDiagramBuilder _diagram;
    private readonly DiagramDirection _direction;
    private List<ClassDiagramBuilder?>? _namespaces;

    internal ClassDiagramBuilder(DiagramDirection direction) : base("classDiagram\ndirection ", s_syntax) {
        _diagram = this;
        _direction = direction;
        Start();
    }

    private ClassDiagramBuilder(ClassDiagramBuilder diagram, int container) : base(diagram.Source) {
        _diagram = diagram;
        Container = container;
    }

    /// <summary>Adds a class without members.</summary>
    /// <param name="name">The name that relations use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Class(string name, string? label = null) {
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        WriteHead(Source.Containers.Line(Container), id, label ?? name);
        Source.Elements.Write('\n');
        return this;
    }

    /// <summary>Adds a class with the members that <paramref name="members"/> adds.</summary>
    /// <param name="name">The name that relations use, which is also what it shows.</param>
    /// <param name="members">Adds the members.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Class(string name, Action<ClassBuilder> members) => Class(name, name, members);

    /// <summary>Adds a class that does not show its name.</summary>
    /// <param name="name">The name that relations use.</param>
    /// <param name="label">What it shows.</param>
    /// <param name="members">Adds the members.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Class(string name, string label, Action<ClassBuilder> members) {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(members);
        members(Open(name, label));
        return this;
    }

    /// <summary>Adds an interface.</summary>
    /// <param name="name">The name that relations use, which is also what it shows.</param>
    /// <param name="members">Adds the members.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Interface(string name, Action<ClassBuilder>? members = null) {
        ClassBuilder added = Open(name, name).Annotation("interface");
        members?.Invoke(added);
        return this;
    }

    /// <summary>Adds an enumeration.</summary>
    /// <param name="name">The name that relations use, which is also what it shows.</param>
    /// <param name="values">The names of its values.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Enumeration(string name, params ReadOnlySpan<string> values) {
        ClassBuilder added = Open(name, name).Annotation("enumeration");
        foreach (string value in values)
            added.Attribute(value, visibility: ClassMemberVisibility.None);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Enumeration(string, ReadOnlySpan{string})"/>
    public ClassDiagramBuilder Enumeration(string name, params string[] values) {
        ArgumentNullException.ThrowIfNull(values);
        return Enumeration(name, new ReadOnlySpan<string>(values));
    }

    /// <summary>Adds a class for each item.</summary>
    /// <param name="items">The items, for example the types of a model.</param>
    /// <param name="name">The name of an item's class.</param>
    /// <param name="members">Adds its members.</param>
    public ClassDiagramBuilder Classes<T>(IEnumerable<T> items, Func<T, string> name, Action<ClassBuilder, T> members) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(members);
        foreach (T item in items) {
            string given = name(item);
            members(Open(given, given), item);
        }
        return this;
    }

    /// <summary>Draws a class as a kind of another.</summary>
    /// <param name="child">The name of the derived class.</param>
    /// <param name="parent">The name of the class it is derived from.</param>
    public ClassDiagramBuilder Inherits(string child, string parent) => Relation(child, parent, null, ClassRelationKind.Inheritance);

    /// <summary>Draws a class as an implementation of an interface.</summary>
    /// <param name="child">The name of the class.</param>
    /// <param name="parent">The name of the interface.</param>
    public ClassDiagramBuilder Implements(string child, string parent) => Relation(child, parent, null, ClassRelationKind.Implementation);

    /// <summary>Relates two classes.</summary>
    /// <param name="from">The name of the first class.</param>
    /// <param name="to">The name of the other class.</param>
    /// <param name="label">The text on the line.</param>
    /// <param name="kind">What the line says.</param>
    /// <param name="fromCount">How many there are of the first, such as <c>1</c> or <c>0..*</c>.</param>
    /// <param name="toCount">How many there are of the other.</param>
    public ClassDiagramBuilder Relation(string from, string to, string? label = null, ClassRelationKind kind = ClassRelationKind.Association, string? fromCount = null, string? toCount = null) {
        (string line, bool isReversed) = kind switch {
            ClassRelationKind.Association => ("-->", false),
            ClassRelationKind.Dependency => ("..>", false),
            ClassRelationKind.Inheritance => ("<|--", true), // what is written first is drawn above
            ClassRelationKind.Implementation => ("<|..", true),
            ClassRelationKind.Composition => ("*--", false),
            ClassRelationKind.Aggregation => ("o--", false),
            ClassRelationKind.Link => ("--", false),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        string first = Source.Names.Use(from).Id!, last = Source.Names.Use(to).Id!;
        if (isReversed)
            (first, last, fromCount, toCount) = (last, first, toCount, fromCount);
        SourceText output = Source.Steps;
        output.Write(first);
        output.Write(' ');
        WriteCount(output, fromCount);
        output.Write(line);
        output.Write(' ');
        WriteCount(output, toCount);
        output.Write(last);
        if (!string.IsNullOrEmpty(label)) {
            output.Write(" : ");
            SourceWriter.Text(output, label, TextPlace.Class);
        }
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a note beside a class.</summary>
    /// <param name="name">The name of the class.</param>
    /// <param name="text">The note.</param>
    public ClassDiagramBuilder Note(string name, string text) {
        ArgumentNullException.ThrowIfNull(text);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Steps;
        output.Write("note for ");
        output.Write(id);
        output.Write(' ');
        SourceWriter.Quoted(output, text, isMarkdown: false, TextPlace.Class);
        output.Write('\n');
        return this;
    }

    /// <summary>Makes a class a link.</summary>
    /// <param name="name">The class.</param>
    /// <param name="url">
    /// Where it leads. It is checked as the SVG writer checks links: an address that is not http, https, mailto or relative,
    /// such as <c>javascript:</c> in any spelling or encoding, is written as <c>about:blank</c>, as Mermaid's own sanitizer does.
    /// </param>
    /// <param name="tooltip">What a browser shows when the pointer rests on it; none when left out.</param>
    /// <param name="target">Where a browser opens it.</param>
    public ClassDiagramBuilder Link(string name, string url, string? tooltip = null, MermaidLinkTarget target = MermaidLinkTarget.Default) {
        SourceLinks.CheckTarget(target);
        ArgumentNullException.ThrowIfNull(url);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Steps;
        output.Write("link ");
        output.Write(id);
        output.Write(' ');
        SourceLinks.Quoted(output, url);
        if (tooltip is not null) {
            output.Write(' ');
            SourceWriter.Quoted(output, tooltip, isMarkdown: false, TextPlace.Class);
        }
        SourceLinks.Target(output, target);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a namespace, a titled box around the classes that <paramref name="content"/> adds, or goes on with the one of this name.</summary>
    /// <param name="name">The title.</param>
    /// <param name="content">Adds the classes in it, with the builder it is given. Mermaid has no namespace without a class.</param>
    public ClassDiagramBuilder Namespace(string name, Action<ClassDiagramBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InNamespace(name));
        return this;
    }

    /// <summary>The builder of a namespace, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">The title.</param>
    /// <returns>The namespace's builder, not this one.</returns>
    public ClassDiagramBuilder InNamespace(string name) {
        ArgumentNullException.ThrowIfNull(name);
        if (Container != 0)
            throw new InvalidOperationException("A namespace cannot stand in another namespace. Give it a full name, such as 'Shop.Orders'.");
        string key = "namespace " + name; // a class may have the same name
        ref NameEntry entry = ref Source.Names.Use(key);
        if (entry.Number == 0) {
            entry = ref Source.Names.Declare(key);
            entry.Number = Source.Containers.Add(0, name, needsContent: true);
            SourceText output = Source.Elements;
            output.Write("namespace ");
            output.Write(entry.Id!);
            output.Write('[');
            SourceWriter.Quoted(output, name, isMarkdown: false, TextPlace.Class);
            output.Write("] {\n");
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _diagram._namespaces, _diagram, entry.Number, static (diagram, part) => new ClassDiagramBuilder(diagram, part));
    }

    /// <summary>Gives classes colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">Their names.</param>
    public ClassDiagramBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        BuilderParts.Style(Source, style, names);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public ClassDiagramBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    internal SourceText Member(int container) => Source.Containers.Line(container);

    private protected override string Missing => "with Class, Interface or Enumeration.";

    private protected override void Start() {
        _types?.Clear();
        _awaited?.Clear();
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private ClassBuilder Open(string name, string label) {
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        int container = Source.Containers.Add(Container, name);
        WriteHead(Source.Elements, id, label);
        Source.Elements.Write(" {\n");
        Source.Containers.EndHead();
        return new(this, container);
    }

    private static void WriteHead(SourceText output, string id, string label) {
        output.Write("class ");
        output.Write(id);
        if (id == label)
            return;
        output.Write('[');
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Class);
        output.Write(']');
    }

    private static void WriteCount(SourceText output, string? count) {
        if (string.IsNullOrEmpty(count))
            return;
        SourceWriter.Quoted(output, count, isMarkdown: false, TextPlace.Class);
        output.Write(' ');
    }
}

/// <summary>Adds members to a class of a <see cref="ClassDiagramBuilder"/>.</summary>
public readonly struct ClassBuilder {
    private readonly ClassDiagramBuilder? _diagram;
    private readonly int _class;

    internal ClassBuilder(ClassDiagramBuilder diagram, int container) {
        _diagram = diagram;
        _class = container;
    }

    /// <summary>Adds an attribute: a field or property.</summary>
    /// <param name="name">The name.</param>
    /// <param name="type">The type; none when left out.</param>
    /// <param name="visibility">Who can use it.</param>
    /// <param name="classifier">Whether it is static or abstract.</param>
    public ClassBuilder Attribute(string name, string? type = null, ClassMemberVisibility visibility = ClassMemberVisibility.Public, ClassMemberClassifier classifier = ClassMemberClassifier.None) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        SourceText output = Begin(name, visibility, classifier);
        if (!string.IsNullOrEmpty(type)) {
            output.Write(" : ");
            SourceWriter.Text(output, type, TextPlace.ClassMember);
        }
        End(output, classifier);
        return this;
    }

    /// <summary>Adds a method.</summary>
    /// <param name="name">The name.</param>
    /// <param name="returns">The type of its result; none when left out.</param>
    /// <param name="parameters">What stands between the parentheses, in the words of your language.</param>
    /// <param name="visibility">Who can use it.</param>
    /// <param name="classifier">Whether it is static or abstract.</param>
    public ClassBuilder Method(string name, string? returns = null, string? parameters = null, ClassMemberVisibility visibility = ClassMemberVisibility.Public, ClassMemberClassifier classifier = ClassMemberClassifier.None) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        SourceText output = Begin(name, visibility, classifier);
        output.Write('(');
        SourceWriter.Text(output, parameters, TextPlace.ClassMember);
        output.Write(')');
        if (!string.IsNullOrEmpty(returns)) {
            output.Write(' ');
            SourceWriter.Text(output, returns, TextPlace.ClassMember);
        }
        End(output, classifier);
        return this;
    }

    /// <summary>Says what kind of class it is, in guillemets above its name, such as <c>abstract</c> or <c>record</c>.</summary>
    /// <param name="text">The kind.</param>
    public ClassBuilder Annotation(string text) {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        SourceText output = Line();
        output.Write("<<");
        SourceWriter.Text(output, text, TextPlace.ClassMember);
        output.Write(">>\n");
        return this;
    }

    private SourceText Line() => (_diagram ?? throw new InvalidOperationException("Use the class that the diagram gives to the lambda.")).Member(_class);

    private SourceText Begin(string name, ClassMemberVisibility visibility, ClassMemberClassifier classifier) {
        string mark = visibility switch {
            ClassMemberVisibility.None => "",
            ClassMemberVisibility.Public => "+",
            ClassMemberVisibility.Private => "-",
            ClassMemberVisibility.Protected => "#",
            ClassMemberVisibility.Package => "~",
            _ => throw new ArgumentOutOfRangeException(nameof(visibility)),
        };
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)classifier, (int)ClassMemberClassifier.Abstract, nameof(classifier));
        SourceText output = Line();
        output.Write(mark);
        SourceWriter.Text(output, name, TextPlace.ClassMember);
        return output;
    }

    private static void End(SourceText output, ClassMemberClassifier classifier) =>
        output.Write(classifier switch { ClassMemberClassifier.Static => "$\n", ClassMemberClassifier.Abstract => "*\n", _ => "\n" });
}
