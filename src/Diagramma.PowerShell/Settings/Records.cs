using System.Collections;
using System.Globalization;
using System.Reflection;

namespace Diagramma.PowerShell.Settings;

/// <summary>Copies the library's settings with the values of a hashtable. The original is never changed.</summary>
internal static class Records {
    private const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;

    internal static object Unwrap(object value) => value is PSObject { BaseObject: not PSCustomObject } wrapped ? wrapped.BaseObject : value;

    internal static PropertyInfo? Find(Type type, string name) {
        foreach (PropertyInfo property in type.GetProperties(Public))
            if (property.SetMethod is { IsPublic: true } && property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return property;
        return null;
    }

    internal static IEnumerable<string> Keys(Type type) => type.GetProperties(Public).Where(property => property.SetMethod is { IsPublic: true }).Select(property => property.Name);

    internal static T Copy<T>(T record) where T : notnull => (T)CopyObject(record);

    // A struct in an object is a copy by itself once it is unboxed and boxed again.
    private static object CopyObject(object record) =>
        record.GetType().GetMethod("<Clone>$", Public) is { } clone ? clone.Invoke(record, null)! : ((Array)Box(record)).GetValue(0)!;

    private static Array Box(object record) {
        var one = Array.CreateInstance(record.GetType(), 1);
        one.SetValue(record, 0);
        return one;
    }

    /// <summary>A copy of the record with the values of the table.</summary>
    internal static object With(object record, IDictionary values, string parameter) {
        object copy = CopyObject(record);
        foreach (DictionaryEntry entry in values) {
            string name = entry.Key.ToString() ?? "";
            PropertyInfo property = Find(copy.GetType(), name)
                ?? throw new SettingException($"Unknown{parameter}Key", Names.Unknown($"-{parameter}", name, [.. Keys(copy.GetType())]), entry.Key);
            Set(copy, property, entry.Value, parameter);
        }
        return copy;
    }

    internal static void Set(object record, PropertyInfo property, object? value, string parameter) {
        value = value is null ? null : Unwrap(value);
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        try {
            object? converted = value switch {
                null when !property.PropertyType.IsValueType || type != property.PropertyType => null,
                IDictionary table when type == typeof(IReadOnlyDictionary<string, string>) => Texts(table),
                IDictionary table when property.GetValue(record) is { } inner => With(inner, table, parameter),
                string color when type == typeof(int) && color.StartsWith('#') => Color(color, parameter),
                string page when type == typeof(Diagramma.Rendering.RgbaColor) => page.Equals("Transparent", StringComparison.OrdinalIgnoreCase) ? Diagramma.Rendering.RgbaColor.Transparent : new(Color(page, parameter)),
                string culture when type == typeof(CultureInfo) => CultureInfo.GetCultureInfo(culture, predefinedOnly: true),
                string zone when type == typeof(TimeZoneInfo) => TimeZoneInfo.FindSystemTimeZoneById(zone),
                _ => LanguagePrimitives.ConvertTo(value, type, CultureInfo.InvariantCulture),
            };
            property.SetValue(record, converted);
        }
        catch (Exception exception) when (exception is not SettingException) {
            Exception cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
            throw new SettingException($"Invalid{parameter}Value", $"-{parameter} cannot set {property.Name}: {cause.Message}", value, cause);
        }
    }

    internal static Dictionary<string, string> Texts(IDictionary table) {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in table)
            texts[entry.Key.ToString() ?? ""] = Text(entry.Value) ?? "";
        return texts;
    }

    /// <summary>A value as Mermaid's settings write it.</summary>
    internal static string? Text(object? value) => (value is null ? null : Unwrap(value)) switch {
        null => null,
        bool flag => flag ? "true" : "false",
        string text => text,
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        { } other => LanguagePrimitives.ConvertTo<string>(other),
    };

    /// <summary>A colour as a number: <c>#rgb</c>, <c>#rrggbb</c> or one of CSS's names.</summary>
    internal static int Color(string text, string parameter) =>
        Colors.TryRead(text, out int rgb) ? rgb
            : throw new SettingException($"Invalid{parameter}Color", $"-{parameter}: '{Names.Clean(text)}' is not a colour. Write it as '#ff8800', '#f80' or a CSS name such as 'orange'.", text);
}
