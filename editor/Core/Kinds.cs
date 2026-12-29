using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;

namespace Diagramma.Editor;

/// <summary>A kind of element or link: what the page sends and gets, and what it shows.</summary>
internal readonly record struct Kind(string Id, string Name);

/// <summary>A shape of a flowchart: its <c>@{ shape: }</c> name and, for the old ones, its brackets.</summary>
internal readonly record struct Shape(FlowchartNodeShape Value, string Id, string Name, string Open = "", string Close = "");

/// <summary>The kinds each type offers. A link's id is its operator as Mermaid writes it.</summary>
internal static class Kinds {
    public static readonly Shape[] Shapes = [
        new(FlowchartNodeShape.Rectangle, "rect", "Box", "[", "]"),
        new(FlowchartNodeShape.Rounded, "rounded", "Rounded box", "(", ")"),
        new(FlowchartNodeShape.Stadium, "stadium", "Pill", "([", "])"),
        new(FlowchartNodeShape.Rhombus, "diam", "Decision", "{", "}"),
        new(FlowchartNodeShape.Cylinder, "cyl", "Database", "[(", ")]"),
        new(FlowchartNodeShape.Circle, "circle", "Circle", "((", "))"),
        new(FlowchartNodeShape.DoubleCircle, "dbl-circ", "Double circle", "(((", ")))"),
        new(FlowchartNodeShape.Hexagon, "hex", "Hexagon", "{{", "}}"),
        new(FlowchartNodeShape.Subroutine, "fr-rect", "Subroutine", "[[", "]]"),
        new(FlowchartNodeShape.LeanRight, "lean-r", "Input or output", "[/", "/]"),
        new(FlowchartNodeShape.LeanLeft, "lean-l", "Output or input", "[\\", "\\]"),
        new(FlowchartNodeShape.Trapezoid, "trap-b", "Trapezoid", "[/", "\\]"),
        new(FlowchartNodeShape.TrapezoidAlternate, "trap-t", "Trapezoid, upside down", "[\\", "/]"),
        new(FlowchartNodeShape.Asymmetric, "odd", "Flag", ">", "]"),
        new(FlowchartNodeShape.Ellipse, "ellipse", "Ellipse", "(-", "-)"),
        new(FlowchartNodeShape.Text, "text", "Text only"),
        new(FlowchartNodeShape.Document, "doc", "Document"),
        new(FlowchartNodeShape.StackedDocument, "docs", "Documents"),
        new(FlowchartNodeShape.LinedDocument, "lin-doc", "Lined document"),
        new(FlowchartNodeShape.TaggedDocument, "tag-doc", "Tagged document"),
        new(FlowchartNodeShape.StackedRectangle, "st-rect", "Processes"),
        new(FlowchartNodeShape.LinedRectangle, "lin-rect", "Shaded process"),
        new(FlowchartNodeShape.DividedRectangle, "div-rect", "Divided process"),
        new(FlowchartNodeShape.TaggedRectangle, "tag-rect", "Tagged process"),
        new(FlowchartNodeShape.WindowPane, "win-pane", "Internal storage"),
        new(FlowchartNodeShape.SlopedRectangle, "sl-rect", "Manual input"),
        new(FlowchartNodeShape.InvertedTriangle, "flip-tri", "Manual file"),
        new(FlowchartNodeShape.Triangle, "tri", "Extract"),
        new(FlowchartNodeShape.NotchedRectangle, "notch-rect", "Card"),
        new(FlowchartNodeShape.NotchedPentagon, "notch-pent", "Loop limit"),
        new(FlowchartNodeShape.Delay, "delay", "Delay"),
        new(FlowchartNodeShape.CurvedTrapezoid, "curv-trap", "Display"),
        new(FlowchartNodeShape.HorizontalCylinder, "h-cyl", "Direct access storage"),
        new(FlowchartNodeShape.LinedCylinder, "lin-cyl", "Disk"),
        new(FlowchartNodeShape.BowRectangle, "bow-rect", "Stored data"),
        new(FlowchartNodeShape.Datastore, "datastore", "Data store"),
        new(FlowchartNodeShape.Flag, "flag", "Paper tape"),
        new(FlowchartNodeShape.Cloud, "cloud", "Cloud"),
        new(FlowchartNodeShape.Bang, "bang", "Bang"),
        new(FlowchartNodeShape.Bolt, "bolt", "Communication link"),
        new(FlowchartNodeShape.Hourglass, "hourglass", "Collate"),
        new(FlowchartNodeShape.Brace, "brace", "Comment, left"),
        new(FlowchartNodeShape.BraceRight, "brace-r", "Comment, right"),
        new(FlowchartNodeShape.Braces, "braces", "Comment, both sides"),
        new(FlowchartNodeShape.Folder, "folder", "Folder"),
        new(FlowchartNodeShape.Bucket, "bucket", "Bucket"),
        new(FlowchartNodeShape.Console, "console", "Console"),
        new(FlowchartNodeShape.Browser, "browser", "Browser"),
        new(FlowchartNodeShape.Person, "person", "Person"),
        new(FlowchartNodeShape.SmallCircle, "sm-circ", "Start"),
        new(FlowchartNodeShape.Stop, "fr-circ", "Stop"),
        new(FlowchartNodeShape.CrossedCircle, "cross-circ", "Summary"),
        new(FlowchartNodeShape.Fork, "fork", "Fork or join"),
        new(FlowchartNodeShape.Choice, "choice", "Small decision"),
        new(FlowchartNodeShape.Anchor, "anchor", "Anchor"),
    ];

    private static readonly Kind[] FlowchartNodes = Array.ConvertAll(Shapes, shape => new Kind(shape.Id, shape.Name));
    private static readonly Kind[] FlowchartLinks = [
        new("-->", "Arrow"), new("---", "Line"), new("-.->", "Dotted arrow"), new("-.-", "Dotted line"), new("==>", "Thick arrow"), new("===", "Thick line"),
        new("<-->", "Arrow both ways"), new("<-.->", "Dotted both ways"), new("<==>", "Thick both ways"), new("--o", "Circle"), new("--x", "Cross"),
        new("o--o", "Circles"), new("x--x", "Crosses"), new("~~~", "Invisible"),
    ];
    private static readonly Kind[] SequenceNodes = [
        new("participant", "Participant"), new("actor", "Actor"), new("boundary", "Boundary"), new("control", "Control"), new("entity", "Entity"),
        new("database", "Database"), new("collections", "Collections"), new("queue", "Queue"),
    ];
    private static readonly Kind[] SequenceLinks = [
        new("->>", "Message"), new("-->>", "Reply"), new("-)", "Asynchronous"), new("--)", "Asynchronous reply"), new("-x", "Lost message"), new("--x", "Lost reply"),
        new("->", "Line"), new("-->", "Dotted line"), new("<<->>", "Both ways"), new("<<-->>", "Dotted both ways"),
    ];
    private static readonly Kind[] ClassNodes = [
        new("class", "Class"), new("interface", "Interface"), new("abstract", "Abstract class"), new("enumeration", "Enumeration"), new("service", "Service"),
    ];
    private static readonly Kind[] ClassLinks = [
        new("-->", "Association"), new("--", "Link"), new("<|--", "Inheritance"), new("--|>", "Inherits from"), new("*--", "Composition"), new("o--", "Aggregation"),
        new("..>", "Dependency"), new("..|>", "Realization"), new("..", "Dashed link"),
    ];
    private static readonly Kind[] StateNodes = [new("state", "State"), new("choice", "Choice"), new("fork", "Fork"), new("join", "Join")];
    private static readonly Kind[] StateLinks = [new("-->", "Transition")];
    private static readonly Kind[] EntityNodes = [new("entity", "Entity")];
    private static readonly Kind[] EntityLinks = [
        new("||--o{", "One to zero or more"), new("||--|{", "One to one or more"), new("||--||", "One to one"), new("||--o|", "One to zero or one"),
        new("}o--o{", "Many to many"), new("}|--|{", "One or more to one or more"), new("}o--||", "Zero or more to one"),
        new("||..o{", "One to zero or more, dashed"), new("}o..o{", "Many to many, dashed"),
    ];

    public static (Kind[] Elements, Kind[] Links) Of(string type) => type switch {
        "flowchart" or "swimlane" => (FlowchartNodes, FlowchartLinks),
        "sequence" => (SequenceNodes, SequenceLinks),
        "class" => (ClassNodes, ClassLinks),
        "state" => (StateNodes, StateLinks),
        "er" => (EntityNodes, EntityLinks),
        _ => ([], []),
    };

    public static string Name(FlowchartNodeShape shape) {
        foreach (ref readonly Shape known in Shapes.AsSpan()) {
            if (known.Value == shape)
                return known.Id;
        }
        return shape == FlowchartNodeShape.Start ? "sm-circ" : "rect";
    }

    public static string Name(FlowchartEdge edge) {
        (char Start, char End) heads = (Head(edge.FromEnd, '<'), Head(edge.ToEnd, '>'));
        string line = (edge.Line, heads.End) switch {
            (FlowchartEdgeStroke.Invisible, _) => "~~~",
            (FlowchartEdgeStroke.Dotted, _) => "-.-",
            (FlowchartEdgeStroke.Thick, '\0') => "===",
            (FlowchartEdgeStroke.Thick, _) => "==",
            (_, '\0') => "---",
            _ => "--",
        };
        return edge.Line == FlowchartEdgeStroke.Invisible ? line : $"{Text(heads.Start)}{line}{Text(heads.End)}";

        static char Head(FlowchartArrowHead head, char arrow) => head switch {
            FlowchartArrowHead.Arrow => arrow,
            FlowchartArrowHead.Circle => 'o',
            FlowchartArrowHead.Cross => 'x',
            _ => '\0',
        };
        static string Text(char head) => head == '\0' ? "" : head.ToString();
    }

    public static string Name(SequenceParticipantKind kind) => SequenceNodes[(int)kind].Id;

    /// <summary>The kind of a state, with <c>start</c> and <c>end</c> for the two that <c>[*]</c> stands for.</summary>
    public static string Name(StateNodeKind kind) => kind switch {
        StateNodeKind.Initial => "start",
        StateNodeKind.Final => "end",
        StateNodeKind.Choice => "choice",
        StateNodeKind.Fork => "fork",
        StateNodeKind.Join => "join",
        _ => "state",
    };

    public static string Name(ReadOnlySpan<char> annotation) {
        foreach (ref readonly Kind known in ClassNodes.AsSpan()) {
            if (annotation.Equals(known.Id, StringComparison.OrdinalIgnoreCase))
                return known.Id;
        }
        return "class";
    }

    public static bool Has(Kind[] kinds, string id) {
        foreach (ref readonly Kind known in kinds.AsSpan()) {
            if (known.Id == id)
                return true;
        }
        return false;
    }
}
