using Diagramma.Mermaid.Diagrams.Requirement;

namespace Diagramma.Mermaid;

/// <summary>How bad it is when a requirement is not met.</summary>
public enum RequirementRisk : byte {
    /// <summary>A low risk.</summary>
    Low,
    /// <summary>A medium risk.</summary>
    Medium,
    /// <summary>A high risk.</summary>
    High,
}

/// <summary>How it is shown that a requirement is met.</summary>
public enum RequirementMethod : byte {
    /// <summary>By calculation or a model.</summary>
    Analysis,
    /// <summary>By using it.</summary>
    Demonstration,
    /// <summary>By looking at it.</summary>
    Inspection,
    /// <summary>By a test.</summary>
    Test,
}

/// <summary>Builds a requirement diagram: requirements, the elements that meet them, and how they relate. Start with <see cref="MermaidDiagram.Requirements"/>.</summary>
/// <remarks>Requirements and elements are known by their name, which is also what they show, and a relation may come before what it names.</remarks>
/// <example><code>
/// var needs = MermaidDiagram.Requirements()
///     .Requirement("Keep orders", "No order is lost")
///     .Element("Orders", "database")
///     .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies);
/// Console.WriteLine(needs.ToMermaid());
/// </code></example>
public sealed class RequirementBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);
    private readonly DiagramDirection _direction;

    internal RequirementBuilder(DiagramDirection direction) : base("requirementDiagram\n", s_syntax) {
        _ = SourceWriter.DirectionName(direction);
        _direction = direction;
        Start();
    }

    /// <summary>Adds a requirement.</summary>
    /// <param name="name">Its name, which relations use.</param>
    /// <param name="text">What is required.</param>
    /// <param name="id">Its number or other id, such as <c>1.2</c>.</param>
    /// <param name="risk">The risk.</param>
    /// <param name="verify">How it is verified.</param>
    /// <param name="kind">What kind of requirement it is.</param>
    /// <exception cref="ArgumentException">There is a requirement or element with this name already.</exception>
    public RequirementBuilder Requirement(string name, MermaidLabel text = default, MermaidLabel id = default, RequirementRisk? risk = null, RequirementMethod? verify = null,
        RequirementKind kind = RequirementKind.Requirement) {
        string word = kind switch {
            RequirementKind.Requirement => "requirement ",
            RequirementKind.FunctionalRequirement => "functionalRequirement ",
            RequirementKind.InterfaceRequirement => "interfaceRequirement ",
            RequirementKind.PerformanceRequirement => "performanceRequirement ",
            RequirementKind.PhysicalRequirement => "physicalRequirement ",
            RequirementKind.DesignConstraint => "designConstraint ",
            RequirementKind.Element => throw new ArgumentException("Add an element with Element.", nameof(kind)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        string? danger = risk switch {
            null => null,
            RequirementRisk.Low => "low",
            RequirementRisk.Medium => "medium",
            RequirementRisk.High => "high",
            _ => throw new ArgumentOutOfRangeException(nameof(risk)),
        };
        string? method = verify switch {
            null => null,
            RequirementMethod.Analysis => "analysis",
            RequirementMethod.Demonstration => "demonstration",
            RequirementMethod.Inspection => "inspection",
            RequirementMethod.Test => "test",
            _ => throw new ArgumentOutOfRangeException(nameof(verify)),
        };
        SourceText output = Open(word, name);
        Field(output, "  id: ", id);
        Field(output, "  text: ", text);
        Word(output, "  risk: ", danger);
        Word(output, "  verifymethod: ", method);
        output.Write("}\n");
        return this;
    }

    /// <summary>Adds a requirement for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's requirement, which must be its own.</param>
    /// <param name="text">What it requires; null for none.</param>
    /// <param name="id">Its number or other id; null for none.</param>
    /// <param name="risk">Its risk; null for none.</param>
    /// <param name="verify">How it is verified; null for none.</param>
    /// <param name="kind">What kind of requirement they are.</param>
    public RequirementBuilder Requirements<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? text = null, Func<T, string?>? id = null,
        Func<T, RequirementRisk?>? risk = null, Func<T, RequirementMethod?>? verify = null, RequirementKind kind = RequirementKind.Requirement) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Requirement(name(item), text?.Invoke(item), id?.Invoke(item), risk?.Invoke(item), verify?.Invoke(item), kind);
        return this;
    }

    /// <summary>Adds an element: a part of the system, a document or whatever else a requirement has to do with.</summary>
    /// <param name="name">Its name, which relations use.</param>
    /// <param name="type">What it is, such as <c>software</c>.</param>
    /// <param name="document">Where more is written about it.</param>
    /// <exception cref="ArgumentException">There is a requirement or element with this name already.</exception>
    public RequirementBuilder Element(string name, MermaidLabel type = default, MermaidLabel document = default) {
        SourceText output = Open("element ", name);
        Field(output, "  type: ", type);
        Field(output, "  docref: ", document);
        output.Write("}\n");
        return this;
    }

    /// <summary>Adds several elements that show only their names.</summary>
    /// <param name="names">The names.</param>
    public RequirementBuilder Elements(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Element(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Elements(ReadOnlySpan{string})"/>
    public RequirementBuilder Elements(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Elements(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an element for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's element, which must be its own.</param>
    /// <param name="type">What it is; null for none.</param>
    /// <param name="document">Where more is written about it; null for none.</param>
    public RequirementBuilder Elements<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? type = null, Func<T, string?>? document = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Element(name(item), type?.Invoke(item), document?.Invoke(item));
        return this;
    }

    /// <summary>Adds a relation. It reads as a sentence: <c>Relation("store", "keep data", RequirementRelationKind.Satisfies)</c>.</summary>
    /// <param name="from">The name of the requirement or element that satisfies, contains or refines.</param>
    /// <param name="to">The name of the one that is satisfied, contained or refined.</param>
    /// <param name="kind">What <paramref name="from"/> does with <paramref name="to"/>.</param>
    public RequirementBuilder Relation(string from, string to, RequirementRelationKind kind) {
        string word = kind switch {
            RequirementRelationKind.Contains => " - contains -> ",
            RequirementRelationKind.Copies => " - copies -> ",
            RequirementRelationKind.Derives => " - derives -> ",
            RequirementRelationKind.Satisfies => " - satisfies -> ",
            RequirementRelationKind.Verifies => " - verifies -> ",
            RequirementRelationKind.Refines => " - refines -> ",
            RequirementRelationKind.Traces => " - traces -> ",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        _ = Source.Names.Use(from);
        _ = Source.Names.Use(to);
        SourceText output = Source.Steps;
        Name(output, from);
        output.Write(word);
        Name(output, to);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a relation for each item, all of one kind.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of the requirement or element that satisfies, contains or refines.</param>
    /// <param name="to">The name of the one that is satisfied, contained or refined.</param>
    /// <param name="kind">What the first does with the second.</param>
    public RequirementBuilder Relations<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, RequirementRelationKind kind) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Relation(from(item), to(item), kind);
        return this;
    }

    /// <summary>Gives requirements or elements colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">The names of the requirements and elements.</param>
    public RequirementBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        if (style.IsDefault)
            return this;
        foreach (string name in names) {
            _ = Source.Names.Use(name);
            SourceText output = Source.Tail;
            output.Write("style ");
            Name(output, name);
            style.WriteTo(output, dashes: "5"); // Mermaid drops blanks here, so that `5 5` would be 55
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public RequirementBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    private protected override string Missing => "with Requirement or Element.";

    private protected override void Start() {
        if (_direction == DiagramDirection.TopToBottom)
            return;
        Source.Elements.Write("direction ");
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private SourceText Open(string kind, string name) {
        _ = Source.Names.Declare(name);
        SourceText output = Source.Elements;
        output.Write(kind);
        Name(output, name);
        output.Write(" {\n");
        return output;
    }

    private static void Name(SourceText output, string name) => SourceWriter.Quoted(output, name, isMarkdown: false, TextPlace.Item);

    private static void Field(SourceText output, string key, MermaidLabel value) {
        if (string.IsNullOrEmpty(value.Text))
            return;
        output.Write(key);
        SourceWriter.Quoted(output, value.Text, value.IsMarkdown, TextPlace.Item);
        output.Write('\n');
    }

    private static void Word(SourceText output, string key, string? value) {
        if (value is null)
            return;
        output.Write(key);
        output.Write(value);
        output.Write('\n');
    }
}
