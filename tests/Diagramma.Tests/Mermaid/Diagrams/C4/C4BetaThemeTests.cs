using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaThemeTests {
    [Theory]
    [InlineData("person", "c4Person")]
    [InlineData("softwareSystem", "c4SoftwareSystem")]
    [InlineData("container", "c4Container")]
    [InlineData("component", "c4Component")]
    [InlineData("infrastructureNode", "c4InfrastructureNode")]
    [InlineData("person", "c4External")]
    public void AuthoredKindRoles_ReachTextAndBorderInBothAppearances(string kind, string prefix) {
        string source = Config("'" + prefix + "Color': '#b02060', '" + prefix + "Border': '#207040'")
            + "c4-beta\nlegend off\n" + kind + " item \"Item\"" + (prefix == "c4External" ? " :::external" : "");
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelGraph graph = Graph(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
            PixelGraph.Box box = Assert.Single(graph.Boxes);
            Assert.Equal(0xb02060, box.Style.Color.Rgb);
            Assert.Equal(0x207040, box.Stroke);
            Assert.Equal(source, document.SourceText.ToString());
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void BoundaryRelationTitleAndLegendRoles_ReachSvgAndKeepSourceParts() {
        string source = Config("'c4BoundaryColor': '#207040', 'c4RelationColor': '#336699', 'c4EdgeLabelColor': '#b02060', 'c4EdgeLabelBackground': '#fff0d0', 'c4TitleColor': '#a04020', 'c4PersonBorder': '#102030'")
            + "c4-beta\ntitle Architecture\ngroup g \"Group\" {\ncontainer app \"App\"\n}\nperson user \"User\"\nuser --> app : \"Uses\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Graph(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(0x207040, graph.Boxes[0].Stroke);
        Assert.Equal(0x207040, graph.Boxes[0].Style.Color.Rgb);
        PixelGraph.Line line = Assert.Single(graph.Lines);
        Assert.Equal(0x336699, line.Stroke);
        Assert.Equal(0xb02060, line.Color);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#fff0d0", svg);
        Assert.Contains("#a04020", svg);
        Assert.Contains("#102030", svg);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("user --> app : \"Uses\"", document.Text(edge.SourceSpan!.Value).ToString());
    }

    [Fact]
    public void KindAndTagStyles_OverrideThemeRolesAndFillRetainsReadableText() {
        string source = Config("'c4PersonColor': '#b02060', 'c4PersonBorder': '#207040', 'c4RelationColor': '#b02060', 'c4EdgeLabelColor': '#207040'")
            + "c4-beta\nlegend off\nperson a \"A\" :::bright\ncontainer b \"B\"\na --> b :::wire\nstyle person color:#123456\nstyle bright fill:white, stroke:#654321\nstyle wire stroke:#112233, color:#445566";
        using var context = new MermaidParserContext();
        PixelGraph graph = Graph(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(0x123456, graph.Boxes[0].Style.Color.Rgb);
        Assert.Equal(0x654321, graph.Boxes[0].Stroke);
        Assert.Equal(0x112233, Assert.Single(graph.Lines).Stroke);
        Assert.Equal(0x445566, Assert.Single(graph.Lines).Color);
        PixelGraph plain = Graph(context.ParseReused(source.Replace("color:#123456", "line:solid", StringComparison.Ordinal)), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        // The role's own ink reads on white, so it stays (diagram-c4 beta/paint.ts).
        Assert.Equal(0xb02060, plain.Boxes[0].Style.Color.Rgb);
    }

    [Fact]
    public void HalfTransparentRoleColor_IsSeenOverThePage() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("'background': '#ffffff', 'c4PersonColor': '#ff000080'") + "c4-beta\nlegend off\nperson a \"A\"");
        int seen = Assert.Single(Graph(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Boxes).Style.Color.Rgb;
        Assert.Equal((0xff, true), (seen >> 16, (seen & 0xff) is > 0x7c and < 0x82));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("var(--accent)")]
    public void UnsupportedRoleColors_WarnOnceAtTheirSourceSpanAndRetainFallback(string value) {
        string source = Config("'c4PersonColor': '" + value + "'") + "c4-beta\nlegend off\nperson a \"A\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, warning.Code);
        Assert.Contains(value, document.Text(warning.Span).ToString());
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void HostResolution_RemainsPerRenderAndSourceThemeOptOutAndReparseAreRespected() {
        string source = Config("'c4PersonColor': 'var(--accent)'") + "c4-beta\nlegend off\nperson a \"A\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver { Value = "#123456" };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver };
        Assert.Equal(0x123456, Assert.Single(Graph(document, options).Boxes).Style.Color.Rgb);
        resolver.Value = "#654321";
        Assert.Equal(0x654321, Assert.Single(Graph(document, options).Boxes).Style.Color.Rgb);
        Assert.NotEqual(0x654321, Assert.Single(Graph(document, options with { Theme = DiagramTheme.Default }).Boxes).Style.Color.Rgb);
        Assert.Equal(source, document.SourceText.ToString());
        document = context.ParseReused("c4-beta\nlegend off\nperson a \"A\"");
        Assert.NotEqual(0x654321, Assert.Single(Graph(document, options).Boxes).Style.Color.Rgb);
    }

    private static string Config(string variables) => "%%{init: {'theme': 'base', 'themeVariables': {" + variables + "}}}%%\n";

    [Fact]
    public void RepeatedPaintReads_AllocateNothingAndConfiguredReparseClearsSourceSlots() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("'c4PersonColor': '#123456', 'c4RelationColor': 'rgb(20, 40, 60)'") + "c4-beta\nperson a \"A\"");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal };
        for (int repeat = 0; repeat < 100; repeat++)
            C4Configuration.C4BetaPaint(document, options);
        int observed = 0;
        long allocated = Allocations.Measure(() => {
            observed = 0;
            for (int repeat = 0; repeat < 500; repeat++)
                observed |= C4Configuration.C4BetaPaint(document, options)[C4BetaThemeColors.Role.Person].Rgb;
        });
        Assert.Equal(0x123456, observed);
        Assert.Equal(0, allocated);
        document = context.ParseReused(Config("'c4ContainerColor': '#654321'") + "c4-beta\ncontainer a \"A\"");
        C4BetaThemeColors colors = C4Configuration.C4BetaPaint(document, options);
        Assert.True(colors[C4BetaThemeColors.Role.Person].IsDefault);
        Assert.Equal(0x654321, colors[C4BetaThemeColors.Role.Container].Rgb);
    }

    [Fact]
    public void LaterDirectiveRoles_OverrideFrontMatterWithoutDroppingOtherRoles() {
        const string source = "---\nconfig:\n  themeVariables:\n    c4PersonColor: '#123456'\n    c4PersonBorder: '#654321'\n---\n%%{init: {'themeVariables': {'c4PersonColor': '#abcdef'}}}%%\nc4-beta\nlegend off\nperson a \"A\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph.Box box = Assert.Single(Graph(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Boxes);
        Assert.Equal(0xabcdef, box.Style.Color.Rgb);
        Assert.Equal(0x654321, box.Stroke);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelGraph Graph(MermaidDocument document, PixelLayoutOptions options) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, ThemeReader.Apply(document, options), ref title));
    }

    private sealed class Resolver : IThemeValueResolver {
        internal string Value = string.Empty;
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = Value;
            return name == "c4PersonColor";
        }
    }
}
