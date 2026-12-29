using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal sealed partial class FlowchartPixelLowering {
    /// <summary>A frame's padding on its sides and below a title at the top: Mermaid 13's <c>groupPad</c> (shared/src/layout/graph.ts:50-61).</summary>
    private float ClusterSide => IsAgentflow ? AgentflowGroupPad : 20 * _options.Font.Size / 16;

    /// <summary>
    /// Where a subgraph's title sits: its own <c>titlePosition</c> (flowchart only), then the configuration's
    /// (shared/src/config/group-title-position.ts:96-104). Swimlanes place their titles their own way.
    /// </summary>
    private GroupTitlePlace TitlePlace(int row) {
        if (_swimlanes)
            return GroupTitlePlace.Unset;
        if (_lowTitles?.Contains(row) == true)
            return GroupTitlePlace.BottomCenter;
        if (!IsAgentflow) {
            // The last valid `titlePosition` in the subgraph's metadata; one that is not a place was warned of when read.
            GroupTitlePlace own = GroupTitlePlace.Unset;
            for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
                if (_document.Row(child).Kind == SyntaxKind.FlowchartNodeProperty && Data<FlowchartPairData>(child).Name(_document) is "titlePosition"
                    && FlowchartConfiguration.ReadPlace(Data<FlowchartPairData>(child).ValueText(_document), topOnly: false) is not GroupTitlePlace.Unset and var place)
                    own = place;
            }
            if (own != GroupTitlePlace.Unset)
                return own;
        }
        return _groupTitlePlace;
    }

    /// <summary>The subgraphs, by row, whose <c>auto</c> title goes to the bottom, as a line ran through it at the top: set for a second layout.</summary>
    private HashSet<int>? _lowTitles;
    /// <summary>The subgraphs whose <c>auto</c> title has a line through it where it is drawn; agentflow has no titles at the bottom.</summary>
    private HashSet<int>? _crossedTitles;
    /// <summary>How many lines run through the titles, once one of them is <c>auto</c>.</summary>
    private int _titleCrossings;
    /// <summary>Whether a title is <c>auto</c>, or was in the first layout.</summary>
    private bool? _autoTitles;

    /// <summary>
    /// A frame's insets: the title's band at the top, or at the bottom for a <c>bottom-…</c> place, where a flowchart puts it
    /// with no room above it (core/src/layout/title-room.ts:13-23, layered/index.ts:220-234).
    /// </summary>
    private Insets ClusterInsets(Box box, GroupTitlePlace place) {
        float side = ClusterSide, height = box.Text.Size.Y;
        if (_swimlanes)
            return new Insets(side, height + (16 * _options.Font.Size / 16), side, side);
        if (IsAgentflow) {
            // diagram-agentflow/src/layout/prepare.ts:439,452: the title's room grows by both margins.
            // A flow without a title (an anonymous one, or an id alone) has the padding at the top too.
            float top = box.Text.Size.X > 0 ? height + AgentflowTitlePad + _subgraphTitleMargin.Top + _subgraphTitleMargin.Bottom : AgentflowGroupPad;
            return new Insets(side, top, side, side);
        }
        float band = height + (16 * _options.Font.Size / 16);
        return GraphTitles.IsLow(place) ? new Insets(side, side, side, band) : new Insets(side, band + _subgraphTitleMargin.Top, side, side);
    }

    /// <summary>
    /// The center of a frame's title in layout coordinates: midway down its band, in the middle or the side padding in from the
    /// side its place names (core/src/layout/layered/index.ts:239-258). A title at the top is <c>subGraphTitleMargin.top</c> lower
    /// (diagram-flowchart/src/render/render.ts:515-516, diagram-agentflow/src/render/render.ts:178).
    /// </summary>
    private Vector2 ClusterTitle(int index, GroupTitlePlace place) {
        LayeredGraph.Item frame = Graph.Items[index];
        Vector2 text = _boxes[index].Text.Size;
        float margin = GraphTitles.IsLow(place) ? 0 : _subgraphTitleMargin.Top;
        // Half of what the band has beside the title, which is less where the width is short; Agentflow's keeps its distance.
        float down = IsAgentflow ? (AgentflowTitlePad + text.Y) / 2 : (GraphTitles.IsLow(place) ? frame.Insets.Bottom - frame.OwnRoom.Bottom : frame.Insets.Top - frame.OwnRoom.Top - margin) / 2;
        float y = GraphTitles.IsLow(place) ? frame.Top + frame.Height - down : frame.Top + down + margin;
        float reach = (frame.Width / 2) - ClusterSide - (text.X / 2);
        return new Vector2(GraphTitles.Across(place, frame.X, reach), y);
    }

    /// <summary>
    /// The title's center for drawing, in layout coordinates. <c>auto</c> takes the first top place no route runs through, else the
    /// one fewest run through, the earliest on a tie (core/src/layout/title-ladder.ts:36-82); with the same frame at every top place
    /// no layout is repeated. A crossed title then moves along its band (core/src/layout/layered/titles.ts), and one with no clear
    /// place there is noted for <c>bottom-center</c>, the ladder's end.
    /// </summary>
    private Vector2 PlaceClusterTitle(int index) {
        Box box = _boxes[index];
        if (index < Graph.LaneTitles.Length && Graph.LaneTitles[index] is { } band && box.TitlePlace is GroupTitlePlace.Unset or GroupTitlePlace.TopCenter) {
            // As the lanes engine places it, but in the frame: the band of a lane that runs across is at its side, only as wide as a line is high.
            LayeredGraph.Item frame = Graph.Items[index];
            float reach = MathF.Max(0, (frame.Width / 2) - ClusterSide - (box.Text.Size.X / 2));
            return Titles.Clear(index, new(Math.Clamp(band.X, frame.X - reach, frame.X + reach), ClusterTitle(index, GroupTitlePlace.TopCenter).Y), ClusterSide);
        }
        GroupTitlePlace place = box.TitlePlace;
        if (place == GroupTitlePlace.Unset && index < Graph.SideTitles.Length && Graph.SideTitles[index] is var across && !float.IsNaN(across))
            return Titles.Clear(index, new(across, Graph.Items[index].Top + LayeredGraph.SideTitleTop + _subgraphTitleMargin.Top + (box.Text.Size.Y / 2)), ClusterSide);
        if (place == GroupTitlePlace.Auto)
            place = Titles.BestAtTop(index, out _);
        Vector2 center = Titles.Clear(index, ClusterTitle(index, place), ClusterSide);
        if (!IsAgentflow && (_autoTitles ??= _lowTitles is not null || _boxes.Exists(static other => other.TitlePlace == GroupTitlePlace.Auto))
            && Titles.Crossings(index, center) is > 0 and var through) {
            _titleCrossings += through;
            if (_lowTitles is null && box.TitlePlace == GroupTitlePlace.Auto)
                (_crossedTitles ??= []).Add(box.Row);
        }
        return center;
    }
}
