using System.Collections;
using System.Globalization;

namespace Diagramma.Layout;

public sealed partial record SecurityProfile {
    private const string Names = $"{nameof(MaxSourceLength)}, {nameof(AllowedTypes)}, {nameof(MaxOutputLength)}, {nameof(MaxRasterPixels)}, {nameof(Deadline)}, "
        + $"{nameof(Links)}, {nameof(AllowedHosts)}, {nameof(KeepUncheckedLinks)}, {nameof(KeepCallbacks)}, {nameof(References)}, {nameof(HonourDiagramConfig)}, {nameof(Bidi)}";

    /// <summary>
    /// This profile with other settings, for a language without C#'s <c>with</c>. In PowerShell:
    /// <c>[SecurityProfile]::Strict.With(@{ MaxSourceLength = 10000; Links = 'None' })</c>. This profile stays as it is.
    /// </summary>
    /// <param name="settings">
    /// The settings to change, by the names of the properties here, in any case. A number may have any type but must be whole, a choice such as
    /// <see cref="Links"/> may be its name, and <see cref="Deadline"/> is a <see cref="TimeSpan"/> or null.
    /// </param>
    /// <exception cref="ArgumentException">A name is no setting, or a value is not of its setting's type or not in its range; the message says which.</exception>
    public SecurityProfile With(IDictionary settings) {
        ArgumentNullException.ThrowIfNull(settings);
        SecurityProfile profile = this with { };
        foreach (DictionaryEntry entry in settings)
            profile = profile.Set(Text(entry.Key) ?? string.Empty, entry.Value);
        profile.Validate();
        return profile;
    }

    // A switch and not reflection, which trimming would break. A test sets every property through it.
    private SecurityProfile Set(string name, object? value) => name.ToUpperInvariant() switch {
        "MAXSOURCELENGTH" => this with { MaxSourceLength = (int)Whole(nameof(MaxSourceLength), value, int.MaxValue) },
        "ALLOWEDTYPES" => this with { AllowedTypes = Typed(nameof(AllowedTypes), value) },
        "MAXOUTPUTLENGTH" => this with { MaxOutputLength = Whole(nameof(MaxOutputLength), value, long.MaxValue) },
        "MAXRASTERPIXELS" => this with { MaxRasterPixels = Whole(nameof(MaxRasterPixels), value, long.MaxValue) },
        "DEADLINE" => this with { Deadline = Time(nameof(Deadline), value) },
        "LINKS" => this with { Links = Choice<LinkPolicy>(nameof(Links), value) },
        "ALLOWEDHOSTS" => this with { AllowedHosts = Hosted(nameof(AllowedHosts), value) },
        "KEEPUNCHECKEDLINKS" => this with { KeepUncheckedLinks = Flag(nameof(KeepUncheckedLinks), value) },
        "KEEPCALLBACKS" => this with { KeepCallbacks = Flag(nameof(KeepCallbacks), value) },
        "REFERENCES" => this with { References = Choice<ReferencePolicy>(nameof(References), value) },
        "HONOURDIAGRAMCONFIG" => this with { HonourDiagramConfig = Flag(nameof(HonourDiagramConfig), value) },
        "BIDI" => this with { Bidi = Choice<BidiPolicy>(nameof(Bidi), value) },
        _ => throw new ArgumentException($"A security profile has no setting '{name}'. It has: {Names}."),
    };

    /// <summary>Whether PowerShell wrapped the value, as it does with what a command gave: its text is then all there is to read.</summary>
    private static bool Wrapped(object? value) => value?.GetType().FullName == "System.Management.Automation.PSObject";

    private static string? Text(object? value) => value as string ?? (Wrapped(value) ? value!.ToString() : null);

    private static long Whole(string name, object? value, long most) {
        long? number = value switch {
            int i => i,
            long l => l,
            short or ushort or byte or sbyte or uint => Convert.ToInt64(value, CultureInfo.InvariantCulture),
            ulong u when u <= long.MaxValue => (long)u,
            // PowerShell reads 1e6 as a double.
            double d when Math.Truncate(d) == d && Math.Abs(d) < 1e15 => (long)d,
            decimal m when decimal.Truncate(m) == m && Math.Abs(m) < 1e15m => (long)m,
            _ when Wrapped(value) && long.TryParse(value!.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long read) => read,
            _ => null,
        };
        return number is not { } whole ? throw Wrong(name, value, "a whole number")
            : whole < 0 || whole > most ? throw Wrong(name, value, string.Create(CultureInfo.InvariantCulture, $"a number from 0 to {most}")) : whole;
    }

    private static bool Flag(string name, object? value) => value is bool flag ? flag
        : Wrapped(value) && bool.TryParse(value!.ToString(), out bool read) ? read : throw Wrong(name, value, "true or false");

    private static TimeSpan? Time(string name, object? value) => value switch {
        null => null,
        TimeSpan time => time,
        // A bare number would be read as days.
        _ when Wrapped(value) && value.ToString() is { } text && text.Contains(':', StringComparison.Ordinal)
            && TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out TimeSpan read) => read,
        _ => throw Wrong(name, value, "a TimeSpan, such as [TimeSpan]::FromSeconds(2), or null for none"),
    };

    private static TEnum Choice<TEnum>(string name, object? value) where TEnum : struct, Enum {
        if (value is TEnum choice && Enum.IsDefined(choice))
            return choice;
        string[] names = Enum.GetNames<TEnum>();
        // By its name and not by Enum.TryParse, which takes numbers and lists too.
        int index = Text(value) is { } text ? Array.FindIndex(names, known => known.Equals(text, StringComparison.OrdinalIgnoreCase)) : -1;
        return index >= 0 ? Enum.Parse<TEnum>(names[index]) : throw Wrong(name, value, "one of " + string.Join(", ", names));
    }

    /// <summary>One text or a list of them: PowerShell makes an <c>object[]</c> of a list, and one text of a list of one.</summary>
    private static List<string>? Hosted(string name, object? value) {
        if (value is null)
            return null;
        if (Text(value) is { } one)
            return [one];
        if (value is IDictionary || value is not IEnumerable list)
            throw Wrong(name, value, "a list of hosts, or null for all");
        List<string> hosts = [];
        foreach (object? item in list)
            hosts.Add(Text(item) ?? throw Wrong(name, item, "a list of texts"));
        return hosts;
    }

    private static List<DiagramType>? Typed(string name, object? value) {
        if (value is null)
            return null;
        if (value is IDictionary || value is not IEnumerable list || Text(value) is not null)
            return [Choice<DiagramType>(name, value)];
        List<DiagramType> types = [];
        foreach (object? item in list)
            types.Add(Choice<DiagramType>(name, item));
        return types;
    }

    private static ArgumentException Wrong(string name, object? value, string wanted) =>
        new(string.Create(CultureInfo.InvariantCulture, $"The setting '{name}' of a security profile must be {wanted}, not {(value is null ? "null" : $"'{value}' ({value.GetType().Name})")}."));
}
