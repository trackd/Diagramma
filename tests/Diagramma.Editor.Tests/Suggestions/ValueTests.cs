using System.Globalization;
using System.Text.Json;
using Xunit;

namespace Diagramma.Editor.Tests.Suggestions;

/// <summary>The numbers and dates of a statement: what they are, how they are written, and how a drag of the drawing changes them.</summary>
public class ValueTests {
    private const string Gantt = "gantt\n dateFormat DD/MM/YYYY\n section S\n One :a, 01/01/2026, 10d\n Two :after a, 2w\n M :milestone, 20/01/2026, 0d\n Three :12/01/2026, 18/01/2026";
    private const string Bars = "xychart-beta\n x-axis [a, b, c]\n y-axis \"n\" 0 --> 100\n bar [10, 40, 90]\n line [20, 30, 50]";
    private const string Flat = "xychart-beta horizontal\n x-axis [a, b, c]\n y-axis 0 --> 100\n bar [10, 40, 90]";
    private const string Radar = "radar-beta\n axis a, b, c\n curve x{10, 20, 30}\n curve y[\"Y\"]{30, 10, 5}\n max 40";
    private const string Wardley = "wardley-beta\n title T\n anchor Biz [0.95, 0.63]\n component Tea [0.79, 0.61]\n component Cup [0.40, 0.3] label [10, -5]\n Biz -> Tea\n evolve Cup 0.8\n note \"N\" [0.2, 0.2]";
    private const string Venn = "venn-beta\n set A[\"A\"]: 20\n set B[\"B\"]\n union A,B[\"AB\"]: 3";
    private const string Packet = "packet-beta\n 0-15: \"One\"\n 16-31: \"Two\"\n +8: \"Three\"";
    private const string Pie = "pie\n \"Cats\" : 10.50\n \"Dogs\" : 30\n \"Fish\" : 20";
    private const string Quadrant = "quadrantChart\n x-axis Low --> High\n A: [0.3, 0.60]\n B: [0.7, 0.2]";
    private const string Git = "gitGraph\n commit id: \"a\" tag: \"v1\" type: REVERSE\n commit id: \"b\"\n branch d\n commit id: \"c\" tag: \"\"\n checkout main\n merge d";
    private const string Treemap = "treemap-beta\n \"S\"\n     \"L\": 10\n     \"M\": 20\n \"T\": 5";

    [Theory]
    [InlineData(Gantt, "One", "Length", "3w", "10d", "3w")]
    [InlineData(Gantt, "One", "Length", "1036800s", "10d", "12d")]
    [InlineData(Gantt, "Two", "Length", "1296000s", "2w", "15d")]
    [InlineData(Gantt, "One", "Start", "2026-02-03", "01/01/2026", "03/02/2026")]
    [InlineData(Gantt, "Three", "End", "19/01/2026", "18/01/2026", "19/01/2026")]
    [InlineData(Pie, "Cats", "Value", "11.25", "10.50", "11.25")]
    [InlineData(Bars, "40", "Value", "-5", "40,", "-5,")]
    [InlineData(Bars, "n", "To", "120", "100", "120")]
    [InlineData(Quadrant, "A", "Across", "0.35", "0.3,", "0.35,")]
    [InlineData(Radar, "5", "Value", "7", " 5}", " 7}")]
    [InlineData("sankey-beta\n A,B,10\n A,C,20", "20", "Value", "25", "20", "25")]
    [InlineData(Packet, "One", "Bits", "8", "0-15: \"One\"\n 16-31", "0-7: \"One\"\n 8-23")]
    [InlineData(Packet, "Three", "Bits", "1", "+8", "+1")]
    [InlineData(Treemap, "L", "Value", "12", "10", "12")]
    [InlineData(Venn, "A", "Size", "7", "20", "7")]
    [InlineData(Venn, "B", "Size", "7", "[\"B\"]", "[\"B\"]: 7")]
    [InlineData("journey\n section S\n  Tea: 5: Me", "Tea", "Score", "3", "5", "3")]
    [InlineData(Wardley, "Cup", "Evolution", "0.35", "0.3]", "0.35]")]
    [InlineData(Wardley, "Cup", "Visibility", "0.5", "0.40", "0.5")]
    [InlineData(Wardley, "N", "Visibility", "0.5", "[0.2,", "[0.5,")]
    [InlineData(Git, "a", "Tag", "v2 & more", "v1", "v2 & more")]
    [InlineData(Git, "a", "Tag", "", " tag: \"v1\"", "")]
    [InlineData(Git, "b", "Tag", "v2", "id: \"b\"", "id: \"b\" tag: \"v2\"")]
    [InlineData(Git, "c", "Tag", "v3", "tag: \"\"", "tag: \"v3\"")]
    [InlineData(Git, "d", "Tag", "v4", "merge d", "merge d tag: \"v4\"")]
    [InlineData("wardley-beta\n component Tea [79.0, 61.0]", "Tea", "Evolution", "1", "61.0", "0.01")]
    public void SetValues_ChangesThatValueOnly(string source, string label, string name, string value, string old, string changed) {
        string id = Items(source).First(item => item.Text("label") == label && item.TryGetProperty("values", out _)).Text("id");
        (string text, string error) = Edit(source, id, (name, value));
        Assert.Equal("", error);
        int at = source.IndexOf(old, StringComparison.Ordinal);
        Assert.Equal(source[..at] + changed + source[(at + old.Length)..], text);
    }

    [Theory]
    [InlineData(Quadrant, "A", "Across", "1.5", "This needs a number from 0 to 1.")]
    [InlineData(Pie, "Cats", "Value", "-1", "This needs a number from 0 up.")]
    [InlineData(Pie, "Cats", "Value", "many", "This needs a number.")]
    [InlineData(Gantt, "One", "Start", "", "This needs a date.")]
    [InlineData(Gantt, "One", "Start", "soon", "Mermaid cannot read this here: it needs a date as the others are written, or a length such as 3d.")]
    [InlineData(Gantt, "Two", "Length", "soon", "Mermaid cannot read this here: it needs a date as the others are written, or a length such as 3d.")]
    [InlineData(Git, "a", "Tag", "a \"b\"", "A tag is one line without the sign \".")]
    [InlineData(Packet, "One", "Bits", "2.5", "This needs a whole number.")]
    public void SetValues_SaysWhatIsWrong(string source, string label, string name, string value, string message) {
        string id = Items(source).First(item => item.Text("label") == label && item.TryGetProperty("values", out _)).Text("id");
        Assert.Equal(("", message), Edit(source, id, (name, value)));
    }

    /// <summary>A drag of 40 pixels, once along each value, moves what is dragged by as much where the scale stays.</summary>
    [Theory]
    [InlineData(Quadrant, "A", "", 40, 0)]
    [InlineData(Quadrant, "B", "", 0, -40)]
    [InlineData(Bars, "40", "top", 0, -40)]
    [InlineData(Bars, "30", "", 0, 40)]
    [InlineData(Flat, "40", "right", 40, 0)]
    [InlineData(Radar, "10", "", 0, -40)]
    [InlineData(Wardley, "Cup", "", 40, 0)]
    [InlineData(Wardley, "Cup", "", 0, 40)]
    [InlineData("wardley-beta\n component Tea [79.0, 61.0]\n component Cup [40.0, 30.0]", "Cup", "", 40, 0)]
    [InlineData(Packet, "One", "right", -40, 0)]
    [InlineData("journey\n section S\n  Tea: 5: Me\n  Work: 1: Me", "Tea", "", 0, 40)]
    [InlineData("gantt\n dateFormat YYYY-MM-DD\n A :a, 2026-01-01, 100d\n B :2026-01-20, 20d", "B", "", 40, 0)]
    [InlineData("gantt\n dateFormat YYYY-MM-DD\n A :a, 2026-01-01, 100d\n B :2026-01-20, 20d", "B", "right", 40, 0)]
    [InlineData("gantt\n dateFormat YYYY-MM-DD\n A :a, 2026-01-01, 100d\n B :2026-01-20, 20d", "B", "left", 40, 0)]
    public void Grips_FollowThePointer(string source, string label, string edge, int x, int y) {
        JsonElement item = Items(source).First(item => item.Text("label") == label && item.TryGetProperty("values", out _));
        JsonElement part = Part(source, item), grip = part.GetProperty("grips").EnumerateArray().First(grip => grip.Text("edge") == edge);
        double step = Number(grip, "step");
        var values = new List<(string, string)>();
        foreach (JsonElement pull in grip.GetProperty("values").EnumerateArray()) {
            JsonElement value = item.GetProperty("values").EnumerateArray().Single(value => value.Text("name") == pull.Text("name"));
            double more = Math.Round(((x * Number(pull, "x")) + (y * Number(pull, "y"))) / step) * step, now = Number(value, "number") + more;
            if (more != 0) {
                values.Add((pull.Text("name"), value.Text("kind") switch {
                    "date" => DateTime.UnixEpoch.AddSeconds(now).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                    "duration" => now.ToString(CultureInfo.InvariantCulture) + "s",
                    _ => Math.Round(now, 6).ToString(CultureInfo.InvariantCulture),
                }));
            }
        }
        (string text, string error) = Edit(source, item.Text("id"), [.. values]);
        Assert.Equal("", error);
        JsonElement after = Part(text, Items(text).First(other => other.Text("id").StartsWith(item.Text("id").Split('@')[0], StringComparison.Ordinal) && Start(other) == Start(item)));
        static double Edge(JsonElement of, string side) {
            return side switch {
                "left" => Get(of, "x"),
                "right" => Get(of, "x") + Get(of, "w"),
                "top" => Get(of, "y"),
                _ => Get(of, "y") + Get(of, "h"),
            };
        }
        // A step can be several pixels.
        const double Near = 20;
        if (x != 0)
            Assert.InRange(Edge(after, edge == "left" ? "left" : "right") - Edge(part, edge == "left" ? "left" : "right"), x - Near, x + Near);
        else
            Assert.InRange(Edge(after, edge == "top" ? "top" : "bottom") - Edge(part, edge == "top" ? "top" : "bottom"), y - Near, y + Near);
    }

    /// <summary>Every value of these is one that a grip moves, or a field alone does; a pie, a treemap and a Venn diagram move with their sum.</summary>
    [Theory]
    [InlineData(Pie, "Value,Value,Value")]
    [InlineData(Treemap, "Value,Value,Value")]
    [InlineData(Venn, "Size")]
    [InlineData("sankey-beta\n A,B,10\n A,C,20\n B,D,5", "Value,Value,Value")]
    [InlineData(Gantt, "Start,Start,Length,Length,Length,Start,Start,End,Start,End")]
    public void Grips_AreThere(string source, string names) {
        var found = new List<string>();
        using var engine = new EditorEngine();
        foreach (JsonElement part in Page.Drawn(engine.Render(source, "")).GetProperty("parts").EnumerateArray()) {
            if (part.TryGetProperty("grips", out JsonElement grips))
                found.AddRange(grips.EnumerateArray().SelectMany(grip => grip.GetProperty("values").EnumerateArray()).Select(pull => pull.Text("name")));
        }
        Assert.Equal(names, string.Join(',', found));
    }

    private static List<JsonElement> Items(string source) => [.. Page.Model(source).GetProperty("elements").EnumerateArray()];

    private static int Start(JsonElement item) => item.GetProperty("span").GetProperty("start").GetInt32();

    private static JsonElement Part(string source, JsonElement item) =>
        Page.Render(source).GetProperty("parts").EnumerateArray().First(part => part.GetProperty("start").GetInt32() == Start(item) && part.TryGetProperty("grips", out _));

    private static double Get(JsonElement of, string name) => of.GetProperty(name).GetDouble();

    private static double Number(JsonElement of, string name) => double.Parse(of.Text(name), CultureInfo.InvariantCulture);

    private static (string Source, string Error) Edit(string source, string id, params (string Name, string Value)[] values) {
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.Edit(source, JsonSerializer.Serialize(new { op = "values", id, values = values.ToDictionary(value => value.Name, value => value.Value) })));
        return answer.RootElement.TryGetProperty("error", out JsonElement error) ? ("", error.GetString()!) : (answer.RootElement.Text("source"), "");
    }
}
