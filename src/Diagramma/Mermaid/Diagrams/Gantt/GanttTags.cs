namespace Diagramma.Mermaid;

/// <summary>A task's tags: <c>done</c>, <c>active</c>, <c>crit</c>, <c>milestone</c> and <c>vert</c>.</summary>
[Flags]
public enum GanttTags : byte {
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Done.</summary>
    Done = 1,
    /// <summary>Active.</summary>
    Active = 2,
    /// <summary>Critical.</summary>
    Critical = 4,
    /// <summary>Milestone.</summary>
    Milestone = 8,
    /// <summary>A vertical marker across the plot, at the authored start.</summary>
    Vertical = 16,
}
