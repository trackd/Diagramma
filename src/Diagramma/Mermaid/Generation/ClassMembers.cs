using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Diagramma.Mermaid.Diagrams.Class;

namespace Diagramma.Mermaid.Generation;

/// <summary>Writes the members of a C# type into a class, and what kind of type it is.</summary>
internal static class ClassMembers {
    private static ClassMemberVisibility Visibility(FieldAttributes field) => (field & FieldAttributes.FieldAccessMask) switch {
        FieldAttributes.Public => ClassMemberVisibility.Public,
        FieldAttributes.Family or FieldAttributes.FamORAssem => ClassMemberVisibility.Protected,
        FieldAttributes.Assembly or FieldAttributes.FamANDAssem => ClassMemberVisibility.Package,
        _ => ClassMemberVisibility.Private,
    };

    // The two enums have one numbering for access.
    private static ClassMemberVisibility Visibility(MethodInfo method) => Visibility((FieldAttributes)(method.Attributes & MethodAttributes.MemberAccessMask));

    /// <summary>Adds the fields, properties and methods that a type declares itself.</summary>
    /// <param name="added">The class.</param>
    /// <param name="type">The type.</param>
    /// <param name="choice">Which members to show.</param>
    /// <param name="known">What is known of a member beyond its declaration; null for what it declares.</param>
    internal static void Add(ClassBuilder added, [DynamicallyAccessedMembers(TypeMembers.Shown)] Type type, TypeMembers choice, Func<MemberInfo, string?>? known = null) {
        bool isDelegate = type.IsSubclassOf(typeof(Delegate));
        if (Kind(type, isDelegate) is { } kind)
            added.Annotation(kind);
        foreach (FieldInfo field in choice.Fields(type)) {
            if (!field.IsSpecialName)
                added.Attribute(field.Name, known?.Invoke(field) ?? TypeNames.Of(field), Visibility(field.Attributes), classifier: field.IsStatic ? ClassMemberClassifier.Static : ClassMemberClassifier.None);
        }
        foreach (PropertyInfo property in choice.Properties(type)) {
            ParameterInfo[] index = property.GetIndexParameters();
            MethodInfo accessor = (property.GetMethod ?? property.SetMethod)!;
            added.Attribute(index.Length == 0 ? property.Name : $"this[{TypeNames.Of(index)}]", known?.Invoke(property) ?? TypeNames.Of(property),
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

    private static string? Kind([DynamicallyAccessedMembers(TypeMembers.Shown)] Type type, bool isDelegate) =>
        type.IsInterface ? "interface"
        : isDelegate ? "delegate"
        : type.IsAbstract && type.IsSealed ? "static"
        : type.IsAbstract ? "abstract"
        : type.IsValueType ? "struct"
        : type.GetMethod("<Clone>$") is not null ? "record" : null;

    // Everything in an interface is abstract, which says nothing there.
    private static ClassMemberClassifier Classifier(MethodInfo method, Type type) =>
        method.IsStatic ? ClassMemberClassifier.Static : method.IsAbstract && !type.IsInterface ? ClassMemberClassifier.Abstract : ClassMemberClassifier.None;
}
