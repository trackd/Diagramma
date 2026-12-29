using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Diagramma.Mermaid.Diagrams.Class;

namespace Diagramma.Mermaid;

public sealed partial class ClassDiagramBuilder {
    private const DynamicallyAccessedMemberTypes Shown =
        DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.Interfaces;
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private readonly record struct TypeRelation(string From, ClassRelationKind Kind, bool IsMany);

    // Of the types added so far: what they are called, and the types they wait for a line to.
    private Dictionary<Type, string>? _types;
    private Dictionary<Type, List<TypeRelation>>? _awaited;

    /// <summary>The members of a type that are shown: those that a caller chose, and also the ones that are not public if it asked for them.</summary>
    private readonly record struct Choice(Func<MemberInfo, bool>? Members, bool NonPublic) {
        private const string Kept = "Without NonPublic only public members are asked for, which the type keeps; the documentation says that trimming can remove the others.";

        private bool Shows(MemberInfo member) => !(NonPublic && member.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)) && (Members is not { } shows || shows(member));

        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
        internal FieldInfo[] Fields([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetFields(Own | BindingFlags.NonPublic) : type.GetFields(Own), Shows);

        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
        internal PropertyInfo[] Properties([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetProperties(Own | BindingFlags.NonPublic) : type.GetProperties(Own), Shows);

        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
        internal MethodInfo[] Methods([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetMethods(Own | BindingFlags.NonPublic) : type.GetMethods(Own), Shows);
    }

    private static ClassMemberVisibility Visibility(FieldAttributes field) => (field & FieldAttributes.FieldAccessMask) switch {
        FieldAttributes.Public => ClassMemberVisibility.Public,
        FieldAttributes.Family or FieldAttributes.FamORAssem => ClassMemberVisibility.Protected,
        FieldAttributes.Assembly or FieldAttributes.FamANDAssem => ClassMemberVisibility.Package,
        _ => ClassMemberVisibility.Private,
    };

    // The two enums have one numbering for access.
    private static ClassMemberVisibility Visibility(MethodInfo method) => Visibility((FieldAttributes)(method.Attributes & MethodAttributes.MemberAccessMask));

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
        var choice = new Choice(members, nonPublic);
        Dictionary<Type, string> types = _diagram._types ??= [];
        string name = TypeNames.Of(type);
        if (types.ContainsValue(name) && !types.ContainsKey(type))
            name = TypeNames.Full(type);
        if (type.IsEnum)
            Enumeration(name, Enum.GetNames(type));
        else
            Members(Open(name, name), type, choice);
        types.Add(type, name);

        if (type.BaseType is { } parent && parent != typeof(object) && parent != typeof(ValueType) && parent != typeof(Enum) && parent != typeof(MulticastDelegate))
            Relate(name, parent, ClassRelationKind.Inheritance);
        Type[] interfaces = type.IsEnum ? [] : type.GetInterfaces();
        foreach (Type implemented in interfaces) {
            // Only those it names itself, not what they or its base class bring.
            if (implemented.IsAssignableFrom(type.BaseType) || Array.Exists(interfaces, other => other != implemented && implemented.IsAssignableFrom(other)))
                continue;
            Relate(name, implemented, type.IsInterface ? ClassRelationKind.Inheritance : ClassRelationKind.Implementation);
        }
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

    private static void Members(ClassBuilder added, [DynamicallyAccessedMembers(Shown)] Type type, Choice choice) {
        bool isDelegate = type.IsSubclassOf(typeof(Delegate));
        if (Kind(type, isDelegate) is { } kind)
            added.Annotation(kind);
        foreach (FieldInfo field in choice.Fields(type)) {
            if (!field.IsSpecialName)
                added.Attribute(field.Name, TypeNames.Of(field), Visibility(field.Attributes), classifier: field.IsStatic ? ClassMemberClassifier.Static : ClassMemberClassifier.None);
        }
        foreach (PropertyInfo property in choice.Properties(type)) {
            ParameterInfo[] index = property.GetIndexParameters();
            MethodInfo accessor = (property.GetMethod ?? property.SetMethod)!;
            added.Attribute(index.Length == 0 ? property.Name : $"this[{TypeNames.Of(index)}]", TypeNames.Of(property),
                Visibility(accessor), Classifier(accessor, type));
        }
        foreach (MethodInfo method in choice.Methods(type)) {
            if (method.IsSpecialName || method.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) || method.GetBaseDefinition().DeclaringType == typeof(object)
                || (isDelegate && method.Name != "Invoke"))
                continue;
            string name = method.IsGenericMethod ? $"{method.Name}<{string.Join(", ", method.GetGenericArguments().Select(TypeNames.Of))}>" : method.Name;
            added.Method(name, method.ReturnType == typeof(void) ? null : TypeNames.Of(method.ReturnParameter), TypeNames.Of(method.GetParameters()), Visibility(method), Classifier(method, type));
        }
    }

    private static string? Kind([DynamicallyAccessedMembers(Shown)] Type type, bool isDelegate) =>
        type.IsInterface ? "interface"
        : isDelegate ? "delegate"
        : type.IsAbstract && type.IsSealed ? "static"
        : type.IsAbstract ? "abstract"
        : type.IsValueType ? "struct"
        : type.GetMethod("<Clone>$") is not null ? "record" : null;

    // Everything in an interface is abstract, which says nothing there.
    private static ClassMemberClassifier Classifier(MethodInfo method, Type type) =>
        method.IsStatic ? ClassMemberClassifier.Static : method.IsAbstract && !type.IsInterface ? ClassMemberClassifier.Abstract : ClassMemberClassifier.None;

    /// <summary>One line to each type that fields and properties hold, however many of them do.</summary>
    private void Holds(string name, [DynamicallyAccessedMembers(Shown)] Type type, Choice choice) {
        var held = new List<(Type Type, bool IsMany)>();
        foreach (FieldInfo field in choice.Fields(type))
            Held(field.FieldType, isMany: false, held);
        foreach (PropertyInfo property in choice.Properties(type))
            Held(property.PropertyType, isMany: false, held);
        foreach ((Type other, bool isMany) in held)
            Relate(name, other, ClassRelationKind.Association, isMany);
    }

    private static void Held(Type type, bool isMany, List<(Type Type, bool IsMany)> held) {
        if (type.IsArray) {
            Held(type.GetElementType()!, isMany: true, held);
            return;
        }
        if (type.IsGenericParameter || type.IsPointer || type.IsByRef)
            return;
        int at = held.FindIndex(other => other.Type == type);
        if (at < 0)
            held.Add((type, isMany));
        else if (isMany)
            held[at] = (type, true);
        else
            return;
        isMany |= typeof(IEnumerable).IsAssignableFrom(type);
        foreach (Type argument in type.GenericTypeArguments)
            Held(argument, isMany, held);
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
