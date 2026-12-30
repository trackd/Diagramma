using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell.Sources;

/// <summary>Starts the builder of a type of diagram.</summary>
internal static class Builders {
    private const DiagramDirection Down = DiagramDirection.TopToBottom, Right = DiagramDirection.LeftToRight;

    /// <summary>The types that flow in a direction.</summary>
    private static readonly DiagramType[] s_directed = [
        DiagramType.Flowchart, DiagramType.Swimlane, DiagramType.ClassDiagram, DiagramType.StateDiagram, DiagramType.GitGraph, DiagramType.Requirements, DiagramType.C4,
        DiagramType.Agentflow, DiagramType.Json, DiagramType.Timeline, DiagramType.UseCase,
    ];

    /// <param name="type">The type.</param>
    /// <param name="direction">The direction, or null for the type's usual one.</param>
    /// <param name="title">The heading; for a mindmap its middle, and for a fishbone its effect.</param>
    /// <param name="settings">The settings that go into the text.</param>
    /// <param name="json">For a JSON diagram, its data.</param>
    internal static MermaidBuilder Create(DiagramType type, DiagramDirection? direction, string? title, MermaidSettings? settings, string? json = null) {
        if (direction is not null && !s_directed.Contains(type))
            throw new SettingException("DirectionNotSupported", $"A diagram of the type {type} has no direction. These have one: {string.Join(", ", s_directed)}.", direction);
        MermaidBuilder builder = type switch {
            DiagramType.Flowchart => MermaidDiagram.Flowchart(direction ?? Down),
            DiagramType.Swimlane => MermaidDiagram.Swimlane(direction ?? Down),
            DiagramType.Sequence => MermaidDiagram.Sequence(),
            DiagramType.ClassDiagram => MermaidDiagram.ClassDiagram(direction ?? Down),
            DiagramType.StateDiagram => MermaidDiagram.StateDiagram(direction ?? Down),
            DiagramType.EntityDiagram => MermaidDiagram.EntityDiagram(),
            DiagramType.Gantt => MermaidDiagram.Gantt(),
            DiagramType.PieChart => MermaidDiagram.PieChart(),
            DiagramType.XyChart => MermaidDiagram.XyChart(),
            DiagramType.Quadrant => MermaidDiagram.Quadrant(),
            DiagramType.Radar => MermaidDiagram.Radar(),
            DiagramType.Sankey => MermaidDiagram.Sankey(),
            DiagramType.Treemap => MermaidDiagram.Treemap(),
            DiagramType.Timeline => MermaidDiagram.Timeline(direction ?? Right),
            DiagramType.Journey => MermaidDiagram.Journey(),
            DiagramType.Kanban => MermaidDiagram.Kanban(),
            DiagramType.Mindmap => MermaidDiagram.Mindmap(title ?? throw NoTitle("A mindmap", "is the text in its middle")),
            DiagramType.GitGraph => MermaidDiagram.GitGraph(direction ?? Right),
            DiagramType.Requirements => MermaidDiagram.Requirements(direction ?? Down),
            DiagramType.Architecture => MermaidDiagram.Architecture(),
            DiagramType.Block => MermaidDiagram.Block(),
            DiagramType.C4 => MermaidDiagram.C4(direction: direction ?? Down),
            DiagramType.Packet => MermaidDiagram.Packet(),
            DiagramType.Agentflow => MermaidDiagram.Agentflow(direction ?? Down),
            DiagramType.Cynefin => MermaidDiagram.Cynefin(),
            DiagramType.EventModeling => MermaidDiagram.EventModeling(),
            DiagramType.Ishikawa => MermaidDiagram.Ishikawa(title ?? throw NoTitle("An Ishikawa diagram", "is the effect at its head")),
            DiagramType.Json => MermaidDiagram.Json(json ?? "{}", direction ?? Right),
            DiagramType.Railroad => MermaidDiagram.Railroad(),
            DiagramType.TreeView => MermaidDiagram.TreeView(),
            DiagramType.UseCase => MermaidDiagram.UseCase(direction ?? Right),
            DiagramType.Venn => MermaidDiagram.Venn(),
            DiagramType.Wardley => MermaidDiagram.Wardley(),
            DiagramType.ZenUml => MermaidDiagram.ZenUml(),
            _ => throw new SettingException("TypeNotSupported", $"A diagram of the type {type} cannot be built.", type),
        };
        Finish(builder, title, settings, type);
        return builder;
    }

    internal static void Finish(MermaidBuilder builder, string? title, MermaidSettings? settings, DiagramType type) {
        if (title is not null && type is not (DiagramType.Mindmap or DiagramType.Ishikawa))
            builder.SetTitle(title);
        if (settings is not null)
            builder.SetSettings(settings);
    }

    private static SettingException NoTitle(string what, string why) => new("NoTitle", $"{what} needs -Title: it {why}.");
}
