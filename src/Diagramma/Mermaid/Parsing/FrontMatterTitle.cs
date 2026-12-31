using D = Diagramma.Mermaid.Diagrams;

namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// The front matter <c>title</c> as Mermaid 13's label reader reads it for the type that draws it (core text/label-source.ts):
/// tags are drawn, and markdown is where the type's <c>markdownAlwaysOn</c> is set, which state and ER diagrams set themselves.
/// </summary>
internal static class FrontMatterTitle {
    /// <summary>The marks without which text reads the same as markdown.</summary>
    private static readonly SearchValues<char> s_marks = SearchValues.Create("*_`[-+\\");

    internal static MermaidLabelText Read(MermaidDocument document, FrontMatterEntry entry) {
        ReadOnlySpan<char> text = AgentflowLabelLines.Read(entry.DecodedValue);
        // Mermaid 13 draws these four types' titles as text, without a label's styles.
        if (document.Parser is UsecaseParser or GitParser or D.Json.JsonParser)
            return new(SyntaxReader.Decode(text, unquote: false), null);
        // It is a caption of the page in these types, which has no icon warning, and the type's own title in the others.
        bool caption = document.Parser is D.Agentflow.AgentflowParser or ArchitectureParser or BlockParser
            or ClassParser or EntityParser or FlowchartParser or IshikawaParser
            or KanbanParser or MindmapParser or RequirementParser or SankeyParser
            or StateParser or TreeViewParser;
        return MermaidLabelText.ReadText(document, entry.ValueSpan, text, text.ContainsAny(s_marks) && Markdown(document), icons: !caption);
    }

    private static bool Markdown(MermaidDocument document) {
        (string? section, bool byDefault) = document.Parser switch {
            // A requirement diagram measures its title without the setting (diagram-requirement layout/prepare.ts).
            RequirementParser => (null, false),
            D.Agentflow.AgentflowParser => ("agentflow", false),
            C4Parser => ("c4", false),
            CartesianParser => ("xyChart", false),
            ClassParser => ("class", false),
            CynefinParser => ("cynefin", false),
            EntityParser => ("er", true),
            FlowchartParser => ("flowchart", false),
            GanttParser => ("gantt", false),
            JourneyParser => ("journey", false),
            PacketParser => ("packet", false),
            PieParser => ("pie", false),
            QuadrantParser => ("quadrantChart", false),
            RadarParser => ("radar", false),
            SequenceParser => ("sequence", false),
            StateParser => ("state", true),
            TimelineParser => ("timeline", false),
            TreemapParser => ("treemap", false),
            VennParser => ("venn", false),
            WardleyParser => ("wardley-beta", false),
            _ => (string.Empty, false),
        };
        return section is not null && MermaidLabelText.MarkdownAlwaysOn(document, section, byDefault);
    }
}
