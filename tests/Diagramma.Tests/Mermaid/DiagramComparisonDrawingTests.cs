using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>The drawing of a <see cref="DiagramComparison"/>: both versions in one, with the changes marked.</summary>
public sealed class DiagramComparisonDrawingTests {
    private const string Before = "flowchart LR\nA[Cart] --> B[Pay]\nB -->|ok| C[Ship]\nB --> D[Old]", After = "flowchart LR\nA[Cart] --> B[Pay by card]\nB -->|paid| C[Ship]\nB --> E[New]";
    private static readonly PixelLayoutOptions s_plain = new() { IncludeSource = false };

    private static string[] Texts(PixelScene scene, ScenePartKind? kind = null) => [.. scene.Parts.Where(part => part.Text.Length > 0 && (kind is null || part.Kind == kind)).Select(static part => part.Text)];

    [Fact]
    public void Changes_HaveASignAndTheOldText() {
        PixelScene scene = MermaidDiagram.Compare(Before, After).Arrange();
        Assert.Equal(["Cart", "~ Pay by card\nwas: Pay", "Ship", "+ New", "\u2212 Old"], Texts(scene, ScenePartKind.Node));
        Assert.Equal(["~ paid\nwas: ok"], Texts(scene, ScenePartKind.Edge));
    }

    [Theory]
    [InlineData(false, "#1a7f37", "#cf222e", "#9a6700")]
    [InlineData(true, "#3fb950", "#f85149", "#d29922")]
    public void Lines_AreInTheColoursOfTheTheme(bool dark, string added, string removed, string changed) {
        string svg = MermaidDiagram.Compare(Before, After).ToSvg(dark ? DiagramTheme.Mermaid13Dark : null);
        Assert.Contains(added, svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(removed, svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(changed, svg, StringComparison.OrdinalIgnoreCase);
        // Not by their colours alone.
        Assert.Contains("stroke-dasharray=\"7", svg, StringComparison.Ordinal);
        Assert.Contains("stroke-dasharray=\"2", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Source_IsNeverInThePicture() {
        DiagramComparison changes = MermaidDiagram.Compare(Before, After);
        Assert.Null(changes.Arrange(layout: new PixelLayoutOptions { IncludeSource = true }).Source);
        Assert.Null(MermaidDiagram.Compare(After, After).Arrange().Source);
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B", "flowchart TB\nA --> B\nstyle A fill:#f00")]
    [InlineData("pie\n\"a\" : 1", "pie title Now\n\"a\" : 1")]
    [InlineData("sequenceDiagram\nA->>B: x", "sequenceDiagram\nautonumber\nA->>B: x")]
    public void WithoutChanges_ItIsTheNewerDiagram(string before, string after) {
        DiagramComparison changes = MermaidDiagram.Compare(before, after);
        Assert.Empty(changes.Changes);
        Assert.Equal(MermaidDiagram.ToSvg(after, layout: s_plain), changes.ToSvg());
        Assert.Equal(MermaidDiagram.ToPng(after, layout: s_plain), changes.ToPng());
        Assert.Equal(MermaidDiagram.ToText(after), changes.ToText());
        Assert.Equal(MermaidDiagram.ToTerminal(after, layout: s_plain), changes.ToTerminal());
    }

    [Fact]
    public void Text_HasASignOnLinksToo() {
        string text = MermaidDiagram.Compare("flowchart TB\nA --> B\nA --> C", "flowchart TB\nA --> B\nA --> D").ToText();
        // One in the box and one on its line.
        Assert.Contains("+ D", text, StringComparison.Ordinal);
        Assert.Contains("\u2212 C", text, StringComparison.Ordinal);
        Assert.Equal((2, 2), (text.Count(static value => value == '+'), text.Count(static value => value == '\u2212')));
    }

    [Theory]
    [InlineData("flowchart LR\nsubgraph g[Shop]\nA\nB[Old]\nend", "flowchart LR\nsubgraph g[Shop]\nA\nend", "\u2212 Old", "Shop")]
    [InlineData("classDiagram\nclass A\nclass Old {\n+int id\n}\nA --> Old : has", "classDiagram\nclass A", "\u2212 Old\n+int id", null)]
    [InlineData("stateDiagram-v2\nstate Busy {\nA --> Old\n}", "stateDiagram-v2\nstate Busy {\nA\n}", "\u2212 Old", "Busy")]
    [InlineData("erDiagram\nA ||--o{ OLD : has\nOLD {\nint id\n}", "erDiagram\nA", "\u2212 OLD\nint id", null)]
    [InlineData("architecture-beta\ngroup api(cloud)[API]\nservice a(server)[A] in api\nservice o(disk)[Old] in api", "architecture-beta\ngroup api(cloud)[API]\nservice a(server)[A] in api", "\u2212 Old", "API")]
    [InlineData("block-beta\ncolumns 3\na[\"A\"] o[\"Old\"] c", "block-beta\ncolumns 3\na[\"A\"] c", "\u2212 Old", null)]
    [InlineData("C4Context\nSystem_Boundary(b, \"Bank\") {\nSystem(a, \"A\")\nSystem(o, \"Old\")\n}", "C4Context\nSystem_Boundary(b, \"Bank\") {\nSystem(a, \"A\")\n}", "\u2212 Old\n[Software System]", "Bank\n[SYSTEM]")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\nrequirement old {\nid: 2\n}", "requirementDiagram\nrequirement a {\nid: 1\n}", "<<Requirement>>\n\u2212 old\nID: 2", null)]
    [InlineData("usecase-beta\nactor U\nU --> Pay\nU --> Old", "usecase-beta\nactor U\nU --> Pay", "\u2212 Old", null)]
    [InlineData("mindmap\nroot\n  A\n  Old\n    Sub", "mindmap\nroot\n  A", "\u2212 Old", null)]
    [InlineData("treeView-beta\nsrc\n  a.cs\n  old.cs", "treeView-beta\nsrc\n  a.cs", "\u2212 old.cs", null)]
    [InlineData("ishikawa\nLate\n  A\n  Old", "ishikawa\nLate\n  A", "\u2212 Old", null)]
    [InlineData("treemap-beta\n\"All\"\n  \"A\": 1\n  \"Old\": 2", "treemap-beta\n\"All\"\n  \"A\": 1", "\u2212 Old", null)]
    [InlineData("swimlane-beta LR\nsubgraph L[One]\nA --> O[Old]\nend", "swimlane-beta LR\nsubgraph L[One]\nA\nend", "\u2212 Old", null)]
    [InlineData("agentflow\nflow f[\"F\"]\na[\"A\"] --> o[\"Old\"]\nend", "agentflow\nflow f[\"F\"]\na[\"A\"]\nend", "\u2212 Old", "F")]
    public void Removed_IsStillThere(string before, string after, string old, string? group) {
        PixelScene scene = MermaidDiagram.Compare(before, after).Arrange();
        ScenePart gone = Assert.Single(scene.Parts, part => part.Text == old);
        int at = scene.Parts.ToList().IndexOf(gone);
        // Inside the box of the group that it was in.
        if (group is not null) {
            var box = scene.PartBounds(at);
            var home = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Text == group));
            Assert.True(home.Min.X <= box.Min.X && home.Min.Y <= box.Min.Y && home.Max.X >= box.Max.X && home.Max.Y >= box.Max.Y);
        }
    }

    [Theory]
    [InlineData("\"quoted\" [x] (y) {z} |a|; end")]
    [InlineData("<script>alert(1)</script> & %% --> #35;")]
    [InlineData("- item")]
    [InlineData("1. **bold** _it_ `code`")]
    [InlineData("caf\u00e9 \ud83d\ude80 \u65e5\u672c")]
    public void OldText_IsShownAsItWas(string text) {
        string encoded = string.Concat(text.EnumerateRunes().Select(static rune => $"#{rune.Value};"));
        PixelScene scene = MermaidDiagram.Compare($"flowchart LR\nA[\"{encoded}\"] --> B[\"{encoded}\"]", "flowchart LR\nA[now]").Arrange();
        Assert.Equal([$"~ now\nwas: {text}", $"\u2212 {text}"], Texts(scene));
    }

    [Fact]
    public void Profile_IsThatOfTheComparisonUnlessTheLayoutHasOne() {
        // Each version keeps to the length, and the two in one do not.
        var tight = new SecurityProfile { MaxSourceLength = Math.Max(Before.Length, After.Length) };
        DiagramComparison changes = MermaidDiagram.Compare(Before, After, tight);
        Assert.Contains("\u2212 Old", Texts(changes.Arrange()));
        Assert.Contains("\u2212 Old", changes.ToText(), StringComparison.Ordinal);
        Assert.Same(tight, MermaidDiagram.Compare(After, After, tight).Arrange().Security);
        var tighter = new SecurityProfile { MaxSourceLength = 20 };
        Assert.Throws<MermaidException>(() => changes.ToSvg(layout: new PixelLayoutOptions { Security = tighter }));
        Assert.Throws<MermaidException>(() => changes.ToText(layout: new TextLayoutOptions { Security = tighter }));
    }

    [Fact]
    public void MarkingAPart_KeepsTheChanges() {
        PixelScene scene = MermaidDiagram.Compare(Before, After).Arrange();
        string svg = new Diagramma.Imaging.ImageRenderer().RenderSvg(scene);
        Assert.True(scene.MarkPart(0));
        Assert.NotEqual(svg, new Diagramma.Imaging.ImageRenderer().RenderSvg(scene));
        Assert.True(scene.MarkPart());
        Assert.Equal(svg, new Diagramma.Imaging.ImageRenderer().RenderSvg(scene));
    }

    [Fact]
    public void Samples_AreDrawnWithEachLineTakenAway() {
        DiagramType[] drawn = [DiagramType.Flowchart, DiagramType.Swimlane, DiagramType.Class, DiagramType.State, DiagramType.Entity, DiagramType.Block, DiagramType.Architecture, DiagramType.Requirement,
            DiagramType.C4, DiagramType.Usecase, DiagramType.Mindmap, DiagramType.TreeView, DiagramType.Ishikawa, DiagramType.Treemap, DiagramType.Agentflow];
        var seen = new HashSet<DiagramType>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd")) {
            string source = File.ReadAllText(file).ReplaceLineEndings("\n");
            string[] lines = source.Split('\n');
            for (int i = 1; i < lines.Length && lines.Length < 100; i++) {
                string less = string.Join('\n', lines.Where((_, line) => line != i));
                foreach ((string before, string after) in new[] { (source, less), (less, source) }) {
                    DiagramComparison changes;
                    try {
                        changes = MermaidDiagram.Compare(before, after);
                    }
                    catch (Exception e) when (e is MermaidException or ArgumentException) {
                        continue;
                    }
                    if (changes.Changes.Count == 0 || !drawn.Contains(changes.Type))
                        continue;
                    seen.Add(changes.Type);
                    foreach (bool signed in new[] { false, true }) {
                        MermaidDocument union = new MermaidParserContext().Parse(changes.SourceOf(0, signed, out _));
                        Assert.True(!union.Diagnostics.ToArray().Any(static said => said.Severity == DiagnosticSeverity.Error && (int)said.Code < 300), $"{Path.GetFileName(file)} line {i + 1}:\n{union.Source}");
                    }
                }
            }
        }
        Assert.Equal(drawn.Order(), seen.Order());
    }

    /// <summary>Everything new, or a tree with each of its lines removed: twice as much takes about twice the memory.</summary>
    [Theory]
    [InlineData("flowchart LR", "a{0}[x{0}]", "flowchart LR\nz")]
    [InlineData("mindmap\n root", "  a{0}", "mindmap\n root\n  z")]
    [InlineData("block-beta", "a{0}[\"x{0}\"]", "block-beta\nz")]
    public void Large_GrowsWithItsSize(string header, string line, string other) {
        Written(100);
        long one = Written(2000), two = Written(4000);
        Assert.True(two < one * 3, $"{one} bytes for 2,000 and {two} for 4,000");

        long Written(int count) {
            string many = header + "\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => string.Format(System.Globalization.CultureInfo.InvariantCulture, line, i)));
            (DiagramComparison there, DiagramComparison back) = (MermaidDiagram.Compare(many, other), MermaidDiagram.Compare(other, many));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            long started = GC.GetAllocatedBytesForCurrentThread();
            there.SourceOf(0, true, out _);
            back.SourceOf(0, true, out _);
            Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
            return GC.GetAllocatedBytesForCurrentThread() - started;
        }
    }

    [Fact]
    public void Cancelled_Stops() {
        DiagramComparison changes = MermaidDiagram.Compare(Before, After);
        Assert.Throws<OperationCanceledException>(() => changes.ToSvg(cancellationToken: new CancellationToken(true)));
        Assert.Throws<OperationCanceledException>(() => changes.ToText(cancellationToken: new CancellationToken(true)));
    }
}
