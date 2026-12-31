namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaSyntaxTests {
    [Theory]
    [InlineData("", C4DiagramKind.Context)]
    [InlineData(" context", C4DiagramKind.Context)]
    [InlineData(" container", C4DiagramKind.Container)]
    [InlineData(" component", C4DiagramKind.Component)]
    [InlineData(" dynamic", C4DiagramKind.Dynamic)]
    [InlineData(" deployment", C4DiagramKind.Deployment)]
    public void Headers_SelectTheViewAndPreserveItsWrittenSpan(string suffix, C4DiagramKind kind) {
        string source = "c4-beta" + suffix + "\nperson user \"User\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        C4BetaDiagram diagram = Assert.Single(All<C4BetaDiagram>(document));
        Assert.Equal(kind, diagram.Kind);
        Assert.Equal("c4-beta", diagram.Keyword.ToString());
        Assert.Equal(suffix.Length > 0, diagram.HasKind);
        Assert.Equal(suffix.Trim(), document.Text(diagram.KindSpan).ToString());
        Assert.True(diagram.TryFindElement("user", out C4BetaElement user));
        Assert.Equal("User", user.Name.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void NestedFieldsAndTags_KeepRawSpansDelimitersAndBodyOwnership(string newline) {
        string source = string.Join(newline, "c4-beta deployment", "deploymentNode host \"Host\" \"\" 'Linux' instances \"3\" :::primary {", "container app '\u0060**App**\u0060' \"Processes\\nrequests\" \"C#\" :::service :::live", "}");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        List<C4BetaElement> elements = All<C4BetaElement>(document);
        Assert.Equal(2, elements.Count);
        C4BetaElement host = elements[0];
        C4BetaElement app = elements[1];
        Assert.Equal(C4BetaElementKind.DeploymentNode, host.Kind);
        Assert.True(host.HasBody && host.IsClosed && host.IsBoundary);
        Assert.True(host.HasDescription);
        Assert.Equal(0, host.DescriptionSpan.Length);
        Assert.True(host.DescriptionSpan.Start > 0);
        Assert.Equal("Linux", host.Technology.ToString());
        Assert.Equal(TextForm.SingleQuoted, host.TechnologyForm);
        Assert.Equal("3", host.Instances.ToString());
        Assert.Equal(host.Node, app.Node.Parent);
        Assert.Equal("**App**", app.Name.ToString());
        Assert.Equal(TextForm.SingleQuoted | TextForm.Markdown, app.NameForm);
        Assert.Equal("Processes\\nrequests", app.Description.ToString());
        Assert.Equal(new[] { "primary", "service", "live" }, All<C4BetaTag>(document).Select(tag => tag.Name.ToString()));
        Assert.Equal(source.IndexOf("**App**", StringComparison.Ordinal), app.NameSpan.Start);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-->", C4BetaRelationKind.Forward, "a", "b")]
    [InlineData("<--", C4BetaRelationKind.Backward, "b", "a")]
    [InlineData("<-->", C4BetaRelationKind.Bidirectional, "a", "b")]
    [InlineData("---", C4BetaRelationKind.Undirected, "a", "b")]
    public void ForwardRelations_KeepRawEndpointsAndProjectEachArrowDirection(string arrow, C4BetaRelationKind kind, string from, string to) {
        string source = "c4-beta dynamic\n2: a " + arrow + " b : \"Uses\" 'HTTP' :::call\nperson a \"A\"\nsoftwareSystem b \"B\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        C4BetaRelation relation = Assert.Single(All<C4BetaRelation>(document));
        Assert.Equal(kind, relation.Kind);
        Assert.Equal(arrow, relation.Arrow.ToString());
        Assert.Equal("a", relation.Left.ToString());
        Assert.Equal("b", relation.Right.ToString());
        Assert.Equal(from, relation.From.ToString());
        Assert.Equal(to, relation.To.ToString());
        Assert.Equal(2, relation.Step);
        Assert.Equal("2", document.Text(relation.StepSpan).ToString());
        Assert.Equal("Uses", relation.Description.ToString());
        Assert.Equal("HTTP", relation.Technology.ToString());
        Assert.Equal("call", Assert.Single(All<C4BetaTag>(document)).Name.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DuplicateIds_RetainBothDeclarationsButLookupKeepsTheFirstWithRelatedSpans() {
        const string source = "c4-beta\nsoftwareSystem app \"First\"\nsoftwareSystem app \"Second\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<C4BetaElement> declarations = All<C4BetaElement>(document);
        Assert.Equal(new[] { "First", "Second" }, declarations.Select(element => element.Name.ToString()));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.DuplicateIdentifier, diagnostic.Code);
        Assert.Equal(declarations[1].IdSpan, diagnostic.Span);
        Assert.Equal(declarations[0].IdSpan, Assert.Single(diagnostic.Related.ToArray()).Span);
        Assert.True(Assert.Single(All<C4BetaDiagram>(document)).TryFindElement("app", out C4BetaElement first));
        Assert.Equal(declarations[0].Node, first.Node);
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void UnknownEndpoints_ReportTheirOriginalIdAndRetainTheRelation() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nperson a \"A\"\na --> missing : \"Uses\"");
        Assert.Single(All<C4BetaRelation>(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidEdge, diagnostic.Code);
        Assert.Equal("missing", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("direction LR")]
    [InlineData("a --> a")]
    [InlineData("style person fill:red")]
    public void Bodies_AcceptOnlyElementsAndRecoverWithoutLosingLaterChildren(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\ngroup root \"Root\" {\n" + statement + "\nperson a \"A\"\n}");
        List<C4BetaElement> elements = All<C4BetaElement>(document);
        Assert.Equal(new[] { "root", "a" }, elements.Select(element => element.Id.ToString()));
        Assert.Equal(elements[0].Node, elements[1].Node.Parent);
        Assert.True(elements[0].IsClosed);
        Assert.Equal(DiagnosticCode.UnexpectedToken, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData("softwareSystem broken")]
    [InlineData("person broken \"Unclosed")]
    [InlineData("unknown broken \"Name\"")]
    [InlineData("a -- b")]
    public void MalformedStatements_DiagnoseAndPreserveALaterValidDeclaration(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\n" + statement + "\nperson valid \"Valid\"");
        Assert.True(document.HasErrors);
        Assert.Equal("valid", Assert.Single(All<C4BetaElement>(document)).Id.ToString());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.ExpectedHeader);
    }

    [Fact]
    public void RecoveryBodies_DoNotInventAnElementOrMisplaceTheirClosingBrace() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nsoftwareSystem broken {\nperson child \"Child\"\n}\nperson after \"After\"");
        List<C4BetaElement> elements = All<C4BetaElement>(document);
        Assert.Equal(new[] { "child", "after" }, elements.Select(element => element.Id.ToString()));
        Assert.All(elements, element => Assert.True(element.Node.Parent.Is<C4BetaDiagram>()));
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Fact]
    public void UnclosedBody_ReportsTheElementIdAndKeepsItsChildren() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\ngroup root \"Root\" {\nperson a \"A\"");
        C4BetaElement root = All<C4BetaElement>(document)[0];
        Assert.True(root.HasBody);
        Assert.False(root.IsClosed);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnclosedBlock, error.Code);
        Assert.Equal(root.IdSpan, error.Span);
    }

    [Fact]
    public void EmptyBody_DoesNotMakeANormalElementABoundaryButGroupsAlwaysAre() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nsoftwareSystem app \"App\" {}\ngroup root \"Root\"");
        List<C4BetaElement> elements = All<C4BetaElement>(document);
        Assert.True(elements[0].HasBody && elements[0].IsClosed);
        Assert.False(elements[0].IsBoundary);
        Assert.True(elements[1].IsBoundary);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void QuotesAndComments_RespectEscapesAndBothQuoteForms() {
        const string source = "c4-beta\nperson a 'A\\' %% B' %% comment\nsoftwareSystem b \"B\\\" %% C\"\na --> b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(new[] { "A\\' %% B", "B\\\" %% C" }, All<C4BetaElement>(document).Select(element => element.Name.ToString()));
        Assert.Single(All<C4BetaRelation>(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SettingsAndStyles_KeepTypedValuesAndOriginalEntrySpans() {
        const string source = "c4-beta\ntitle Visible\ndirection LR\nlegend off\nstyle storage fill:rgb(10, 20, 30), shape:cylinder, line:dashed\nsoftwareSystem db \"Database\" :::storage";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("Visible", Assert.Single(All<Title>(document)).Text.ToString());
        Assert.True(document.TryGetTitle(out SourceSpan title));
        Assert.Equal("Visible", document.Text(title).ToString());
        Assert.Equal(DiagramDirection.LeftToRight, Assert.Single(All<C4BetaDirection>(document)).Direction);
        Assert.False(Assert.Single(All<C4BetaLegend>(document)).IsVisible);
        C4BetaStyle style = Assert.Single(All<C4BetaStyle>(document));
        Assert.True(style.IsValid);
        Assert.Equal("storage", style.Target.ToString());
        List<C4BetaStyleEntry> entries = All<C4BetaStyleEntry>(document);
        Assert.Equal(new[] { C4BetaStylePropertyKind.Fill, C4BetaStylePropertyKind.Shape, C4BetaStylePropertyKind.Line }, entries.Select(entry => entry.Kind));
        Assert.Equal(new[] { "rgb(10, 20, 30)", "cylinder", "dashed" }, entries.Select(entry => entry.Value.ToString()));
        Assert.Equal(source.IndexOf("rgb", StringComparison.Ordinal), entries[0].ValueSpan.Start);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("person å \"Name\"")]
    [InlineData("person a.b \"Name\"")]
    [InlineData("person a- \"Name\"")]
    [InlineData("person direction \"Name\"")]
    [InlineData("person\u00A0a \"Name\"")]
    public void InvalidIdAndBlankPartitions_DiagnoseAndRecover(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\n" + statement + "\nperson valid \"Valid\"");
        Assert.True(document.HasErrors);
        Assert.Equal("valid", Assert.Single(All<C4BetaElement>(document)).Id.ToString());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.ExpectedHeader);
    }

    [Fact]
    public void InapplicableFieldsAndSteps_KeepWrittenValuesWithPreciseWarnings() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nperson a \"A\" \"Description\" \"C#\" instances \"3\"\nsoftwareSystem b \"B\"\n0: a --> b");
        Assert.False(document.HasErrors);
        C4BetaElement a = All<C4BetaElement>(document)[0];
        Assert.Equal("C#", a.Technology.ToString());
        Assert.Equal("3", a.Instances.ToString());
        Assert.Equal(0, Assert.Single(All<C4BetaRelation>(document)).Step);
        Assert.Equal(new[] { DiagnosticCode.C4BetaFieldIgnored, DiagnosticCode.C4BetaFieldIgnored, DiagnosticCode.C4BetaStepIgnored }, document.Diagnostics.ToArray().Select(item => item.Code));
        Assert.Equal(new[] { "C#", "3", "0" }, document.Diagnostics.ToArray().Select(item => document.Text(item.Span).ToString()));
    }

    [Fact]
    public void UnsupportedStyleEntries_StayTypedAndUnreadableValuesDropTheWholeLine() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nperson a \"A\"\nstyle person line:zigzag, unknown:red\nstyle person fill:#12, stroke:blue");
        Assert.False(document.HasErrors);
        List<C4BetaStyle> styles = All<C4BetaStyle>(document);
        Assert.True(styles[0].IsValid);
        Assert.False(styles[1].IsValid);
        Assert.Equal(new[] { "zigzag", "red", "#12" }, All<C4BetaStyleEntry>(document).Select(entry => entry.Value.ToString()));
        Assert.Equal(3, document.Diagnostics.Length);
        Assert.All(document.Diagnostics.ToArray(), item => Assert.Equal(DiagnosticCode.C4BetaStyleIgnored, item.Code));
    }

    [Theory]
    [InlineData("\"Line\\nTwo\"", "Line\nTwo")]
    [InlineData("'A\\'B'", "A'B")]
    [InlineData("\"A\\tB\\u0041\"", "AtBu0041")]
    [InlineData("'\\`**Name**\\`'", "**Name**")]
    public void QuotedText_DecodesNativeEscapesWithoutChangingSourceSpans(string written, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nperson a " + written);
        C4BetaElement element = Assert.Single(All<C4BetaElement>(document));
        Assert.Equal(expected, C4BetaText.Decode(document, element.NameSpan));
        Assert.Equal(written, document.Text(new SourceSpan(element.IdSpan.End + 1, written.Length)).ToString());
        if (written.Contains("**", StringComparison.Ordinal))
            Assert.True((element.NameForm & TextForm.Markdown) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("style person fill:red stroke:blue", true)]
    [InlineData("style person fill:#123 foo", true)]
    [InlineData("style person fill:'red'", false)]
    [InlineData("style person fill:direction", false)]
    [InlineData("style person fill:rgb(1,2,3) extra", true)]
    public void MalformedStyleTokenSequences_AreErrorsAndPreserveLaterElements(string statement, bool retainsReadablePrefix) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\n" + statement + "\nperson a \"A\"");
        Assert.True(document.HasErrors);
        Assert.Equal(retainsReadablePrefix, Assert.Single(All<C4BetaStyle>(document)).IsValid);
        Assert.Equal("a", Assert.Single(All<C4BetaElement>(document)).Id.ToString());
    }

    [Fact]
    public void WarmedParsingAndEnumeration_KeepSourceSpansWithoutAllocating() {
        const string source = "c4-beta deployment\ndeploymentNode host \"Host\" instances \"2\" {\ncontainer app \"App\" \"\" \"C#\" :::service\n}\nstyle service fill:#123456,stroke:rgb(10,20,30)\napp --> host : \"Uses\"";
        using var context = new MermaidParserContext();
        int total = 0;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            total = 0;
            foreach (C4BetaElement element in document.Descendants<C4BetaElement>())
                total += element.IdSpan.Length;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(7, total);
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }
}
