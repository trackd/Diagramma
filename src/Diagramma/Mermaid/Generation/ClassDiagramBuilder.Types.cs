using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Diagramma.Mermaid.Diagrams.Class;

namespace Diagramma.Mermaid;

public sealed partial class ClassDiagramBuilder {
    private const DynamicallyAccessedMemberTypes Shown = TypeMembers.Shown;

    private readonly record struct TypeRelation(string From, ClassRelationKind Kind, bool IsMany);

    // Of the types added so far: what they are called, and the types they wait for a line to.
    private Dictionary<Type, string>? _types;
    private Dictionary<Type, List<TypeRelation>>? _awaited;

    /// <summary>
    /// Adds a class for a C# type: its public properties, fields and methods, or the values of an enum. Lines join it to the types
    /// added before and after it: to its base class, to the interfaces it implements, and to the types its properties and fields
    /// hold, also in a list. A type that is not added is only named.
    /// </summary>
    /// <typeparam name="T">The type. It is called what C# calls it, such as <c>Repository&lt;Order&gt;</c>.</typeparam>
    /// <param name="members">Which members to show, for example <c>member => member.Name != "Id"</c>; all without it. Lines to the types of the others are left out too.</param>
    /// <param name="nonPublic">Whether to show members that are not public too, each with its mark. A trimmed app has only those that it uses.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Type<[DynamicallyAccessedMembers(Shown)] T>(Func<MemberInfo, bool>? members = null, bool nonPublic = false) => Type(typeof(T), members, nonPublic);

    /// <summary>The same as <see cref="Type{T}(Func{MemberInfo, bool}, bool)"/>, also for an open generic type such as <c>typeof(Repository&lt;&gt;)</c>.</summary>
    /// <param name="type">The type. It is called what C# calls it, such as <c>Repository&lt;T&gt;</c>.</param>
    /// <param name="members">Which members to show, for example <c>member => member.Name != "Id"</c>; all without it. Lines to the types of the others are left out too.</param>
    /// <param name="nonPublic">Whether to show members that are not public too, each with its mark. A trimmed app has only those that it uses.</param>
    /// <exception cref="ArgumentException">There is a class with this name already.</exception>
    public ClassDiagramBuilder Type([DynamicallyAccessedMembers(Shown)] Type type, Func<MemberInfo, bool>? members = null, bool nonPublic = false) {
        ArgumentNullException.ThrowIfNull(type);
        Source.Containers.Check(Container);
        var choice = new TypeMembers(members, nonPublic);
        Dictionary<Type, string> types = _diagram._types ??= [];
        string name = TypeNames.Of(type);
        if (types.ContainsValue(name) && !types.ContainsKey(type))
            name = TypeNames.Full(type);
        if (type.IsEnum)
            Enumeration(name, Enum.GetNames(type));
        else
            ClassMembers.Add(Open(name, name), type, choice);
        types.Add(type, name);

        if (TypeMembers.Base(type) is { } parent)
            Relate(name, parent, ClassRelationKind.Inheritance);
        foreach (Type implemented in TypeMembers.Interfaces(type))
            Relate(name, implemented, type.IsInterface ? ClassRelationKind.Inheritance : ClassRelationKind.Implementation);
        if (!type.IsEnum)
            Holds(name, type, choice);

        if (_diagram._awaited is { } awaited && awaited.Remove(type, out List<TypeRelation>? waiting)) {
            foreach (TypeRelation relation in waiting)
                Draw(relation, name);
        }
        return this;
    }

    /// <summary>Adds a class for each C# type, as <see cref="Type{T}(Func{MemberInfo, bool}, bool)"/> does.</summary>
    /// <param name="types">The types, for example those of a namespace.</param>
    [RequiresUnreferencedCode("Trimming cannot see which members of these types to keep. Use Type<T>() for each type.")]
    public ClassDiagramBuilder Types(params ReadOnlySpan<Type> types) {
        foreach (Type type in types)
            Type(type);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Types(ReadOnlySpan{Type})"/>
    [RequiresUnreferencedCode("Trimming cannot see which members of these types to keep. Use Type<T>() for each type.")]
    public ClassDiagramBuilder Types(params Type[] types) {
        ArgumentNullException.ThrowIfNull(types);
        return Types(new ReadOnlySpan<Type>(types));
    }

    /// <summary>Adds a class for each C# type, as <see cref="Type{T}(Func{MemberInfo, bool}, bool)"/> does.</summary>
    /// <param name="types">The types, for example those of a namespace: <c>assembly.GetTypes().Where(type => type.Namespace == "Shop")</c>.</param>
    /// <param name="members">Which members to show, for example <c>member => member.Name != "Id"</c>; all without it. Lines to the types of the others are left out too.</param>
    /// <param name="nonPublic">Whether to show members that are not public too, each with its mark. A trimmed app has only those that it uses.</param>
    [RequiresUnreferencedCode("Trimming cannot see which members of these types to keep. Use Type<T>() for each type.")]
    public ClassDiagramBuilder Types(IEnumerable<Type> types, Func<MemberInfo, bool>? members = null, bool nonPublic = false) {
        ArgumentNullException.ThrowIfNull(types);
        foreach (Type type in types)
            Type(type, members, nonPublic);
        return this;
    }

    /// <summary>
    /// Adds a class for each of these C# types and for the types that they lead to, except those of .NET itself: to an <c>Owner</c> with a
    /// <c>List&lt;Pet&gt;</c> also <c>Pet</c>. It is short for <c>Types(TypeGraph.From(types))</c>, which can also stop earlier or leave types out.
    /// </summary>
    /// <param name="types">The types to start at. A type may come once in a diagram, so give them all in one call.</param>
    [RequiresUnreferencedCode("Trimming cannot see which members of these types to keep. Use Type<T>() for each type.")]
    public ClassDiagramBuilder TypesFrom(params ReadOnlySpan<Type> types) => Types(TypeGraph.From(types));

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="TypesFrom(ReadOnlySpan{Type})"/>
    [RequiresUnreferencedCode("Trimming cannot see which members of these types to keep. Use Type<T>() for each type.")]
    public ClassDiagramBuilder TypesFrom(params Type[] types) {
        ArgumentNullException.ThrowIfNull(types);
        return TypesFrom(new ReadOnlySpan<Type>(types));
    }

    /// <summary>One line to each type that fields and properties hold, however many of them do.</summary>
    private void Holds(string name, [DynamicallyAccessedMembers(Shown)] Type type, TypeMembers choice) {
        foreach ((Type other, bool isMany) in choice.Held(type))
            Relate(name, other, ClassRelationKind.Association, isMany);
    }

    private void Relate(string from, Type to, ClassRelationKind kind, bool isMany = false) {
        var relation = new TypeRelation(from, kind, isMany);
        One(to);
        if (to.IsConstructedGenericType)
            One(to.GetGenericTypeDefinition());

        void One(Type type) {
            if (_diagram._types!.TryGetValue(type, out string? name))
                Draw(relation, name);
            else {
                Dictionary<Type, List<TypeRelation>> awaited = _diagram._awaited ??= [];
                if (!awaited.TryGetValue(type, out List<TypeRelation>? waiting))
                    awaited.Add(type, waiting = []);
                waiting.Add(relation);
            }
        }
    }

    private void Draw(TypeRelation relation, string to) => Relation(relation.From, to, kind: relation.Kind, toCount: relation.IsMany ? "*" : null);
}
