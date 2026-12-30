using System.Collections;
using Diagramma.Layout;

namespace Diagramma.PowerShell.Settings;

/// <summary>What <c>-Security</c> means: a name, a hashtable over a named profile (<c>Base</c>), or a profile.</summary>
internal static class SecurityArgument {
    internal static readonly string[] KnownNames = [nameof(SecurityProfile.Standard), nameof(SecurityProfile.Strict), nameof(SecurityProfile.Stricter)];

    internal static SecurityProfile Read(object argument) {
        object value = Records.Unwrap(argument);
        if (value is SecurityProfile profile)
            return Records.Copy(profile);
        if (value is not IDictionary table)
            return Named(LanguagePrimitives.ConvertTo<string>(value));

        SecurityProfile? basis = null;
        var changes = new Hashtable(StringComparer.OrdinalIgnoreCase);
        string[] known = [.. Records.Keys(typeof(SecurityProfile))];
        foreach (DictionaryEntry entry in table) {
            string key = entry.Key.ToString() ?? "";
            if (key.Equals("Base", StringComparison.OrdinalIgnoreCase))
                basis = Records.Unwrap(entry.Value ?? "") is SecurityProfile own ? own : Named(Records.Text(entry.Value) ?? "");
            else if (known.Contains(key, StringComparer.OrdinalIgnoreCase))
                changes[key] = Plain(key, entry.Value);
            else
                throw new SettingException("UnknownSecurityKey", Names.Unknown("-Security", key, known), key);
        }
        if (basis is null)
            throw new SettingException("SecurityWithoutBase", $"-Security needs to know which profile you change: @{{ Base = 'Strict'; … }}. There are: {string.Join(", ", KnownNames)}.", table);
        try {
            return basis.With(changes);
        }
        catch (ArgumentException exception) {
            throw new SettingException("InvalidSecurityValue", exception.Message, table, exception);
        }
    }

    private static object? Plain(string key, object? value) => (value is null ? null : Records.Unwrap(value)) switch {
        string time when key.Equals(nameof(SecurityProfile.Deadline), StringComparison.OrdinalIgnoreCase) =>
            TimeSpan.TryParse(time, System.Globalization.CultureInfo.InvariantCulture, out TimeSpan span) ? span
                : throw new SettingException("InvalidSecurityValue", $"-Security: Deadline is a time such as '00:00:05', not '{Names.Clean(time)}'.", value),
        var plain => plain,
    };

    private static SecurityProfile Named(string name) => KnownNames.FirstOrDefault(known => known.Equals(name, StringComparison.OrdinalIgnoreCase)) switch {
        nameof(SecurityProfile.Standard) => SecurityProfile.Standard,
        nameof(SecurityProfile.Strict) => SecurityProfile.Strict,
        nameof(SecurityProfile.Stricter) => SecurityProfile.Stricter,
        _ => throw new SettingException("InvalidSecurity", $"There is no security profile '{Names.Clean(name)}'. {(Names.Nearest(name, KnownNames) is { } near ? $"Did you mean '{near}'? " : "")}There are: {string.Join(", ", KnownNames)}.", name),
    };
}
