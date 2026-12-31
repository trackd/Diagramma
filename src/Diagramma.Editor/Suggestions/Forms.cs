using System.Collections.ObjectModel;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Suggestions;

/// <summary>
/// What a statement can be without being another statement: the shape of a block, the icon of a service, the macro of a C4 element, the
/// tag of a task. The one table of it for the types without an edit class of their own; <see cref="ItemEdit"/> writes it.
/// </summary>
internal static class Forms {
    private static readonly ReadOnlyCollection<DiagramKind>
        s_icons = List(("server", "Server"), ("database", "Database"), ("disk", "Disk"), ("cloud", "Cloud"), ("internet", "Internet")),
        s_blocks = Array.AsReadOnly(Array.ConvertAll(Array.FindAll(Kinds.Shapes, shape => shape.Open.Length > 0 && shape.Value != FlowchartNodeShape.Ellipse), shape => new DiagramKind(shape.Id, shape.Name))),
        s_requirements = List(("requirement", "Requirement"), ("functionalRequirement", "Functional requirement"), ("interfaceRequirement", "Interface requirement"),
            ("performanceRequirement", "Performance requirement"), ("physicalRequirement", "Physical requirement"), ("designConstraint", "Design constraint"), ("element", "Element")),
        s_macros = List(("Person", "Person"), ("Person_Ext", "Person from outside"),
            ("System", "System"), ("SystemDb", "Database system"), ("SystemQueue", "Queue system"), ("System_Ext", "System from outside"), ("SystemDb_Ext", "Database system from outside"), ("SystemQueue_Ext", "Queue system from outside"),
            ("Container", "Container"), ("ContainerDb", "Database"), ("ContainerQueue", "Queue"), ("Container_Ext", "Container from outside"), ("ContainerDb_Ext", "Database from outside"), ("ContainerQueue_Ext", "Queue from outside"),
            ("Component", "Component"), ("ComponentDb", "Database component"), ("ComponentQueue", "Queue component"), ("Component_Ext", "Component from outside"), ("ComponentDb_Ext", "Database component from outside"),
            ("ComponentQueue_Ext", "Queue component from outside")),
        s_boundaries = List(("Boundary", "Boundary"), ("System_Boundary", "System boundary"), ("Enterprise_Boundary", "Enterprise boundary"), ("Container_Boundary", "Container boundary")),
        s_places = List(("Deployment_Node", "Deployment node"), ("Node", "Node"), ("Node_L", "Node on the left"), ("Node_R", "Node on the right")),
        s_steps = List(("task", "Task"), ("input", "Input"), ("action", "Action"), ("tool", "Tool"), ("decision", "Decision"), ("refdoc", "Document")),
        s_frames = List(("ui", "Screen"), ("cmd", "Command"), ("evt", "Event"), ("rmo", "Read model"), ("pcr", "Processor")),
        s_topics = List(("text", "Text only"), ("rect", "Box"), ("rounded", "Rounded box"), ("circle", "Circle"), ("cloud", "Cloud"), ("bang", "Bang"), ("hex", "Hexagon")),
        s_series = List(("bar", "Bars"), ("line", "Line")),
        s_tasks = List(("task", "Task"), ("active", "Active"), ("done", "Done"), ("crit", "Critical"), ("milestone", "Milestone"), ("vert", "Vertical line")),
        s_commits = List(("NORMAL", "Normal"), ("REVERSE", "Reverse"), ("HIGHLIGHT", "Highlight"));

    // Every pair closes with as many signs as it opens with.
    private static readonly string[] s_topicOpen = ["", "[", "(", "((", ")", "))", "{{"], s_topicClose = ["", "]", ")", "))", "(", "((", "}}"];

    private static ReadOnlyCollection<DiagramKind> List(params ReadOnlySpan<(string Id, string Name)> forms) {
        var list = new DiagramKind[forms.Length];
        for (int i = 0; i < list.Length; i++)
            list[i] = new DiagramKind(forms[i].Id, forms[i].Name);
        return Array.AsReadOnly(list);
    }

    /// <summary>What a statement is now and what else it can be; null for one that is the only thing it can be.</summary>
    public static (string? Form, ReadOnlyCollection<DiagramKind>? Others) Of(string type, SyntaxNode node) => node.Kind switch {
        SyntaxKind.ArchitectureService => (Known(s_icons, node.As<ArchitectureService>().Icon), s_icons),
        SyntaxKind.ArchitectureGroup => (Known(s_icons, node.As<ArchitectureGroup>().Icon), s_icons),
        // An arrow is no shape of a block.
        SyntaxKind.BlockNode when node.As<BlockNode>().FirstMention is { Arrow: null } block => (Shape(block.Shape), s_blocks),
        SyntaxKind.RequirementDefinition => (s_requirements[(int)node.As<RequirementDefinition>().Kind].Id, s_requirements),
        SyntaxKind.C4Element => (Known(s_macros, node.As<C4Element>().Macro), s_macros),
        SyntaxKind.C4Boundary when node.As<C4Boundary>() is var around => (Known(around.Kind >= C4BoundaryKind.DeploymentNode ? s_places : s_boundaries, around.Macro), around.Kind >= C4BoundaryKind.DeploymentNode ? s_places : s_boundaries),
        // A connector is always drawn the same.
        SyntaxKind.FlowchartNode when type == "agentflow" && !node.As<AgentflowNode>().IsConnector => (node.As<FlowchartNode>().Shape switch {
            FlowchartNodeShape.LeanRight => "input",
            FlowchartNodeShape.Hexagon => "action",
            FlowchartNodeShape.Subroutine => "tool",
            FlowchartNodeShape.Rhombus => "decision",
            FlowchartNodeShape.Document => "refdoc",
            _ => "task",
        }, s_steps),
        SyntaxKind.EventModelingFrame => (node.As<EventModelingFrame>().Kind switch {
            EventModelingKind.Ui => "ui",
            EventModelingKind.Processor => "pcr",
            EventModelingKind.Command => "cmd",
            EventModelingKind.ReadModel => "rmo",
            _ => "evt",
        }, s_frames),
        SyntaxKind.MindmapNode => (node.As<MindmapNode>().Shape switch {
            MindmapNodeShape.Square => "rect",
            MindmapNodeShape.Rounded => "rounded",
            MindmapNodeShape.Circle => "circle",
            MindmapNodeShape.Cloud => "cloud",
            MindmapNodeShape.Bang => "bang",
            MindmapNodeShape.Hexagon => "hex",
            _ => "text",
        }, s_topics),
        SyntaxKind.CartesianSeries => (node.Text.StartsWith("bar") ? "bar" : "line", s_series),
        SyntaxKind.GanttTask => (Tags(node.As<GanttTask>().Tags), s_tasks),
        SyntaxKind.GitCommit => (s_commits[(int)node.As<GitCommit>().Type].Id, s_commits),
        _ => default,
    };

    /// <summary>The brackets of a form of a block or a topic.</summary>
    public static (string Open, string Close) Brackets(string type, string form) {
        if (type == "block")
            return Array.Find(Kinds.Shapes, shape => shape.Id == form) is var shape ? (shape.Open, shape.Close) : default;
        for (int i = 0; i < s_topics.Count; i++) {
            if (s_topics[i].Id == form)
                return (s_topicOpen[i], s_topicClose[i]);
        }
        return default;
    }

    public static bool Has(ReadOnlyCollection<DiagramKind> forms, string id) {
        foreach (DiagramKind form in forms) {
            if (form.Id == id)
                return true;
        }
        return false;
    }

    // An icon of a pack is what the source says.
    private static string Known(ReadOnlyCollection<DiagramKind> forms, ReadOnlySpan<char> name) {
        name = name.Trim();
        foreach (DiagramKind form in forms) {
            if (name.SequenceEqual(form.Id))
                return form.Id;
        }
        return name.ToString();
    }

    private static string Shape(BlockShape? shape) => shape switch {
        BlockShape.Rounded => "rounded",
        BlockShape.Diamond => "diam",
        BlockShape.Hexagon => "hex",
        BlockShape.LeanRight => "lean-r",
        BlockShape.LeanLeft => "lean-l",
        BlockShape.Trapezoid => "trap-b",
        BlockShape.TrapezoidAlternate => "trap-t",
        BlockShape.Subroutine => "fr-rect",
        BlockShape.Cylinder => "cyl",
        BlockShape.DoubleCircle => "dbl-circ",
        BlockShape.Circle => "circle",
        BlockShape.Stadium => "stadium",
        BlockShape.Asymmetric => "odd",
        _ => "rect",
    };

    // Several tags are one form of their own, which another replaces as a whole.
    private static string Tags(GanttTags tags) {
        switch (tags) {
            case GanttTags.None:
                return "task";
            case GanttTags.Active:
                return "active";
            case GanttTags.Done:
                return "done";
            case GanttTags.Critical:
                return "crit";
            case GanttTags.Milestone:
                return "milestone";
            case GanttTags.Vertical:
                return "vert";
        }
        var names = new System.Text.StringBuilder();
        foreach ((GanttTags tag, string name) in (ReadOnlySpan<(GanttTags, string)>)[(GanttTags.Critical, "crit"), (GanttTags.Done, "done"), (GanttTags.Active, "active"), (GanttTags.Milestone, "milestone"), (GanttTags.Vertical, "vert")]) {
            if ((tags & tag) != 0)
                names.Append(names.Length > 0 ? ", " : "").Append(name);
        }
        return names.ToString();
    }
}
