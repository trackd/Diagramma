using D = Diagramma.Mermaid.Diagrams;

namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// The front matter <c>title</c> as Mermaid 13's label reader reads it for the type that draws it (core text/label-source.ts):
/// tags are drawn, and markdown is where the type's <c>markdownAlwaysOn</c> is set, which state and ER diagrams set themselves.
/// </summary>
internal static class FrontMatterTitle {
    /// <summary>The marks without which text reads the same as markdown.</summary>
    private static readonly System.Buffers.SearchValues<char> s_marks = System.Buffers.SearchValues.Create("*_`[-+\\");

    internal static MermaidLabelText Read(MermaidDocument document, FrontMatterEntry entry) {
        ReadOnlySpan<char> text = D.Flowchart.AgentflowLabelLines.Read(entry.DecodedValue);
        // Mermaid 13 draws these four types' titles as text, without a label's styles.
        if (document.Parser is D.Usecase.UsecaseParser or D.Git.GitParser or D.Json.JsonParser)
            return new(SyntaxReader.Decode(text, unquote: false), null);
        // It is a caption of the page in these types, which has no icon warning, and the type's own title in the others.
        bool caption = document.Parser is D.Agentflow.AgentflowParser or D.Architecture.ArchitectureParser or D.Block.BlockParser
            or D.Class.ClassParser or D.Entity.EntityParser or D.Flowchart.FlowchartParser or D.Ishikawa.IshikawaParser
            or D.Kanban.KanbanParser or D.Mindmap.MindmapParser or D.Requirement.RequirementParser or D.Sankey.SankeyParser
            or D.State.StateParser or D.TreeView.TreeViewParser;
        return MermaidLabelText.ReadText(document, entry.ValueSpan, text, text.ContainsAny(s_marks) && Markdown(document), icons: !caption);
    }

    private static bool Markdown(MermaidDocument document) {
        (string? section, bool byDefault) = document.Parser switch {
            // A requirement diagram measures its title without the setting (diagram-requirement layout/prepare.ts).
            D.Requirement.RequirementParser => (null, false),
            D.Agentflow.AgentflowParser => ("agentflow", false),
            D.C4.C4Parser => ("c4", false),
            D.Cartesian.CartesianParser => ("xyChart", false),
            D.Class.ClassParser => ("class", false),
            D.Cynefin.CynefinParser => ("cynefin", false),
            D.Entity.EntityParser => ("er", true),
            D.Flowchart.FlowchartParser => ("flowchart", false),
            D.Gantt.GanttParser => ("gantt", false),
            D.Journey.JourneyParser => ("journey", false),
            D.Packet.PacketParser => ("packet", false),
            D.Pie.PieParser => ("pie", false),
            D.Quadrant.QuadrantParser => ("quadrantChart", false),
            D.Radar.RadarParser => ("radar", false),
            D.Sequence.SequenceParser => ("sequence", false),
            D.State.StateParser => ("state", true),
            D.Timeline.TimelineParser => ("timeline", false),
            D.Treemap.TreemapParser => ("treemap", false),
            D.Venn.VennParser => ("venn", false),
            D.Wardley.WardleyParser => ("wardley-beta", false),
            _ => (string.Empty, false),
        };
        return section is not null && MermaidLabelText.MarkdownAlwaysOn(document, section, byDefault);
    }
}
