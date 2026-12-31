using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>Architecture text as Mermaid 13's ascii.ts writes it (each expected drawing is Mermaid 13's, charset unicode).</summary>
public sealed class ArchitectureTextTests {
    private static string Text(string source) => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode);

    [Fact]
    public void Text_OverTheSizeLimitHasColumnsAsWideAsTheirOwnBoxes() {
        // architecture.spec.ts#7: 335 columns with every column as wide as the widest box and four groups, 301 in Mermaid 13.
        const string Source = """
            architecture-beta
                group sub1(cloud)[Subscription A]
                group vnet1(cloud)[VNet A] in sub1
                service vm1(server)[VM] in vnet1

                group sub2(cloud)[Subscription B]
                group shared(cloud)[Shared] in sub2
                service reg(database)[Registry] in shared

                group env(cloud)[Environment] in sub2
                group vnet(cloud)[VNet] in env
                group snet1(cloud)[App Subnet] in vnet
                service nsg(server)[NSG] in snet1
                service asp(server)[App Plan] in snet1
                service web(server)[Web App] in snet1

                group snet2(cloud)[PE Subnet] in vnet
                service pe1(server)[PE Blob] in snet2
                service pe2(server)[PE Bus] in snet2

                service storage(disk)[Storage] in env
                service container(disk)[Container] in env
                service bus(server)[Service Bus] in env
                service dns(server)[DNS Zone] in env

                service client(internet)[Client]

                reg:B --> T:web
                nsg:R --> L:asp
                asp:R --> L:web
                web:R --> L:pe1
                pe1:R --> L:storage
                storage:B --> T:container
                web:B --> T:pe2
                pe2:R --> L:bus
                vm1:R --> L:pe2
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        Assert.InRange(scene.Width, 161, 240);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || diagnostic.Code == DiagnosticCode.StraightRoutes);
        string text = scene.ToText(CellCharset.Unicode);
        foreach (string box in (string[])["│VM ├", "│Registry│", "│NSG├", "┤App Plan├", "┤Web App├", "┤PE Blob├", "┤PE Bus├", "┤Storage│", "│Container│", "┤Service Bus│", "│DNS Zone│", "│Client│"])
            Assert.Contains(box, text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("architecture-beta\n")]
    [InlineData("architecture-beta\ntitle Only\n")]
    [InlineData("---\ntitle: Front\n---\narchitecture-beta\n")]
    public void Text_AChartWithNothingInItIsEmpty(string source) =>
        // Mermaid 13 draws no title in architecture text, the front matter's included.
        Assert.Equal("", Text(source));

    [Fact]
    public void Text_AnEmptyGroupIsItsFrame() => Assert.Equal("""
        ┌───────────┐
        │empty      │
        │Empty      │
        │           │
        │           │
        │           │
        │           │
        │           │
        │           │
        └───────────┘
        """.ReplaceLineEndings("\n"), Text("architecture-beta\ngroup empty(cloud)[Empty]"));

    [Fact]
    public void Text_DropsIconsWithAWarningAndWritesTextIcons() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("architecture-beta\nservice a(logos:aws-s3)[S3]\nservice b \"WWW\"[Web]\na:R --> L:b");
        // A named icon is dropped, warned of once; a text icon is written over the id and title. A title that is the id alone
        // is written once.
        Assert.Equal("""
            ┌──┐    ┌───┐
            │a │    │WWW│
            │S3├──1►┤ b │
            └──┘    │Web│
                    └───┘

            [1] a.R --> b.L
            """.ReplaceLineEndings("\n"), MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }).ToText(CellCharset.Unicode));
        Assert.Equal(DiagnosticCode.AsciiDropped, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void Text_AnEdgeFromAGroupLeavesItsFrameAndNamesIt() => Assert.Equal("""
        ┌───────┐
        │g      │
        │G      │
        │       │
        │  ┌─┐  │    ┌─┐
        │  │a│  │    │b│
        │  │A│  │ ┌1►┤B│
        │  └─┘  ├─┘  └─┘
        │       │
        └───────┘

        [1] group g.R --> b.L
        """.ReplaceLineEndings("\n"), Text("architecture-beta\ngroup g(cloud)[G]\nservice a(server)[A] in g\nservice b(server)[B]\na{group}:R --> L:b"));

    [Fact]
    public void Text_LikeSidesPlaceTheSecondAcrossTheWayTheyFace() {
        // Mermaid 13's grid: two bottoms side by side, two lefts one over the other, the line looping round between them.
        Assert.Equal("""
            ┌─┐   ┌─┐
            │a│   │b│
            │A│   │B│
            └┬┘   └┬┘
             ▲     ▲
             └──1──┘

            [1] a.B <--> b.B
            """.ReplaceLineEndings("\n"), Text("architecture-beta\nservice a(server)[A]\nservice b(database)[B]\na:B <--> B:b"));
        Assert.Equal("""
              ┌─┐
              │a│
            ┌►┤A│
            │ └─┘
            │
            │
            1
            │ ┌─┐
            │ │b│
            └►┤B│
              └─┘

            [1] a.L <--> b.L
            """.ReplaceLineEndings("\n"), Text("architecture-beta\nservice a(server)[A]\nservice b(database)[B]\na:L <--> L:b"));
    }

    [Fact]
    public void Text_StandsOnTheGridOfTheWholeDrawing() {
        // A service and a junction outside a group stand under the member they are linked to, and `align` reaches into the group, as in the SVG.
        Assert.Equal("""
            ┌─────────────────┐
            │g                │
            │G                │
            │                 │
            │  ┌─┐       ┌─┐  │
            │  │x│       │y│  │
            │  │X├───1──►┤Y│  │
            │  └─┘       └┬┘  │
            │             │   │
            └─────────────┼───┘
                          │
                          │
                          │
                          2
                          │
                          │
                          │
                          │
                          ▼
                         ┌┴┐
                         │z│
                         │Z│
                         └┬┘
                          │
                          │
                          │
                          │
                          │
                          │
                          3
                          │
                          │
                          │
                          │
                          │
                          │
                          ●

            [1] x.R --> y.L
            [2] y.B --> z.T
            [3] z.B -- j.T
            ● j (14,36)
            """.ReplaceLineEndings("\n"),
            Text("architecture-beta\ngroup g[G]\nservice x(server)[X] in g\nservice y(server)[Y] in g\nservice z(server)[Z]\njunction j\nx:R --> L:y\ny:B --> T:z\nz:B -- T:j\nalign column y z"));
    }

    [Fact]
    public void Text_RoutesTwoLinesFromOneSideApartAndOffTheBoxes() {
        // Two lines leave a's right side by two ports, and neither runs through b or c: each box keeps its text cells, as in
        // Mermaid 13's drawing.
        string text = Text("architecture-beta\nservice a[A]\nservice b[B]\nservice c[C]\na:R --> L:b\nb:R --> L:c\na:R --> L:c");
        Assert.EndsWith("[1] a.R --> b.L\n[2] b.R --> c.L\n[3] a.R --> c.L", text);
        Assert.Contains("│b│", text);
        Assert.Contains("┤B├", text);
        Assert.Contains("│C│", text);
        Assert.Equal(3, text.Count(c => c == '►'));
    }

    [Fact]
    public void Text_AsciiDrawsTheSameCellsInPlainCharacters() {
        TextScene scene = MermaidDiagram.ArrangeText("architecture-beta\nservice a(server)[A]\njunction j\nservice b(database)[B]\na:R --> L:j\nj:R --> L:b", new TextLayoutOptions { Width = 160 });
        string unicode = scene.ToText(CellCharset.Unicode), ascii = scene.ToText(CellCharset.Ascii);
        Assert.All(ascii, c => Assert.True(c < 128, $"'{c}' is not ASCII"));
        Assert.Equal(unicode.Split('\n').Length, ascii.Split('\n').Length);
        Assert.Equal("""
            ┌─┐         ┌─┐
            │a│         │b│
            │A├──1►●──2►┤B│
            └─┘         └─┘

            [1] a.R --> j.L
            [2] j.R --> b.L
            ● j (7,2)
            """.ReplaceLineEndings("\n"), unicode);
        Assert.EndsWith("\n* j (7,2)", ascii);
    }
}
