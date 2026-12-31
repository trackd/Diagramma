namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4NodeKindTests {
    private const string Body = "C4Context\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"A\")\n}\n";

    [Theory]
    [InlineData("node", false)]
    [InlineData("nodeL", false)]
    [InlineData("nodeR", false)]
    [InlineData("node", true)]
    [InlineData("nodeL", true)]
    [InlineData("nodeR", true)]
    public void KnownNodeKinds_ChangeTheModernFrameWithoutChangingCaptionPaletteOrLayout(string kind, bool declaration) {
        string source = declaration ? Body.Replace("group,\"Group\")", "group,\"Group\",$nodeType=\"" + kind + "\")", StringComparison.Ordinal)
            : Body + "UpdateElementStyle(group,$nodeType=\"" + kind + "\")";
        using var baselineContext = new MermaidParserContext();
        using var actualContext = new MermaidParserContext();
        PixelGraph baseline = Arrange(baselineContext.ParseReused(Body), true);
        MermaidDocument document = actualContext.ParseReused(source);
        PixelGraph actual = Arrange(document, true);
        Assert.Equal((7f, 7f), baseline.Boxes[0].Style.StrokeDash);
        Assert.Null(actual.Boxes[0].Style.StrokeDash);
        Assert.Equal("Group\n[SYSTEM]", actual.Boxes[0].Label);
        Assert.Equal(baseline.Boxes[0].Fill, actual.Boxes[0].Fill);
        Assert.Equal(baseline.Boxes[0].Stroke, actual.Boxes[0].Stroke);
        Assert.Equal(baseline.Graph.Items.ToArray().Select(item => (item.X, item.Y, item.Width, item.Height)), actual.Graph.Items.ToArray().Select(item => (item.X, item.Y, item.Width, item.Height)));
        Assert.Equal(0, actual.Boxes[1].Parent);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("node")]
    [InlineData("nodeL")]
    [InlineData("nodeR")]
    public void ClassicAppearance_ConsumesKnownKindsAndRetainsItsFramePolicy(string kind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body + "UpdateElementStyle(group,$nodeType=\"" + kind + "\")");
        PixelGraph graph = Arrange(document, false);
        Assert.Null(graph.Boxes[0].Style.StrokeDash);
        Assert.Equal("Group\n[SYSTEM]", graph.Boxes[0].Label);
        Assert.Equal(0, graph.Boxes[1].Parent);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void UnknownKinds_KeepThePreviousFrameAndWarnOnceAtTheOriginalValue(bool declaration, bool previousKind) {
        string source = Body + (previousKind ? "UpdateElementStyle(group,$nodeType=\"node\")\n" : "")
            + (declaration ? "System_Boundary(group,\"Group\",$nodeType=\"Node_R\") {\nSystem(b,\"B\")\n}" : "UpdateElementStyle(group,$nodeType=\"Node_R\")");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        _ = Arrange(document, true);
        Assert.Equal(previousKind ? null : ((float Dash, float Gap)?)(7f, 7f), graph.Boxes[0].Style.StrokeDash);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal("Node_R", document.Text(warning.Span).ToString());
        Assert.Equal(source.IndexOf("Node_R", StringComparison.Ordinal), warning.Span.Start);
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void OrdinaryBoundaryRedeclaration_PreservesTheEarlierDeploymentKindButRestoresItsTypeCaption() {
        const string source = "C4Deployment\nNode_L(group,\"Original node\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(group,\"Final boundary\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Null(graph.Boxes[0].Style.StrokeDash);
        Assert.Equal("Final boundary\n[SYSTEM]", graph.Boxes[0].Label);
        Assert.Equal(new[] { -1, 0, 0 }, graph.Boxes.Select(box => box.Parent));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DeploymentDeclaration_ResetsTheKindLastAndIgnoresAnInvalidNamedOverride() {
        const string source = "C4Deployment\nSystem_Boundary(group,\"Original\") {\nSystem(a,\"A\")\n}\nUpdateElementStyle(group,$nodeType=\"nodeR\")\nNode(group,\"Final\",\"Host\",$nodeType=\"ignored invalid\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Null(graph.Boxes[0].Style.StrokeDash);
        Assert.Equal("Final\n[Host]", graph.Boxes[0].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ElementTargets_KeepTheNodeKindAsUnsupportedMetadataWithoutChangingTheirShape() {
        const string source = "C4Context\nSystem(a,\"A\")\nUpdateElementStyle(a,$nodeType=\"node\",$bgColor=\"red\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph.Box box = Assert.Single(Arrange(document, true).Boxes);
        Assert.Equal(PixelShapes.C4Box, box.Shape);
        Assert.Equal(0xff0000, box.Fill);
        Assert.Equal("A\n[Software System]", box.Label);
        Diagnostic info = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Equal(DiagnosticCode.NotRendered, info.Code);
    }

    [Fact]
    public void FutureBoundaryTarget_DoesNotApplyOrWarnForItsEarlierInvalidKind() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nUpdateElementStyle(group,$nodeType=\"unknown\")\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"A\")\n}");
        Assert.Equal((7f, 7f), Arrange(document, true).Boxes[0].Style.StrokeDash);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("System_Boundary(group,\"Original\")", "Node(group,\"Final\",$nodeType=\"ignored invalid\")", "SYSTEM")]
    [InlineData("Node(group,\"Original\")", "Boundary(group,\"Final\",$bgColor=\"red\")", "node")]
    [InlineData("Node(group,\"Original\",\"Host\")", "Boundary(group,\"Final\")", "system")]
    [InlineData("Boundary(group,\"Original\",\"Custom\")", "Node(group,\"Final\")", "node")]
    [InlineData("Node(group,\"Original\")", "System_Boundary(group,\"Final\",$type=\"Explicit\")", "Explicit")]
    public void BoundaryTypeDefaults_InheritOrResetIndependentlyOfDeploymentKind(string first, string last, string expected) {
        string source = "C4Deployment\n" + first + " {\nSystem(a,\"A\")\n}\n" + last + " {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Arrange(document, true);
        Assert.Equal("Final\n[" + expected + "]", graph.Boxes[0].Label);
        Assert.Null(graph.Boxes[0].Style.StrokeDash);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Node", "node")]
    [InlineData("System_Boundary", "SYSTEM")]
    public void ImplicitType_OverridesANamedTypeInTheRequiredSlots(string macro, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Deployment\n" + macro + "($type=\"Ignored\",\"Group\") {\nSystem(a,\"A\")\n}");
        Assert.Equal("Group\n[" + expected + "]", Arrange(document, true).Boxes[0].Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("Node(group,\"Group\",\"Type\",\"Description\",$nodeType=\"unknown\")", true)]
    [InlineData("System_Boundary(group,\"Group\",\"\",\"\",$nodeType=\"node\")", false)]
    [InlineData("System_Boundary(group,\"Group\")", false)]
    public void DroppedOrTrailingKinds_AreIgnoredBeforeValidation(string call, bool deployment) {
        string source = "C4Deployment\n" + call + " {\nSystem(a,\"A\")\n}";
        if (call == "System_Boundary(group,\"Group\")")
            source += "\nUpdateElementStyle(group,\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",\"\",$nodeType=\"unknown\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(deployment ? null : ((float Dash, float Gap)?)(7f, 7f), Arrange(document, true).Boxes[0].Style.StrokeDash);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedImplicitKindAndTypeReplay_RetainsSeparateMacroSpansWithoutAllocating() {
        const string source = "C4Deployment\nNode_L(group,\"Original\") {\nSystem(a,\"A\")\n}\nSystem_Boundary(group,\"Final\") {\nSystem(b,\"B\")\n}";
        using var context = new MermaidParserContext();
        SourceSpan kind = default, type = default;
        bool valid = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            using var structure = C4Structure.Create(document, C4Structure.HasSharedDeclarations(document), 10, out valid);
            int row = structure.Endpoint(document, new SourceSpan(source.IndexOf("group", StringComparison.Ordinal), 5));
            Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
            valid &= C4Arguments.Read(document, row, fields, out _, out _, includeStyles: true, structure);
            kind = fields[(int)C4Arguments.Role.NodeKind];
            type = fields[(int)C4Arguments.Role.BoundaryDefaultType];
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(valid);
        MermaidDocument parsed = context.ParseReused(source);
        Assert.Equal("Node_L", parsed.Text(kind).ToString());
        Assert.Equal(source.IndexOf("Node_L", StringComparison.Ordinal), kind.Start);
        Assert.Equal("System_Boundary", parsed.Text(type).ToString());
        Assert.Equal(source.IndexOf("System_Boundary", StringComparison.Ordinal), type.Start);
        Assert.Empty(parsed.Diagnostics.ToArray());
    }

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
