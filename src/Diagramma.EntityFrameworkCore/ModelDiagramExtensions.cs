using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Diagramma.EntityFrameworkCore;

/// <summary>Makes entity relationship diagrams of Entity Framework Core models.</summary>
public static class ModelDiagramExtensions {
    /// <summary>
    /// Makes an entity relationship diagram of the model: its entity types with their fields and keys, and a line for each relationship.
    /// Draw it with <c>ToSvg()</c>, or first add to it as to any other diagram.
    /// </summary>
    /// <param name="model">The model, <c>context.Model</c>. The database isn't read, so it need not exist.</param>
    /// <param name="options">What to show; every class with all its fields when null.</param>
    /// <returns>A builder that has the diagram. It is yours: the model doesn't change with it.</returns>
    /// <exception cref="InvalidOperationException">Tables were asked for, and the provider of the model has none.</exception>
    /// <example><code>
    /// using var context = new ShopContext();
    /// string svg = context.Model.ToEntityDiagram().ToSvg();
    /// </code></example>
    public static EntityDiagramBuilder ToEntityDiagram(this IModel model, ModelDiagramOptions? options = null) {
        ArgumentNullException.ThrowIfNull(model);
        options ??= new();
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)options.Names, (int)ModelNames.Tables, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)options.Fields, (int)ModelFields.None, nameof(options));
        EntityDiagramBuilder diagram = MermaidDiagram.EntityDiagram(options.Direction);
        if (options.Names == ModelNames.Tables)
            TableDiagram.Add(diagram, model, options);
        else
            ClassDiagram.Add(diagram, model, options);
        return diagram;
    }

    /// <summary>Adds an entity with those of its fields that the options ask for.</summary>
    internal static void Add(this EntityDiagramBuilder diagram, string name, List<Field> fields, ModelFields shown) {
        if (shown == ModelFields.None)
            fields.Clear();
        else if (shown == ModelFields.Keys)
            fields.RemoveAll(static field => field.Keys == EntityKeys.None);
        if (fields.Count == 0)
            diagram.Entity(name);
        else
            diagram.Entity(name, entity => entity.Fields(fields, static field => field.Name, static field => field.Type, static field => field.Keys));
    }

    /// <summary>A line from the one that is referred to, which the foreign key's end may do without, to those that refer to it.</summary>
    internal static void Add(this EntityDiagramBuilder diagram, string principal, bool isRequired, string dependent, IForeignKey key, string label, bool isIdentifying) =>
        diagram.Relation(principal, isRequired ? EntityCardinality.ExactlyOne : EntityCardinality.ZeroOrOne, dependent,
            !key.IsUnique ? EntityCardinality.ZeroOrMore : key.IsRequiredDependent ? EntityCardinality.ExactlyOne : EntityCardinality.ZeroOrOne, label, isIdentifying);
}

/// <summary>A line in an entity's box.</summary>
internal readonly record struct Field(string Name, string Type, EntityKeys Keys);
