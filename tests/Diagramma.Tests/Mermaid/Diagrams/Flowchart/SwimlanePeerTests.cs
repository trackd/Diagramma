using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Class, state, ER, requirement, use case and agentflow diagrams under <c>layout: swimlane</c>: the boxes and the lanes stand where Mermaid
/// 13.0.0 has them (Fixtures/swimlane-peers.json), every link is drawn whole, and labels stand on or beside their links.
/// </summary>
public sealed class SwimlanePeerTests {
    private const string Swimlane = "%%{init: {\"layout\": \"swimlane\"}}%%\n";

    public static TheoryData<string> Names() {
        using JsonDocument all = Fixture();
        // In one Mermaid has a state among those of a composite that it is not in (AGroupInALane_HoldsOnlyWhatIsInIt).
        return [.. all.RootElement.EnumerateArray().Select(static entry => entry.GetProperty("name").GetString()!).Where(static name => name != "state-nested")];
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void BoxesAndLanes_StandAsInMermaid13(string name) {
        using JsonDocument all = Fixture();
        JsonElement entry = all.RootElement.EnumerateArray().Single(entry => entry.GetProperty("name").GetString() == name);
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, entry.GetProperty("source").GetString()!);
        // A class box is placed by its corner in Mermaid's SVG, any other box by its middle.
        bool corner = entry.GetProperty("corner").GetBoolean();
        Vector2[] ours = [.. Parts(scene, ScenePartKind.Node).Concat(Parts(scene, ScenePartKind.Note)).Select(box => corner ? box.Min : (box.Min + box.Max) / 2)];
        Vector2[] theirs = [.. entry.GetProperty("nodes").EnumerateArray().Select(static at => new Vector2(at[0].GetSingle(), at[1].GetSingle()))];
        Assert.Equal(theirs.Length, ours.Length);
        Vector2 shift = Lowest(theirs) - Lowest(ours);
        Assert.All(ours, box => Assert.Contains(theirs, at => Near(box + shift, at)));
        Assert.All(theirs, at => Assert.Contains(ours, box => Near(box + shift, at)));
        // Mermaid leaves its lane for the boxes in no group out of the drawing, as ours does, but not out of the size.
        (Vector2 Min, Vector2 Max)[] frames = [.. entry.GetProperty("frames").EnumerateArray().Select(static at =>
            (new Vector2(at[0].GetSingle(), at[1].GetSingle()), new Vector2(at[0].GetSingle() + at[2].GetSingle(), at[1].GetSingle() + at[3].GetSingle())))];
        Assert.All(Parts(scene, ScenePartKind.Group), frame => Assert.Contains(frames, at => Near(frame.Min + shift, at.Min) && Near(frame.Max + shift, at.Max)));
        Assert.Equal(frames.Length, Parts(scene, ScenePartKind.Group).Count());

        static Vector2 Lowest(Vector2[] all) {
            return all.Aggregate(Vector2.Min);
        }

        static bool Near(Vector2 a, Vector2 b) {
            return MathF.Abs(a.X - b.X) <= 1 && MathF.Abs(a.Y - b.Y) <= 1;
        }
    }

    // A link that starts on a composite's frame and runs through the frame was cut where it came back in.
    [Theory]
    [InlineData("state Out {\n  [*] --> Idle\n  Idle --> Config : a\n  Config --> Idle : b\n}\nstate Config {\n  [*] --> Pick\n  Pick --> Show : c\n}\n", "Idle")]
    [InlineData("state Config {\n  [*] --> Pick\n  Pick --> Show\n}\nConfig --> Show : b\n", "Show")]
    public void ATransitionFromACompositesFrame_IsDrawnWhole(string source, string target) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + "stateDiagram-v2\n" + source);
        (Vector2 Min, Vector2 Max) frame = Bounds(scene, ScenePartKind.Group, "Config"), box = Bounds(scene, ScenePartKind.Node, target);
        int link = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge && scene.Parts[scene.Parts[i].From].Id == "Config" && scene.Parts[scene.Parts[i].To].Id == target);
        var ends = new List<Vector2>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Part == link)
                ends.AddRange(area.Points!);
        }

        Assert.Contains(ends, at => OnBorder(at, frame));
        Assert.Contains(ends, at => OnBorder(at, box));

        // As near as an arrowhead is long, which is no part of the line.
        static bool OnBorder(Vector2 at, (Vector2 Min, Vector2 Max) of) {
            return Vector2.Distance(at, Vector2.Clamp(at, of.Min, of.Max)) < 16 && !(at.X > of.Min.X + 6 && at.X < of.Max.X - 6 && at.Y > of.Min.Y + 6 && at.Y < of.Max.Y - 6);
        }
    }

    // The loop ended on the box round the shape: 3.6 px below an oval, further from a choice's diamond.
    [Theory]
    [InlineData("usecase-beta\nA --> A\nA --> B\n", false)]
    [InlineData("stateDiagram-v2\nstate A <<choice>>\nA --> A\nA --> B\n", true)]
    public void ALoop_BeginsAndEndsOnItsShape(string source, bool choice) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + source);
        (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, "A");
        // A choice is 28 px from corner to corner, before those are rounded.
        Vector2 middle = (min + max) / 2, half = choice ? new(14) : (max - min) / 2;
        int link = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge && scene.Parts[i].From == scene.Parts[i].To);
        var line = new List<Vector2>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Part == link)
                line.AddRange(area.Points!);
        }
        // How far out of the middle a point is, 1 on the outline.
        Vector2 from = Vector2.Abs(line[0] - middle) / half;
        Assert.Equal(1, choice ? from.X + from.Y : from.Length(), 0.03f);
    }

    // Two of the five go round. The route of another turns within the box of the oval, and what stood out of the oval was drawn.
    [Fact]
    public void LinksThatTurnWithinAnOval_AreStraight() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + "usecase-beta\nA --> B\nA --> B\nA --> B\nA --> B\nA --> B\n");
        Assert.Equal(3, Parts(scene, ScenePartKind.Edge).Count(static link => link.Max.Y - link.Min.Y < 20));
    }

    // 13.0.0 has the label over the whole line and its head.
    [Theory]
    [InlineData("swimlane-beta TB\nsubgraph A\na\nend\nsubgraph B\nb\nend\nA -->|yes| B\n")]
    [InlineData("swimlane-beta BT\nsubgraph A\na\nend\nsubgraph B\nb\nend\nA -->|yes| B\n")]
    [InlineData(Swimlane + "erDiagram\nsubgraph A\na1\nend\nsubgraph B\nb1\nend\nA ||--|| B : links\n")]
    [InlineData(Swimlane + "erDiagram\nsubgraph G\nA\nend\nB ||--o{ G : \"relates to\"\n")]
    public void ALabelThatWouldHideAShortLink_StandsBesideIt(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source);
        // The link's line is the first path and level; the label's outline is the only one with these corners.
        XElement[] shapes = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
        string[] path = shapes.First(static e => e.Name.LocalName == "path").Attribute("d")!.Value.Split(' ', ',');
        float line = float.Parse(path[1], CultureInfo.InvariantCulture);
        Assert.Equal(line, float.Parse(path[^1], CultureInfo.InvariantCulture), 0.1f);
        XElement label = shapes.First(static e => e.Name.LocalName == "rect" && (string?)e.Attribute("rx") == "6");
        float top = float.Parse(label.Attribute("y")!.Value, CultureInfo.InvariantCulture), height = float.Parse(label.Attribute("height")!.Value, CultureInfo.InvariantCulture);
        Assert.True(top + height < line || top > line, $"{top}+{height} covers {line}");
    }

    // The route turns well clear of the title, but its curve cuts the corner (usecase.md, the example with two systems).
    [Fact]
    public void ACurve_DoesNotRunOverALanesTitle() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + "usecase-beta\ndirection LR\nactor Customer\nactor Support\nsystemBoundary Storefront\n  Browse(\"Browse catalogue\")\n  Checkout(\"Checkout\")\nend\nsystemBoundary Fulfilment\n  Track(\"Track delivery\")\nend\nCustomer --> Browse\nCustomer --> Checkout\nCustomer --> Track\nSupport --> Track\nCheckout ..> : include Browse\n");
        XElement[] shapes = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
        XElement title = shapes.Single(static e => e.Name.LocalName == "text" && e.Value == "Fulfilment");
        // The text is about 58 px wide, in the middle of its x, and 10 px high above its y.
        Vector2 middle = new(float.Parse(title.Attribute("x")!.Value, CultureInfo.InvariantCulture), float.Parse(title.Attribute("y")!.Value, CultureInfo.InvariantCulture) - 5);
        int curves = 0;
        foreach (string path in shapes.Where(static e => e.Name.LocalName == "path").Select(static e => e.Attribute("d")!.Value).Where(static d => d.Contains('C') && !d.Contains('Z'))) {
            float[] at = [.. path.Split(['M', 'C', ' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(static n => float.Parse(n, CultureInfo.InvariantCulture))];
            curves++;
            for (int i = 0; i + 7 < at.Length; i += 6) {
                for (float t = 0; t <= 1; t += 0.01f) {
                    float u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                    var away = Vector2.Abs(new Vector2((a * at[i]) + (b * at[i + 2]) + (c * at[i + 4]) + (d * at[i + 6]), (a * at[i + 1]) + (b * at[i + 3]) + (c * at[i + 5]) + (d * at[i + 7])) - middle);
                    Assert.False(away.X < 29 && away.Y < 5, $"{path} runs over the title at {middle}");
                }
            }
        }
        Assert.True(curves >= 5);
    }

    // The gaps between lanes that run down, or between ranks that lie across, close up.
    [Theory]
    [InlineData("stateDiagram-v2\nstate A {\na1\n}\nstate B {\nb1\n}\nstate C {\nc1\n}\na1 --> b1\nb1 --> c1\n")]
    [InlineData("erDiagram\ndirection LR\nA ||--|| B : x\nB ||--|| C : y\nC ||--|| D : z\n")]
    public void ADrawingWiderThanTheHost_ClosesItsGaps(string source) {
        using var context = new MermaidParserContext();
        int wide = Width(null), narrow = Width(wide - 25);
        Assert.InRange(narrow, wide * 3 / 4, wide - 25);
        Assert.Equal(wide, Width(wide + 1));

        int Width(int? available) {
            return MermaidDiagram.Arrange(context.ParseReused(Swimlane + source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = available }).GetSize().Width;
        }
    }

    private const string Camera = "stateDiagram\n\n        scale 350 width\n        [*] --> NotShooting\n\n        state NotShooting {\n          [*] --> Idle\n          Idle --> Configuring : EvConfig\n          Configuring --> Idle : EvConfig\n        }\n\n        state Configuring {\n          [*] --> NewValueSelection\n          NewValueSelection --> NewValuePreview : EvNewValue\n          NewValuePreview --> NewValueSelection : EvNewValueRejected\n          NewValuePreview --> NewValueSelection : EvNewValueSaved\n\n          state NewValuePreview {\n          State1 --> State2\n          }\n        }\n";

    private const string Results = "stateDiagram\n\n        scale 600 width\n\n        [*] --> State1\n        State1 --> State2 : Succeeded\n        State1 --> [*] : Aborted\n        State2 --> State3 : Succeeded\n        State2 --> [*] : Aborted\n        state State3 {\n          state \"Accumulate Enough Data\nLong State Name\" as long1\n          long1 : Just a test\n          [*] --> long1\n          long1 --> long1 : New Data\n          long1 --> ProcessData : Enough Data\n        }\n        State3 --> State3 : Failed\n        State3 --> [*] : Succeeded / Save Result\n        State3 --> [*] : Aborted\n";

    private const string Nested = "erDiagram\n    direction LR\n    subgraph TOP\n        direction TB\n        subgraph B1\n            direction RL\n            I1 ||--|| F1 : links\n        end\n        subgraph B2\n            direction BT\n            I2 ||--|| F2 : links\n        end\n    end\n    A ||--|| TOP : links\n    TOP ||--|| B : links\n    B1 ||--|| B2 : links\n";

    // 13.0.0 leads a link to the middle of a group's side, through what stands there, and starts one behind its own box.
    [Theory]
    [InlineData("stateDiagram-v2\n    [*] --> First\n\n    state First {\n        [*] --> Second\n\n        state Second {\n            [*] --> second\n            second --> Third\n\n            state Third {\n                [*] --> third\n                third --> [*]\n            }\n        }\n    }\n", null)]
    [InlineData(Camera, null)]
    [InlineData(Nested, null)]
    [InlineData(Nested, 800)]
    // More than 5,000 px long, which counted as no way at all.
    [InlineData("stateDiagram-v2\n    direction RL\n    state Comp0 {\n        S0 --> S1\n        S1 --> S2\n        --\n        S3 --> S4\n        S4 --> S5\n        S5 --> S3\n        --\n        S6 --> S7\n        S7 --> S8\n        S8 --> S6 : back\n        --\n        [*] --> S9\n        S9 --> S10 : go\n        S10 --> S9 : back\n    }\n    X0 --> S3\n    X1 --> S9\n    X2 --> S7\n    S4 --> S1 : over\n    X0 --> Comp0\n", null)]
    [InlineData("stateDiagram-v2\n    direction RL\n    state Comp0 {\n        S0 --> S1\n        S1 --> S2\n        --\n        S3\n        state C4 {\n            S5 --> S6\n            S6 --> S7 : go\n            --\n            S8\n            --\n            S9 --> S10\n            S10 --> S11\n        }\n        S3 --> C4\n        --\n        S12 --> S13\n        S13 --> S14 : go\n        state C15 {\n            S16\n            --\n            S17\n            --\n            S18\n        }\n        S12 --> C15\n    }\n    S10 --> X0\n    S7 --> X1\n", null)]
    [InlineData("usecase-beta\nactor \"Customer Service\"\nactor \"System Administrator\"\n\"Customer Service\" --> \"Handle Tickets\"\n\"System Administrator\" --> \"Manage System\"\n", 800)]
    // Crosses one link more than on its way through three boxes.
    [InlineData("stateDiagram-v2\n    direction RL\n    state Comp0 {\n        S0 --> S1\n        S1 --> S0 : back\n        --\n        [*] --> S2\n        S2 --> S3\n        S3 --> S4\n        S4 --> S5\n        S5 --> S2\n        --\n        S6\n    }\n    state Comp1 {\n        S7 --> S8\n        S8 --> S9\n        --\n        [*] --> S10\n        S10 --> S11 : go\n        S11 --> S12 : go\n        S12 --> S13 : go\n        S13 --> S10\n    }\n    S3 --> X0\n    S3 --> X1 : out\n    S3 --> S7 : over\n", 800)]
    public void ALink_GoesRoundTheBoxes(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        var inset = new Vector2(3);
        (Vector2 Min, Vector2 Max)[] boxes = [.. Parts(scene, ScenePartKind.Node).Select(box => (box.Min + inset, box.Max - inset))];
        Vector2[][] lines = Lines(scene, steps: 8);
        Assert.NotEmpty(lines);
        foreach (Vector2[] line in lines) {
            for (int i = 1; i < line.Length; i++) {
                foreach ((Vector2 min, Vector2 max) in boxes)
                    Assert.False(PixelRoutes.Crosses(line[i - 1], line[i], min, max), $"{line[i - 1]} to {line[i]} runs through {min} to {max}");
            }
        }
    }

    // With its gaps closed up, the link into B and the one out of it ran 3 px apart.
    [Fact]
    public void LinksAtAGroupInANarrowDrawing_KeepApart() {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + "stateDiagram\n    direction LR\n    [*] --> A\n    A --> B\n    B --> C\n    state B {\n      direction LR\n      a --> b\n    }\n    B --> D\n"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 800 });
        float[] upright = [.. Lines(scene).SelectMany(static line => line.Zip(line.Skip(1))).Where(static run => run.First.X == run.Second.X && MathF.Abs(run.First.Y - run.Second.Y) > 20).Select(static run => run.First.X).Distinct().Order()];
        Assert.Equal(3, upright.Length);
        Assert.All(upright.Zip(upright.Skip(1)), static pair => Assert.True(pair.Second - pair.First > 10, $"{pair}"));
    }

    // It went from the box down, up over it, and down again past it.
    [Fact]
    public void ALinkToAGroupInANarrowDrawing_DoesNotGoRoundItsOwnBox() {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + Nested), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 800 });
        float top = Bounds(scene, ScenePartKind.Node, "B").Min.Y;
        Assert.All(Lines(scene).SelectMany(static line => line), point => Assert.True(point.Y > top, $"{point}"));
    }

    private const string Locks = "stateDiagram-v2\n  direction TB\n  [*] --> Active\n  state Active {\n    [*] --> NumOff\n    NumOff --> NumOn : press\n    NumOn --> NumOff : press\n    --\n    [*] --> CapsOff\n    CapsOff --> CapsOn : press\n    CapsOn --> CapsOff : press\n    --\n    [*] --> ScrollOff\n    ScrollOff --> ScrollOn : press\n  }\n";
    private const string Job = "stateDiagram-v2\n    state Job {\n        [*] --> Load\n        Load --> Parse\n        --\n        [*] --> Wait\n        Wait --> Save\n        --\n        Watch --> Alarm\n        Alarm --> Load : reload\n    }\n    Parse --> Wait : done\n    Save --> Report\n";

    // 13.0.0 ranks a composite's states without regard to its regions: they run into each other, and no divider is drawn.
    [Theory]
    [InlineData(Locks, "TB", "NumOff NumOn|CapsOff CapsOn|ScrollOff ScrollOn")]
    [InlineData(Locks, "LR", "NumOff NumOn|CapsOff CapsOn|ScrollOff ScrollOn")]
    [InlineData(Locks, "BT", "NumOff NumOn|CapsOff CapsOn|ScrollOff ScrollOn")]
    [InlineData(Locks + "  Off --> CapsOn : restore\n  ScrollOn --> NumOn : over\n", "TB", "NumOff NumOn|CapsOff CapsOn|ScrollOff ScrollOn")]
    [InlineData(Locks + "  Off --> CapsOn : restore\n  ScrollOn --> NumOn : over\n", "LR", "NumOff NumOn|CapsOff CapsOn|ScrollOff ScrollOn")]
    [InlineData(Job, "TB", "Parse|Wait Save|Watch Alarm Load")]
    [InlineData("stateDiagram-v2\n  direction TB\n  state Machine {\n    [*] --> Idle\n    Idle --> Running : start\n    state Running {\n      [*] --> Heating\n      Heating --> Warm\n      --\n      [*] --> Spinning\n      Spinning --> Slow\n    }\n    Idle --> Broken\n  }\n", "TB", "Heating Warm|Spinning Slow")]
    public void TheRegionsOfAState_StayTogetherInTheOrderWritten(string source, string direction, string written) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + source.Replace("direction TB", "direction " + direction, StringComparison.Ordinal));
        bool across = direction == "LR";
        float Along(Vector2 at) {
            return (across ? at.X : at.Y) * (direction == "BT" ? -1 : 1);
        }

        string[][] regions = [.. written.Split('|').Select(static region => region.Split(' '))];
        (Vector2 From, Vector2 To)[] dividers = [.. Dividers(scene).OrderBy(line => Along(line.From))];
        Assert.Equal(regions.Length - 1, dividers.Length);
        for (int i = 0; i < dividers.Length; i++) {
            (Vector2 from, Vector2 to) = dividers[i];
            Assert.Equal(Along(from), Along(to));
            Assert.All(regions[i], id => Assert.True(Middle(id) < Along(from), $"{id} is after its region"));
            Assert.All(regions[i + 1], id => Assert.True(Middle(id) > Along(from), $"{id} is before its region"));
            // Across a divider a link may run, but not along it.
            foreach (Vector2[] line in Lines(scene)) {
                foreach ((Vector2 a, Vector2 b) in line.Zip(line.Skip(1)))
                    Assert.False(Vector2.Distance(a, b) > 20 && MathF.Abs(Along(a) - Along(b)) < 1 && MathF.Abs(Along(a) - Along(from)) < 6, $"{a} to {b} runs along the divider");
            }
        }

        float Middle(string id) {
            (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, id);
            return Along((min + max) / 2);
        }
    }

    private static IEnumerable<(Vector2 From, Vector2 To)> Dividers(PixelScene scene) =>
        XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()
            .Where(static e => e.Name.LocalName == "line" && (string?)e.Attribute("stroke-dasharray") == "10 10")
            .Select(static e => (new Vector2(Number(e, "x1"), Number(e, "y1")), new Vector2(Number(e, "x2"), Number(e, "y2"))));

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    // 13.0.0 ranks the boxes of two groups in one lane by turns, so that the frames cover each other and a box stands in a group that is not its own.
    [Theory]
    [InlineData(Swimlane + Nested, "B1:I1 F1|B2:I2 F2")]
    [InlineData(Swimlane + "stateDiagram-v2\n    [*] --> First\n    state First {\n        [*] --> Second\n        state Second {\n            [*] --> second\n            second --> Third\n            state Third {\n                [*] --> third\n                third --> [*]\n            }\n        }\n    }\n", "Third:third")]
    [InlineData("swimlane-beta LR\n  subgraph lane\n    subgraph ex\n      a --> b\n    end\n    subgraph as\n      c --> d\n    end\n    ex --> as\n  end\n", "ex:a b|as:c d")]
    [InlineData(Swimlane + "stateDiagram-v2\n[*] --> Idle\nstate Active {\n  Idle --> Config : set\n  Config --> Idle : ok\n}\nstate Config {\n  [*] --> Pick\n  Pick --> Show\n}", "Config:Pick Show")]
    public void AGroupInALane_HoldsOnlyWhatIsInIt(string source, string written) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source);
        foreach (string group in written.Split('|')) {
            (Vector2 low, Vector2 high) = Bounds(scene, ScenePartKind.Group, group.Split(':')[0]);
            string[] members = group.Split(':')[1].Split(' ');
            foreach (ScenePart part in scene.Parts.Where(static part => part.Kind == ScenePartKind.Node && part.Id.Length > 0 && part.Id.All(char.IsLetterOrDigit))) {
                (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, part.Id);
                Assert.True(members.Contains(part.Id) ? min.X > low.X && min.Y > low.Y && max.X < high.X && max.Y < high.Y
                    : max.X <= low.X || min.X >= high.X || max.Y <= low.Y || min.Y >= high.Y, $"{part.Id} and {group}");
            }
        }
    }

    // A head was half hidden behind another link's label, which had no other place: the link comes to another side of its box.
    [Theory]
    [InlineData("stateDiagram\n\n        state Configuring {\n          [*] --> NewValueSelection\n          NewValueSelection --> NewValuePreview : EvNewValue\n          NewValuePreview --> NewValueSelection : EvNewValueRejected\n          NewValuePreview --> NewValueSelection : EvNewValueSaved1\n        }\n      ", null, "EvNewValue")]
    [InlineData("stateDiagram\n\n        state Configuring {\n          [*] --> NewValueSelection\n          NewValueSelection --> NewValuePreview : EvNewValue\n          NewValuePreview --> NewValueSelection : EvNewValueRejected\n          NewValuePreview --> NewValueSelection : EvNewValueSaved\n\n          state NewValuePreview {\n          State1 --> State2\n          }\n        }\n      ", null, "EvNewValueSaved")]
    [InlineData("stateDiagram\n\n        state Configuring {\n          [*] --> NewValueSelection\n          NewValueSelection --> NewValuePreview : EvNewValue\n          NewValuePreview --> NewValueSelection : EvNewValueRejected\n          NewValuePreview --> NewValueSelection : EvNewValueSaved\n\n          state NewValuePreview {\n          State1 --> State2\n          }\n        }\n      ", 800, "EvNewValueSaved")]
    [InlineData(Camera, null, "EvNewValueSaved")]
    public void ALinkUnderAnothersLabel_ComesToAnotherSide(string source, int? width, string label) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, "NewValueSelection");
        int link = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge && scene.Parts[i].Text == label);
        var ends = new List<Vector2>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Part == link)
                ends.AddRange(area.Points!);
        }

        Assert.Contains(ends, at => at.X > max.X - 1 && at.X < max.X + 16 && at.Y > min.Y && at.Y < max.Y);
    }

    // Three labelled links between a box and the group after it: 13.0.0 leaves no room for a label, and one of theirs stands far off.
    [Fact]
    public void LabelsBetweenABoxAndTheGroupAfterIt_AreBesideTheirLinks() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + Camera);
        int seen = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            seen++;
            (Vector2 min, Vector2 max) = (area.Min, area.Max);
            foreach ((Vector2 low, Vector2 high) in Parts(scene, ScenePartKind.Node))
                Assert.False(max.X > low.X && min.X < high.X && max.Y > low.Y && min.Y < high.Y, $"{scene.Parts[area.Part].Text} covers a box");
            float off = float.PositiveInfinity;
            foreach (SceneArea line in scene.PartAreas) {
                if (line.Line && line.Part == area.Part && line.Points is { } points) {
                    for (int i = 1; i < points.Length; i++)
                        off = MathF.Min(off, Vector2.Distance(Vector2.Max(Vector2.Zero, Vector2.Max(min - Vector2.Max(points[i - 1], points[i]), Vector2.Min(points[i - 1], points[i]) - max)), Vector2.Zero));
                }
            }

            Assert.True(off < 10, $"{scene.Parts[area.Part].Text} is {off} px off its link");
        }
        Assert.Equal(5, seen);
    }

    // A line along the border of a box or along a divider is not seen as one.
    [Theory]
    [InlineData("%%{init: {\"layout\": \"swimlane\"}}%%\nstateDiagram-v2\n    state Comp0 {\n        state C1 {\n            S2\n            --\n            [*] --> S3\n            S3 --> S4 : go\n            S7\n            S16\n        }\n        S17\n    }\n    S2 --> X0\n    X1 --> S17\n    X0 --> Comp0\n")]
    [InlineData("%%{init: {\"layout\": \"swimlane\", \"swimlane\": {\"ignoreCrossLaneEdges\": false, \"automaticLaneOrdering\": true}}}%%\nstateDiagram-v2\n    state Comp0 {\n        S1 --> S0 : back\n        state C2 {\n            [*] --> S8\n            S8 --> S9\n            S20 --> S21 : go\n            S21 --> S22 : go\n        }\n        S12 --> C16\n        --\n        [*] --> S23\n        S23 --> S24 : go\n        state C25 {\n            S26 --> S27\n            S27 --> S28 : go\n            [*] --> S29\n            S31 --> S32\n            S32 --> S29\n            S33 --> S34 : go\n            S34 --> S35 : go\n        }\n        S23 --> C25\n        --\n        [*] --> S36\n        S36 --> S37 : go\n        S37 --> S38 : go\n        S38 --> S39 : go\n        state C40 {\n            S42 --> S43\n            --\n            [*] --> S44\n        }\n        S36 --> C40\n    }\n    X0 --> S35\n    X1 --> S7\n    X2 --> S12\n    S43 --> S8 : over\n    X0 --> Comp0\n")]
    public void NoLink_RunsAlongABorderOrADivider(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source);
        List<(Vector2 From, Vector2 To)> marks = [.. Dividers(scene)];
        Assert.NotEmpty(marks);
        foreach ((Vector2 min, Vector2 max) in Parts(scene, ScenePartKind.Node))
            marks.AddRange([(min, new(max.X, min.Y)), (new(min.X, max.Y), max), (min, new(min.X, max.Y)), (new(max.X, min.Y), max)]);
        foreach (Vector2[] line in Lines(scene)) {
            foreach ((Vector2 a, Vector2 b) in line.Zip(line.Skip(1))) {
                foreach ((Vector2 from, Vector2 to) in marks) {
                    bool level = from.Y == to.Y;
                    if (level ? MathF.Abs(a.Y - from.Y) < 1.5f && MathF.Abs(b.Y - from.Y) < 1.5f : MathF.Abs(a.X - from.X) < 1.5f && MathF.Abs(b.X - from.X) < 1.5f)
                        Assert.True((level ? MathF.Min(MathF.Max(a.X, b.X), to.X) - MathF.Max(MathF.Min(a.X, b.X), from.X) : MathF.Min(MathF.Max(a.Y, b.Y), to.Y) - MathF.Max(MathF.Min(a.Y, b.Y), from.Y)) < 8, $"{a} to {b} runs along {from} to {to}");
                }
            }
        }
    }

    // 13.0.0 starts it in the middle of the composite's lower side, leads it along that inside, and out through the frame.
    [Theory]
    [InlineData(Results, null)]
    [InlineData(Results, 800)]
    [InlineData("stateDiagram-v2\n    [*] --> First\n    First --> Second\n    First --> Third\n    state First {\n        [*] --> fir\n    }\n    state Second {\n        [*] --> sec\n    }\n    state Third {\n        [*] --> thi\n    }\n", null)]
    public void ALinkToAComposite_EndsOnItsFrame(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        int seen = 0;
        foreach (SceneArea area in scene.PartAreas) {
            ScenePart part = scene.Parts[area.Part];
            if (!area.Line || area.Points is not { } points || part.From < 0 || part.To < 0 || part.From == part.To)
                continue;
            foreach (int end in (int[])[part.From, part.To]) {
                if (scene.Parts[end].Kind != ScenePartKind.Group)
                    continue;
                (Vector2 min, Vector2 max) = scene.PartBounds(end);
                seen++;
                for (int i = 1; i < points.Length; i++) {
                    Vector2 inside = Vector2.Min(Vector2.Max(points[i - 1], points[i]), max) - Vector2.Max(Vector2.Min(points[i - 1], points[i]), min);
                    Assert.True(MathF.Min(inside.X, inside.Y) < 0 || MathF.Max(inside.X, inside.Y) < 24, $"{part.Text} runs within {scene.Parts[end].Id}");
                }
            }
        }
        Assert.True(seen > 2);
    }

    // 13.0.0 hides one of the three behind the boxes. Led anew, one went round in a ring for the sake of a leg that its label fits on.
    [Fact]
    public void LinksBetweenTwoCloseBoxes_GoRoundThemWithoutARing() {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + "stateDiagram\n    state Configuring {\n      [*] --> NewValueSelection\n      NewValueSelection --> NewValuePreview : EvNewValue\n      NewValuePreview --> NewValueSelection : EvNewValueRejected\n      NewValuePreview --> NewValueSelection : EvNewValueSaved\n      state NewValuePreview {\n        State1 --> State2\n      }\n    }\n");
        (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, "NewValueSelection");
        Vector2[][] beside = [.. Lines(scene).Where(line => line.Any(at => at.X < min.X - 10 || at.X > max.X + 10))];
        // Two have room in the gap, which is as high as their labels.
        Assert.Single(beside);
        // Down or up, and never back.
        Assert.All(beside, static line => Assert.True(line.Zip(line.Skip(1)).All(static run => run.Second.Y >= run.First.Y - 0.01f) || line.Zip(line.Skip(1)).All(static run => run.Second.Y <= run.First.Y + 0.01f)));
    }

    // The two links into the end stand just as far apart as is too close; a rounding by the theme's font size led one of them anew or not.
    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    [InlineData("base")]
    [InlineData("forest")]
    [InlineData("neo")]
    [InlineData("redux")]
    [InlineData("redux-dark")]
    public void ALinkAtAComposite_TakesTheSameRouteInEveryTheme(string theme) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, $"%%{{init: {{\"theme\": \"{theme}\"}}}}%%\n" + Swimlane + Results);
        (Vector2 min, Vector2 _) = Bounds(scene, ScenePartKind.Group, "State3");
        int straight = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points && scene.Parts[area.Part] is { Text: "Aborted" or "Succeeded / Save Result", From: >= 0 and var from } && scene.Parts[from].Id == "State3") {
                Assert.All(points, at => Assert.True(at.X <= min.X + 1, $"{at}"));
                straight += points.All(at => MathF.Abs(at.Y - points[0].Y) < 0.01f) ? 1 : 0;
            }
        }

        Assert.True(straight > 0);
    }

    // 13.0.0 ends a link to a lane with nothing in it in another lane. The way to its own border crossed what stands between, where a way above or below does not.
    [Theory]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  A --> Work\n  Work --> Q\n  subgraph Bare\n  end\n  A --> Bare\n  Bare --> Y\n")]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  A --> Work\n  Work --> Q\n  subgraph Bare\n  end\n  A --> Bare\n  Bare --> Y\n")]
    public void LinksAtAnEmptyLane_CrossNoOtherLinkAndRunAlongNoFrame(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        var runs = new List<(int Link, Vector2 Low, Vector2 High)>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points) {
                for (int i = 1; i < points.Length; i++)
                    runs.Add((area.Part, Vector2.Min(points[i - 1], points[i]), Vector2.Max(points[i - 1], points[i])));
            }
        }

        (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Group, "Inner");
        foreach ((int link, Vector2 low, Vector2 high) in runs) {
            Assert.DoesNotContain(runs, run => run.Link != link && run.Low.X <= high.X && run.High.X >= low.X && run.Low.Y <= high.Y && run.High.Y >= low.Y);
            Assert.False(high.X - low.X > 30 && low.X < max.X && high.X > min.X && (MathF.Abs(low.Y - min.Y) < 4 || MathF.Abs(low.Y - max.Y) < 4));
            Assert.False(high.Y - low.Y > 30 && low.Y < max.Y && high.Y > min.Y && (MathF.Abs(low.X - min.X) < 4 || MathF.Abs(low.X - max.X) < 4));
        }
        Assert.Equal(10, runs.Select(static run => run.Link).Distinct().Count());
    }

    // A flowchart's links in lanes: from a lane to what is in it, between a lane and a group in the next, and one whose way another box took when the gaps closed up.
    [Theory]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Work --> Inner\n", null)]
    [InlineData("swimlane-beta BT\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Work --> C\n", null)]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Rest -->|yes| Inner\n  Inner -->|yes| Rest\n", 800)]
    [InlineData("swimlane-beta RL\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Rest --> Inner\n  Inner --> Rest\n", 800)]
    [InlineData("---\nconfig:\n  layout: swimlane\n  swimlane:\n    ignoreCrossLaneEdges: true\n    optimizeRanksByCrossings: true\n---\nswimlane-beta LR\n\n\n\n  subgraph \"Head of Engineering\"\n      E{Can answer?}\n      E --Yes--> F(Answer)\n      E --No --> G(Investigate) --> F2(Answer)\n  end\n\n    subgraph StatusSeeker\n    A(Incoming query)\n    A2{Knows<br/>which team?}\n  end\n\n  subgraph \"Tech Lead\"\n      B{Can answer?}\n      B --Yes--> C(Answer)\n\n  end\n  A --> A2\n  A2 --Yes --> B\n  A2 --No --> E\n  B --No --> E\n", 800)]
    public void AFlowchartsLink_GoesRoundTheBoxesWithinItsLanes(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        (int wide, int tall) = scene.GetSize();
        int seen = 0;
        var runs = new List<(int Link, Vector2 Low, Vector2 High)>();
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || area.Points is not { } points)
                continue;
            seen++;
            ScenePart part = scene.Parts[area.Part];
            for (int i = 1; i < points.Length; i++) {
                (Vector2 low, Vector2 high) = (Vector2.Min(points[i - 1], points[i]), Vector2.Max(points[i - 1], points[i]));
                Assert.DoesNotContain(runs, run => run.Link != area.Part && run.Low.X < high.X - 1 && run.High.X > low.X + 1 && run.Low.Y < high.Y - 1 && run.High.Y > low.Y + 1);
                runs.Add((area.Part, low - new Vector2(1.5f), high + new Vector2(1.5f)));
                Assert.True(low.X > 8 && low.Y > 8 && high.X < wide - 8 && high.Y < tall - 8, $"{part.Text} leaves the lanes");
                for (int box = 0; box < scene.Parts.Count; box++) {
                    if (scene.Parts[box].Kind == ScenePartKind.Node && box != part.From && box != part.To && scene.PartBounds(box) is var (min, max))
                        Assert.False(high.X > min.X + 1 && low.X < max.X - 1 && high.Y > min.Y + 1 && low.Y < max.Y - 1, $"a link runs through {scene.Parts[box].Id}");
                }
            }
        }
        Assert.True(seen > 3);
    }

    // The labels of links led round a box, of two links between two lanes, and of one that runs behind the boxes of its own lane.
    [Theory]
    [InlineData(Swimlane + Camera, null)]
    [InlineData(Swimlane + Camera, 800)]
    [InlineData(Swimlane + Results, 800)]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Rest -->|yes| Inner\n  Inner -->|yes| Rest\n", null)]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Work -->|yes| Inner\n", null)]
    public void ALabel_DoesNotLieOnTheLineOfAnotherLink(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        Dictionary<int, List<Vector2>> links = [];
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points) {
                if (!links.TryGetValue(area.Part, out List<Vector2>? line))
                    links[area.Part] = line = [];
                // The pieces of a line that is cut at a label follow each other.
                line.AddRange(points);
            }
        }

        (Vector2 Min, Vector2 Max)[] labels = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()
            .Where(static e => e.Name.LocalName == "rect" && (string?)e.Attribute("rx") == "6" && (string?)e.Attribute("fill") == "none")
            .Select(static e => (new Vector2(Read(e, "x"), Read(e, "y")), new Vector2(Read(e, "x") + Read(e, "width"), Read(e, "y") + Read(e, "height"))))];
        Assert.NotEmpty(labels);
        Assert.All(labels, label => Assert.InRange(links.Values.Count(line => RunsUnder(line, label.Min + Vector2.One, label.Max - Vector2.One)), 0, 1));

        static bool RunsUnder(List<Vector2> line, Vector2 min, Vector2 max) {
            for (int i = 1; i < line.Count; i++) {
                if (Vector2.Min(line[i - 1], line[i]) is var low && Vector2.Max(line[i - 1], line[i]) is var high && high.X > min.X && low.X < max.X && high.Y > min.Y && low.Y < max.Y)
                    return true;
            }

            return false;
        }

        static float Read(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }
    }

    // A label over a turn of its link, on the edge of a box, or beside a link that has room for it. The turn is worse than a lane's thin border.
    [Theory]
    [InlineData("classDiagram\nnamespace Core.Sub0 {\n  class In0\n  class My-Class\n}\nnamespace Shapes1 {\n  class In1\n}\nnamespace Shapes2 {\n  class In2\n  class A\n  class Größe\n}\nclass Animal\nclass Order\nA <|-- My-Class : Web\nMy-Class <--> Duck : SQL\nBox --* A\nMy-Class \"many\" -- A : Payment provider\n<<abstract>> Größe\n", "Payment provider")]
    [InlineData("erDiagram\nCUSTOMER {\n  string[] name\n}\nORDER {\n  string name\n  decimal total\n}\nBig ||--|| Web : \"\"\nBig |o..|| CUSTOMER : \"API gateway\"\nORDER }o--|| CUSTOMER : \"code\"\n", "API gateway")]
    [InlineData("swimlane-beta TB\nsubgraph g0\n  A[Report]\n  d_2[(Audit)]\n  subgraph g2\n    c1@{ shape: flip-tri }\n    E3(((Payment provider)))\n  end\nend\nA -->|\"SQL\"| d_2\nc1 <-- a: b --> E3\nA ~~~ d_2\nd_2 e0@-->|API gateway| A\nA --- d_2\n", "API gateway")]
    public void ALabel_StandsOnAStraightStretchOfItsLink(string source, string text) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source.StartsWith("swimlane", StringComparison.Ordinal) ? source : Swimlane + source);
        XElement[] shapes = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
        (Vector2 low, Vector2 high) = Assert.Single(shapes.Where(static e => e.Name.LocalName == "rect" && (string?)e.Attribute("rx") == "6" && (string?)e.Attribute("fill") == "none")
            .Select(static e => (Min: new Vector2(Read(e, "x"), Read(e, "y")), Max: new Vector2(Read(e, "x") + Read(e, "width"), Read(e, "y") + Read(e, "height")))),
            box => shapes.Any(e => e.Name.LocalName == "text" && e.Value == text && Read(e, "x") > box.Min.X && Read(e, "x") < box.Max.X && Read(e, "y") > box.Min.Y && Read(e, "y") < box.Max.Y));
        Assert.All(Parts(scene, ScenePartKind.Node), box => Assert.False(low.X < box.Max.X + 2.9f && high.X > box.Min.X - 2.9f && low.Y < box.Max.Y + 2.9f && high.Y > box.Min.Y - 2.9f, $"{low} {high} touches {box}"));
        // Its line goes straight on at both sides of it.
        Assert.True(Across(new(low.X - 4, low.Y), new(low.X - 4, high.Y)).Intersect(Across(new(high.X + 4, low.Y), new(high.X + 4, high.Y))).Any()
            || Across(new(low.X, low.Y - 4), new(high.X, low.Y - 4)).Intersect(Across(new(low.X, high.Y + 4), new(high.X, high.Y + 4))).Any(), $"{low} {high}");

        // Where lines run across a side.
        List<double> Across(Vector2 from, Vector2 to) {
            List<double> at = [];
            foreach (SceneArea area in scene.PartAreas) {
                for (int i = 1; area.Line && i < (area.Points?.Length ?? 0); i++) {
                    (Vector2 min, Vector2 max) = (Vector2.Min(area.Points![i - 1], area.Points[i]), Vector2.Max(area.Points[i - 1], area.Points[i]));
                    if (from.X == to.X ? max.Y - min.Y < 0.1f && min.X <= from.X && max.X >= from.X && min.Y > from.Y && min.Y < to.Y
                        : max.X - min.X < 0.1f && min.Y <= from.Y && max.Y >= from.Y && min.X > from.X && min.X < to.X) {
                        at.Add(Math.Round(from.X == to.X ? min.Y : min.X, 1));
                    }
                }
            }

            return at;
        }

        static float Read(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }
    }

    // A link that turned 7 px before its box, so that only the tip of its arrowhead showed: the turn moves off the box where that crosses nothing.
    [Theory]
    [InlineData("requirementDiagram\ndirection BT\nphysicalRequirement test_req {\n  id: \"R-4\"\n  text: x\n  verifymethod: inspection\n}\ndesignConstraint \"Quoted, name\" {\n  id: 1\n  text: \"Audit\"\n  verifymethod: analysis\n}\nelement \"An element\" {\n  docref: \"Users\"\n}\nelement e3 {\n  type: API gateway\n}\ne3 - derives -> \"Quoted, name\"\ne3 - derives -> test_req\ne3 - verifies -> test_req\ne3 - derives -> test_req\n")]
    [InlineData("flowchart RL\nsubgraph Group 0\n  A(\"Billing\")\nend\nsubgraph g1 [\"Search index\"]\n  direction RL\n  d_2@{ shape: fr-circ }\nend\nE3[Payment provider]\nB <--> A\nc1 -.- c1\nd_2 & B <--->|Payment provider| B -- Orders --- d_2\nA <-.-> E3\n")]
    public void ALink_LeavesRoomForItsArrowhead(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + source);
        int seen = 0;
        Dictionary<int, List<Vector2>> links = [];
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points && scene.Parts[area.Part].From != scene.Parts[area.Part].To) {
                if (!links.TryGetValue(area.Part, out List<Vector2>? pieces))
                    links[area.Part] = pieces = [];
                pieces.AddRange(points);
            }
        }

        foreach ((int part, List<Vector2> drawn) in links) {
            // The one link without a head needs no room.
            if (scene.Parts[part].Text == "Orders")
                continue;
            Vector2[] line = [.. drawn];
            foreach ((Vector2[] way, int box) in (ReadOnlySpan<(Vector2[], int)>)[(line, scene.Parts[part].From), ([.. line.Reverse()], scene.Parts[part].To)]) {
                // The first point past the rounded corner lies on the run the last leg turns into.
                Vector2 run = way.FirstOrDefault(at => Vector2.Distance(at, way[0]) > 15 && MathF.Min(MathF.Abs(at.X - way[0].X), MathF.Abs(at.Y - way[0].Y)) > 0.3f, way[0]);
                if (run == way[0])
                    continue;
                (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Node, scene.Parts[box].Id);
                var outside = Vector2.Max(min - run, run - max);
                float off = way[0].X > min.X + 0.5f && way[0].X < max.X - 0.5f ? outside.Y : outside.X;
                Assert.True(off >= 13.9f, $"{scene.Parts[part].Text} turns {off} off its box at {run}");
                seen++;
            }
        }
        Assert.InRange(seen, 4, 12);
    }

    // At this size the search over all lines is too large: 27, 6 and 34 of the links ran through boxes (16, 6 and 34 in 13.0.0).
    [Theory]
    [InlineData(Swimlane + "flowchart TD\n", "n{0}-->n0\n", 3)]
    [InlineData(Swimlane + "classDiagram\n", "n0 --> n{0}\n", 1)]
    [InlineData("swimlane TB\nsubgraph A\na0\nend\nsubgraph B\nb0\nend\n", "n0-->n{0}\n", 23)]
    public void AHubsLinks_GoRoundTheBoxes(string header, string link, int most) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, header + string.Concat(Enumerable.Range(1, 150).Select(i => string.Format(CultureInfo.InvariantCulture, link, i))));
        var inset = new Vector2(3);
        (int Part, Vector2 Min, Vector2 Max)[] boxes = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node)
            .Select(i => (i, scene.PartBounds(i).Min + inset, scene.PartBounds(i).Max - inset))];
        HashSet<int> links = [];
        Dictionary<int, HashSet<int>> through = [];
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Points is { } points && scene.Parts[area.Part] is { Kind: ScenePartKind.Edge } edge) {
                links.Add(area.Part);
                for (int i = 1; i < points.Length; i++) {
                    foreach ((int part, Vector2 min, Vector2 max) in boxes) {
                        if (part != edge.From && part != edge.To && PixelRoutes.Crosses(points[i - 1], points[i], min, max))
                            (through.TryGetValue(area.Part, out HashSet<int>? hit) ? hit : through[area.Part] = []).Add(part);
                    }
                }
            }
        }

        Assert.Equal(150, links.Count);
        Assert.InRange(through.Count, 0, most);
        // One struck out 140 of them.
        Assert.All(through.Values, static hit => Assert.InRange(hit.Count, 1, 5));
    }

    /// <summary>The drawn lines that are open, by points on their pieces: the ends alone, or so many steps along each.</summary>
    private static Vector2[][] Lines(PixelScene scene, int steps = 1) =>
        [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()
            .Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none").Select(static e => e.Attribute("d")!.Value).Where(static d => d.Contains('C') && !d.Contains('Z'))
            .Select(static d => d.Split(['M', 'C', ' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(static n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray())
            .Select(at => Enumerable.Range(0, ((at.Length - 2) / 6 * steps) + 1).Select(i => On(at, i, steps)).ToArray())];

    private static Vector2 On(float[] at, int step, int steps) {
        int piece = Math.Min(step / steps, ((at.Length - 2) / 6) - 1) * 6;
        float t = (step - (piece / 6 * steps)) / (float)steps, u = 1 - t;
        Vector2 Point(int i) {
            return new(at[piece + i], at[piece + i + 1]);
        }

        return (u * u * u * Point(0)) + (3 * u * u * t * Point(2)) + (3 * u * t * t * Point(4)) + (t * t * t * Point(6));
    }

    private static JsonDocument Fixture() => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "swimlane-peers.json")));

    private static PixelScene Arrange(MermaidParserContext context, string source) =>
        MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });

    private static IEnumerable<(Vector2 Min, Vector2 Max)> Parts(PixelScene scene, ScenePartKind kind) =>
        Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == kind).Select(scene.PartBounds);

    // One lane from the top down, in 13.0.0's order (equal nodes go by name), at any width: the tree's sides and columns are for its own engine.
    [Theory]
    [InlineData(null)]
    [InlineData(800)]
    public void AMindmap_StandsInOneLaneInMermaid13sOrder(int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + "mindmap\n  root\n    Photograph\n      Waterfall\n      Landscape\n    Geography\n      Mountains\n      Rocks\n"),
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        (string Text, Vector2 Min, Vector2 Max)[] boxes = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node)
            .Select(i => (scene.Parts[i].Text, scene.PartBounds(i).Min, scene.PartBounds(i).Max)).OrderBy(static box => box.Min.Y)];
        Assert.Equal(["root", "Geography", "Mountains", "Photograph", "Landscape", "Rocks", "Waterfall"], boxes.Select(static box => box.Text));
        // The boxes are Mermaid 13's to the pixel, 40 px apart.
        Assert.All(boxes.Zip(boxes.Skip(1)), static pair => Assert.Equal(40, pair.Second.Min.Y - pair.First.Max.Y, 1f));
        // Its links, straight before, go round the boxes between their ends: a curve may touch a corner.
        foreach (Vector2[] line in Lines(scene, steps: 8))
            Assert.DoesNotContain(line, point => boxes.Any(box => point.X > box.Min.X + 16 && point.X < box.Max.X - 16 && point.Y > box.Min.Y + 4 && point.Y < box.Max.Y - 4));
    }

    // 13.0.0 starts a line at the corner of the box round a circle, in the air beside it.
    [Fact]
    public void AMindmapsLinks_MeetARoundNode() {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + "mindmap\n  root((Branches))\n" + string.Concat(Enumerable.Range(1, 13).Select(static i => $"    B{i}\n"))), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        int root = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Text == "Branches");
        (Vector2 min, Vector2 max) = scene.PartBounds(root);
        Vector2 middle = (min + max) / 2;
        float radius = (max.X - min.X) / 2;
        Vector2[][] lines = Lines(scene);
        Assert.Equal(13, lines.Length);
        Assert.All(lines, line => Assert.True(Vector2.Distance(line[0], middle) < radius + 1, $"{line[0]} is {Vector2.Distance(line[0], middle) - radius} off"));
    }

    [Theory]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Rest -->|yes| Inner\n  Inner -->|yes| Rest\n", null)]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  A -->|yes| Work\n", null)]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  C -->|yes| Work\n", 800)]
    public void ALabel_StandsOffTheBordersOfLanesAndGroups(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        int labels = 0;
        foreach (SceneArea label in scene.PartAreas) {
            if (label.Line || scene.Parts[label.Part].Kind != ScenePartKind.Edge)
                continue;
            labels++;
            foreach (int group in Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Group)) {
                (Vector2 min, Vector2 max) = scene.PartBounds(group);
                // The part is the text; the box round it is drawn some 5 px larger.
                bool apart = label.Max.X < min.X - 6 || label.Min.X > max.X + 6 || label.Max.Y < min.Y - 6 || label.Min.Y > max.Y + 6;
                bool within = label.Min.X > min.X + 6 && label.Max.X < max.X - 6 && label.Min.Y > min.Y + 6 && label.Max.Y < max.Y - 6;
                Assert.True(apart || within, $"{label.Min} {label.Max} on {scene.Parts[group].Text} {min} {max}");
            }
        }
        Assert.NotEqual(0, labels);
    }

    // 13.0.0 leads the link past the middle of the box's lower side and back, in the room of its arrowhead, which curled up.
    [Fact]
    public void AnArrowhead_HasAStraightRunBeforeIt() {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Inner --> A\n  Inner --> G\n"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        int link = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge && scene.Parts[scene.Parts[i].From].Id == "Inner" && scene.Parts[scene.Parts[i].To].Id == "A");
        SceneArea? line = null;
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && area.Part == link)
                line = area;
        }

        Vector2[] points = [.. line!.Value.Points!];
        // Up out of the group, along, and up to the box: it never goes down.
        Assert.All(points.Zip(points.Skip(1)), static pair => Assert.True(pair.Second.Y <= pair.First.Y + 0.01f));
        Assert.All(points.Zip(points.Skip(1)), static pair => Assert.True(pair.Second.X <= pair.First.X + 0.01f));
    }

    // 13.0.0 widens the lanes round their links, but not the composites in them, whose frames links between their states then cover.
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void ACompositesFrame_StandsOffTheLinksWithinIt(string direction) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused($$"""
            ---
            config:
              layout: swimlane
            ---
            stateDiagram-v2
              direction {{direction}}
              state Outer {
                Before --> Inner
                state Inner {
                  A --> B
                  B --> C
                  C --> A
                  --
                  D --> E
                  E --> D
                }
              }
              Start --> Outer
            """), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (Vector2 min, Vector2 max) = scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Group && scene.Parts[i].Id == "Inner"));
        int within = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge || scene.Parts[scene.Parts[area.Part].From].Id is not ("A" or "B" or "C" or "D" or "E"))
                continue;
            within++;
            foreach (Vector2 point in area.Points!)
                Assert.True(point.X > min.X + 6 && point.X < max.X - 6 && point.Y > min.Y + 6 && point.Y < max.Y - 6, $"{point} in {min} {max}");
        }
        Assert.Equal(5, within);
    }

    // A lane that runs across has a band at its side as wide as a line is high: 13.0.0 centres the title on it, half outside the frame.
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void AnAgentflowsTitles_StandInTheirLanes(string direction) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + $"agentflow-beta {direction}\nflow one[\"Triage Agent\"]\n  a[\"ticket\"]@{{ shape: input }} --> b{{\"Severe?\"}}\nend\nflow two[\"Resolution Agent\"]\n  c[\"draft\"]@{{ shape: task }}\nend\nb --> c\n");
        XElement[] shapes = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
        foreach ((string id, string title) in ((string, string)[])[("one", "Triage Agent"), ("two", "Resolution Agent")]) {
            (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Group, id);
            XElement text = shapes.Single(e => e.Name.LocalName == "text" && e.Value == title);
            float x = float.Parse(text.Attribute("x")!.Value, CultureInfo.InvariantCulture), y = float.Parse(text.Attribute("y")!.Value, CultureInfo.InvariantCulture);
            // Its middle, and about 6 px for a letter.
            Assert.InRange(x, min.X + (title.Length * 3), max.X - (title.Length * 3));
            Assert.InRange(y, min.Y + 10, min.Y + 30);
        }
    }

    // The drawing moves right by what sticks out of its lanes on the left, and the titles stayed behind.
    [Theory]
    [InlineData("classDiagram\nnamespace Shapes {\n  class In\n}\nclass A\nclass B\nA .. B : Payment provider of the whole shop\n", "", "Shapes")]
    [InlineData("stateDiagram-v2\nstate Comp {\n  In --> [*]\n}\nA --> B : Payment provider of the whole shop\n", "Comp", "Comp")]
    [InlineData("agentflow-beta TB\nflow f0[Billing]\n  c1[one]\nend\nA[a]\nB[b]\nA -->|https://a.example/shop/order=1&line=2&part=3| B\n", "f0", "Billing")]
    public void ATitle_IsCentredOnItsLane_WhereALinkSticksOutOnTheLeft(string source, string id, string title) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + source);
        (Vector2 min, Vector2 max) = Bounds(scene, ScenePartKind.Group, id);
        Assert.True(Parts(scene, ScenePartKind.Node).Min(static box => box.Min.X) > 20, "nothing sticks out on the left");
        XElement text = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Single(e => e.Name.LocalName == "text" && e.Value == title);
        Assert.Equal((min.X + max.X) / 2, float.Parse(text.Attribute("x")!.Value, CultureInfo.InvariantCulture), 0.6f);
    }

    // 13.0.0 rounds the corners of a link from a box to itself whatever the curve (drawEdgeRoute).
    [Theory]
    [InlineData("swimlane-beta TB", "basis")]
    [InlineData("swimlane-beta TB", "step")]
    [InlineData("flowchart LR", "basis")]
    [InlineData("flowchart LR", "step")]
    public void AFlowchartsLoop_HasRoundedCornersUnderEveryCurve(string header, string curve) {
        Assert.Equal(Loop("rounded"), Loop(curve));

        string Loop(string its) {
            using var context = new MermaidParserContext();
            PixelScene scene = Arrange(context, $"%%{{init: {{\"layout\": \"swimlane\", \"flowchart\": {{\"curve\": \"{its}\"}}}}}}%%\n{header}\nsubgraph L\na --> a\na --> b\nend\n");
            // The first path is the first link's.
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().First(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none").Attribute("d")!.Value;
        }
    }

    // The routes go round the boxes; 13.0.0's curves cut their corners so far that the lines run on behind the boxes.
    [Theory]
    [InlineData(14, "mindmap\n  root((mindmap))\n    origins{{Origins}}\n      history[Long history]\n      popularisation[Popularisation]\n        British popular psychology author Tony Buzan\n    research{{Research}}\n      effectiveness[On effectiveness and features]\n      creation[On Automatic creation]\n        uses[Uses]\n          Creative techniques\n          Strategic planning\n          Argument mapping\n    tools{{Tools}}\n      Pen and paper\n      Mermaid\n")]
    // A line under its label is two.
    [InlineData(6, "usecase-beta\nactor Developer(\"Developer\")\nactor Reviewer(\"Reviewer\")\nactor Manager(\"Release manager\")\nWriteCode(\"Write code\")\nReviewCode(\"Review code\")\nApproveRelease(\"Approve release\")\nDeveloper --> WriteCode\nReviewer --> ReviewCode\nManager --> ApproveRelease\nDeveloper -- \"collaborates with\" --> Reviewer\nManager --> Developer\n")]
    public void Curves_KeepOffTheBoxesTheyPass(int lines, string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, Swimlane + source);
        int links = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            links++;
            Vector2[] points = [.. area.Points!];
            for (int box = 0; box < scene.Parts.Count; box++) {
                if (scene.Parts[box].Kind != ScenePartKind.Node || box == scene.Parts[area.Part].From || box == scene.Parts[area.Part].To)
                    continue;
                (Vector2 min, Vector2 max) = scene.PartBounds(box);
                for (int i = 1; i < points.Length; i++)
                    Assert.False(PixelRoutes.Crosses(points[i - 1], points[i], min + new Vector2(2), max - new Vector2(2)), $"{points[i - 1]} {points[i]} in {min} {max}");
            }
        }
        Assert.Equal(lines, links);
    }

    // JSON: 13.0.0's route starts at the top of the box; led there from its row, the line went up over the page and down again 10 px beside itself.
    // Lanes: 13.0.0 leads a link between two that touch into the one, back into the other and to the border, with the arrowhead in the middle.
    [Theory]
    [InlineData("json\ndirection TB\n{\n  \"name\": \"Apple\",\n  \"details\": { \"type\": \"Pome\", \"season\": \"Fall\" },\n  \"nutrients\": {\n    \"calories\": 52,\n    \"fiber\": \"2.4g\",\n    \"vitamins\": { \"c\": \"4.6mg\", \"k\": \"2.2\" }\n  },\n  \"origin\": { \"country\": \"Kazakhstan\", \"region\": \"Almaty\" },\n  \"storage\": { \"temperature\": \"0-4\", \"days\": 30 }\n}\n", 5)]
    [InlineData("json\ndirection BT\n{\n  \"name\": \"Apple\",\n  \"details\": { \"type\": \"Pome\", \"season\": \"Fall\" },\n  \"nutrients\": {\n    \"calories\": 52,\n    \"fiber\": \"2.4g\",\n    \"vitamins\": { \"c\": \"4.6mg\", \"k\": \"2.2\" }\n  },\n  \"origin\": { \"country\": \"Kazakhstan\", \"region\": \"Almaty\" },\n  \"storage\": { \"temperature\": \"0-4\", \"days\": 30 }\n}\n", 5)]
    [InlineData("stateDiagram-v2\nstate First {\n  a --> b\n}\nstate Second {\n  c --> d\n}\nFirst --> Second\n", 3)]
    [InlineData("flowchart LR\nsubgraph Work\n  B --> C\nend\nsubgraph Rest\n  F --> G\nend\nWork -->|yes| Rest\n", 3)]
    [InlineData("flowchart TB\nsubgraph Work\n  B --> C\nend\nsubgraph Rest\n  F --> G\nend\nRest --> Work\n", 3)]
    // Past its box by 24 px and back, 10 px lower.
    [InlineData("swimlane\nsubgraph g0 [Mail]\n  A[Report]\n  d_2\nend\nB(Stock)\nc1 & A =====x|\"Users\"| B <--> A\nA ~~~ c1\nd_2 ===> c1 <-.-> A & d_2\nd_2 e19@<-->|\"`1. a`\"| B === B\nA <==>|title| c1\nc1 <-.-> A\nc1 o--o d_2\nclick A call go(\"x\")\n", 11)]
    public void NoLink_GoesBackBesideItself(string source, int links) {
        using var context = new MermaidParserContext();
        PixelScene scene = Arrange(context, source.StartsWith("swimlane", StringComparison.Ordinal) ? source : Swimlane + source);
        int lines = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            lines++;
            // A link from a box to itself has to come back.
            if (scene.Parts[area.Part].From == scene.Parts[area.Part].To)
                continue;
            Vector2[] points = [.. area.Points!];
            for (int i = 1; i < points.Length; i++) {
                for (int j = i + 1; j < points.Length; j++) {
                    (Vector2 a, Vector2 b, Vector2 c, Vector2 d) = (points[i - 1], points[i], points[j - 1], points[j]);
                    if (Vector2.Dot(b - a, d - c) >= 0)
                        continue;
                    bool upright = MathF.Abs(a.X - b.X) < 0.1f && MathF.Abs(c.X - d.X) < 0.1f, level = MathF.Abs(a.Y - b.Y) < 0.1f && MathF.Abs(c.Y - d.Y) < 0.1f;
                    if (!upright && !level)
                        continue;
                    Vector2 low = Vector2.Max(Vector2.Min(a, b), Vector2.Min(c, d)), high = Vector2.Min(Vector2.Max(a, b), Vector2.Max(c, d));
                    float along = upright ? high.Y - low.Y : high.X - low.X, apart = upright ? MathF.Abs(a.X - c.X) : MathF.Abs(a.Y - c.Y);
                    Assert.False(along > 5 && apart < 24, $"{a} {b} and back {c} {d}");
                }
            }
        }
        Assert.Equal(links, lines);
    }

    // 13.0.0 lets a line run along the border of a group or between two lanes, where it cannot be told from the frame.
    [Theory]
    [InlineData("swimlane-beta TD\nsubgraph g0 [\"three<br>short<br />lines\"]\n  E3[\\x$\\]\n  subgraph g1 [Audit]\n    B[\\x y\\]\n    c1[Web]\n    F{{Audit}}\n  end\nend\nA{{Web}}\nd_2 ~~~|\"<b>html</b>\"| E3 === F\nc1 -..-|\"-\"| A\nc1 --o F\n", null)]
    [InlineData("swimlane-beta TB\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  A ----> Work\n  Work ----> Q\n  Rest ----> Q\n  A ----> F\n  Q ----> G\n  B ----> E\n", null)]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  A ----> Work\n  Work ----> Q\n  Rest ----> Q\n  A ----> F\n  Q ----> G\n  B ----> E\n", null)]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Work -->|yes| C\n", null)]
    [InlineData("swimlane-beta LR\n  start --> A\n  subgraph Work\n    B --> C\n    subgraph Inner\n      D --> E\n    end\n    C --> D\n  end\n  subgraph Rest\n    F --> G\n  end\n  A --> Z\n  Work --> Rest\n", 800)]
    public void NoLink_RunsAlongAFrame(string source, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        int[] groups = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Group)];
        int runs = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            Vector2[] points = [.. area.Points!];
            for (int i = 1; i < points.Length; i++) {
                (Vector2 a, Vector2 b) = (points[i - 1], points[i]);
                if (Vector2.Distance(a, b) <= 16)
                    continue;
                runs++;
                bool level = a.Y == b.Y;
                Assert.True(level || a.X == b.X, $"{a} {b} is slanted");
                foreach (int group in groups) {
                    (Vector2 min, Vector2 max) = scene.PartBounds(group);
                    if (group == scene.Parts[area.Part].From || group == scene.Parts[area.Part].To)
                        continue;
                    float beside = level ? MathF.Min(MathF.Abs(a.Y - min.Y), MathF.Abs(a.Y - max.Y)) : MathF.Min(MathF.Abs(a.X - min.X), MathF.Abs(a.X - max.X));
                    float along = level ? MathF.Min(MathF.Max(a.X, b.X), max.X) - MathF.Max(MathF.Min(a.X, b.X), min.X) : MathF.Min(MathF.Max(a.Y, b.Y), max.Y) - MathF.Max(MathF.Min(a.Y, b.Y), min.Y);
                    Assert.True(beside >= 4 || along <= 16, $"{a} {b} along {scene.Parts[group].Text} {min} {max}");
                }
            }
        }
        Assert.NotEqual(0, runs);
    }

    // Between two ranks there is room for a few links. 13.0.0 lays the others on each other, up to four on one line here.
    [Theory]
    [InlineData(null)]
    [InlineData(800)]
    public void LinksWithNoRoomBesideEachOther_OpenTheDrawing(int? width) {
        const string Links = "4>2 12>10 0>17 7>9 1>0 19>10 9>0 12>7 15>3 9>6 7>17 1>16 16>3 3>2 2>11 9>12 2>14 15>17 12>10 5>17 7>13 10>4 6>10 17>9 7>6 9>13 5>3 11>1 3>12 3>4 13>8 2>13 14>11 7>15 12>8 10>0 15>14 6>3 4>10 18>12";
        string source = "swimlane-beta TB\n" + string.Concat(Enumerable.Range(0, 5).Select(static lane => $"  subgraph L{lane}\n    n{lane}\n    n{lane + 5}\n    n{lane + 10}\n    n{lane + 15}\n  end\n"))
            + string.Concat(Links.Split(' ').Select(static link => $"  n{link.Split('>')[0]} --> n{link.Split('>')[1]}\n"));
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        Assert.True(width is null || scene.Parts.Select((_, i) => scene.PartBounds(i).Max.X).Max() <= width);
        var lines = new List<(ScenePart Link, Vector2[] Points)>();
        foreach (SceneArea area in scene.PartAreas) {
            if (area.Line && scene.Parts[area.Part].Kind == ScenePartKind.Edge)
                lines.Add((scene.Parts[area.Part], [.. area.Points!]));
        }

        Assert.Equal(40, lines.Count);
        for (int i = 0; i < lines.Count; i++) {
            for (int j = 0; j < i; j++) {
                (ScenePart one, Vector2[] a) = lines[i];
                (ScenePart two, Vector2[] b) = lines[j];
                for (int p = 1; p < a.Length; p++) {
                    for (int q = 1; q < b.Length; q++) {
                        if ((one.From == two.From && p == 1 && q == 1) || (one.To == two.To && p == a.Length - 1 && q == b.Length - 1))
                            continue;
                        Vector2 low = Vector2.Max(Vector2.Min(a[p - 1], a[p]), Vector2.Min(b[q - 1], b[q])), high = Vector2.Min(Vector2.Max(a[p - 1], a[p]), Vector2.Max(b[q - 1], b[q]));
                        Assert.False(MathF.Min(high.X - low.X, high.Y - low.Y) > -1 && MathF.Max(high.X - low.X, high.Y - low.Y) > 16, $"{one.Text} {two.Text} {low} {high}");
                    }
                }
            }
        }
    }

    // 13.0.0 moves the boxes of a rank over each other once the lines are drawn. Before, the lines ran behind the boxes here.
    [Theory]
    [InlineData("", null)]
    [InlineData("", 800)]
    [InlineData("direction RL\n", null)]
    [InlineData("direction TB\n", null)]
    [InlineData("direction BT\n", 300)]
    public void AJsonDocumentsLinks_LeaveTheirRowsAndKeepOffTheBoxes(string direction, int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.ParseReused(Swimlane + "json\n" + direction +
            "{ \"nicknames\": [\"Johnny\", \"JS\"], \"scores\": [9.5, 7, null, true], \"tags\": [\"fresh\", { \"origin\": \"Spain\" }, [{ \"lot\": 1 }, { \"lot\": 2 }]], \"phones\": [{ \"type\": \"home\" }, { \"type\": \"office\" }] }\n"),
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        // A row's part is in its box's; a box has none.
        int[] boxes = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node && scene.Parts[i].From < 0)];
        Assert.Equal(9, boxes.Length);
        for (int i = 0; i < boxes.Length; i++) {
            for (int j = 0; j < i; j++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(boxes[i]);
                (Vector2 low, Vector2 high) = scene.PartBounds(boxes[j]);
                Assert.True(min.X >= high.X || low.X >= max.X || min.Y >= high.Y || low.Y >= max.Y);
            }
        }

        int links = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            links++;
            (Vector2 top, Vector2 bottom) = scene.PartBounds(scene.Parts[area.Part].From);
            Assert.Equal((top.Y + bottom.Y) / 2, area.Points![0].Y, 0.5f);
            for (int p = 1; p < area.Points.Length; p++) {
                foreach (int box in boxes) {
                    (Vector2 min, Vector2 max) = scene.PartBounds(box);
                    Assert.False(PixelRoutes.Crosses(area.Points[p - 1], area.Points[p], min + Vector2.One, max - Vector2.One), $"{scene.Parts[box].Text}: {string.Join(' ', area.Points)}");
                }
            }
        }
        Assert.Equal(8, links);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, ScenePartKind kind, string id) =>
        scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == kind && scene.Parts[i].Id == id));
}
