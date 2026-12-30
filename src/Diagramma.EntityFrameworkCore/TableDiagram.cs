using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Diagramma.EntityFrameworkCore;

/// <summary>The tables that EF Core maps a model to.</summary>
internal static class TableDiagram {
    internal static void Add(EntityDiagramBuilder diagram, IModel model, ModelDiagramOptions options) {
        IRelationalModel relational;
        try {
            relational = model.GetRelationalModel();
        }
        catch (InvalidOperationException error) {
            throw new InvalidOperationException("The provider of this model has no tables. Use ModelNames.Classes, or the model of a context with a relational provider such as SQL Server or SQLite.", error);
        }
        var view = new ModelView(model, options);
        List<ITable> tables = [.. relational.Tables.Where(table => table.EntityTypeMappings.Any(mapping => mapping.TypeBase is IEntityType type && view.IsShown(type)))];
        Dictionary<string, int> uses = tables.CountBy(static table => table.Name, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        Dictionary<ITable, string> names = tables.ToDictionary(static table => table, table => uses[table.Name] > 1 ? table.SchemaQualifiedName : table.Name);
        foreach (ITable table in tables)
            diagram.Add(names[table], Fields(table), options.Fields);
        foreach (ITable table in tables) {
            foreach (IForeignKeyConstraint constraint in table.ForeignKeyConstraints) {
                if (names.TryGetValue(constraint.PrincipalTable, out string? principal)) {
                    diagram.Add(principal, constraint.Columns.All(static column => !column.IsNullable), names[table], constraint.MappedForeignKeys.First(),
                        string.Join(", ", constraint.Columns.Select(static column => column.Name)), table.PrimaryKey is { } key && constraint.Columns.All(key.Columns.Contains));
                }
            }
        }
    }

    private static List<Field> Fields(ITable table) {
        Dictionary<IProperty, int> order = Order(table);
        return [.. table.Columns.OrderBy(column => column.PropertyMappings.Min(mapping => (int?)order.GetValueOrDefault(mapping.Property, int.MaxValue)) ?? int.MaxValue)
            .Select(column => new Field(column.Name, column.StoreType, Keys(table, column)))];
    }

    private static EntityKeys Keys(ITable table, IColumn column) =>
        (table.PrimaryKey?.Columns.Contains(column) == true ? EntityKeys.Primary : EntityKeys.None)
        | (table.ForeignKeyConstraints.Any(key => key.Columns.Contains(column)) ? EntityKeys.Foreign : EntityKeys.None)
        | (table.UniqueConstraints.Any(key => key.Columns.Count == 1 && key.Columns[0] == column && key != table.PrimaryKey)
            || table.Indexes.Any(index => index.IsUnique && index.Columns.Count == 1 && index.Columns[0] == column) ? EntityKeys.Unique : EntityKeys.None);

    /// <summary>Where each property comes among those of its table, as the classes have them; EF Core itself keeps the columns by name.</summary>
    private static Dictionary<IProperty, int> Order(ITable table) {
        var order = new Dictionary<IProperty, int>();
        // First the types whose table it is, then those that share it, such as an owned type.
        foreach (ITableMapping mapping in table.EntityTypeMappings.OrderBy(static mapping => mapping.IsSharedTablePrincipal == false)) {
            foreach (IEntityType type in ((IEntityType)mapping.TypeBase).GetAllBaseTypesInclusive())
                Walk(type);
        }
        return order;

        void Walk(ITypeBase type) {
            foreach (IPropertyBase member in ModelView.Members(type)) {
                if (member is IProperty property)
                    order.TryAdd(property, order.Count);
                else if (member is IComplexProperty complex)
                    Walk(complex.ComplexType);
            }
        }
    }
}
