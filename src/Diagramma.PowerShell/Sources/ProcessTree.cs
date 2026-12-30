using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell.Sources;

/// <summary>Processes, each with a line from the one that started it, if that one was given too. Deserialized ones say it by ParentProcessId.</summary>
internal static class ProcessTree {
    internal static void Draw(FlowchartBuilder builder, IReadOnlyList<PSObject> items, CancellationToken stop) {
        var known = new Dictionary<int, PSObject>();
        foreach (PSObject item in items) {
            if (Number(item, "Id") is { } id && known.TryAdd(id, item))
                builder.Node(Name(id), string.Create(CultureInfo.InvariantCulture, $"{Read(item, "ProcessName") as string ?? Read(item, "Name") as string ?? "(ended)"} {id}"));
        }
        foreach ((int id, PSObject item) in known) {
            stop.ThrowIfCancellationRequested();
            // PowerShell's own property; it is null or throws for one that nobody may look at.
            int? parent = Read(item, "Parent") is Process above ? above.Id : Number(item, "ParentProcessId");
            if (parent is { } from && from != id && known.TryGetValue(from, out PSObject? other) && StartedBefore(other, item))
                builder.Edge(Name(from), Name(id));
        }
    }

    private static string Name(int id) => string.Create(CultureInfo.InvariantCulture, $"p{id}");

    private static int? Number(PSObject item, string name) => Read(item, name) is { } value && LanguagePrimitives.TryConvertTo(value, CultureInfo.InvariantCulture, out int number) ? number : null;

    private static object? Read(PSObject item, string name) {
        try {
            return item.Properties[name]?.Value is { } value ? Records.Unwrap(value) : null;
        }
        catch (Exception exception) when (exception is RuntimeException or InvalidOperationException or Win32Exception) {
            return null;
        }
    }

    // Windows gives the number of a process that ended to a new one, which then looks like the parent of older ones.
    private static bool StartedBefore(PSObject parent, PSObject child) =>
        Read(parent, "StartTime") is not DateTime first || Read(child, "StartTime") is not DateTime then || first <= then;
}
