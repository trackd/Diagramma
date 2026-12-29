using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Processes, each with a line from the one that started it, if that one was given too.</summary>
internal static class ProcessTree {
    internal static void Draw(FlowchartBuilder builder, IReadOnlyList<PSObject> items, CancellationToken stop) {
        var known = new Dictionary<int, (string Name, Process Process)>();
        foreach (PSObject item in items) {
            var process = (Process)item.BaseObject;
            if (known.TryAdd(process.Id, ("", process)))
                known[process.Id] = (Name(builder, process), process);
        }
        foreach (PSObject item in items) {
            stop.ThrowIfCancellationRequested();
            var process = (Process)item.BaseObject;
            if (!ReferenceEquals(known[process.Id].Process, process))
                continue;
            // PowerShell's own property; it is null or throws for one that nobody may look at.
            if (Parent(item) is { } parent && parent.Id != process.Id && known.TryGetValue(parent.Id, out var other) && StartedBefore(other.Process, process))
                builder.Edge(other.Name, known[process.Id].Name);
        }
    }

    private static string Name(FlowchartBuilder builder, Process process) {
        string id = string.Create(CultureInfo.InvariantCulture, $"p{process.Id}");
        string? name;
        try {
            name = process.ProcessName;
        }
        catch (InvalidOperationException) {
            name = null;
        }
        builder.Node(id, string.Create(CultureInfo.InvariantCulture, $"{name ?? "(ended)"} {process.Id}"));
        return id;
    }

    private static Process? Parent(PSObject item) {
        try {
            return item.Properties["Parent"]?.Value is { } parent ? Records.Unwrap(parent) as Process : null;
        }
        catch (Exception exception) when (exception is RuntimeException or InvalidOperationException or Win32Exception) {
            return null;
        }
    }

    // Windows gives the number of a process that ended to a new one, which then looks like the parent of older ones.
    private static bool StartedBefore(Process parent, Process child) {
        try {
            return parent.StartTime <= child.StartTime;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException) {
            return true;
        }
    }
}
