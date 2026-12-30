namespace Diagramma.Rendering.Scenes;

[Flags]
internal enum ScheduleTaskStatus {
    None = 0,
    Done = 1,
    Active = 2,
    Critical = 4,
    Milestone = 8,
    Vertical = 16,
}

/// <summary>Resolved schedule data, independent of terminal-cell quantization. Id identifies its retained shape.</summary>
internal readonly record struct ScheduleTask(string Id, string Label, string Section, DateTime Start, DateTime End, ScheduleTaskStatus Status);
