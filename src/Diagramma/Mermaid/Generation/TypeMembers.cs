using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Diagramma.Mermaid.Generation;

/// <summary>The members of a type that are shown: those that a caller chose, and also the ones that are not public if it asked for them.</summary>
internal readonly record struct TypeMembers(Func<MemberInfo, bool>? Chosen, bool NonPublic) {
    internal const DynamicallyAccessedMemberTypes Shown =
        DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.Interfaces;
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private const string Kept = "Without NonPublic only public members are asked for, which the type keeps; the documentation says that trimming can remove the others.";

    private bool Shows(MemberInfo member) => !(NonPublic && member.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)) && (Chosen is not { } shows || shows(member));

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
    internal FieldInfo[] Fields([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetFields(Own | BindingFlags.NonPublic) : type.GetFields(Own), Shows);

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
    internal PropertyInfo[] Properties([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetProperties(Own | BindingFlags.NonPublic) : type.GetProperties(Own), Shows);

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
    internal MethodInfo[] Methods([DynamicallyAccessedMembers(Shown)] Type type) => Array.FindAll(NonPublic ? type.GetMethods(Own | BindingFlags.NonPublic) : type.GetMethods(Own), Shows);

    /// <summary>The base class, without those that every class, struct, enum or delegate has.</summary>
    internal static Type? Base(Type type) =>
        type.BaseType is { } parent && parent != typeof(object) && parent != typeof(ValueType) && parent != typeof(Enum) && parent != typeof(MulticastDelegate) ? parent : null;

    /// <summary>The interfaces that a type names itself, not what they or its base class bring.</summary>
    internal static Type[] Interfaces([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type) {
        Type[] all = type.IsEnum ? [] : type.GetInterfaces();
        return Array.FindAll(all, implemented => !implemented.IsAssignableFrom(type.BaseType) && !Array.Exists(all, other => other != implemented && implemented.IsAssignableFrom(other)));
    }

    /// <summary>The types that fields and properties hold, each once, also those in a list. A class that is a list itself holds what is in it.</summary>
    internal List<(Type Type, bool IsMany)> Held([DynamicallyAccessedMembers(Shown)] Type type) {
        var held = new List<(Type Type, bool IsMany)>();
        foreach (FieldInfo field in Fields(type))
            Add(field.FieldType, isMany: false, held);
        foreach (PropertyInfo property in Properties(type))
            Add(property.PropertyType, isMany: false, held);
        if (Base(type) is { } parent)
            Listed(parent);
        foreach (Type implemented in Interfaces(type))
            Listed(implemented);
        return held;

        void Listed(Type list) {
            if (IsFramework(list) && typeof(IEnumerable).IsAssignableFrom(list)) {
                foreach (Type argument in list.GenericTypeArguments)
                    Add(argument, isMany: true, held);
            }
        }
    }

    /// <summary>A type of .NET itself or of Microsoft, by its namespace.</summary>
    internal static bool IsFramework(Type type) => type.Namespace is { } space
        && (space is "System" or "Microsoft" || space.StartsWith("System.", StringComparison.Ordinal) || space.StartsWith("Microsoft.", StringComparison.Ordinal));

    /// <summary>A single value, which is a member's type and no class of its own.</summary>
    internal static bool IsPlain(Type type) => !type.IsEnum && (type.IsPrimitive || type == typeof(string) || type == typeof(decimal) || type == typeof(object)
        || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(TimeSpan) || type == typeof(Guid)
        || type == typeof(ValueType) || type == typeof(Enum) || type == typeof(Delegate) || type == typeof(MulticastDelegate));

    /// <summary>What a value is of, and whether there can be many: of <c>Dictionary&lt;string, Line?[]&gt;</c> itself, <c>string</c> and many of <c>Line</c>.</summary>
    internal static List<(Type Type, bool IsMany)> Parts(Type type) {
        var parts = new List<(Type Type, bool IsMany)>();
        Add(type, isMany: false, parts);
        return parts;
    }

    private static void Add(Type type, bool isMany, List<(Type Type, bool IsMany)> held) {
        if (type.IsArray) {
            Add(type.GetElementType()!, isMany: true, held);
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
            Add(argument, isMany, held);
    }

    /// <summary>What a table of the type has a column for: the fields and properties of an instance.</summary>
    internal List<MemberInfo> Columns([DynamicallyAccessedMembers(Shown)] Type type) {
        var columns = new List<MemberInfo>();
        foreach (FieldInfo field in Fields(type)) {
            if (!field.IsStatic && !field.IsSpecialName)
                columns.Add(field);
        }
        foreach (PropertyInfo property in Properties(type)) {
            if (!(property.GetMethod ?? property.SetMethod)!.IsStatic && property.GetIndexParameters().Length == 0)
                columns.Add(property);
        }
        return columns;
    }

    /// <summary>The members with a [Key] attribute, whichever library has it; else the one called Id, or the type's name and Id.</summary>
    internal static MemberInfo[] Keys(Type type, List<MemberInfo> members) {
        List<MemberInfo> marked = members.FindAll(static member => {
            foreach (CustomAttributeData attribute in member.CustomAttributes) {
                if (attribute.AttributeType.Name == "KeyAttribute")
                    return true;
            }
            return false;
        });
        if (marked.Count > 0)
            return [.. marked];
        int mark = type.Name.IndexOf('`', StringComparison.Ordinal);
        string own = (mark < 0 ? type.Name : type.Name[..mark]) + "Id";
        MemberInfo? key = members.Find(static member => member.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)) ?? members.Find(member => member.Name.Equals(own, StringComparison.OrdinalIgnoreCase));
        return key is null ? [] : [key];
    }
}
