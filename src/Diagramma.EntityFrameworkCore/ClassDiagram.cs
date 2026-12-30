using Diagramma.Mermaid;
using Diagramma.Mermaid.Generation;
using Diagramma.Mermaid.Diagrams.Entity;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Diagramma.EntityFrameworkCore;

/// <summary>The entity types of a model, as C# has them.</summary>
internal static class ClassDiagram {
    internal static void Add(EntityDiagramBuilder diagram, IModel model, ModelDiagramOptions options) {
        var view = new ModelView(model, options);
        List<IEntityType> types = [.. model.GetEntityTypes().Where(type => view.IsShown(type) && !(view.IsJoin(type) && SaysNothing(type)))];
        Dictionary<IEntityType, string> names = Names(types);
        foreach (IEntityType type in types) {
            var fields = new List<Field>();
            foreach (IEntityType level in Levels(type, names))
                Fields(fields, level, "");
            diagram.Add(names[type], fields, options.Fields);
        }
        foreach (IEntityType type in types) {
            IEntityType? parent = type.BaseType;
            while (parent is not null && !names.ContainsKey(parent))
                parent = parent.BaseType;
            if (parent is not null)
                diagram.Relation(names[type], EntityCardinality.ZeroOrOne, names[parent], EntityCardinality.ExactlyOne, "is a");
        }
        foreach (IEntityType type in types) {
            foreach (IForeignKey key in Levels(type, names).SelectMany(static level => level.GetDeclaredForeignKeys())) {
                if (!ModelView.IsInheritance(key) && names.TryGetValue(key.PrincipalEntityType, out string? principal))
                    diagram.Add(principal, key.IsRequired, names[type], key, Label(key), key.Properties.All(static property => property.IsPrimaryKey()));
            }
        }
        var drawn = new HashSet<ISkipNavigation>();
        foreach (IEntityType type in types) {
            foreach (ISkipNavigation navigation in Levels(type, names).SelectMany(static level => level.GetDeclaredSkipNavigations())) {
                // Where the join entity is shown, its own two lines say it.
                if (names.ContainsKey(navigation.JoinEntityType) || !names.TryGetValue(navigation.TargetEntityType, out string? target) || drawn.Contains(navigation.Inverse))
                    continue;
                drawn.Add(navigation);
                // Of a relationship with one navigation in C#, EF Core makes up the other.
                if (navigation.IsShadowProperty() && !navigation.Inverse.IsShadowProperty())
                    diagram.ManyToMany(target, names[type], navigation.Inverse.Name);
                else
                    diagram.ManyToMany(names[type], target, navigation.Name);
            }
        }
    }

    /// <summary>Whether a join entity has only the two foreign keys, and nothing refers to it, so that one line can stand for it.</summary>
    private static bool SaysNothing(IEntityType join) => join.BaseType is null && !join.GetDirectlyDerivedTypes().Any() && !join.GetReferencingForeignKeys().Any()
        && !join.GetComplexProperties().Any() && join.GetProperties().All(static property => property.IsForeignKey());

    /// <summary>The type itself, after those of its bases that are not shown and whose fields it shows therefore.</summary>
    private static List<IEntityType> Levels(IEntityType type, Dictionary<IEntityType, string> names) {
        var levels = new List<IEntityType> { type };
        for (IEntityType? level = type.BaseType; level is not null && !names.ContainsKey(level); level = level.BaseType)
            levels.Insert(0, level);
        return levels;
    }

    private static void Fields(List<Field> fields, ITypeBase type, string path) {
        foreach (IPropertyBase member in ModelView.Members(type)) {
            if (member is IComplexProperty complex) {
                if (complex.IsCollection)
                    fields.Add(new(path + complex.Name, TypeText(complex.ClrType, complex.IsNullable), EntityKeys.None));
                else
                    Fields(fields, complex.ComplexType, path + complex.Name + ".");
            }
            else if (member is IProperty property && !IsHidden(property)) {
                fields.Add(new(path + property.Name, TypeText(property.ClrType, property.IsNullable), Keys(property)));
            }
        }
    }

    /// <summary>What no class has: the column that tells derived types apart, and the key that EF Core gives an owned type.</summary>
    private static bool IsHidden(IProperty property) => property.IsShadowProperty() && property.DeclaringType is IEntityType type
        && (property == type.FindDiscriminatorProperty() || type.IsOwned() && (property.IsKey() || property.IsForeignKey()));

    private static EntityKeys Keys(IProperty property) =>
        (property.IsPrimaryKey() ? EntityKeys.Primary : EntityKeys.None)
        | (property.GetContainingForeignKeys().Any(static key => !ModelView.IsInheritance(key)) ? EntityKeys.Foreign : EntityKeys.None)
        | (property.GetContainingKeys().Any(static key => key.Properties.Count == 1 && !key.IsPrimaryKey())
            || property.GetContainingIndexes().Any(static index => index.IsUnique && index.Properties.Count == 1) ? EntityKeys.Unique : EntityKeys.None);

    /// <summary>The C# type, with a <c>?</c> when the model allows null, which can differ from the class.</summary>
    private static string TypeText(Type type, bool isNullable) {
        string text = TypeNames.Of(Nullable.GetUnderlyingType(type) ?? type);
        return isNullable ? text + "?" : text;
    }

    private static string Label(IForeignKey key) => key.PrincipalToDependent?.Name ?? key.DependentToPrincipal?.Name ?? string.Join(", ", key.Properties.Select(static property => property.Name));

    /// <summary>The short name of each class. Where two have the same, the full one, or for an owned type its owner and the property that holds it.</summary>
    private static Dictionary<IEntityType, string> Names(List<IEntityType> types) {
        Dictionary<string, int> uses = types.CountBy(Short, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
        var names = new Dictionary<IEntityType, string>(types.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (IEntityType type in types)
            Name(type);
        return names;

        string Name(IEntityType type) {
            if (names.TryGetValue(type, out string? name))
                return name;
            name = Short(type);
            if (uses.GetValueOrDefault(name) > 1)
                name = type.FindOwnership() is { PrincipalToDependent: { } navigation } ownership ? $"{Name(ownership.PrincipalEntityType)}.{navigation.Name}" : TypeNames.Full(type.ClrType);
            if (!taken.Add(name))
                taken.Add(name = type.Name);
            names.Add(type, name);
            return name;
        }

        // Several entity types can share a class, such as Dictionary<string, object>; those have a name of their own.
        static string Short(IEntityType type) => type.HasSharedClrType && !type.IsOwned() ? type.Name : TypeNames.Of(type.ClrType);
    }
}
