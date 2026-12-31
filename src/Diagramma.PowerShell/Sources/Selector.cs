using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Diagramma.PowerShell.Sources;

/// <summary>Takes a value from each object: a property by its name, or what a script block outputs with the object as <c>$_</c>.</summary>
internal sealed class Selector {
    private readonly ScriptBlock? _script;
    private readonly string[] _names;

    private Selector(string parameter, ScriptBlock? script, string[] names, bool isGiven) {
        (Parameter, _script, _names, IsGiven) = (parameter, script, names, isGiven);
    }

    internal string Parameter { get; }

    /// <summary>Whether somebody asked for it; else it is a property that the objects may have.</summary>
    internal bool IsGiven { get; }

    /// <summary>Whether an object had it.</summary>
    internal bool IsFound { get; private set; }

    /// <summary>A name that no object has is a mistyped one.</summary>
    internal bool IsMistyped => _isRead && !IsFound && IsGiven && _script is null;

    private bool _isRead;

    internal string Asked => _names.Length > 0 ? _names[0] : "";

    /// <param name="parameter">The parameter's name.</param>
    /// <param name="argument">What was given to it, or null.</param>
    /// <param name="otherwise">The properties to look for when nothing was given.</param>
    internal static Selector From(string parameter, object? argument, params string[] otherwise) => (argument is null ? null : Records.Unwrap(argument)) switch {
        null => new(parameter, null, otherwise, false),
        ScriptBlock script => new(parameter, script, [], true),
        IDictionary table => Calculated(parameter, table),
        var name => new(parameter, null, [LanguagePrimitives.ConvertTo<string>(name)], true),
    };

    /// <summary>What a calculated property calls its value, or the property's name; empty for a script block alone.</summary>
    internal string Caption { get; private init; } = "";

    // As Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.
    private static Selector Calculated(string parameter, IDictionary table) {
        object? name = null, expression = null;
        foreach (DictionaryEntry entry in table) {
            string key = entry.Key.ToString() ?? "";
            bool isName = Means(key, "Name") || Means(key, "Label");
            if (!isName && !Means(key, "Expression"))
                throw new SettingException("InvalidProperty", $"-{parameter} does not know '{Names.Clean(key)}'. A calculated property has Name or Label, and Expression.", table);
            if ((isName ? name : expression) is not null)
                throw new SettingException("InvalidProperty", $"-{parameter}: the calculated property has {(isName ? "a name" : "Expression")} twice.", table);
            object value = entry.Value is null ? "" : Records.Unwrap(entry.Value);
            if (isName)
                name = value;
            else
                expression = value;
        }
        string caption = name is null ? "" : LanguagePrimitives.ConvertTo<string>(name);
        return expression switch {
            ScriptBlock script => new(parameter, script, [], true) { Caption = caption },
            string { Length: > 0 } property => new(parameter, null, [property], true) { Caption = caption.Length > 0 ? caption : property },
            _ => throw new SettingException("InvalidProperty", $"-{parameter}: a calculated property needs an Expression, which is a script block or a property's name.", table),
        };

        static bool Means(string key, string whole) {
            return key.Length > 0 && whole.StartsWith(key, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal object? Of(PSObject item) {
        _isRead = true;
        if (_script is not null) {
            Collection<PSObject> found = _script.InvokeWithContext(null, [new PSVariable("_", item)]);
            object? value = found.Count switch { 0 => null, 1 => found[0], _ => found };
            IsFound |= value is not null;
            return value is null ? null : Records.Unwrap(value);
        }
        foreach (string name in _names) {
            if (item.BaseObject is IDictionary table) {
                foreach (DictionaryEntry entry in table) {
                    if (name.Equals(entry.Key.ToString(), StringComparison.OrdinalIgnoreCase)) {
                        IsFound = true;
                        return entry.Value is null ? null : Records.Unwrap(entry.Value);
                    }
                }
                // Count of a table is how many keys it has, which nobody means.
                continue;
            }
            if (item.Properties[name] is { } property) {
                IsFound = true;
                object? value;
                try {
                    value = property.Value;
                }
                catch (GetValueException) {
                    // A process that ended, or one that belongs to somebody else.
                    value = null;
                }
                return value is null ? null : Records.Unwrap(value);
            }
        }
        return null;
    }

    /// <summary>A text on a label; null for nothing.</summary>
    internal string? Text(PSObject item) => ToText(Of(item));

    internal string Required(PSObject item) => Text(item) is { Length: > 0 } text ? text : throw Missing();

    internal IEnumerable<string> Texts(PSObject item) => Of(item) switch {
        null => [],
        string text => text.Length == 0 ? [] : [text],
        IDictionary table => [ToText(table) ?? ""],
        IEnumerable list => [.. list.Cast<object?>().Select(ToText).Where(text => !string.IsNullOrEmpty(text)).Select(text => text!)],
        var one => ToText(one) is { Length: > 0 } text ? [text] : [],
    };

    internal double Number(PSObject item) {
        object value = Of(item) ?? throw Missing();
        if (value is TimeSpan span)
            return span.TotalSeconds;
        return LanguagePrimitives.TryConvertTo(value, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number) ? number
            : throw new SettingException("NotANumber", $"-{Parameter} needs a number, not '{Names.Clean(ToText(value))}'.");
    }

    internal DateTime Time(PSObject item) => ToTime(Of(item) ?? throw Missing()) ?? throw new SettingException("NotATime", $"-{Parameter} needs a date or a time, not '{Names.Clean(Text(item))}'.");

    internal static DateTime? ToTime(object value) => value switch {
        DateTime time => time,
        DateTimeOffset time => time.DateTime,
        DateOnly day => day.ToDateTime(TimeOnly.MinValue),
        string text => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time) ? time : null,
        _ => null,
    };

    internal SettingException Missing() => new("NoValue", _script is not null ? $"The script block of -{Parameter} gave nothing for this object."
        : IsGiven ? $"This object has no value in '{Names.Clean(Asked)}' for -{Parameter}."
        : $"This object says no {Parameter}. Name a property or give a script block with -{Parameter}; without it, the property {string.Join(" or ", _names)} is read.");

    internal static string? ToText(object? value) => (value is null ? null : Records.Unwrap(value)) switch {
        null => null,
        string text => text,
        // As PowerShell writes it in a string, which is the same on every computer.
        var other => LanguagePrimitives.ConvertTo<string>(other),
    };
}
