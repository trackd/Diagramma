using System.Collections;
using System.Reflection;

namespace Diagramma.PowerShell.Sources;

/// <summary>One property of an object or one entry of a hashtable. Nothing is read before <see cref="Read"/>.</summary>
internal readonly struct ObjectMember(string name, PSPropertyInfo? property, object? entry) {
    internal string Name { get; } = name;

    internal PSPropertyInfo? Property { get; } = property;

    /// <summary>The value; a property that throws gives its exception.</summary>
    internal object? Read(out Exception? problem) {
        problem = null;
        if (Property is null)
            return entry;
        try {
            return Property.Value;
        }
        catch (GetValueException exception) {
            problem = exception.InnerException ?? exception;
            return null;
        }
    }
}

/// <summary>What an object is called and which properties belong in a drawing of it: live, deserialized, made in PowerShell, or a hashtable.</summary>
/// <param name="run">Runs a script with one argument.</param>
/// <param name="members">The properties that somebody asked for, or null for those that PowerShell shows.</param>
/// <param name="isAll">Whether hidden ones belong too.</param>
internal sealed class ObjectReader(Func<string, object, IEnumerable<PSObject>> run, WildcardPattern[]? members, bool isAll) {
    private const string Deserialized = "Deserialized.", Selected = "Selected.";

    /// <summary>More properties than this say nothing in a drawing.</summary>
    internal const int MostMembers = 256;

    // What PowerShell's providers and remoting add to an object.
    private static readonly HashSet<string> s_added = new(StringComparer.OrdinalIgnoreCase) {
        "PSPath", "PSParentPath", "PSChildName", "PSDrive", "PSProvider", "PSIsContainer", "PSComputerName", "PSShowComputerName", "RunspaceId", "PSSourceJobInstanceId",
    };

    private readonly Dictionary<string, IReadOnlyList<string>> _shown = new(StringComparer.Ordinal);

    internal WildcardPattern[]? Asked => members;

    /// <summary>A single value, which has no properties of its own that anybody means.</summary>
    internal static bool IsPlain(object? value) => value is null || (Records.Unwrap(value) is var plain && plain is not PSObject && plain is string or IConvertible or IFormattable or Type or Version or Uri or ScriptBlock or SwitchParameter);

    /// <summary>A list whose entries count, not itself; a list that says what it holds is told by its type.</summary>
    internal static bool IsList(object value) => value is ICollection and not IDictionary;

    /// <summary>The type names without what remoting and Select-Object put in front.</summary>
    internal static IEnumerable<string> TypeNamesOf(PSObject item) => item.TypeNames.Select(static name => Strip(name));

    private static string Strip(string name) {
        if (name.StartsWith(Selected, StringComparison.Ordinal))
            name = name[Selected.Length..];
        return name.StartsWith(Deserialized, StringComparison.Ordinal) ? name[Deserialized.Length..] : name;
    }

    internal static bool IsDeserialized(PSObject item) => item.TypeNames.Count > 0 && item.TypeNames[0].StartsWith(Deserialized, StringComparison.Ordinal);

    internal static bool Is(PSObject item, string type) => IsDeserialized(item) && item.TypeNames.Contains(Deserialized + type);

    /// <summary>A .NET object with a type of its own, not a list, a table or an object made in PowerShell.</summary>
    internal static bool IsLive(PSObject item) => item.BaseObject is not (PSCustomObject or IDictionary) && !IsDeserialized(item);

    /// <summary>The whole name of an object's type, or null for one that has none.</summary>
    internal static string? FullNameOf(PSObject item) {
        if (item.TypeNames.Count == 0)
            return null;
        string name = Strip(item.TypeNames[0]);
        int cim = name.LastIndexOf('/');
        if (cim >= 0 && name.Contains("CimInstance#", StringComparison.Ordinal))
            return name[(cim + 1)..];
        // PowerShell's own addition, as in System.ServiceProcess.ServiceController#StartupType.
        if (name.IndexOf('#', StringComparison.Ordinal) is > 0 and var added)
            name = name[..added];
        return name is "System.Management.Automation.PSCustomObject" or "System.Object" or "System.Collections.Hashtable" or "System.Management.Automation.PSObject"
            || name.StartsWith("System.Collections.", StringComparison.Ordinal) ? null : name;
    }

    /// <summary>The name to draw: <c>Pet</c> of <c>My.Zoo.Pet</c>.</summary>
    internal static string? NameOf(PSObject item) {
        if (FullNameOf(item) is not { } full)
            return null;
        if (IsLive(item) && item.BaseObject.GetType() is var type && type.FullName == full)
            return TypeNames.Of(type);
        int end = full.AsSpan().IndexOfAny('`', '[');
        string name = end > 0 ? full[..end] : full;
        name = name[(name.AsSpan().LastIndexOfAny('.', '+') + 1)..];
        return name.Length == 0 ? full : name;
    }

    /// <summary>Whether a type of .NET itself is meant, which is only a value of the object that holds it.</summary>
    internal static bool IsFramework(string? full) =>
        full is not null && (full.StartsWith("System.", StringComparison.Ordinal) || full.StartsWith("Microsoft.", StringComparison.Ordinal));

    /// <summary>The properties of an object that belong in a drawing, with values that are read only when they are asked for.</summary>
    internal IEnumerable<ObjectMember> Members(PSObject item) {
        if (item.BaseObject is IDictionary table) {
            int count = 0;
            IEnumerable<(string Name, object? Value)> entries = table.Cast<DictionaryEntry>().Select(static entry => (LanguagePrimitives.ConvertTo<string>(entry.Key), entry.Value));
            // A hashtable has another order in each process, and a drawing should not.
            if (table is Hashtable)
                entries = entries.OrderBy(static entry => entry.Name, StringComparer.OrdinalIgnoreCase);
            foreach ((string name, object? value) in entries) {
                if (IsAskedFor(name) && ++count <= MostMembers)
                    yield return new(name, null, value);
            }
            yield break;
        }
        IReadOnlyList<string>? shown = members is null && (IsLive(item) || IsDeserialized(item)) ? Shown([.. TypeNamesOf(item)], name => item.Properties[name] is not null) : null;
        if (shown is { Count: > 0 }) {
            foreach (string name in shown)
                yield return new(item.Properties[name].Name, item.Properties[name], null);
            yield break;
        }
        // Those of a class in the order in which it was written.
        Dictionary<string, int>? order = IsLive(item) ? Order(item.BaseObject.GetType()) : null;
        IEnumerable<PSPropertyInfo> all = item.Properties;
        // The columns of a table's row and what is in an XML element say more than their class does.
        if (order is not null && members is null && !isAll && all.Any(IsContent))
            all = all.Where(IsContent);
        else if (order is not null)
            all = all.OrderBy(property => order.GetValueOrDefault(property.Name, int.MaxValue));
        foreach (PSPropertyInfo property in all.Where(property => IsAskedFor(property.Name) && !IsNoise(property) && (isAll || !IsHidden(item, property))).Take(MostMembers))
            yield return new(property.Name, property, null);

        bool IsContent(PSPropertyInfo property) {
            return property.MemberType == PSMemberTypes.Property && !order.ContainsKey(property.Name) && Find(item.BaseObject.GetType(), property.Name) is null;
        }
    }

    /// <summary>The properties that somebody added to an object of a class.</summary>
    internal IEnumerable<PSPropertyInfo> Added(PSObject item) =>
        item.Properties.Where(property => IsAskedFor(property.Name) && !IsNoise(property) && Find(item.BaseObject.GetType(), property.Name) is null).Take(MostMembers);

    /// <summary>The members of a type that belong in a drawing.</summary>
    internal TypeMembers Choice => new(Wants, isAll);

    /// <summary>Whether a member of a type belongs in a drawing.</summary>
    internal bool Wants(MemberInfo member) => IsAskedFor(member.Name) && (isAll || !IsHidden(member));

    private bool IsAskedFor(string name) => members is null || Array.Exists(members, wanted => wanted.IsMatch(name));

    private bool IsNoise(PSPropertyInfo property) => members is null && !isAll && (s_added.Contains(property.Name) || property.MemberType == PSMemberTypes.AliasProperty);

    private static bool IsHidden(PSObject item, PSPropertyInfo property) => IsLive(item) && Find(item.BaseObject.GetType(), property.Name) is { } member && IsHidden(member);

    /// <summary>A member that a PowerShell class marks as <c>hidden</c>.</summary>
    internal static bool IsHidden(MemberInfo member) => member.IsDefined(typeof(HiddenAttribute), inherit: false);

    /// <summary>The property or field that a class declares, or its base class if it does not.</summary>
    internal static MemberInfo? Find(Type type, string name) {
        for (Type? level = type; level is not null; level = level.BaseType) {
            const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            foreach (MemberInfo member in level.GetMember(name, MemberTypes.Property | MemberTypes.Field, Own)) {
                if (member is not PropertyInfo property || property.GetIndexParameters().Length == 0)
                    return member;
            }
        }
        return null;
    }

    /// <summary>The public properties and fields of a class, those of its base class first, each level in the order in which it was written.</summary>
    internal static List<MemberInfo> Declared(Type type) {
        var levels = new Stack<Type>();
        for (Type? level = type; level is not null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
            levels.Push(level);
        var found = new List<MemberInfo>();
        foreach (Type level in levels) {
            const BindingFlags Own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            foreach (MemberInfo member in level.GetMembers(Own).Where(static member => member is FieldInfo || (member is PropertyInfo { CanRead: true } property && property.GetIndexParameters().Length == 0))
                .OrderBy(static member => member.MetadataToken)) {
                int old = found.FindIndex(other => other.Name == member.Name);
                if (old < 0)
                    found.Add(member);
                else
                    found[old] = member;
            }
        }
        return found;
    }

    private static Dictionary<string, int> Order(Type type) {
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (MemberInfo member in Declared(type))
            order.TryAdd(member.Name, order.Count);
        return order;
    }

    /// <summary>
    /// What PowerShell itself shows of a type: its default properties, or else the columns of its table that are properties. Empty if it says nothing.
    /// </summary>
    internal IReadOnlyList<string> Shown(IReadOnlyList<string> types, Func<string, bool> has) {
        if (types.Count == 0)
            return [];
        if (!_shown.TryGetValue(types[0], out IReadOnlyList<string>? names))
            _shown.Add(types[0], names = Columns(types));
        return [.. names.Where(has).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private List<string> Columns(IReadOnlyList<string> types) {
        var names = new List<string>();
        foreach (PSObject found in run("""
            param($names)
            foreach ($name in $names) {
                $escaped = [System.Management.Automation.WildcardPattern]::Escape($name)
                $set = (Microsoft.PowerShell.Utility\Get-TypeData -TypeName $escaped -ErrorAction Ignore).DefaultDisplayPropertySet
                if ($set) {
                    $set.ReferencedProperties
                    return
                }
            }
            foreach ($name in $names) {
                $escaped = [System.Management.Automation.WildcardPattern]::Escape($name)
                foreach ($view in (Microsoft.PowerShell.Utility\Get-FormatData -TypeName $escaped -PowerShellVersion $PSVersionTable.PSVersion -ErrorAction Ignore).FormatViewDefinition) {
                    if ($view.Control -is [System.Management.Automation.TableControl]) {
                        $view.Control
                        return
                    }
                }
            }
            """, types.Where(static name => name is not ("System.Object" or "System.Management.Automation.PSCustomObject") && !name.Contains('[', StringComparison.Ordinal)).ToArray())) {
            if (found.BaseObject is not TableControl table) {
                names.Add(LanguagePrimitives.ConvertTo<string>(found));
                continue;
            }
            if (table.Rows.Count == 0)
                continue;
            List<TableControlColumn> columns = table.Rows[0].Columns;
            for (int i = 0; i < columns.Count; i++) {
                DisplayEntry shown = columns[i].DisplayEntry;
                string? label = i < table.Headers.Count && table.Headers[i].Label is { Length: > 0 } header ? header : null;
                // Files have a column Length of a property LengthString, which is only how it looks. A script's column counts if its heading is a property.
                if (label is not null && (shown.ValueType == DisplayEntryValueType.ScriptBlock || shown.Value.StartsWith(label, StringComparison.OrdinalIgnoreCase)))
                    names.Add(label);
                else if (shown.ValueType == DisplayEntryValueType.Property)
                    names.Add(shown.Value);
            }
        }
        return names;
    }
}
