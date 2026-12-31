using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Mermaid's subgraph example (flowchart docs): 13.0.0 orders a level's items by the first of their members
/// (core/src/layout/layered/compound-levels.ts levelsOf, <c>seq</c>), so group three, whose c1 comes first, starts the cycle
/// of groups and sits on top, then one, then two. An edge into a group's member and one out of the group run on separate
/// stubs, and no line runs over a group's title, as in 13.0.0's drawing (lane/layered probes).
/// </summary>
public sealed partial class LayeredGroupOrderTests {
    [Fact]
    public void ManyEdgesFromAGroupToItsOwnBoxes_AreDrawn() {
        var source = new StringBuilder("flowchart TB\nsubgraph g\n");
        for (int i = 0; i < 40; i++)
            source.Append('n').Append(i).Append('\n');
        source.Append("end\n");
        for (int i = 0; i < 40; i++)
            source.Append("g --> n").Append(i).Append('\n');
        Assert.NotNull(MermaidDiagram.Arrange(source.ToString(), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
    }

    /// <summary>Links between a group and boxes in it, or in groups inside it, either way or both, alone and past the room of the box and the group.</summary>
    [Theory]
    [InlineData("TB", 20)]
    [InlineData("TB", 200)]
    [InlineData("LR", 20)]
    [InlineData("LR", 200)]
    public void LinksBetweenAGroupAndItsOwnBoxes_AreDrawn(string direction, int links) {
        foreach (int boxes in (int[])[1, 7]) {
            foreach (int nested in (int[])[0, 1, 3]) {
                for (int ways = 1; ways <= 3; ways++) {
                    Draw("flowchart ", "\n", "subgraph g\n", "subgraph h", "\n", "", "end\n");
                    Draw("stateDiagram-v2\ndirection ", "\n", "state g {\n", "state h", " {\n", "state ", "}\n");

                    void Draw(string header, string afterDirection, string group, string inner, string open, string box, string close) {
                        StringBuilder source = new StringBuilder(header).Append(direction).Append(afterDirection).Append(group);
                        for (int i = 0; i < nested; i++)
                            source.Append(inner).Append(i).Append(open);
                        for (int i = 0; i < boxes; i++)
                            source.Append(box).Append('n').Append(i).Append('\n');
                        for (int i = 0; i <= nested; i++)
                            source.Append(close);
                        for (int i = 0; i < links; i++) {
                            bool outward = ways == 1 || (ways == 3 && i % 2 == 1);
                            source.Append(outward ? "g --> n" : "n").Append(i % boxes).Append(outward ? "\n" : " --> g\n");
                        }
                        Assert.True(MermaidDiagram.TryArrange(source.ToString(), out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), source.ToString());
                    }
                }
            }
        }
    }

    private const string Source = "flowchart TB\n    c1-->a2\n    subgraph one\n    a1-->a2\n    end\n    subgraph two\n    b1-->b2\n    end\n"
        + "    subgraph three\n    c1-->c2\n    end\n    one --> two\n    three --> two\n    two --> c2\n";

    private const string ErSource = "erDiagram\nsubgraph G1\n  A\nend\nsubgraph G2\n  B\nend\nA }|--|| B : \"relates to\"\n";

    [Fact]
    public void Mermaid13_SubgraphExample_OrdersGroupsByTheirFirstMember() {
        XElement svg = Svg(Source);
        Assert.True(Title(svg, "three")[1] < Title(svg, "one")[1]);
        Assert.True(Title(svg, "one")[1] < Title(svg, "two")[1]);
    }

    [Fact]
    public void Mermaid13_SubgraphExample_KeepsEdgesInAndOutApartAndOffTheTitles() {
        XElement svg = Svg(Source);
        List<List<(float X, float Y)>> lines = [.. svg.Descendants().Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none")
            .Select(static e => Points((string)e.Attribute("d")!)).Where(static p => p.Count > 1)];
        for (int i = 0; i < lines.Count; i++) {
            for (int j = i + 1; j < lines.Count; j++)
                Assert.False(Opposite(lines[i], lines[j]), $"lines {i} and {j} share a stub the opposite way");
        }
        foreach (string title in (ReadOnlySpan<string>)["one", "two", "three"]) {
            float[] box = Title(svg, title);
            foreach (List<(float X, float Y)> line in lines) {
                for (int k = 0; k + 1 < line.Count; k++)
                    Assert.False(Meets(line[k], line[k + 1], box), $"a line runs over the title {title}");
            }
        }
    }

    /// <summary>13.0.0 moves a title a route runs through along its band, clear of the route (titles.ts clearTitles; ER subgraph spec 12).</summary>
    [Fact]
    public void Mermaid13_TitleARouteRunsThrough_MovesAside() {
        XElement svg = Svg(ErSource);
        float[] box = Title(svg, "G2");
        foreach (List<(float X, float Y)> line in Lines(svg)) {
            for (int k = 0; k + 1 < line.Count; k++)
                Assert.False(Meets(line[k], line[k + 1], box), "a line runs over the title G2");
        }
    }

    /// <summary>13.0.0 turns a group round to keep more boxes as written though its lines go on outside it (layered.ts `reduceCrossings`).</summary>
    [Fact]
    public void Mermaid13_GroupWithLinesOut_TurnsRound() {
        XElement svg = Svg("""
            flowchart TD
              N2[(Cache)]
              N4[API gateway]
              N9[(Audit)]
              N11[Login]
              subgraph G0[Group 0]
                N0(Orders)
                N1((Users))
                N3[Billing]
                N5{SQL}
                N6[Queue]
                N7[Mail]
                N8[Search index]
                N10((Report))
              end
              N0 --> N1
              N0 --> N2
              N3 --> N4
              N4 --> N5
              N2 -->|sends to| N6
              N3 -->|sends to| N7
              N7 --> N9
              N6 -->|no| N10
              N10 -->|uses| N11
              N1 --> N8
              N1 -->|uses| N7
              N2 --> N5
              N6 --> N8
              N0 -->|sends to| N11
              N1 --> N10
            """);
        Assert.True(Title(svg, "SQL")[0] < Title(svg, "Billing")[0]);
        Assert.True(Title(svg, "Billing")[0] < Title(svg, "Orders")[0]);
        Assert.True(Title(svg, "Mail")[0] < Title(svg, "Report")[0]);
    }

    /// <summary>
    /// A group stays as it is where the drawing would cross more with it turned, with the lines outside it counted: here four
    /// crossings and not one, a deliberate difference from 13.0.0, which counts those inside the group.
    /// </summary>
    [Fact]
    public void GroupWhoseTurnCrossesMoreLinesOutside_StaysAsItIs() {
        XElement svg = Svg("""
            flowchart LR
              N4[API gateway]
              N7[Mail]
              N8[Search index]
              N9[Audit]
              subgraph G0[Group 0]
                N0[Orders]
                N1[Users]
                N2[Cache]
                N3((Billing))
              end
              subgraph G1[Group 1]
                N5{SQL}
                N6(Queue)
              end
              N0 --> N2
              N0 --> N3
              N1 -->|uses| N4
              N2 -->|yes| N5
              N3 --> N6
              N6 --> N7
              N5 --> N8
              N8 --> N9
              N5 --> N6
              N4 --> N6
              N2 -->|uses| N8
              N8 --> N1
            """);
        Assert.True(Title(svg, "SQL")[1] < Title(svg, "Queue")[1]);
    }

    /// <summary>
    /// An edge to a group and one to a box in it are different ends: 13.0.0 (layered.ts `settle`) keeps them its
    /// `portPitch`, 16 px, apart where they come in, so neither is drawn along the other (flowchart subgraph specs 20 and 22,
    /// flow-direction spec 4: x 239.5 and 255.5, x 154.5 and 170.5, y 113.24 and 129.24). Ours are further apart where the edge
    /// to the member has room to run straight in.
    /// </summary>
    [Theory]
    [InlineData("flowchart TB\nsubgraph A\nb-->B\na\nend\na-->c\nsubgraph B\nc\nend\n", false)]
    [InlineData("flowchart TB\nsubgraph A\na\nb-->B\nend\na-->c\nsubgraph B\nc\nend\n", false)]
    [InlineData("flowchart TB\nsubgraph A\ndirection RL\nb-->B\na\nend\na-->c\nsubgraph B\ndirection LR\nc\nend\n", true)]
    public void Mermaid13_EdgesToAGroupAndToItsMember_AreAPortPitchApartOrMore(string source, bool sideways) {
        List<List<(float X, float Y)>> lines = Lines(Svg(source));
        Assert.Equal(2, lines.Count);
        float Across(int line) {
            return sideways ? lines[line][^1].Y : lines[line][^1].X;
        }

        Assert.True(MathF.Abs(Across(0) - Across(1)) >= 15.9f);
        if (!sideways)
            Assert.Contains(lines, static line => line.All(point => MathF.Abs(point.X - line[0].X) < 0.1f));
    }

    /// <summary>
    /// Two lines leave Users for two boxes of the next group: when the far side of Services has been put in the order the lines go
    /// on in (13.0.0's `refinePortOrder`), the near side of Data follows, as only ports with a hint are held. No
    /// two lines cross in 13.0.0's drawing.
    /// </summary>
    [Theory]
    [InlineData("  subgraph Web\n    A[Browser] --> B[API gateway]\n  end\n", "  B --> C\n  B --> E\n")]
    [InlineData("", "")]
    public void Mermaid13_LinesToTwoBoxesOfTheNextGroup_DoNotCross(string web, string links) {
        XElement svg = Svg("flowchart LR\n" + web + "  subgraph Services\n    C[Orders] --> D[Billing]\n    E[Users]\n  end\n  subgraph Data\n    F[(SQL)]\n    G[(Cache)]\n  end\n"
            + links + "  C --> F\n  D --> F\n  E --> G\n  E --> F\n");
        // Without the rims of the cylinders.
        float data = Title(svg, "SQL")[0] - 60;
        List<List<(float X, float Y)>> lines = [.. Lines(svg).Where(line => line[0].X < data)];
        Assert.Equal(links.Length == 0 ? 5 : 8, lines.Count);
        for (int i = 0; i < lines.Count; i++) {
            for (int j = i + 1; j < lines.Count; j++)
                Assert.False(Cross(lines[i], lines[j]), $"lines {i} and {j} cross");
        }

        static bool Cross(List<(float X, float Y)> a, List<(float X, float Y)> b) {
            for (int i = 0; i + 1 < a.Count; i++) {
                for (int j = 0; j + 1 < b.Count; j++) {
                    if (Side(a[i], a[i + 1], b[j]) * Side(a[i], a[i + 1], b[j + 1]) < 0 && Side(b[j], b[j + 1], a[i]) * Side(b[j], b[j + 1], a[i + 1]) < 0)
                        return true;
                }
            }
            return false;
        }

        static float Side((float X, float Y) p, (float X, float Y) q, (float X, float Y) at) {
            return MathF.Sign(((q.X - p.X) * (at.Y - p.Y)) - ((q.Y - p.Y) * (at.X - p.X)));
        }
    }

    private static List<List<(float X, float Y)>> Lines(XElement svg) => [.. svg.Descendants().Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none")
        .Select(static e => Points((string)e.Attribute("d")!)).Where(static p => p.Count > 1)];

    /// <summary>
    /// The line from Users to API gateway runs straight out of its group and into the next one, where 13.0.0 turns it twice: a
    /// deliberate difference, "a line whose two ends can meet straight" (<c>LayeredGraph.MeetStraight</c>).
    /// </summary>
    [Fact]
    public void LineOutOfAGroupIntoAnother_RunsStraight() {
        XElement svg = Svg("flowchart TD\nsubgraph G0\nN0{Orders}\nN1[Users]\nsubgraph G1\nN2[(Cache)]\nend\nend\nsubgraph G2\nN3[(Billing)]\nN4[API gateway]\nend\n"
            + "subgraph G3\nN5((SQL))\nend\nN0 --> N1\nN1 --> N2\nN1 --> N3\nN1 --> N4\nN3 --> N5\nN2 --> N3\nN0 --> N2\n");
        List<(float X, float Y)> line = Lines(svg).MaxBy(static points => points[^1].X)!;
        Assert.True(line[^1].Y > line[0].Y + 300);
        Assert.All(line, point => Assert.Equal(line[0].X, point.X, 0.1f));
    }

    private const string BesideAGroup = """
        classDiagram
          direction LR
          class N0["Orders"]
          class N5["SQL"]
          class N9["Audit"]
          class N12["Stock"]
          class N13["Web"]
          namespace Group0 {
            class N1["Users"]
            class N2["Cache"]
            class N3["Billing"]
            class N4["API gateway"]
            class N6["Queue"]
            class N7["Mail"]
            class N8["Search index"]
            class N10["Report"]
            class N11["Login"]
            class N14["Payment provider"]
          }
          N0 --|> N1
          N0 --* N2
          N2 --|> N4
          N1 --|> N5
          N2 ..> N6
          N4 --|> N7
          N4 --* N8
          N8 --* N9
          N7 --* N10
          N9 --> N11
          N8 --> N12
          N10 ..> N13
          N13 --* N14
          N0 --|> N11
        """;

    /// <summary>
    /// The first order follows a box's links as they are written, not by where they leave a group's side (13.0.0 layered.ts
    /// `layOut`): the lines to Web and Stock cross past the group, so Web stands in line with Payment provider.
    /// </summary>
    [Fact]
    public void Mermaid13_BoxBesideAGroup_StandsInLineWithItsEdge() {
        XElement svg = Svg(BesideAGroup);
        float web = Title(svg, "Web")[1], payment = Title(svg, "Payment provider")[1];
        Assert.InRange(web - payment, 21, 24);
    }

    // The text box of a group's title: its width by an average glyph, from its baseline.
    private static float[] Title(XElement svg, string text) {
        XElement element = svg.Descendants().First(e => e.Name.LocalName == "text" && e.Value == text);
        float x = Number(element, "x"), y = Number(element, "y"), size = Number(element, "font-size");
        float half = text.Length * size * 0.55f / 2;
        return [x - half, y - (size * 0.8f), x + half, y + (size * 0.2f)];
    }

    private static bool Opposite(List<(float X, float Y)> a, List<(float X, float Y)> b) {
        for (int i = 0; i + 1 < a.Count; i++) {
            for (int j = 0; j + 1 < b.Count; j++) {
                (float ax, float ay, float bx, float by) = (a[i].X, a[i].Y, a[i + 1].X, a[i + 1].Y);
                (float cx, float cy, float dx, float dy) = (b[j].X, b[j].Y, b[j + 1].X, b[j + 1].Y);
                if (MathF.Abs(ax - bx) < 0.5f && MathF.Abs(cx - dx) < 0.5f && MathF.Abs(ax - cx) <= 1 && Overlap(ay, by, cy, dy))
                    return true;
                if (MathF.Abs(ay - by) < 0.5f && MathF.Abs(cy - dy) < 0.5f && MathF.Abs(ay - cy) <= 1 && Overlap(ax, bx, cx, dx))
                    return true;
            }
        }
        return false;

        static bool Overlap(float a0, float a1, float b0, float b1) {
            return MathF.Sign(a1 - a0) != MathF.Sign(b1 - b0) && MathF.Min(MathF.Max(a0, a1), MathF.Max(b0, b1)) - MathF.Max(MathF.Min(a0, a1), MathF.Min(b0, b1)) >= 3;
        }
    }

    private static bool Meets((float X, float Y) p, (float X, float Y) q, float[] box) {
        for (int step = 0; step <= 64; step++) {
            float t = step / 64f, x = p.X + ((q.X - p.X) * t), y = p.Y + ((q.Y - p.Y) * t);
            if (x > box[0] + 1 && x < box[2] - 1 && y > box[1] + 1 && y < box[3] - 1)
                return true;
        }
        return false;
    }

    private static List<(float X, float Y)> Points(string d) {
        float[] values = [.. NumberPattern().Matches(d).Select(static m => float.Parse(m.Value, CultureInfo.InvariantCulture))];
        List<(float X, float Y)> points = [];
        for (int i = 0; i + 1 < values.Length; i += 2)
            points.Add((values[i], values[i + 1]));
        return points;
    }

    [GeneratedRegex(@"-?\d+(?:\.\d+)?(?:e-?\d+)?")]
    private static partial Regex NumberPattern();

    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    private static XElement Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
    }
}
