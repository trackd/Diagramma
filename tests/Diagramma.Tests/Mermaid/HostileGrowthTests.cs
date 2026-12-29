using System.Globalization;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// What a drawing of many items costs, for the types that lay themselves out: twice the items may take a little over twice the
/// memory, and a route search stays within its steps. Counted, not timed, so that a loaded machine gives the same answer.
/// </summary>
public class HostileGrowthTests {
    private static string Lines(string header, int count, Func<int, string> line) {
        var source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < count; i++)
            source.Append(line(i)).Append('\n');
        return source.ToString();
    }

    private static string I(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string Source(string type, int n) => type switch {
        "sequence" => Lines("sequenceDiagram", n, i => I($"p{i * 7 % 40}->>p{((i * 11) + 1) % 40}: message {i}")),
        "zenuml" => Lines("zenuml", n, i => I($"A{i * 7 % 40}->A{((i * 11) + 1) % 40}: m{i}")),
        "gantt" => Lines("gantt\ndateFormat YYYY-MM-DD\nsection S", n, i => I($"t{i} :a{i}, 2024-01-{1 + (i % 28):00}, {1 + (i % 30)}d")),
        "gantt markers" => Lines("gantt\ndateFormat YYYY-MM-DD\nsection S", n, i => I($"v{i} :vert, v{i}, 2024-0{1 + (i % 9)}-1{i % 7}, 0d")),
        "quadrant" => Lines("quadrantChart", n, i => I($"point {i}: [0.{i * 37 % 999:000}, 0.{i * 91 % 999:000}]")),
        "sankey" => Lines("sankey-beta", n, i => I($"a{i * 7 % 90},b{i * 13 % 91},{1 + (i % 9)}")),
        "treemap" => Lines("treemap-beta\n\"root\"", n, i => i % 50 == 0 ? I($"  \"g{i}\"") : I($"    \"l{i}\": {1 + (i % 9)}")),
        "kanban" => Lines("kanban\ncol[C]", n, i => i % 100 == 0 ? I($"c{i}[C]") : I($"  t{i}[Task {i}]")),
        "timeline" => Lines("timeline", n, i => I($"{i} : event {i}")),
        "journey" => Lines("journey\nsection S", n, i => I($"t{i}: 3: A{i % 9}")),
        "mindmap" => Lines("mindmap\nroot", n, i => new string(' ', 2 + (i % 8)) + I($"n{i}")),
        "treeview" => Lines("treeView", n, i => i % 50 == 0 ? I($"  d{i}/") : I($"    f{i}")),
        "ishikawa" => Lines("ishikawa\nProblem", n, i => i % 20 == 0 ? I($"    C{i}") : I($"        c{i}")),
        "wardley" => Lines("wardley", n, i => I($"component C{i} [0.{i * 37 % 99:00}, 0.{i * 91 % 99:00}]")),
        "gitgraph" => Lines("gitGraph", n, i => I($"commit id: \"c{i}\"")),
        "packet" => Lines("packet", n, i => I($"{i * 8}-{(i * 8) + 7}: \"f{i}\"")),
        "c4" => Lines("C4Context", n, i => I($"System(s{i},\"S\")")),
        "architecture" => Lines("architecture-beta", n, i => I($"service s{i}(server)[S]")),
        "block" => Lines("block-beta\ncolumns 8", n, i => I($"b{i}")),
        "radar" => "radar-beta\naxis " + string.Join(", ", Enumerable.Range(0, n).Select(static i => I($"a{i}"))) + "\ncurve c{" + string.Join(",", Enumerable.Range(0, n).Select(static i => I($"{i % 89}"))) + "}\n",
        "venn" => Lines("venn-beta\nset A:20\nset B:12\nunion A,B:4", n, i => I($"text {(i % 2 == 0 ? "A" : "A,B")} t{i}[\"text {i}\"]")),
        "pie" => Lines("pie", n, i => I($"\"s{i}\" : {1 + (i % 9)}")),
        "xychart" => I($"xychart-beta\nbar [{string.Join(",", Enumerable.Range(0, n).Select(static i => I($"{i % 97}")))}]\n"),
        "railroad" => Lines("railroad-beta", n / 4, i => I($"r{i} = sequence(choice(terminal(\"a{i}\"), terminal(\"b\")), oneOrMore(nonterminal(\"r{i / 2}\"))) ;")),
        "event modeling" => Lines("eventmodeling", n, i => I($"tf {i + 1} {(i % 3 == 0 ? "ui" : i % 3 == 1 ? "cmd" : "evt")} N{i % 40}.E{i}")),
        "cynefin" => Lines("cynefin-beta\ncomplex", n, i => I($"\"item {i}\"")),
        _ => "json\n[" + string.Join(",", Enumerable.Range(0, n)) + "]\n",
    };

    private static long Allocated(string source) {
        long least = long.MaxValue;
        for (int run = 0; run < 3; run++) {
            using var context = new MermaidParserContext();
            long before = GC.GetAllocatedBytesForCurrentThread();
            MermaidDocument document = context.Parse(source);
            PixelScene? scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { Now = new DateTime(2026, 1, 7) });
            Assert.True(scene is not null, string.Join("; ", document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Message)));
            new ImageRenderer().RenderSvg(scene);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        return least;
    }

    [Theory]
    [InlineData("sequence")]
    [InlineData("zenuml")]
    [InlineData("gantt")]
    [InlineData("gantt markers")]
    [InlineData("quadrant")]
    [InlineData("sankey")]
    [InlineData("treemap")]
    [InlineData("kanban")]
    [InlineData("timeline")]
    [InlineData("journey")]
    [InlineData("mindmap")]
    [InlineData("treeview")]
    [InlineData("ishikawa")]
    [InlineData("wardley")]
    [InlineData("gitgraph")]
    [InlineData("packet")]
    [InlineData("c4")]
    [InlineData("architecture")]
    [InlineData("block")]
    [InlineData("json")]
    [InlineData("radar")]
    [InlineData("venn")]
    [InlineData("pie")]
    [InlineData("xychart")]
    [InlineData("railroad")]
    [InlineData("event modeling")]
    [InlineData("cynefin")]
    public void TwiceTheItems_TakeAboutTwiceTheMemory(string type) {
        long one = Allocated(Source(type, 400)), two = Allocated(Source(type, 800));
        Assert.True(two < one * 3, I($"{type}: {one} bytes for 400, {two} for 800"));
    }

    /// <summary>The widening passes of a crowded block diagram are left out where the steps have no room for them: every edge keeps its routed line.</summary>
    [Fact]
    public void CrowdedBlock_StaysWithinItsSearchSteps() {
        string source = Lines("block-beta\ncolumns 25", 850, i => i < 600 ? I($"b{i}[\"block {i}\"]") : I($"b{i * 7919 % 600} -- \"lab\" --> b{((i * 104729) + 1) % 600}"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelRouter.SearchWork.t_taken = 0;
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.InRange(PixelRouter.SearchWork.t_taken, 1, (2 * PixelRouter.SearchWork.Limit) - 1);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes);
    }

    /// <summary>The labels of markers on one day stand one below the other, however many there are.</summary>
    [Fact]
    public void GanttMarkersOnOneDay_HaveTheirLabelsApart() {
        using var context = new MermaidParserContext();
        PixelScene? scene = MermaidDiagram.Arrange(context.Parse(Lines("gantt\ndateFormat YYYY-MM-DD\nsection S\ntask :t, 2024-01-01, 30d", 300, i => I($"v{i} :vert, v{i}, 2024-01-15, 0d"))));
        Assert.NotNull(scene);
        // 300 labels of at least 15 px each.
        string svg = new ImageRenderer().RenderSvg(scene), box = svg[(svg.IndexOf("viewBox=\"", StringComparison.Ordinal) + 9)..];
        float height = float.Parse(box[..box.IndexOf('"')].Split(' ')[3], CultureInfo.InvariantCulture);
        Assert.True(height > 300 * 15, I($"{height} px high"));
    }

    /// <summary>A marker's label is held once against each label before it: moving it down starts no new pass over them.</summary>
    [Fact]
    public void GanttMarkers_AreHeldOnceAgainstEachOther() {
        const int Count = 400;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Lines("gantt\ndateFormat YYYY-MM-DD\nsection S\ntask :t, 2024-01-01, 30d", Count, i => I($"v{i} :vert, v{i}, 2024-01-15, 0d")));
        Diagramma.Charts.ScheduleContent.t_markerLooks = 0;
        Assert.NotNull(MermaidDiagram.Arrange(document));
        // At most each pair once, in each of the passes that a drawing makes.
        Assert.InRange(Diagramma.Charts.ScheduleContent.t_markerLooks, Count, Count * Count);
    }

    /// <summary>
    /// A filled polygon looks up the segments of each pixel row once and goes over the pixels it covers, not over all it reaches: a
    /// thin band across the whole image, and an outline of many sides, cost what they fill.
    /// </summary>
    [Fact]
    public void PolygonFill_CostsWhatItCovers() {
        const int Size = 2000;
        var pixels = new byte[Size * Size * 4];
        var coverage = new float[Size + 2];
        var painter = new Diagramma.Rendering.PixelPainter(pixels, Size, Size, coverage);
        Diagramma.Rendering.PixelPainter.t_fillWork = 0;
        painter.FillPolygon([new(0, 0), new(6, 0), new(Size, Size - 6), new(Size, Size)]);
        // Two sides and about eight pixels in a row; the reach of the band is 2,000.
        Assert.InRange(Diagramma.Rendering.PixelPainter.t_fillWork, 1, Size * 24);

        var circle = new System.Numerics.Vector2[4000];
        for (int i = 0; i < circle.Length; i++) {
            (double sin, double cos) = Math.SinCos(i * 2 * Math.PI / circle.Length);
            circle[i] = new(1000 + (900 * (float)cos), 1000 + (900 * (float)sin));
        }
        Diagramma.Rendering.PixelPainter.t_fillWork = 0;
        painter.FillPolygon(circle);
        // The parts of the outline in a row, of 4,000 / 128 sides each, and not all of it.
        Assert.InRange(Diagramma.Rendering.PixelPainter.t_fillWork, 1, 1801 * 400);
    }

    /// <summary>
    /// A source may ask for lines a thousand pixels wide. A curve is painted as short runs that each reach that far, and still costs what
    /// it covers, with every pixel as far from the nearest run as its coverage says.
    /// </summary>
    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    public void ThickCurve_CostsWhatItCovers(int width) {
        const int Size = 600;
        var pixels = new byte[Size * Size * 4];
        var painter = new Diagramma.Rendering.PixelPainter(pixels, Size, Size, new float[Size + 2]);
        painter.SetInk(new Diagramma.Rendering.RgbaColor(0));
        var curve = new System.Numerics.Vector2[500];
        for (int i = 0; i < curve.Length; i++) {
            (double sin, double cos) = Math.SinCos(i * Math.PI / 2 / curve.Length);
            curve[i] = new(500 * (float)cos, 500 * (float)sin);
        }
        Diagramma.Rendering.PixelPainter.t_strokeWork = 0;
        painter.StrokePolyline(curve, false, width, false, null);
        // A few looks at a pixel, not one for each of the hundreds of runs that reach it.
        Assert.InRange(Diagramma.Rendering.PixelPainter.t_strokeWork, 1, Size * Size * 8);

        for (int y = 0; y < Size; y += 7) {
            for (int x = 0; x < Size; x += 7) {
                float nearest = float.PositiveInfinity;
                for (int i = 0; i + 1 < curve.Length; i++) {
                    System.Numerics.Vector2 at = new(x + 0.5f, y + 0.5f), run = curve[i + 1] - curve[i];
                    float t = Math.Clamp(System.Numerics.Vector2.Dot(at - curve[i], run) / run.LengthSquared(), 0, 1);
                    nearest = Math.Min(nearest, (at - curve[i] - (run * t)).Length());
                }
                float expected = Math.Clamp((width / 2f) + 0.5f - nearest, 0, 1) * 255;
                Assert.InRange(pixels[(((y * Size) + x) * 4) + 3], expected - 2, expected + 2);
            }
        }
    }

    /// <summary>
    /// The gaps of a wide dashed curve stay open to both sides of the line, and a wide dashed outline costs what it covers: a run doesn't
    /// draw its dashes over those of the runs beside it.
    /// </summary>
    [Fact]
    public void ThickDashedCurve_KeepsItsGaps_AndAnOutlineCostsWhatItCovers() {
        const int Size = 600;
        var pixels = new byte[Size * Size * 4];
        var painter = new Diagramma.Rendering.PixelPainter(pixels, Size, Size, new float[Size + 2]);
        painter.SetInk(new Diagramma.Rendering.RgbaColor(0));
        var curve = new System.Numerics.Vector2[400];
        for (int i = 0; i < curve.Length; i++) {
            (double sin, double cos) = Math.SinCos(i * Math.PI / 2 / (curve.Length - 1));
            curve[i] = new(400 * (float)cos, 400 * (float)sin);
        }
        painter.StrokePolyline(curve, false, 200, true, new Diagramma.Rendering.StrokePattern(40, 40));
        foreach (int radius in new[] { 320, 400, 480 }) {
            for (int dash = 1; dash < 6; dash++) {
                Assert.Equal(255, Alpha(radius, (dash * 80) + 20));
                Assert.Equal(0, Alpha(radius, (dash * 80) + 60));
            }
        }
        Diagramma.Rendering.PixelPainter.t_strokeWork = 0;
        painter.StrokePolyline(curve, true, 200, true, new Diagramma.Rendering.StrokePattern(40, 40));
        Assert.InRange(Diagramma.Rendering.PixelPainter.t_strokeWork, 1, Size * Size * 8);

        // The pixel at a distance along the line, on a circle beside it.
        byte Alpha(int radius, float along) {
            (double sin, double cos) = Math.SinCos(along / 400);
            return pixels[((((int)(radius * sin) * Size) + (int)(radius * cos)) * 4) + 3];
        }
    }
}
