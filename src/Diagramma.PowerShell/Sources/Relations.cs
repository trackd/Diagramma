using System.Collections;
using System.Globalization;

namespace Diagramma.PowerShell.Sources;

/// <summary>
/// How objects belong together when nobody said it: by the services or modules that they need, or by the number of the one above. Nothing else is guessed.
/// </summary>
/// <param name="Said">What was used, for the verbose stream.</param>
/// <param name="Key">What an object is called in the diagram, if that is not its name.</param>
/// <param name="From">The one above an object: a line from there to it.</param>
/// <param name="To">Those that an object needs: a line to each.</param>
internal sealed record Relations(string Said, Func<PSObject, string?>? Key, Func<PSObject, string?>? From, Func<PSObject, IEnumerable<string>>? To) {
    private static readonly string[] s_needs = ["ServicesDependedOn", "RequiredModules"];
    private static readonly (string Id, string Parent)[] s_parents = [("Id", "ParentId"), ("ProcessId", "ParentProcessId"), ("Id", "ParentProcessId")];

    internal static Relations? Of(IReadOnlyList<PSObject> items) {
        // An object that says From or To says it all.
        if (items.Any(item => Has(item, "From") || Has(item, "To")))
            return null;
        foreach (string name in s_needs) {
            if (!items.Any(item => Has(item, name)))
                continue;
            // Services and modules are found by a name in any letters, and one is drawn once.
            var written = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (PSObject item in items) {
                if (Text(item, "Name") is { } own)
                    written.TryAdd(own, own);
            }
            return new($"The lines are from {name}.", null, null, item => Needed(Value(item, name)).Select(needed => written.TryAdd(needed, needed) ? needed : written[needed]));
        }
        foreach ((string id, string parent) in s_parents) {
            var known = new Dictionary<string, PSObject>(StringComparer.OrdinalIgnoreCase);
            foreach (PSObject item in items) {
                if (Text(item, id) is { } key)
                    known.TryAdd(key, item);
            }
            if (!items.Any(item => Above(item) is not null))
                continue;
            return new($"The lines are from {parent} to {id}.", item => Text(item, id), Above, null);

            string? Above(PSObject item) =>
                Text(item, parent) is { } above && known.TryGetValue(above, out PSObject? other) && !above.Equals(Text(item, id), StringComparison.OrdinalIgnoreCase) && !IsYounger(other, item) ? Text(other, id) : null;
        }
        return null;
    }

    // Windows gives the number of a process that ended to a new one, which then looks like the parent of older ones.
    private static bool IsYounger(PSObject parent, PSObject child) =>
        (Value(parent, "CreationDate") ?? Value(parent, "StartTime")) is DateTime started && (Value(child, "CreationDate") ?? Value(child, "StartTime")) is DateTime then && started > then;

    private static bool Has(PSObject item, string name) => item.BaseObject is IDictionary table ? table.Keys.Cast<object>().Any(key => name.Equals(key.ToString(), StringComparison.OrdinalIgnoreCase)) : item.Properties[name] is not null;

    private static object? Value(PSObject item, string name) => Selector.From(name, name).Of(item);

    private static string? Text(PSObject item, string name) => Value(item, name) is { } value && ObjectReader.IsPlain(value) && Selector.ToText(value) is { Length: > 0 } text ? text : null;

    private static IEnumerable<string> Needed(object? value) {
        foreach (object? entry in value is IEnumerable list and not string and not IDictionary ? list : new[] { value }) {
            if (entry is null)
                continue;
            var item = PSObject.AsPSObject(entry);
            string? name = item.BaseObject is string text ? text : Text(item, "Name") ?? Text(item, "ModuleName") ?? Text(item, "ServiceName") ?? Selector.ToText(entry);
            if (!string.IsNullOrEmpty(name))
                yield return name;
        }
    }
}
