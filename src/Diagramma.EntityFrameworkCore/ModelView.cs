using System.Reflection;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Diagramma.EntityFrameworkCore;

/// <summary>What the classes and the tables of a diagram have in common: which entity types are shown, and the order of their properties.</summary>
internal sealed class ModelView {
    private readonly Func<IReadOnlyEntityType, bool>? _filter;

    private readonly Dictionary<IEntityType, bool> _shown = [];

    /// <summary>The entity types that stand between the two ends of a many-to-many relationship.</summary>
    private readonly HashSet<IEntityType> _joins = [];

    internal ModelView(IModel model, ModelDiagramOptions options) {
        _filter = options.Filter;
        foreach (IEntityType type in model.GetEntityTypes()) {
            foreach (ISkipNavigation navigation in type.GetDeclaredSkipNavigations())
                _joins.Add(navigation.JoinEntityType);
        }
    }

    internal bool IsJoin(IEntityType type) => _joins.Contains(type);

    internal bool IsShown(IEntityType type) {
        if (_shown.TryGetValue(type, out bool isShown))
            return isShown;
        // Nobody can name a join table that EF Core made itself, so it follows its ends.
        isShown = type.IsPropertyBag && IsJoin(type)
            ? type.GetForeignKeys().All(key => IsShown(key.PrincipalEntityType))
            : (_filter is null || _filter(type)) && (type.FindOwnership() is not { } ownership || IsShown(ownership.PrincipalEntityType));
        _shown.Add(type, isShown);
        return isShown;
    }

    /// <summary>The properties and complex properties that the type itself declares: the key first, then as the class has them, then those without a member.</summary>
    internal static IEnumerable<IPropertyBase> Members(ITypeBase type) => type.GetDeclaredProperties().Concat<IPropertyBase>(type.GetDeclaredComplexProperties())
        .OrderBy(static member => member is IProperty property && property.IsPrimaryKey() ? 0 : member.IsShadowProperty() ? 2 : 1)
        .ThenBy(static member => Depth(Member(member)?.DeclaringType))
        .ThenBy(static member => Member(member) is { } info && info.HasMetadataToken() ? info.GetMetadataToken() : int.MaxValue);

    /// <summary>
    /// Whether the key only says that a row of a derived type's table belongs to a row of its base's: the same properties at both ends.
    /// </summary>
    internal static bool IsInheritance(IForeignKey key) => key.Properties.SequenceEqual(key.PrincipalKey.Properties);

    private static MemberInfo? Member(IPropertyBase member) => (MemberInfo?)member.PropertyInfo ?? member.FieldInfo;

    private static int Depth(Type? type) {
        int depth = 0;
        for (; type is not null; type = type.BaseType)
            depth++;
        return depth;
    }
}
