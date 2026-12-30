using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// What arranging and writing a drawing allocates never grows while the JIT tiers its methods up. LINQ or a foreach over a list
/// typed as an interface boxes the list's enumerator, which tier-1 code with dynamic PGO keeps off the heap at some times and not at
/// others (see <see cref="SwimlaneNarrowLayoutTests.Arrangement_AllocatesTheSameWhileTheJitTiersUp"/>), so layout and drawing keep to
/// loops; <see cref="SourceConventionTests.Source_UsesNoLinqWhereItDraws"/> keeps LINQ out of them. An interpolated number can be
/// boxed the same way. It may shrink: once a method is optimised, the JIT can keep off the heap what it allocated before. A venn
/// takes 384 bytes less after some 3,000 drawings, and nothing less with dynamic PGO off; a quadrant chart takes 112 less, as it does
/// from its first drawing with tiered compilation off.
/// <para>
/// This catches what grows steadily, not every boxed number: how long the JIT takes to optimise a method varies, and a small rise
/// can come after the last round or before the first.
/// </para>
/// <para>
/// It runs alone: what is on for the whole process, as a listener to the array pools' events, allocates on this thread too.
/// </para>
/// </summary>
[Collection(SerialAllocations.Name)]
public sealed class JitTieringAllocationTests {
    // The smallest object in each drawing of a batch. Less is not in every drawing, as when a full collection trims the shared
    // array pool and an array is made once more (88 bytes in a batch).
    private const int Growth = 32 * 24;

#if DEBUG
    // A debug build is not optimised, so nothing tiers up in the library.
    private const int Rounds = 4, FixtureRounds = 4;
#else
    private const int Rounds = 96, FixtureRounds = 48;
#endif

    public static TheoryData<string, string> Sources => new() {
        { "flowchart", "flowchart LR\nsubgraph Shop\na[Choose the products] -->|checks out| b{Paid?}\nend\nb -->|yes| c([Ship it])\nb -.->|no| d[(Orders)]\nc ==> e((Done))\nd --> a" },
        { "class", "classDiagram\nclass Animal {\n  +String name\n  +int age\n  +eat(food) bool\n  +sleep()\n}\nclass Duck {\n  +swim()\n}\nclass Fish {\n  -int size\n}\nAnimal <|-- Duck\nAnimal <|-- Fish : is a\nDuck \"1\" --> \"*\" Fish : eats\nnote for Duck \"can fly\"" },
        { "state", "stateDiagram-v2\n[*] --> Idle\nIdle --> Busy : start\nstate Busy {\n  [*] --> Working\n  Working --> Waiting : block\n  Waiting --> Working : unblock\n}\nBusy --> Idle : stop\nnote right of Idle : waits for work\nBusy --> [*]" },
        { "sequence", "sequenceDiagram\nactor Alice\nparticipant Bob as Bob the builder\nAlice->>+Bob: Hello Bob, how are you?\nBob-->>-Alice: Fine, thanks\nloop Every minute\n  Alice->>Bob: Still there?\nend\nNote over Alice,Bob: A long note across both\nalt is well\n  Bob->>Alice: Yes\nelse is sick\n  Bob->>Alice: No\nend" },
        { "cynefin", "cynefin-beta\ntitle Work\ncomplex \"Discovery\"\ncomplicated \"Tuning\"\nconfusion \"Unsorted\"\ncomplex --> complicated: \"Learn\"" },
    };

    /// <summary>A fixture of each type that <see cref="Sources"/> has none of.</summary>
    public static TheoryData<string> Fixtures => [
        "agentflow-basic",
        "architecture",
        "block",
        "c4-boundaries",
        "entity",
        "eventmodeling-rich",
        "gantt-schedule",
        "git-markers",
        "info",
        "ishikawa",
        "journey-label-reading",
        "json-theme-roles",
        "kanban-metadata",
        "mindmap-branches",
        "packet-dark",
        "pie-theme-dark",
        "quadrant-themed",
        "radar",
        "railroad",
        "requirement",
        "sankey-colored",
        "swimlane-expanded",
        "timeline-label-reading",
        "treemap-styled",
        "treeview",
        "usecase",
        "venn-styled",
        "wardley",
        "xychart-themed",
        "yaml-typography-cascade",
        "zenuml",
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void ArrangeAndSvg_NeverAllocateMoreWhileTheJitTiersUp(string kind, string source) => NeverGrows(kind, source, Rounds, warns: false);

    // Some of these warn, and draw all the same.
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void ArrangeAndSvg_OfEveryType_NeverAllocateMoreWhileTheJitTiersUp(string name) =>
        NeverGrows(name, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison", name + ".mmd")), FixtureRounds, warns: true);

    private static void NeverGrows(string kind, string source, int rounds, bool warns) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        if (!warns)
            Assert.Empty(document.Diagnostics.ToArray());
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        var scene = MermaidDiagram.Arrange(document, options);
        Assert.NotNull(scene);
        var raster = new RasterOptions();
        long arrange = Allocations.Measure(() => MermaidDiagram.Arrange(document, options));
        long svg = Allocations.Measure(() => SvgEncoder.EncodeToString(scene!, raster));
        for (int round = 0; round < rounds; round++) {
            long arranged = Allocations.Measure(() => MermaidDiagram.Arrange(document, options));
            Assert.True(arranged < arrange + Growth, $"{kind} arrange, round {round}: lowest {arrange}, actual {arranged}");
            arrange = Math.Min(arrange, arranged);
            long written = Allocations.Measure(() => SvgEncoder.EncodeToString(scene!, raster));
            Assert.True(written < svg + Growth, $"{kind} svg, round {round}: lowest {svg}, actual {written}");
            svg = Math.Min(svg, written);
        }
    }
}
