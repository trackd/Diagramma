using System.Globalization;
using System.Text.Json;

namespace Diagramma.Tests.Layout.Pixels.Swimlanes;

/// <summary>
/// Our port of Mermaid 13's swimlane routing against what Mermaid 13.0.0 does, step by step and to the last bit of every
/// coordinate. The recordings are made by tools/mermaid-comparison/lane-recordings.mjs, which says how to run the whole set.
/// </summary>
public sealed class LaneRouteTests {
    public static TheoryData<string> Recordings() {
        string folder = Environment.GetEnvironmentVariable("DIAGRAMMA_LANE_RECORDINGS") is { Length: > 0 } all ? all
            : Path.Combine(AppContext.BaseDirectory, "Fixtures", "SwimlaneRoutes");
        return [.. Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal)];
    }

    [Theory]
    [MemberData(nameof(Recordings))]
    public void Router_GivesMermaidsRoutes(string file) {
        var recording = LaneRecording.Read(file);
        List<LanePoint>[] routes = recording.Route();
        recording.Next("router");
        recording.AssertRoutes("router", routes);
    }

    [Theory]
    [MemberData(nameof(Recordings))]
    public void EveryPass_ChangesWhatMermaidsDoes(string file) {
        var recording = LaneRecording.Read(file);
        Assert.True(recording.Next("orthogonalize"), "nothing recorded");
        LanePasses passes = recording.Passes();
        // Each pass starts from Mermaid's own routes and boxes, so that one that errs is named, and errs once.
        passes.Routes.Passed = pass => {
            Assert.True(recording.Next(pass), $"Mermaid runs no {pass} here");
            passes.AssertSame(pass);
            passes.Load();
        };
        passes.Routes.Run(recording.Sideways);
        Assert.True(recording.Next("postProcessSwimlaneLayout"), "Mermaid does not end here");
        passes.AssertSame("postProcessSwimlaneLayout");
    }

    [Theory]
    [MemberData(nameof(Recordings))]
    public void Passes_InARow_EndWhereMermaidDoes(string file) {
        var recording = LaneRecording.Read(file);
        recording.Next("orthogonalize");
        LanePasses passes = recording.Passes();
        passes.Routes.Run(recording.Sideways);
        recording.Next("postProcessSwimlaneLayout");
        passes.AssertSame("postProcessSwimlaneLayout");
        passes.Finish();
        while (recording.Next("placeNestedTitles")) { }
        passes.AssertSame("placeNestedTitles");
    }

    // From the sizes and ranks alone to the drawing Mermaid ends with.
    [Theory]
    [MemberData(nameof(Recordings))]
    public void WholeLayout_IsMermaids(string file) {
        var recording = LaneRecording.Read(file);
        LanePasses passes = recording.Passes();
        if (passes.Place())
            return;
        while (recording.Next("placeNestedTitles")) { }
        passes.AssertSame("placeNestedTitles");
    }

    [Theory]
    [MemberData(nameof(Recordings))]
    public void EveryLastStep_ChangesWhatMermaidsDoes(string file) {
        var recording = LaneRecording.Read(file);
        Assert.True(recording.Next("postProcessSwimlaneLayout"), "nothing recorded");
        LanePasses passes = recording.Passes();
        int steps = 0;
        passes.Last.Passed = step => {
            Assert.True(recording.Next(step), $"Mermaid runs no {step} here");
            passes.AssertSame(step);
            passes.Load();
            steps++;
        };
        passes.Finish();
        Assert.Equal(6, steps);
    }
}

/// <summary>Our passes over a recorded drawing's routes.</summary>
internal sealed class LanePasses {
    private readonly LaneRecording _recording;
    private readonly LaneNode[] _nodes;
    private readonly List<LanePoint>[] _routes;
    private readonly int[] _drawn;

    internal LaneRoutes Routes { get; } = new();
    internal LaneFinish Last { get; } = new();
    private readonly LaneEdge[] _edges;

    internal void Finish() => Last.Run(_nodes, _nodes.Length, _edges, _edges.Length, _routes, _recording.Sideways,
        LaneFinish.LoopSides(_recording.Sideways, _recording.Direction is "RL" or "BT"));

    internal LanePasses(LaneRecording recording) {
        _recording = recording;
        _nodes = [.. recording.Nodes.Select((node, i) => new LaneNode {
            Group = LaneRecording.Is(node, "group"), Label = LaneRecording.Is(node, "label"), Parent = LaneRecording.Place(node, "parent"),
            Lane = recording.Lane(i), Shape = recording.Outline(i), DrawsBox = recording.DrawsBox(i),
            Padding = recording.Padding(i), TitleSize = recording.TitleSize(i), Inset = recording.Inset(i),
        })];
        _drawn = [.. Enumerable.Range(0, recording.Edges.Length).Where(recording.IsDrawn)];
        LaneEdge[] edges = _edges = [.. _drawn.Select(e => recording.Edges[e]).Select(edge => new LaneEdge(LaneRecording.Place(edge, "from"), LaneRecording.Place(edge, "to"), LaneRecording.Place(edge, "label")))];
        _routes = [.. edges.Select(_ => new List<LanePoint>())];
        Load();
        Routes.Begin(_nodes, _nodes.Length, edges, edges.Length, _routes);
    }

    /// <summary>
    /// Lays the drawing out, with the recorded ranks and order in a row. Under <c>ignoreCrossLaneEdges:
    /// false</c>, and for a circle through a group, of which the recording does not say where it was cut, Mermaid counts more
    /// columns, which moves the whole along: then only the places are compared, less that, and this returns true.
    /// </summary>
    internal bool Place() {
        int[] steps = [.. Enumerable.Range(0, _nodes.Length).Where(i => !_nodes[i].Group && !_nodes[i].Label)];
        double[] rows = [.. steps.Select(i => _nodes[i].Y).Distinct().Order()];
        int[] ranks = new int[_nodes.Length], keys = new int[_nodes.Length];
        foreach ((int place, int node) in steps.OrderBy(i => _nodes[i].X).Index())
            (ranks[node], keys[node]) = (Array.IndexOf(rows, _nodes[node].Y), place);
        bool[] closing = [.. _edges.Select(edge => !_nodes[edge.From].Group && !_nodes[edge.To].Group && ranks[edge.From] > ranks[edge.To])];
        for (int i = 0; i < _nodes.Length; i++) {
            (_nodes[i].X, _nodes[i].Y, _nodes[i].Title) = (0, 0, null);
            if (_nodes[i].Group)
                (_nodes[i].Width, _nodes[i].Height) = (0, 0);
        }
        bool moved = _recording.CrossLanes || _edges.Any(edge => edge.From != edge.To && (_nodes[edge.From].Group || _nodes[edge.To].Group) && Leads(edge.To, edge.From, []));
        new LaneLayout { Placed = AssertPlaced }.Run(_nodes, _nodes.Length, _edges, _edges.Length, ranks, _recording.Lanes, keys, closing,
            _recording.Spacing.Node, _recording.Spacing.Rank, _recording.Flow, _routes);
        return moved;

        bool Leads(int from, int to, HashSet<int> seen) {
            return from == to
            || (seen.Add(from) && _edges.Any(edge => edge.From == from && edge.To != from && Leads(edge.To, to, seen)));
        }

        void AssertPlaced() {
            LaneNode[] placed = [.. _nodes];
            double by = moved ? _recording.Boxes[steps[0]].X - placed[steps[0]].X : 0;
            for (int i = 0; i < placed.Length; i++) {
                if (double.IsNaN(placed[i].X))
                    (placed[i].X, placed[i].Y) = (0, 0);
                else if (moved)
                    Assert.Equal((_recording.Boxes[i].X - by, _recording.Boxes[i].Y), (placed[i].X, placed[i].Y));
            }
            if (!moved)
                _recording.AssertBoxes("placed", placed);
        }
    }

    /// <summary>Takes the recording's state.</summary>
    internal void Load() {
        for (int i = 0; i < _nodes.Length; i++) {
            (_nodes[i].X, _nodes[i].Y, _nodes[i].Width, _nodes[i].Height, double[]? title) = _recording.Boxes[i];
            _nodes[i].Title = title is null ? null : new(title[0], title[1], title[2], title[3]);
        }
        for (int i = 0; i < _drawn.Length; i++) {
            _routes[i].Clear();
            _routes[i].AddRange(_recording.Routes[_drawn[i]]);
        }
    }

    internal void AssertSame(string step) {
        var all = new List<LanePoint>[_recording.Edges.Length];
        for (int i = 0; i < _drawn.Length; i++)
            all[_drawn[i]] = _routes[i];
        _recording.AssertRoutes(step, all);
        _recording.AssertBoxes(step, _nodes);
    }
}

/// <summary>A drawing as Mermaid 13's swimlane router gets it, and the state after each of its steps.</summary>
internal sealed class LaneRecording {
    private readonly JsonElement _steps;
    private readonly string _name;
    private int _step;

    internal string Direction { get; }
    internal bool Sideways => Direction is "LR" or "RL";
    internal FlowDirection Flow => Direction switch { "LR" => FlowDirection.Right, "RL" => FlowDirection.Left, "BT" => FlowDirection.Up, _ => FlowDirection.Down };
    internal (double Node, double Rank) Spacing { get; }
    internal int[] Lanes { get; }
    internal bool CrossLanes { get; }
    internal JsonElement[] Nodes { get; }
    internal JsonElement[] Edges { get; }
    /// <summary>The state after the last step gone to: the routes, and each box's middle, size and title.</summary>
    internal LanePoint[][] Routes { get; }
    internal (double X, double Y, double Width, double Height, double[]? Title)[] Boxes { get; }

    private LaneRecording(string name, JsonElement root) {
        _name = name;
        Direction = root.GetProperty("direction").GetString()!;
        Spacing = (root.GetProperty("spacing")[0].GetDouble(), root.GetProperty("spacing")[1].GetDouble());
        Lanes = [.. root.GetProperty("lanes").EnumerateArray().Select(lane => lane.GetInt32())];
        CrossLanes = Is(root, "crossLanes");
        Nodes = [.. root.GetProperty("nodes").EnumerateArray()];
        Edges = [.. root.GetProperty("edges").EnumerateArray()];
        _steps = root.GetProperty("steps");
        Routes = [.. Edges.Select(_ => Array.Empty<LanePoint>())];
        Boxes = [.. Nodes.Select(node => Box(node.GetProperty("box")))];
    }

    internal static LaneRecording Read(string file) {
        using var document = JsonDocument.Parse(File.ReadAllBytes(file));
        return new(Path.GetFileNameWithoutExtension(file), document.RootElement.Clone());
    }

    private static (double, double, double, double, double[]?) Box(JsonElement box) {
        double At(int i) {
            return box[i].ValueKind == JsonValueKind.Number ? box[i].GetDouble() : 0;
        }

        return (At(0), At(1), At(2), At(3), box.GetArrayLength() > 4 ? [.. box[4].EnumerateArray().Select(side => side.GetDouble())] : null);
    }

    internal static int Place(JsonElement item, string property) => item.TryGetProperty(property, out JsonElement place) ? place.GetInt32() : -1;
    internal static bool Is(JsonElement item, string property) => item.TryGetProperty(property, out JsonElement value) && value.GetBoolean();
    internal bool IsDrawn(int edge) => !Is(Edges[edge], "layoutOnly");
    internal string? Shape(int node) => Nodes[node].TryGetProperty("shape", out JsonElement shape) ? shape.GetString() : null;

    internal LaneShape Outline(int node) => Shape(node) switch {
        "question" or "diamond" or "diam" or "decision" => LaneShape.Diamond,
        "hexagon" or "hex" or "notch-pent" => LaneShape.Hexagon,
        _ => LaneShape.Flat,
    };

    /// <summary>Whether a shape is drawn as its box: the names in Mermaid's edgeEndCrop.ts that the recordings have.</summary>
    internal bool DrawsBox(int node) => Shape(node) is null or "rect" or "squareRect" or "fr-rect" or "subroutine" or "note" or "square" or "datastore" or "lin-rect" or "div-rect";

    internal double Padding(int node) => Nodes[node].TryGetProperty("padding", out JsonElement padding) ? padding.GetDouble() : 20;
    internal (double, double)? TitleSize(int node) =>
        Nodes[node].TryGetProperty("titleSize", out JsonElement size) ? (size.GetProperty("width").GetDouble(), size.GetProperty("height").GetDouble()) : null;
    internal LaneRect? Inset(int node) => !Nodes[node].TryGetProperty("paddingBox", out JsonElement box) ? null
        : new(box.GetProperty("left").GetDouble(), box.GetProperty("top").GetDouble(), box.GetProperty("right").GetDouble(), box.GetProperty("bottom").GetDouble());

    internal LanePasses Passes() => new(this);

    /// <summary>The lane a node stands in or is, -1 for none.</summary>
    internal int Lane(int node) {
        while (Place(Nodes[node], "parent") is >= 0 and int parent)
            node = parent;
        return Is(Nodes[node], "group") ? node : -1;
    }

    /// <summary>Goes on to the next step of a name; false when there is none.</summary>
    internal bool Next(string name) {
        while (_step < _steps.GetArrayLength()) {
            JsonElement step = _steps[_step++];
            if (step[1].ValueKind == JsonValueKind.Object) {
                foreach (JsonProperty route in step[1].EnumerateObject())
                    Routes[int.Parse(route.Name, CultureInfo.InvariantCulture)] = [.. route.Value.EnumerateArray().Select(point => new LanePoint(point[0].GetDouble(), point[1].GetDouble()))];
            }

            if (step[2].ValueKind == JsonValueKind.Object) {
                foreach (JsonProperty box in step[2].EnumerateObject())
                    Boxes[int.Parse(box.Name, CultureInfo.InvariantCulture)] = Box(box.Value);
            }

            if (step[0].ValueEquals(name))
                return true;
        }
        return false;
    }

    /// <summary>Our router's routes for the drawing as recorded before the first step, for each edge.</summary>
    internal List<LanePoint>[] Route() {
        LaneNode[] nodes = [.. Enumerable.Range(0, Nodes.Length).Select(i => new LaneNode {
            X = Boxes[i].X, Y = Boxes[i].Y, Width = Boxes[i].Width, Height = Boxes[i].Height,
            Group = Is(Nodes[i], "group"), Label = Is(Nodes[i], "label"), Lane = Lane(i), Shape = Outline(i),
        })];
        int[] drawn = [.. Enumerable.Range(0, Edges.Length).Where(IsDrawn)];
        LaneEdge[] edges = [.. drawn.Select(e => new LaneEdge(Place(Edges[e], "from"), Place(Edges[e], "to"), Place(Edges[e], "label")))];
        List<LanePoint>[] found = [.. edges.Select(_ => new List<LanePoint>())];
        new LaneLayout().Route(nodes, nodes.Length, edges, edges.Length, Sideways, found);
        List<LanePoint>[] routes = [.. Edges.Select(_ => new List<LanePoint>())];
        for (int i = 0; i < drawn.Length; i++)
            routes[drawn[i]].AddRange(found[i]);
        return routes;
    }

    internal void AssertRoutes(string step, List<LanePoint>[] routes) {
        for (int e = 0; e < Edges.Length; e++) {
            if (IsDrawn(e)) {
                Assert.True(Routes[e].AsSpan().SequenceEqual(routes[e].ToArray()),
                    $"{_name}, {step}, edge {e}:\nMermaid {string.Join(' ', Routes[e])}\nours    {string.Join(' ', routes[e])}");
            }
        }
    }

    internal void AssertBoxes(string step, LaneNode[] nodes) {
        for (int i = 0; i < nodes.Length; i++) {
            (double x, double y, double width, double height, double[]? title) = Boxes[i];
            // Not placed yet.
            if (double.IsNaN(nodes[i].X))
                nodes[i].X = 0;
            LaneRect? band = title is null ? null : new(title[0], title[1], title[2], title[3]);
            Assert.True((x, y, width, height, band) == (nodes[i].X, nodes[i].Y, nodes[i].Width, nodes[i].Height, nodes[i].Title),
                $"{_name}, {step}, box {i}:\nMermaid {(x, y, width, height, band)}\nours    {(nodes[i].X, nodes[i].Y, nodes[i].Width, nodes[i].Height, nodes[i].Title)}");
        }
    }
}
