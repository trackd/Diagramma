using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class SwimlaneCaptionSpacingTests {
    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void SequentialNestedGroups_LeaveRoomForBothClosingAndOpeningBands(bool modern, string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Team\nsubgraph first[First]\nA[Read] --> B[Write]\nend\nsubgraph second[Second]\nsubgraph third[Third]\nsubgraph fourth[Fourth]\nC[Confirm] --> D[Deliver]\nend\nend\nend\nend\nB --> C";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Render(document, modern, 300);
        Contains(scene, "Team", "first");
        Contains(scene, "Team", "second");
        Contains(scene, "second", "third");
        Contains(scene, "third", "fourth");
        Contains(scene, "first", "A");
        Contains(scene, "fourth", "D");
        (Vector2 Min, Vector2 Max) first = Bounds(scene, "first");
        (Vector2 Min, Vector2 Max) second = Bounds(scene, "second");
        Assert.True(direction == "TB" ? first.Max.Y < second.Min.Y : second.Max.Y < first.Min.Y);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void ManyRanks_KeepNestedCaptionsAndNodesInsideTheLane(bool modern, string direction) {
        StringBuilder source = new StringBuilder("swimlane-beta ").Append(direction).Append("\nsubgraph Team\nsubgraph group[Heading]\n");
        for (int i = 0; i < 150; i++) {
            source.Append('n').Append(i).Append("[Task ").Append(i).Append("]\n");
            if (i > 0)
                source.Append('n').Append(i - 1).Append(" --> n").Append(i).Append('\n');
        }
        source.Append("end\nend");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        PixelScene scene = Render(document, modern, 300);
        Contains(scene, "Team", "group");
        foreach (string id in new[] { "n0", "n74", "n149" })
            Contains(scene, "group", id);
        Assert.Equal(150, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(149, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    public void EmptyNestedGroups_StayInsideTheirParentAfterEarlierTasks(bool modern, string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Team\nBefore[Start]\nsubgraph outer[Outer]\nsubgraph empty[Empty group]\nend\nA[Read] --> B[Write]\nend\nend\nBefore --> A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (float? width in new float?[] { null, 300, 600 }) {
            PixelScene scene = Render(document, modern, width);
            Contains(scene, "Team", "outer");
            Contains(scene, "outer", "empty");
            Contains(scene, "outer", "A");
            Contains(scene, "outer", "B");
            Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            if (direction is "LR" or "RL") {
                var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
                XElement title = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Team");
                float size = Number(title, "font-size");
                float half = modern ? size / 2 : new LabelFont { Size = size }.Measure("Team") / 2;
                Assert.True(Bounds(scene, "outer").Min.X > Number(title, "x") + half + 2, "A nested group overlaps its lane title.");
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void AuthoredRankSpacing_RemainsTheMinimumBetweenCaptionFreeTasks(bool modern, string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'flowchart':{'rankSpacing':140}}}%%\n" + Source(direction, 2, multiline: true));
        PixelScene scene = Render(document, modern, 300);
        (Vector2 Min, Vector2 Max) a = Bounds(scene, "A");
        (Vector2 Min, Vector2 Max) b = Bounds(scene, "B");
        float gap = direction == "TB" ? b.Min.Y - a.Max.Y : a.Min.Y - b.Max.Y;
        Assert.InRange(gap, 139.99f, 140.01f);
        AssertHierarchy(scene, 2);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, string, int> Depths {
        get {
            var data = new TheoryData<bool, string, int>();
            foreach (bool modern in new[] { false, true }) {
                foreach (string direction in new[] { "TB", "BT" }) {
                    foreach (int depth in new[] { 1, 2, 3 })
                        data.Add(modern, direction, depth);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void InnerRankGaps_ReserveCaptionsOnlyWhereTheyAppear(bool modern, string direction, int depth) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(direction, depth, multiline: false));
        ScenePart[]? original = null;
        foreach (float? width in new float?[] { null, 300, 600 }) {
            PixelScene scene = Render(document, modern, width);
            (Vector2 Min, Vector2 Max) a = Bounds(scene, "A");
            (Vector2 Min, Vector2 Max) b = Bounds(scene, "B");
            float gap = direction == "TB" ? b.Min.Y - a.Max.Y : a.Min.Y - b.Max.Y;
            Assert.InRange(gap, 49.99f, 50.01f);
            AssertHierarchy(scene, depth);
            if (original is null)
                original = scene.Parts.ToArray();
            else
                Assert.Equal(original, scene.Parts);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Depths))]
    public void MultilineCaptions_KeepTheirInkAboveChildrenAndInsideOwners(bool modern, string direction, int depth) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(direction, depth, multiline: true));
        foreach (float? width in new float?[] { null, 300, 600 }) {
            PixelScene scene = Render(document, modern, width);
            AssertHierarchy(scene, depth);
            var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
            foreach (XElement? text in svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value.StartsWith("Heading ", StringComparison.Ordinal))) {
                float y = Number(text, "y"), size = Number(text, "font-size");
                Assert.True(y + (size / 2) < MathF.Min(Bounds(scene, "A").Min.Y, Bounds(scene, "B").Min.Y), $"Caption '{text.Value}' overlaps a task.");
            }
            for (int i = 1; i < depth; i++) {
                float bottom = svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value.StartsWith("Heading ", StringComparison.Ordinal) && element.Value.EndsWith(" " + i, StringComparison.Ordinal))
                    .Max(element => Number(element, "y") + (Number(element, "font-size") / 2));
                Assert.True(bottom < Bounds(scene, "g" + (i + 1)).Min.Y, "A parent caption overlaps its child group.");
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    internal static string Source(string direction, int depth, bool multiline) {
        StringBuilder source = new StringBuilder("%% 😀\nswimlane-beta ").Append(direction).Append("\nsubgraph Team\n");
        for (int i = 1; i <= depth; i++) {
            source.Append("subgraph g").Append(i).Append("[\"Heading ").Append(i);
            if (multiline)
                source.Append("<br/>Heading continuation ").Append(i).Append("<br/>Heading final ").Append(i);
            source.Append("\"]\n");
        }
        source.Append("A[Read] --> B[Write]\n");
        for (int i = 0; i < depth; i++)
            source.Append("end\n");
        return source.Append("C[Confirm]\nend\nsubgraph Delivery\nD[Deliver]\nend\nB --> C --> D").ToString();
    }

    private static PixelScene Render(MermaidDocument document, bool modern, float? width) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
        }));

    private static void AssertHierarchy(PixelScene scene, int depth) {
        string parent = "Team";
        for (int i = 1; i <= depth; i++) {
            string child = "g" + i;
            Contains(scene, parent, child);
            parent = child;
        }
        Contains(scene, parent, "A");
        Contains(scene, parent, "B");
        Contains(scene, "Team", "C");
        Contains(scene, "Delivery", "D");
        foreach (string id in new[] { "A", "B", "C", "D" }) {
            int index = Index(scene, id);
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
            Assert.Equal(index, scene.HitTest((bounds.Min + bounds.Max) / 2, 0));
        }
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    private static void Contains(PixelScene scene, string parent, string child) {
        (Vector2 Min, Vector2 Max) outer = Bounds(scene, parent);
        (Vector2 Min, Vector2 Max) inner = Bounds(scene, child);
        Assert.True(inner.Min.X >= outer.Min.X - 0.01f && inner.Max.X <= outer.Max.X + 0.01f && inner.Min.Y >= outer.Min.Y - 0.01f && inner.Max.Y <= outer.Max.Y + 0.01f, $"{child} {inner} escapes {parent} {outer}");
    }
    private static int Index(PixelScene scene, string id) => Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == id);
    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) => scene.PartBounds(Index(scene, id));
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
}
