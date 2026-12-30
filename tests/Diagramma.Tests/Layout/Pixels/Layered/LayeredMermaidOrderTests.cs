using System.Globalization;
using System.Numerics;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Graphs with groups that stand box for box as in Mermaid 13.0.0: the middle of each box in its drawing, from the leftmost
/// and the topmost (sources of tools/mermaid-comparison/generated-graphs.mjs, read by layered-routes.mjs).
/// </summary>
public sealed class LayeredMermaidOrderTests {
    [Theory]
    [InlineData("flowchart LR\n  N0(Orders)\n  N1(Users)\n  N2{Cache}\n  N3{Billing}\n  N4[API gateway]\n  N0 --> N1\n  N0 --> N2\n  N1 --> N3\n  N2 -->|no| N4\n  N2 -->|no| N3",
        "Orders=0,84.6; Users=208,0; Cache=208,162.6; Billing=470.2,16; API gateway=463.2,184.7")]
    [InlineData("classDiagram\n  direction TB\n  class N2[\"Cache\"]\n  class N4[\"API gateway\"]\n  namespace Group0 {\n    class N0[\"Orders\"]\n    class N1[\"Users\"]\n    class N3[\"Billing\"]\n    class N5[\"SQL\"]\n  }\n  N0 --* N2\n  N1 -- N3\n  N2 --|> N4\n  N2 --* N5\n  N1 --> N4",
        "Cache=111.3,0; API gateway=278.9,466.4; Orders=0,178.2; Users=219.2,178.2; Billing=185,304.3; SQL=111.3,178.2")]
    [InlineData("stateDiagram-v2\n  direction LR\n  state \"SQL\" as N5\n  state \"Report\" as N10\n  state \"Payment provider\" as N14\n  state \"Log\" as N15\n  state \"Sync\" as N16\n  state \"Export\" as N17\n  state \"Group 0\" as G0 {\n    state \"Orders\" as N0\n    state \"Users\" as N1\n    state \"Cache\" as N2\n    state \"Billing\" as N3\n    state \"API gateway\" as N4\n    state \"Queue\" as N6\n    state \"Mail\" as N7\n    state \"Search index\" as N8\n    state \"Audit\" as N9\n    state \"Login\" as N11\n    state \"Stock\" as N12\n    state \"Web\" as N13\n    state \"Rules\" as N18\n  }\n  N0 --> N1\n  N0 --> N2\n  N1 --> N3 : sends to\n  N3 --> N4 : uses\n  N2 --> N6\n  N5 --> N7\n  N4 --> N8\n  N5 --> N9\n  N6 --> N10\n  N9 --> N11 : yes\n  N11 --> N12\n  N9 --> N13\n  N12 --> N14\n  N11 --> N15\n  N13 --> N17 : yes\n  N6 --> N16\n  N0 --> N8 : uses\n  N0 --> N6\n  N3 --> N18\n  N6 --> N14 : uses\n  N0 --> N11\n  N1 --> N13",
        "SQL=0,491.1; Report=1517.3,82.1; Payment provider=1517.3,174.2; Log=1517.3,296.8; Sync=1517.3,0; Export=1517.3,494.5; Orders=226,132.3; Users=481.8,393; Cache=481.8,76.6; Billing=758.7,388.9; API gateway=1004.8,430; Queue=758.7,51; Mail=226,532.2; Search index=1190.8,245.8; Audit=226,450.1; Login=481.8,245.8; Stock=758.7,194.7; Web=758.7,494.5; Rules=1004.8,347.9")]
    [InlineData("classDiagram\n  direction LR\n  class N4[\"API gateway\"]\n  class N6[\"Queue\"]\n  class N7[\"Mail\"]\n  namespace Group0 {\n    class N0[\"Orders\"]\n    class N1[\"Users\"]\n    class N2[\"Cache\"]\n    class N3[\"Billing\"]\n  }\n  namespace Group1 {\n    class N5[\"SQL\"]\n  }\n  namespace Group2 {\n    class N8[\"Search index\"]\n    class N9[\"Audit\"]\n    class N10[\"Report\"]\n  }\n  namespace Group3 {\n    class N11[\"Login\"]\n    class N12[\"Stock\"]\n    class N13[\"Web\"]\n  }\n  N0 --|> N1\n  N0 --* N2 : yes\n  N1 -- N3\n  N3 --* N4\n  N4 -- N5\n  N4 --> N6\n  N6 -- N8\n  N8 --* N9\n  N8 ..> N10\n  N9 --> N11\n  N11 ..> N12 : no\n  N1 ..> N7 : sends to\n  N0 --* N12\n  N4 --> N11\n  N7 --* N10\n  N4 ..> N9\n  N6 ..> N12\n  N1 ..> N2\n  N0 ..> N8\n  N6 --* N1 : no\n  N12 --|> N9 : sends to",
        "API gateway=0,122.2; Queue=155.6,695.8; Mail=872.7,399.2; Orders=392.5,464.4; Users=511.9,414.9; Cache=626.4,493; Billing=626.8,344.8; SQL=165.6,0; Search index=1039.9,245.9; Audit=1180,182.8; Report=1180,308.9; Login=1492.6,183.8; Stock=1643.8,268.8; Web=1492.6,369.9")]
    [InlineData("classDiagram\n  direction LR\n  class N0[\"Orders\"]\n  class N1[\"Users\"]\n  class N5[\"SQL\"]\n  class N8[\"Search index\"]\n  class N10[\"Report\"]\n  namespace Group0 {\n    class N2[\"Cache\"]\n  }\n  namespace Group1 {\n    class N3[\"Billing\"]\n    class N4[\"API gateway\"]\n  }\n  namespace Group2 {\n    class N6[\"Queue\"]\n    class N7[\"Mail\"]\n  }\n  namespace Group3 {\n    class N9[\"Audit\"]\n    class N11[\"Login\"]\n  }\n  N0 --|> N1\n  N1 -- N3\n  N3 ..> N5\n  N3 -- N6\n  N5 --* N7\n  N4 --* N8\n  N5 -- N9\n  N10 --|> N11\n  N4 -- N10\n  N6 -- N8\n  N0 --|> N11\n  N5 --|> N1\n  N9 --|> N2",
        "Orders=0,176.1; Users=116.4,334.4; SQL=460.9,112.3; Search index=793.6,470.9; Report=460.9,293.3; Cache=807,0; Billing=287.1,376.4; API gateway=287.1,502.4; Queue=618.2,426.4; Mail=618.2,300.3; Audit=618.2,0; Login=618.2,126.1")]
    [InlineData("stateDiagram-v2\n  direction TB\n  state \"Cache\" as N2\n  state \"SQL\" as N5\n  state \"Queue\" as N6\n  state \"Mail\" as N7\n  state \"Search index\" as N8\n  state \"Group 0\" as G0 {\n    state \"Orders\" as N0\n    state \"Users\" as N1\n    state \"Billing\" as N3\n    state \"Group 1\" as G1 {\n      state \"API gateway\" as N4\n    }\n    state \"Group 2\" as G2 {\n      state \"Audit\" as N9\n      state \"Report\" as N10\n      state \"Login\" as N11\n    }\n  }\n  state \"Group 3\" as G3 {\n    state \"Stock\" as N12\n    state \"Web\" as N13\n    state \"Payment provider\" as N14\n  }\n  N0 --> N1\n  N0 --> N2\n  N0 --> N3\n  N0 --> N4 : sends to\n  N2 --> N5\n  N4 --> N6\n  N3 --> N7\n  N4 --> N8\n  N8 --> N9\n  N8 --> N10\n  N10 --> N11\n  N11 --> N12\n  N10 --> N13\n  N12 --> N14 : no\n  N0 --> N13\n  N6 --> N14 : no\n  N3 --> N5\n  N9 --> N11\n  N3 --> N9\n  N3 --> N6\n  N6 --> N2\n  N5 --> N4",
        "Cache=391.2,0; SQL=391.2,82.1; Queue=561.8,896; Mail=364.5,896; Search index=158.5,896; Orders=483.8,235.3; Users=99.5,427.6; Billing=285.5,427.6; API gateway=521,441.6; Audit=0,631.8; Report=192,631.8; Login=55.5,713.9; Stock=196.5,1092.3; Web=382.5,1092.3; Payment provider=341,1206")]
    [InlineData("stateDiagram-v2\n  direction TB\n  state \"Orders\" as N0\n  state \"Cache\" as N2\n  state \"Queue\" as N6\n  state \"Group 0\" as G0 {\n    state \"Users\" as N1\n    state \"Group 2\" as G2 {\n      state \"API gateway\" as N4\n      state \"SQL\" as N5\n    }\n  }\n  state \"Group 1\" as G1 {\n    state \"Billing\" as N3\n  }\n  N0 --> N1\n  N0 --> N2\n  N2 --> N3\n  N1 --> N4\n  N0 --> N5 : yes\n  N2 --> N4\n  N4 --> N5\n  N5 --> N6",
        "Orders=131.8,0; Cache=326.3,82.1; Queue=90.3,626.7; Users=0,232.3; API gateway=38.8,382.5; SQL=90.3,464.6; Billing=336.3,378.5")]
    [InlineData("flowchart LR\n  N3(Billing)\n  N8[Search index]\n  N11((Login))\n  N12[Stock]\n  N14[Payment provider]\n  N19[(Notifier)]\n  N20[(Archive)]\n  N21[(Import job)]\n  N23[Price list]\n  subgraph G0[Group 0]\n    N0[(Orders)]\n    N1[Users]\n    N2[Cache]\n    N4[API gateway]\n    N5{SQL}\n    N6[Queue]\n    N7{Mail}\n    N9{Audit}\n    N10[Report]\n  end\n  subgraph G1[Group 1]\n    N13{Web}\n    N15[(Log)]\n    N16[(Sync)]\n    N17[(Export)]\n    N18[Rules]\n    N22[Session]\n  end\n  N0 --> N1\n  N1 --> N2\n  N0 --> N3\n  N0 --> N4\n  N2 --> N5\n  N2 --> N6\n  N3 --> N7\n  N6 -->|uses| N8\n  N7 --> N9\n  N8 --> N10\n  N7 --> N11\n  N8 --> N12\n  N10 --> N13\n  N13 --> N14\n  N11 --> N15\n  N12 --> N16\n  N13 --> N17\n  N14 --> N18\n  N15 --> N19\n  N17 --> N21\n  N20 -->|yes| N22\n  N22 -->|uses| N23\n  N0 -->|uses| N8\n  N4 -->|sends to| N18\n  N7 -->|sends to| N16\n  N2 --> N23\n  N17 -->|yes| N23\n  N0 -->|no| N19\n  N5 --> N23\n  N11 -->|yes| N19\n  N10 --> N16\n  N2 --> N3\n  N4 --> N0",
        "Billing=0,248.9; Search index=1264.9,431.1; Login=1469.9,141.6; Stock=1469.9,496.1; Payment provider=2376.3,525; Notifier=2372.3,270.7; Archive=1469.9,364.4; Import job=2372.3,391.6; Price list=2376.3,0; Orders=248,248.9; Users=467.2,158.1; Cache=676.2,103; API gateway=467.2,248.2; SQL=888.2,8.5; Queue=888.3,161.6; Mail=248,514.3; Audit=467.2,441.3; Report=248,667.4; Web=1808.7,216.4; Log=1808.7,384.9; Sync=1808.7,686; Export=2013.8,181.1; Rules=1808.7,580.5; Session=1808.7,490.4")]
    public void Mermaid13_BoxesOfGroups_StandInItsPlaces(string source, string places) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var middles = new Dictionary<string, Vector2>();
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != ScenePartKind.Node)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            middles.Add(scene.Parts[i].Text, (min + max) / 2);
        }
        float left = middles.Values.Min(static at => at.X), top = middles.Values.Min(static at => at.Y);
        string[] expected = places.Split("; ");
        Assert.Equal(expected.Length, middles.Count);
        Assert.All(expected, place => {
            int name = place.LastIndexOf('='), comma = place.IndexOf(',', name);
            Vector2 middle = middles[place[..name]];
            Assert.Equal(float.Parse(place.AsSpan(name + 1, comma - name - 1), CultureInfo.InvariantCulture), middle.X - left, 0.6f);
            Assert.Equal(float.Parse(place.AsSpan(comma + 1), CultureInfo.InvariantCulture), middle.Y - top, 0.6f);
        });
    }
}
