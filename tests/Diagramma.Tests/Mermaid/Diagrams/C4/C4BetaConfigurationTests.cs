using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaConfigurationTests {
    private const string Body = "c4-beta\nlegend off\nperson user \"One two three four five six seven eight nine ten\"\ncontainer app \"App\" \"Description\" \"C#\"\nuser --> app : \"Uses\"";
    private static string Init(string settings, string body = Body) => "%%{init:{\"c4beta\":{" + settings + "}}}%%\n" + body;

    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData("\"false\"", true)]
    [InlineData("0", true)]
    [InlineData("{}", true)]
    [InlineData("[]", true)]
    public void Stereotypes_OnlyBooleanFalseHidesTheKindWhileTechnologyRemains(string value, bool shown) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"showStereotypes\":" + value));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text.Contains("[Person]", StringComparison.Ordinal) == shown);
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text == (shown ? "App\n[Container: C#]\nDescription" : "App\n[C#]\nDescription"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("[\"person\",\"container\"]", true, true)]
    [InlineData("[\"per\\u0073on\"]", true, false)]
    [InlineData("[\"Person\",null,5,{},[\"container\"]]", false, false)]
    [InlineData("\"person\"", false, false)]
    [InlineData("{\"person\":true}", false, false)]
    public void HiddenKinds_UseExactDecodedArrayMembersWithoutTreatingOtherValuesAsLists(string value, bool person, bool container) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"hideStereotypes\":" + value));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text.Contains("[Person]", StringComparison.Ordinal) != person);
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text.Contains("[Container: C#]", StringComparison.Ordinal) != container);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("[person, container]")]
    [InlineData("\n      - person\n      - container")]
    [InlineData("[\"per\\u0073on\", 'container']")]
    public void YamlHiddenKinds_ReadFlowAndBlockListsAndKeepConfigurationSpans(string value) {
        string source = "---\nconfig:\n  c4beta:\n    hideStereotypes: " + value + "\n---\n" + Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.DoesNotContain(scene.Parts, part => part.Text.Contains("[Person]", StringComparison.Ordinal) || part.Text.Contains("[Container:", StringComparison.Ordinal));
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text.Contains("[C#]", StringComparison.Ordinal));
        Assert.Equal(source, document.SourceText.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("30", 30)]
    [InlineData("\" 0x20 \"", 32)]
    public void DiagramPadding_ChangesOuterGeometryWithoutChangingParts(string value, float padding) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"diagramPadding\":" + value, "c4-beta\nlegend off\nsoftwareSystem app \"App\""));
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), ref title));
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        Assert.Equal(padding, graph.Boxes[0].Outline.Min(point => point.X), 3);
        Assert.Equal(padding, graph.Boxes[0].Outline.Min(point => point.Y), 3);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData("\"false\"", true)]
    [InlineData("0", true)]
    public void SvgSizing_UsesTheBetaSectionAndOnlyBooleanFalseDisablesIt(string value, bool responsive) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"useMaxWidth\":" + value));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(responsive, scene.UseMaxWidth);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MacroSection_SuppliesSharedSvgSizingWithoutSupplyingBetaSpecificSettings() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"showStereotypes\":false,\"diagramPadding\":60,\"personWrappingWidth\":30,\"useMaxWidth\":false}}}%%\n" + Body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.False(scene.UseMaxWidth);
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text.Contains("[Person]", StringComparison.Ordinal));
        Assert.Empty(document.Diagnostics.ToArray().WithoutConfigKeys());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PersonWrapping_ChangesOnlyPersonMeasurementAndHonorsWrapFalse(bool modern) {
        using var context = new MermaidParserContext();
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        string? title = null;
        PixelGraph baseline = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(context.ParseReused(Body), options, ref title));
        PixelGraph narrow = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(context.ParseReused(Init("\"personWrappingWidth\":60")), options, ref title));
        Assert.True(narrow.Boxes[0].LabelSize.Y > baseline.Boxes[0].LabelSize.Y);
        Assert.Equal(baseline.Boxes[1].LabelSize, narrow.Boxes[1].LabelSize);
        PixelGraph unwrapped = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(context.ParseReused("%%{init:{\"wrap\":false,\"c4beta\":{\"personWrappingWidth\":60}}}%%\n" + Body), options, ref title));
        Assert.True(unwrapped.Boxes[0].LabelSize.X > narrow.Boxes[0].LabelSize.X);
        Assert.True(unwrapped.Boxes[0].LabelSize.Y < narrow.Boxes[0].LabelSize.Y);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("{}")]
    [InlineData("10001")]
    public void InvalidOrExcessiveNumericSettings_KeepHostDefaultsAndReportTheOriginalValue(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"diagramPadding\":" + value));
        C4Configuration.C4BetaMetrics metrics = C4Configuration.C4BetaGeometry(document);
        Assert.Null(metrics.Padding);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("[\"container\"]", true, true)]
    [InlineData("[]", true, false)]
    [InlineData("null", true, false)]
    [InlineData("\"person\"", false, false)]
    public void HiddenKindLists_UnionAcrossSourcesWhileNullPreservesAndScalarReplacementClears(string later, bool person, bool container) {
        string source = "---\nconfig:\n  c4beta:\n    hideStereotypes: [person]\n---\n" + Init("\"hideStereotypes\":" + later);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text.Contains("[Person]", StringComparison.Ordinal) != person);
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text.Contains("[Container: C#]", StringComparison.Ordinal) != container);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SharedRoleFonts_ReachElementBoundaryRelationAndLegendMeasurementAndPaint() {
        const string source = "%%{init:{\"c4\":{\"personFontSize\":20,\"containerFontSize\":18,\"boundaryFontSize\":22,\"messageFontSize\":24}}}%%\nc4-beta\ngroup g \"Boundary\" {\ncontainer app \"App\"\n}\nperson user \"User\"\nuser --> app : \"Uses\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(20, Assert.Single(drawing.Labels, label => label.Value == "User").FontSize);
        Assert.Equal(18, Assert.Single(drawing.Labels, label => label.Value == "App").FontSize);
        Assert.Equal(24, Assert.Single(drawing.Labels, label => label.Value == "Boundary").FontSize);
        Assert.Equal(24, Assert.Single(drawing.Labels, label => label.Value == "Uses").FontSize);
        Assert.Equal(22, Assert.Single(drawing.Labels, label => label.Value == "Legend").FontSize);
        Assert.Equal(24, Assert.Single(drawing.Labels, label => label.Value == "Person").FontSize);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void HiddenStereotypes_DoNotRemoveBoundaryTechnologyOrDeploymentInstances() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"showStereotypes\":false", "c4-beta deployment\nlegend off\ndeploymentNode host \"Host\" \"Region\" \"Linux\" instances \"3\" {\ncontainer app \"App\" \"Description\" \"C#\"\n}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "host" && part.Text == "Host\n[Linux] x3\nRegion");
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text == "App\n[C#]\nDescription");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("false", true)]
    [InlineData("[]", true)]
    [InlineData("\"ignored\"", true)]
    [InlineData("\"{}\"", true)]
    [InlineData("{}", false)]
    [InlineData("null", false)]
    public void WholeSectionReplacement_ResetsBetaFieldsWhileEmptyObjectsAndNullPreserveThem(string later, bool resets) {
        string source = "---\nconfig:\n  c4beta:\n    showStereotypes: false\n    diagramPadding: 30\n    useMaxWidth: false\n---\n%%{init:{\"c4beta\":" + later + "}}%%\n" + Body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text.Contains("[Person]", StringComparison.Ordinal) == resets);
        C4Configuration.C4BetaMetrics metrics = C4Configuration.C4BetaGeometry(document);
        Assert.Equal(resets ? null : (float?)30, metrics.Padding);
        Assert.Equal(resets ? null : false, scene.UseMaxWidth);
    }

    [Fact]
    public void RepeatedSourceSettingsReads_AllocateNothingAndResetWithTheParserContext() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"diagramPadding\":20,\"hideStereotypes\":[\"person\",\"container\"]"));
        for (int repeat = 0; repeat < 100; repeat++)
            C4Configuration.C4BetaGeometry(document);
        Assert.Equal(0, Allocations.Measure(() => {
            for (int repeat = 0; repeat < 500; repeat++)
                C4Configuration.C4BetaGeometry(document);
        }));
        Assert.False(C4Configuration.C4BetaGeometry(document).Shows(C4BetaElementKind.Person));
        document = context.ParseReused(Init("\"diagramPadding\":40"));
        C4Configuration.C4BetaMetrics settings = C4Configuration.C4BetaGeometry(document);
        Assert.Equal(40, settings.Padding);
        Assert.True(settings.Shows(C4BetaElementKind.Person));
        Assert.True(settings.Shows(C4BetaElementKind.Container));
    }
}
