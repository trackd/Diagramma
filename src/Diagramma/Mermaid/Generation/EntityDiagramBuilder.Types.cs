using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Diagramma.Mermaid.Diagrams.Entity;

namespace Diagramma.Mermaid;

public sealed partial class EntityDiagramBuilder {
    private const string Trimmed = "Trimming cannot see which members of these types to keep.";

    /// <summary>One end of what a property says: that an entity has one, perhaps one, or many of another.</summary>
    private sealed record TypeLink(Type From, Type To, string Label, bool IsMany, bool IsOptional) {
        internal bool IsDrawn { get; set; }
    }

    /// <summary>
    /// Adds an entity for each of these C# types and for the types that they lead to, except those of .NET itself. It is short for
    /// <c>Types(TypeGraph.From(types))</c>, which can also stop earlier or leave types out.
    /// </summary>
    /// <param name="types">The types to start at. A type may come once in a diagram, so give them all in one call.</param>
    [RequiresUnreferencedCode(Trimmed)]
    public EntityDiagramBuilder TypesFrom(params ReadOnlySpan<Type> types) => Types(TypeGraph.From(types));

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="TypesFrom(ReadOnlySpan{Type})"/>
    [RequiresUnreferencedCode(Trimmed)]
    public EntityDiagramBuilder TypesFrom(params Type[] types) {
        ArgumentNullException.ThrowIfNull(types);
        return TypesFrom(new ReadOnlySpan<Type>(types));
    }

    /// <summary>
    /// Adds an entity for each C# type, with its properties and fields. One that holds another of these types, also in a list, becomes a line
    /// between the two with its name. The key is the property with a <c>[Key]</c> attribute, or else <c>Id</c> or the type's name and
    /// <c>Id</c>. Enums, delegates and static classes are no entities, and an interface is one only if another type here holds it.
    /// </summary>
    /// <param name="types">The types. A property of a base class is shown at that class if it is one of them.</param>
    /// <param name="members">Which properties and fields to show, for example <c>member => member.Name != "Tag"</c>; all without it.</param>
    /// <param name="nonPublic">Whether to show members that are not public too.</param>
    /// <exception cref="ArgumentException">There is an entity with this name already.</exception>
    [RequiresUnreferencedCode(Trimmed)]
    public EntityDiagramBuilder Types(IEnumerable<Type> types, Func<MemberInfo, bool>? members = null, bool nonPublic = false) {
        ArgumentNullException.ThrowIfNull(types);
        var choice = new TypeMembers(members, nonPublic);
        var known = new HashSet<Type>();
        var order = new List<Type>();
        foreach (Type type in types) {
            ArgumentNullException.ThrowIfNull(type, nameof(types));
            if (!type.IsEnum && !type.IsSubclassOf(typeof(Delegate)) && !(type.IsAbstract && type.IsSealed) && known.Add(type))
                order.Add(type);
        }
        var columns = new Dictionary<Type, List<(MemberInfo Member, Type Type, string Text)>>(order.Count);
        var links = new List<TypeLink>();
        foreach (Type type in order) {
            var own = new List<(MemberInfo Member, Type Type, string Text)>();
            // The base's first, as a table has them.
            for (Type? level = type; level is not null && (level == type || Find(known, level) is null); level = TypeMembers.Base(level))
                own.InsertRange(0, Columns(level, choice));
            columns.Add(type, own);
            for (int i = 0; i < own.Count; i++) {
                (MemberInfo member, Type value, string text) = own[i];
                bool isLink = false;
                foreach ((Type part, bool isMany) in TypeMembers.Parts(value)) {
                    if (Find(known, part) is { } to) {
                        links.Add(new(type, to, member.Name, isMany, text.EndsWith('?')));
                        isLink = true;
                    }
                }
                // A line says it already.
                if (isLink)
                    own.RemoveAt(i--);
            }
        }
        order.RemoveAll(type => type.IsInterface && !links.Exists(link => link.To == type));

        var names = new Dictionary<Type, string>(order.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type type in order) {
            string name = TypeNames.Of(type);
            if (!taken.Add(name))
                taken.Add(name = TypeNames.Full(type));
            names.Add(type, name);
        }
        foreach (Type type in order) {
            List<(MemberInfo Member, Type Type, string Text)> own = columns[type];
            if (own.Count == 0) {
                Entity(names[type]);
                continue;
            }
            MemberInfo[] keys = TypeMembers.Keys(type, own.ConvertAll(static column => column.Member));
            EntityBuilder entity = Open(names[type]);
            foreach ((MemberInfo member, _, string text) in own) {
                EntityKeys key = Array.IndexOf(keys, member) >= 0 ? EntityKeys.Primary : EntityKeys.None;
                // CustomerId beside a property Customer.
                if (member.Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
                    && links.Exists(link => link.From == type && !link.IsMany && member.Name.AsSpan(0, member.Name.Length - 2).Equals(link.Label, StringComparison.OrdinalIgnoreCase)))
                    key |= EntityKeys.Foreign;
                entity.Field(member.Name, text, key);
            }
        }
        foreach (Type type in order) {
            Type? parent = TypeMembers.Base(type);
            while (parent is not null && Find(known, parent) is null)
                parent = TypeMembers.Base(parent);
            if (parent is not null)
                Relationship(names[type], EntityCardinality.ZeroOrOne, names[Find(known, parent)!], EntityCardinality.ExactlyOne, "is a");
        }
        foreach (TypeLink link in links) {
            if (link.IsDrawn || !names.ContainsKey(link.From))
                continue;
            link.IsDrawn = true;
            TypeLink? back = Only(links, link.From, link.To) && Only(links, link.To, link.From) && link.From != link.To ? links.Find(other => other.From == link.To && other.To == link.From) : null;
            // From the one to the many, whichever of the two comes first.
            if (back is { IsMany: true } && !link.IsMany) {
                back.IsDrawn = true;
                Relationship(names[back.From], End(link), names[back.To], End(back), back.Label);
                continue;
            }
            if (back is not null)
                back.IsDrawn = true;
            // With no way back, one that is held by a list is taken to be in that list only, and any other to be shared.
            Relationship(names[link.From], back is not null ? End(back) : link.IsMany ? EntityCardinality.ExactlyOne : EntityCardinality.ZeroOrMore, names[link.To], End(link), link.Label);
        }
        return this;
    }

    private static EntityCardinality End(TypeLink link) => link.IsMany ? EntityCardinality.ZeroOrMore : link.IsOptional ? EntityCardinality.ZeroOrOne : EntityCardinality.ExactlyOne;

    private static bool Only(List<TypeLink> links, Type from, Type to) => links.FindAll(link => link.From == from && link.To == to).Count == 1;

    /// <summary>The type itself, or for <c>Page&lt;Order&gt;</c> the <c>Page&lt;T&gt;</c> that is there.</summary>
    private static Type? Find(HashSet<Type> known, Type type) =>
        known.Contains(type) ? type : type.IsConstructedGenericType && type.GetGenericTypeDefinition() is var definition && known.Contains(definition) ? definition : null;

    [RequiresUnreferencedCode(Trimmed)]
    private static IEnumerable<(MemberInfo Member, Type Type, string Text)> Columns(Type type, TypeMembers choice) {
        foreach (MemberInfo member in choice.Columns(type))
            yield return member is PropertyInfo property ? (member, property.PropertyType, TypeNames.Of(property)) : (member, ((FieldInfo)member).FieldType, TypeNames.Of((FieldInfo)member));
    }
}
