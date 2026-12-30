using System.Numerics;
using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Xunit;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// The ranks of a swimlane whose links start or end at a lane or a nested group, against Mermaid 13.0.0's: such a group takes its
/// place in the order as a box does, so that what follows it comes after what leads to it. And where such links end.
/// </summary>
public sealed class SwimlaneLinkRankTests {
    private const string Lanes = "  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n";

    // The boxes of each rank, as Mermaid 13.0.0 draws them; the second value is `ignoreCrossLaneEdges: false`.
    [Theory]
    [InlineData("TB", false, "A --> Work", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "A --> Work; Work --> Q", "B F start | A C G | D Q | E Z")]
    [InlineData("TB", false, "Work --> Rest", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Work --> C", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "C --> Work", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "A --> Inner", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Inner --> A; Inner --> G", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Rest --> Inner; Inner --> Rest", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Work --> Inner", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Z --> Work; Work --> start", "B F start | A C G | D Z | E")]
    [InlineData("TB", false, "Work --> Q; Q --> Rest; Rest --> P; P --> B", "F Q | B G P | C start | A D | E Z")]
    [InlineData("LR", false, "A --> Work; Work --> Q", "B F start | A C G | D Z | E Q")]
    [InlineData("LR", false, "Inner --> A; Inner --> G", "B F start | A C G | D Z | E")]
    [InlineData("LR", false, "Z --> Work; Work --> start", "B F start | A C G | D Z | E")]
    [InlineData("LR", false, "Work --> Q; Q --> Rest; Rest --> P; P --> B", "F start | A G | Q | Z | B P | C | D | E")]
    [InlineData("TB", false, "A -->|yes| Work; Work -->|yes| Q", "B F start | A C G | D Q | E Z")]
    [InlineData("LR", false, "Work -->|yes| Q; Q -->|yes| Rest; Rest -->|yes| P; P -->|yes| B", "F start | A G | Q | Z | B P | C | D | E")]
    [InlineData("BT", false, "A --> Work; Work --> Q", "B F start | A C G | D Q | E Z")]
    [InlineData("RL", false, "Work --> Q; Q --> Rest; Rest --> P; P --> B", "F Q | B G P | C start | A D | E Z")]
    [InlineData("TB", false, "Work --> Work; Inner --> Inner; A --> A; Work --> Q", "B F Q | C G start | A D | E Z")]
    [InlineData("TB", false, "A ~~~ Work; Work ~~~ Q; Rest ~~~ Q; A ~~~ F; Q ~~~ G; B ~~~ E", "B start | A C F | D G Q | E Z")]
    [InlineData("TB", false, "A ----> Work; Work ----> Q; Rest ----> Q; A ----> F; Q ----> G; B ----> E", "B start | A C F | D G Q | E Z")]
    [InlineData("TB", false, "A <--> Work; Work <--> Q; Rest <--> Q; A <--> F; Q <--> G; B <--> E", "B start | A C F | D G Q | E Z")]
    [InlineData("TB", true, "A --> Work; Work --> Q", "B F start | A C G | D Z | E Q")]
    [InlineData("TB", true, "Z --> Work; Work --> start", "B F | C G start | A D | E Z")]
    [InlineData("TB", true, "Work --> Q; Q --> Rest; Rest --> P; P --> B", "F start | A G Q | Z | P | B | C | D | E")]
    [InlineData("TB", true, "Inner --> A; Inner --> G", "B F start | A C G | D Z | E")]
    [InlineData("TB", true, "Work --> Rest", "B F start | A C G | D Z | E")]
    public void LinksAtALane_RankWhatFollowsIt(string direction, bool crossLanes, string links, string ranks) {
        string source = (crossLanes ? "---\nconfig:\n  swimlane:\n    ignoreCrossLaneEdges: false\n---\n" : "") + $"swimlane-beta {direction}\n{Lanes}  {links.Replace("; ", "\n  ")}\n";
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source);
        var boxes = new List<(string Id, float At)>();
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != ScenePartKind.Node)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Vector2 middle = (min + max) / 2;
            boxes.Add((scene.Parts[i].Id!, direction switch { "TB" => middle.Y, "BT" => -middle.Y, "LR" => middle.X, _ => -middle.X }));
        }
        var found = new StringBuilder();
        float last = float.NaN;
        foreach ((string id, float at) in boxes.OrderBy(box => MathF.Round(box.At)).ThenBy(box => box.Id, StringComparer.Ordinal)) {
            found.Append(found.Length == 0 ? "" : at - last > 2 ? " | " : " ").Append(id);
            last = at;
        }
        Assert.Equal(ranks, found.ToString());
    }

    // Mermaid 13.0.0 draws all of these through a title but the last.
    [Theory]
    [InlineData("TB", "Work --> Q; Q --> Rest; Rest --> P; P --> B")]
    [InlineData("TB", "Work --> C")]
    [InlineData("BT", "Work --> Inner")]
    [InlineData("TB", "Work --> Work; Work --> Q")]
    [InlineData("TB", "Z --> Work; Work -->|yes| start")]
    [InlineData("LR", "Work --> C; Q --> Rest")]
    public void LinksAtALane_StayOffItsTitle(string direction, string links) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, $"swimlane-beta {direction}\n{Lanes}  {links.Replace("; ", "\n  ")}\n");
        bool upright = direction is "TB" or "BT";
        (Vector2 lane, _) = Bounds(scene, ScenePartKind.Group, "Work");
        Assert.All(Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Edge), i => {
            (Vector2 min, _) = scene.PartBounds(i);
            // The band is 21 px; a line is 2 px wide.
            Assert.True((upright ? min.Y - lane.Y : min.X - lane.X) >= 19, $"{scene.Parts[i].Id}: {min} in {lane}");
        });
    }

    // Mermaid 13.0.0 ends these links in the lane before.
    [Theory]
    [InlineData("TB")]
    [InlineData("LR")]
    [InlineData("BT")]
    [InlineData("RL")]
    public void ALinkToAnEmptyLane_EndsAtIt(string direction) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, $"swimlane-beta {direction}\n  A --> B\n  subgraph Work\n    C --> D\n  end\n  subgraph Bare\n  end\n  subgraph Rest\n    F --> G\n  end\n  B --> Bare\n  Bare --> F\n");
        bool upright = direction is "TB" or "BT";
        ((Vector2 low, Vector2 high), (_, Vector2 before), (Vector2 after, _)) = (Bounds(scene, ScenePartKind.Group, "Bare"), Bounds(scene, ScenePartKind.Group, "Work"), Bounds(scene, ScenePartKind.Group, "Rest"));
        int[] links = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Edge)];
        (_, Vector2 to) = scene.PartBounds(links[^2]);
        (Vector2 from, _) = scene.PartBounds(links[^1]);
        // The bounds are the line's, without its arrowhead.
        Assert.InRange(upright ? low.X - to.X : low.Y - to.Y, 0, 15);
        Assert.InRange(upright ? high.X - from.X : high.Y - from.Y, -1.5f, 1.5f);
        // It lies where the source has it.
        Assert.True(upright ? before.X <= low.X + 1 && after.X >= high.X - 1 : before.Y <= low.Y + 1 && after.Y >= high.Y - 1);
    }

    private static PixelScene Arrange(MermaidParserContext context, string source) =>
        MermaidDiagram.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })!;

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, ScenePartKind kind, string id) =>
        scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == kind && scene.Parts[i].Id == id));
}
