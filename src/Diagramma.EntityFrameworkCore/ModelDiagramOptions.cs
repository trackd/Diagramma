using Diagramma.Mermaid.Syntax;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Diagramma.EntityFrameworkCore;

/// <summary>What <see cref="ModelDiagramExtensions.ToEntityDiagram"/> shows of a model.</summary>
/// <example><code>
/// var tables = context.Model.ToEntityDiagram(new ModelDiagramOptions {
///     Names = ModelNames.Tables,
///     Fields = ModelFields.Keys,
///     Filter = entity =&gt; entity.ClrType.Namespace == "Shop.Orders",
/// });
/// </code></example>
public sealed record ModelDiagramOptions {
    /// <summary>Whether the diagram shows the classes, which is the default, or the tables of the database.</summary>
    public ModelNames Names { get; init; }

    /// <summary>Which fields each entity shows; all unless you change it.</summary>
    public ModelFields Fields { get; init; }

    /// <summary>
    /// Which entity types to show, for example <c>entity => entity.ClrType.Namespace == "Shop.Orders"</c>; all when null. A line is drawn when both
    /// its ends are shown. An owned type needs its owner too, and a join table without a class of its own is there when both its ends are.
    /// </summary>
    public Func<IReadOnlyEntityType, bool>? Filter { get; init; }

    /// <summary>Where the diagram runs.</summary>
    public DiagramDirection Direction { get; init; } = DiagramDirection.TopToBottom;
}

/// <summary>What the entities of a diagram stand for.</summary>
public enum ModelNames : byte {
    /// <summary>The classes, with their properties and C# types.</summary>
    Classes,
    /// <summary>The tables, with their columns and the types of the database. It takes a relational provider, such as SQL Server or SQLite.</summary>
    Tables,
}

/// <summary>Which fields the entities of a diagram show.</summary>
public enum ModelFields : byte {
    /// <summary>All of them.</summary>
    All,
    /// <summary>Those that are a primary, foreign or unique key.</summary>
    Keys,
    /// <summary>None: only names and lines.</summary>
    None,
}
