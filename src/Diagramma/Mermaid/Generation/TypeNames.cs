using System.Reflection;

namespace Diagramma.Mermaid.Generation;

/// <summary>What C# calls a type: <c>int?</c>, <c>List&lt;Order&gt;</c>, <c>(int, string)[]</c>.</summary>
internal static class TypeNames {
    /// <summary>Without namespaces and without the <c>?</c> of a class, which a <see cref="Type"/> does not know.</summary>
    internal static string Of(Type type) => Append(new StringBuilder(), type, null, isFull: false).ToString();

    /// <summary>With the namespace and the types around it.</summary>
    internal static string Full(Type type) => Append(new StringBuilder(), type, null, isFull: true).ToString();

    internal static string Of(PropertyInfo property) => Of(property.PropertyType, Context is { } context ? context.Create(property) : null);
    internal static string Of(FieldInfo field) => Of(field.FieldType, Context is { } context ? context.Create(field) : null);
    internal static string Of(ParameterInfo parameter) => Of(parameter.ParameterType, Context is { } context ? context.Create(parameter) : null);
    internal static string Of(ParameterInfo[] parameters) => string.Join(", ", Array.ConvertAll(parameters, static parameter => $"{Of(parameter)} {parameter.Name}"));

    private static string Of(Type type, NullabilityInfo? nullability) => Append(new StringBuilder(), type, nullability, isFull: false).ToString();

    // A trimmed program does not keep where a ? stands on a class, and says so with this switch.
    private static NullabilityInfoContext? Context =>
        AppContext.TryGetSwitch("System.Reflection.NullabilityInfoContext.IsSupported", out bool isSupported) && !isSupported ? null : new NullabilityInfoContext();

    private static StringBuilder Append(StringBuilder text, Type type, NullabilityInfo? nullability, bool isFull) {
        if (type.IsByRef)
            return Append(text.Append("ref "), type.GetElementType()!, nullability?.ElementType, isFull);
        if (type.IsPointer)
            return Append(text, type.GetElementType()!, null, isFull).Append('*');
        if (type.IsArray) {
            // int[][,] is an array of int[,]: the outer rank stands first.
            Type element = type;
            var ranks = new StringBuilder();
            for (; element.IsArray; element = element.GetElementType()!) {
                ranks.Append('[').Append(',', element.GetArrayRank() - 1).Append(']');
                if (nullability is not null) {
                    if (nullability.ReadState == NullabilityState.Nullable)
                        ranks.Append('?');
                    nullability = nullability.ElementType;
                }
            }
            return Append(text, element, nullability, isFull).Append(ranks);
        }
        if (Nullable.GetUnderlyingType(type) is { } inner)
            return Append(text, inner, null, isFull).Append('?');
        Type[] arguments = type.IsGenericType ? type.GetGenericArguments() : [];
        if (type.IsConstructedGenericType && type.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true)
            Arguments(text.Append('('), 0).Append(')');
        else if (Keyword(type) is { } keyword)
            text.Append(keyword);
        else
            Named(text, type);
        // A type parameter may stand for a class or not, so C# writes no ? for it unless its author did; reflection cannot tell.
        return nullability?.ReadState == NullabilityState.Nullable && !type.IsValueType && !type.IsGenericParameter ? text.Append('?') : text;

        void Named(StringBuilder text, Type type) {
            int outer = 0;
            if (isFull && !type.IsGenericParameter) {
                if (type.DeclaringType is { } around) {
                    Named(text, around);
                    text.Append('.');
                    outer = around.IsGenericType ? around.GetGenericArguments().Length : 0;
                }
                else if (type.Namespace is { } space) {
                    text.Append(space).Append('.');
                }
            }
            else if (type is { IsNested: true, IsGenericParameter: false, DeclaringType: { IsGenericType: true } holder }) {
                outer = holder.GetGenericArguments().Length;
            }

            int mark = type.Name.IndexOf('`', StringComparison.Ordinal);
            text.Append(mark < 0 ? type.Name : type.Name[..mark]);
            int own = type.IsGenericType ? type.GetGenericArguments().Length : 0;
            if (own > outer)
                Arguments(text.Append('<'), outer, own).Append('>');
        }

        StringBuilder Arguments(StringBuilder text, int from, int? to = null) {
            for (int index = from; index < (to ?? arguments.Length); index++) {
                if (index > from)
                    text.Append(", ");
                Append(text, arguments[index], nullability is { GenericTypeArguments: { } known } && index < known.Length ? known[index] : null, isFull);
            }
            return text;
        }
    }

    private static string? Keyword(Type type) => type.IsEnum ? null : Type.GetTypeCode(type) switch {
        TypeCode.Boolean => "bool",
        TypeCode.Byte => "byte",
        TypeCode.SByte => "sbyte",
        TypeCode.Char => "char",
        TypeCode.Int16 => "short",
        TypeCode.UInt16 => "ushort",
        TypeCode.Int32 => "int",
        TypeCode.UInt32 => "uint",
        TypeCode.Int64 => "long",
        TypeCode.UInt64 => "ulong",
        TypeCode.Single => "float",
        TypeCode.Double => "double",
        TypeCode.Decimal => "decimal",
        TypeCode.String => "string",
        _ => type == typeof(object) ? "object" : type == typeof(nint) ? "nint" : type == typeof(nuint) ? "nuint" : type == typeof(void) ? "void" : null,
    };
}
