using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Conformance;

public sealed class RenderedPlacementReviewTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static PixelScene Render(string source, bool modern = true) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XElement Xml(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    private static int Find(PixelScene scene, string id) => Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index;
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
    private static bool Contains(XElement rectangle, Vector2 point) => point.X >= Number(rectangle, "x") && point.X <= Number(rectangle, "x") + Number(rectangle, "width") && point.Y >= Number(rectangle, "y") && point.Y <= Number(rectangle, "y") + Number(rectangle, "height");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchitectureJunction_StraightThroughPortsStayAlignedAndContinuous(bool modern) {
        PixelScene scene = Render("architecture-beta\nservice a(server)[API]\njunction j\nservice b(database)[Data]\na:R -- L:j\nj:R --> L:b", modern);
        (ScenePart Part, int Index)[] edges = scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Vector2[] first = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edges[0].Index && area.Line).Points!;
        Vector2[] second = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edges[1].Index && area.Line).Points!;
        Assert.All(first.Concat(second), point => Assert.Equal(first[0].Y, point.Y, 2));
        Assert.Equal(first[^1], second[0]);
        Assert.Equal("j", scene.Parts[edges[0].Part.To].Id);
        Assert.Equal("j", scene.Parts[edges[1].Part.From].Id);
        (Vector2 Min, Vector2 Max) junction = scene.PartBounds(Find(scene, "j"));
        Vector2 center = (junction.Min + junction.Max) / 2;
        Assert.DoesNotContain(Xml(scene).Descendants(Svg + "circle"), circle => Vector2.Distance(new(Number(circle, "cx"), Number(circle, "cy")), center) < 0.1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClassNotes_PrecedeTheirTargetAndKeepGeneralNotesBesideTheNoteRank(bool modern) {
        PixelScene scene = Render("classDiagram\nclass A\nnote for A \"Useful note\"\nnote \"General note\"", modern);
        (Vector2 Min, Vector2 Max) target = scene.PartBounds(Find(scene, "A"));
        (ScenePart Part, int Index)[] notes = scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Note).ToArray();
        (ScenePart Part, int Index) attached = Assert.Single(notes, item => item.Part.Text == "Useful note");
        (ScenePart Part, int Index) general = Assert.Single(notes, item => item.Part.Text == "General note");
        (Vector2 Min, Vector2 Max) own = scene.PartBounds(attached.Index);
        (Vector2 Min, Vector2 Max) free = scene.PartBounds(general.Index);
        Assert.True(own.Max.Y < target.Min.Y);
        Assert.True(free.Min.X > own.Max.X);
        Assert.True(free.Min.Y < target.Min.Y);
        Assert.Equal(Find(scene, "A"), attached.Part.From);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UsecaseNotes_StayOnThePrecedingSideBesideTheActor(bool modern) {
        PixelScene scene = Render("usecase-beta\nactor User\nA(\"Work\")\nnote for A \"Details\"\nUser --> A", modern);
        (Vector2 Min, Vector2 Max) target = scene.PartBounds(Find(scene, "A"));
        (Vector2 Min, Vector2 Max) actor = scene.PartBounds(Find(scene, "User"));
        (ScenePart Part, int Index) note = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Kind == ScenePartKind.Note);
        (Vector2 Min, Vector2 Max) own = scene.PartBounds(note.Index);
        Assert.True(own.Max.X < target.Min.X);
        Assert.True(own.Min.Y > actor.Max.Y);
        Assert.Equal(Find(scene, "A"), note.Part.From);
    }

    [Theory]
    [InlineData("extend")]
    [InlineData("include")]
    public void UsecaseStereotype_HasAVisibleRoundedCaptionBox(string relation) {
        PixelScene scene = Render("usecase-beta\nA(\"Optional\")\nB(\"Base\")\nA ..> : " + relation + " B");
        XElement root = Xml(scene);
        XElement text = Assert.Single(root.Descendants(Svg + "text"), label => label.Value.Contains(relation, StringComparison.Ordinal));
        Vector2 center = new(Number(text, "x"), Number(text, "y"));
        Assert.Contains(root.Descendants(Svg + "rect"), rectangle => rectangle.Attribute("stroke") is not null && rectangle.Attribute("rx") is not null && Number(rectangle, "rx") > 0 && Contains(rectangle, center));
    }

    [Fact]
    public void StateComposite_HasARoundedFrameAndSeparatedHeaderBand() {
        PixelScene scene = Render("stateDiagram-v2\nstate Work {\n[*] --> A\nA --> B\nB --> [*]\n}\nWork --> Done");
        (Vector2 Min, Vector2 Max) group = scene.PartBounds(Find(scene, "Work"));
        XElement root = Xml(scene);
        XElement frame = Assert.Single(root.Descendants(Svg + "rect"), rectangle => rectangle.Attribute("stroke") is not null && rectangle.Attribute("rx") is not null && MathF.Abs(Number(rectangle, "x") - group.Min.X) < 0.1f && MathF.Abs(Number(rectangle, "y") - group.Min.Y) < 0.1f);
        Assert.True(Number(frame, "rx") > 0);
        XElement heading = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "Work");
        Vector2 at = new(Number(heading, "x"), Number(heading, "y"));
        // The body is a square one over the frame, from below the title to its foot.
        Assert.Contains(root.Descendants(Svg + "rect"), rectangle => rectangle.Attribute("rx") is null && rectangle.Attribute("stroke") is not null && rectangle.Attribute("x") is not null
            && Number(rectangle, "x") == Number(frame, "x") && Number(rectangle, "width") == Number(frame, "width") && Number(rectangle, "y") > at.Y
            && MathF.Abs(Number(rectangle, "y") + Number(rectangle, "height") - group.Max.Y) < 0.1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThreeSetVenn_UsesTheFamiliarLeftRightTopOrder(bool modern) {
        PixelScene scene = Render("venn-beta\nset A: 10\nset B: 10\nset C: 10\nunion A,B: 3\nunion A,C: 3\nunion B,C: 3\nunion A,B,C: 1", modern);
        XElement root = Xml(scene);
        Assert.Equal(3, root.Descendants(Svg + "circle").Count());
        XElement Label(string name) {
            return Assert.Single(root.Descendants(Svg + "text"), text => text.Value == name);
        }

        Assert.True(Number(Label("A"), "x") < Number(Label("B"), "x"));
        Assert.True(Number(Label("C"), "y") < Number(Label("A"), "y"));
        Assert.True(Number(Label("C"), "y") < Number(Label("B"), "y"));
    }

    [Fact]
    public void ConcurrentStateRegions_UseOneDashedDividerInsideTheSharedFrame() {
        PixelScene scene = Render("stateDiagram-v2\nstate Work {\nA --> B\n--\nC --> D\n}");
        XElement[] dividers = Xml(scene).Descendants().Where(element => element.Attribute("stroke-dasharray") is not null).ToArray();
        XElement divider = Assert.Single(dividers);
        Assert.Equal(Number(divider, "x1"), Number(divider, "x2"));
        Assert.True(Number(divider, "y1") < Number(divider, "y2"));
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
    }

    [Fact]
    public void StateHeaders_PreserveAuthoredFrameColorsAndNestedDirection() {
        PixelScene scene = Render("stateDiagram-v2\ndirection LR\nstate Work {\ndirection TB\nA --> B\n}\nWork --> Done\nstyle Work fill:#123456,stroke:#abcdef,color:#ffffff");
        (Vector2 Min, Vector2 Max) group = scene.PartBounds(Find(scene, "Work"));
        (Vector2 Min, Vector2 Max) first = scene.PartBounds(Find(scene, "A"));
        (Vector2 Min, Vector2 Max) second = scene.PartBounds(Find(scene, "B"));
        (Vector2 Min, Vector2 Max) done = scene.PartBounds(Find(scene, "Done"));
        Assert.True(first.Max.Y < second.Min.Y);
        Assert.Equal(first.Min.X, second.Min.X);
        Assert.True(group.Max.X < done.Min.X);
        XElement root = Xml(scene);
        Assert.Contains(root.Descendants(Svg + "rect"), rectangle => (string?)rectangle.Attribute("fill") == "#123456" && MathF.Abs(Number(rectangle, "x") - group.Min.X) < 0.1f);
        Assert.Contains(root.Descendants(Svg + "rect"), rectangle => (string?)rectangle.Attribute("stroke") == "#abcdef" && MathF.Abs(Number(rectangle, "x") - group.Min.X) < 0.1f);
        XElement title = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "Work");
        Assert.Equal("#ffffff", (string?)title.Attribute("fill"));
        Assert.True(Number(title, "y") < first.Min.Y);
    }

    [Fact]
    public void ThreeConcurrentRegions_KeepTheirMembershipAndTwoInteriorDividers() {
        PixelScene scene = Render("stateDiagram-v2\nstate Work {\nA --> B\n--\nC --> D\n--\nE --> F\n}");
        (Vector2 Min, Vector2 Max) frame = scene.PartBounds(Find(scene, "Work"));
        XElement[] dividers = Xml(scene).Descendants().Where(element => element.Attribute("stroke-dasharray") is not null).ToArray();
        Assert.Equal(2, dividers.Length);
        foreach (XElement? divider in dividers) {
            Assert.Equal(Number(divider, "x1"), Number(divider, "x2"));
            Assert.InRange(Number(divider, "x1"), frame.Min.X + 1, frame.Max.X - 1);
            Assert.InRange(Number(divider, "y1"), frame.Min.Y + 1, frame.Max.Y - 1);
            // Down to the frame's foot, as in Mermaid 13.0.0.
            Assert.InRange(Number(divider, "y2"), Number(divider, "y1") + 1, frame.Max.Y + 0.1f);
        }
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Equal(6, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void VerticalGitMerge_FitsACompactTerminalPanelWithoutShrinkingText(string direction) {
        PixelScene scene = Render("gitGraph " + direction + ":\ncommit id: \"root\" tag: \"v1\"\nbranch feature\ncommit id: \"change\" type: HIGHLIGHT\ncheckout main\ncommit id: \"main-work\" type: REVERSE\nmerge feature id: \"release\" tag: \"v2\"");
        XElement root = Xml(scene);
        Assert.InRange(Number(root, "width"), 100, 220);
        foreach (string id in new[] { "root", "change", "main-work", "release" }) {
            XElement label = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == id);
            Assert.Equal(10, Number(label, "font-size"));
        }
        foreach (string branch in new[] { "main", "feature" }) {
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(Find(scene, branch));
            XElement label = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == branch);
            Assert.Equal(14, Number(label, "font-size"));
            float measured = new LabelFont { Size = 14 }.Measure(branch) * 1.1f;
            // Mermaid 13's box: the name, boxExtraX 18 and gitBranchLabelPaddingX 16 (diagram-gitgraph layout/labels.ts).
            Assert.InRange(bounds.Max.X - bounds.Min.X - measured, 30, 34.1f);
        }
        Assert.Equal(4, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void VerticalGitLabels_StayLeftOfTheirOwnCommitAndHeadersFollowTheTimeOrigin(string direction) {
        PixelScene scene = Render("gitGraph " + direction + ":\ncommit id: \"root\" tag: \"v1\"\nbranch feature\ncommit id: \"change\"\ncheckout main\ncommit id: \"main-work\"\nmerge feature id: \"release\"");
        XElement root = Xml(scene);
        Vector2 Position(string id) {
            int node = Find(scene, id);
            foreach ((ScenePart Part, int Index) edge in scene.Parts.Select((part, index) => (Part: part, Index: index)).Where(item => item.Part.Kind == ScenePartKind.Edge)) {
                Vector2[] points = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge.Index && area.Line).Points!;
                if (edge.Part.From == node)
                    return points[0];
                if (edge.Part.To == node)
                    return points[^1];
            }
            throw new InvalidOperationException("Missing commit route.");
        }
        foreach (string id in new[] { "root", "change", "main-work", "release" }) {
            XElement label = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == id);
            Assert.True(Number(label, "x") < Position(id).X - 7, id);
        }
        XElement header = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "main");
        Assert.True(direction == "BT" ? Number(header, "y") > Position("root").Y : Number(header, "y") < Position("root").Y);
        XElement tag = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "v1");
        Assert.True(Number(tag, "x") > Position("root").X);
    }
}
