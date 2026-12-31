using System.Numerics;
using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowInteractionTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "interactions.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Fact]
    public void MetadataSnapshots_RetainSourceSpansAndTooltipHitsAfterParserReuse() {
        const string linkStatement = "click A href \"/orders\" \"Open orders\" _blank";
        const string callbackStatement = "click A call inspect(42, \"detail\") \"Inspect order\"";
        string source = "agentflow-beta\nA[Order]\n" + linkStatement + "\n" + callbackStatement;
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source)));
        ScenePart part = Assert.Single(scene.Parts);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(0);
        Vector2 point = (bounds.Min + bounds.Max) / 2;
        Assert.Equal("Inspect order", scene.DescribeAt(point));
        Assert.Equal("Order", scene.Describe(0));
        Assert.Equal("A", source[part.SourceSpan!.Value.Start..part.SourceSpan.Value.End]);
        Assert.Equal(linkStatement, source[part.Link!.SourceSpan!.Value.Start..part.Link.SourceSpan.Value.End]);
        SceneCallback callback = Assert.Single(part.Callbacks);
        Assert.Equal(callbackStatement, source[callback.SourceSpan!.Value.Start..callback.SourceSpan.Value.End]);
        Assert.Equal("Inspect order", source[part.TooltipSourceSpan!.Value.Start..part.TooltipSourceSpan.Value.End]);
        IList<SceneCallback> callbacks = Assert.IsAssignableFrom<IList<SceneCallback>>(part.Callbacks);
        Assert.True(callbacks.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => callbacks.Add(new("other")));
        context.ParseReused("agentflow-beta\nA[Different]\nclick A href \"/different\" \"Different\"");
        Assert.Equal("/orders", part.Link.Url);
        Assert.Equal("_blank", part.Link.Target);
        Assert.Equal("inspect", callback.Name);
        Assert.Equal("42, \"detail\"", callback.Arguments);
        Assert.Equal("Inspect order", scene.DescribeAt(point));
        Assert.Equal(0, scene.HitTest(point));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FlowTooltip_HitTestsUseItsOwnIdentityAndNeverPromoteMemberActions(bool collapsed) {
        string source = "agentflow-beta\nflow work[Work]" + (collapsed ? "@{ view: collapsed }" : "")
            + "\nA\nend\nclick A href \"/member\" \"Member tooltip\"\nclick A memberAction\nclick work href \"/flow\" \"Flow information\"";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        int group = scene.Parts.ToList().FindIndex(part => part.Id == "work");
        ScenePart part = scene.Parts[group];
        Assert.Null(part.Link);
        Assert.Empty(part.Callbacks);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(group);
        var point = new Vector2((bounds.Min.X + bounds.Max.X) / 2, bounds.Min.Y + 5);
        Assert.Equal(group, scene.HitTest(point));
        Assert.Equal("Flow information", scene.DescribeAt(point));
        if (collapsed) {
            Assert.DoesNotContain(scene.Parts, part => part.Id == "A");
        }
        else {
            ScenePart member = Assert.Single(scene.Parts, part => part.Id == "A");
            Assert.Equal("/member", member.Link!.Url);
            Assert.Equal("memberAction", Assert.Single(member.Callbacks).Name);
        }
    }

    [Theory]
    [InlineData("https://example.test/orders")]
    [InlineData("javascript:launch()")]
    public void InteractionMetadata_LeavesSvgAndCpuStatic(string url) {
        const string body = "agentflow-beta\nA[Order]";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + $"\nclick A href \"{url}\" \"Order details\"\nclick A launch"));
        Assert.Equal(url, Assert.Single(actual.Parts).Link!.Url);
        Assert.Equal("launch", Assert.Single(actual.Parts[0].Callbacks).Name);
        var svgOptions = new SvgOptions { Links = LinkPolicy.None };
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions(), svgOptions), SvgEncoder.EncodeToString(actual, new RasterOptions(), svgOptions));
        var before = new RgbaRaster();
        var after = new RgbaRaster();
        baseline.Rasterize(before, new RasterOptions { Labels = RasterLabels.Bake });
        actual.Rasterize(after, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(before.Pixels.ToArray(), after.Pixels.ToArray());
    }

    [Fact]
    public void CallbackWarnings_AggregateWithoutLosingDeclarationSpans() {
        const string first = "click A first";
        const string last = "click A call last(2)";
        string source = "agentflow-beta\nA\n" + first + "\n" + last;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.CallbackIgnored, warning.Code);
        Assert.Equal("`click … callback` and `call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.", warning.Message);
        Assert.Equal(first, document.Text(warning.Span).ToString());
        Assert.Equal(last, document.Text(Assert.Single(warning.Related.ToArray()).Span).ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(new[] { "first", "last" }, Assert.Single(scene.Parts).Callbacks.Select(callback => callback.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Tooltip")]
    public void FlowchartClickBehavior_RemainsUnchangedAfterAgentflowParsing(string tooltip) {
        using var context = new MermaidParserContext();
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused("agentflow-beta\nA\nclick A callback")));
        MermaidDocument document = context.ParseReused($"flowchart TD\nA\nclick A href \"/flowchart\" \"{tooltip}\"");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart part = Assert.Single(scene.Parts);
        Assert.Equal("/flowchart", part.Link?.Url);
        Assert.Null(part.Link?.Target);
        Assert.Equal(tooltip.Length == 0 ? null : tooltip, part.Tooltip);
        Assert.Empty(part.Callbacks);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("click A href")]
    [InlineData("click A call run(")]
    [InlineData("click A href \"/orders\" \"\"")]
    public void MalformedInteraction_DoesNotContaminateTheNextParse(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument invalid = context.ParseReused("agentflow-beta\nA\n" + statement);
        Assert.True(invalid.HasErrors);
        Assert.Null(OrNull.Arrange(invalid));
        MermaidDocument valid = context.ParseReused("agentflow-beta\nA\nclick A href \"/valid\" \"Valid\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(valid));
        Assert.Equal("/valid", Assert.Single(scene.Parts).Link!.Url);
        Assert.Equal("Valid", scene.Parts[0].Tooltip);
        Assert.Empty(scene.Parts[0].Callbacks);
        Assert.Empty(valid.Diagnostics.ToArray());
    }

    [Fact]
    public void ClickTargets_ResolveExistingAnonymousFlowsWithoutBindingForwardReferences() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nclick future href \"/future\"\nfuture\nflow\ninside\nend\nclick subGraph0 href \"/flow\" \"Group\"");
        var clicks = new List<Click>();
        foreach (Click click in document.Descendants<Click>())
            clicks.Add(click);
        Assert.False(clicks[0].TryGetTarget(out _));
        Assert.True(clicks[1].TryGetTarget(out SyntaxNode target));
        Assert.Equal(SyntaxKind.FlowchartSubgraph, target.Kind);
        Assert.Equal("subGraph0", new FlowchartNode(target).Id.ToString());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceInteractions_RetainDeclarationsAndProjectVisibleMetadata(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        JsonElement expected = entry.GetProperty("expected");
        string source = entry.GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (expected.GetProperty("errors").GetInt32() > 0) {
            Assert.True(document.HasErrors);
            Assert.Null(OrNull.Arrange(document));
            return;
        }
        Assert.False(document.HasErrors);
        Assert.Equal(expected.GetProperty("warnings").EnumerateArray().Select(value => value.GetString()),
            document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Select(diagnostic => diagnostic.Code switch {
                DiagnosticCode.AgentflowConnectorReplaced => "AGENTFLOW_CONNECTOR_REPLACED",
                DiagnosticCode.CallbackIgnored => "CALLBACK_IGNORED",
                _ => diagnostic.Code.ToString(),
            }));
        var clicks = new List<Click>();
        foreach (Click click in document.Descendants<Click>())
            clicks.Add(click);
        var links = new List<(Click Click, string Target)>();
        var callbacks = new List<(Click Click, string Target)>();
        foreach (Click click in clicks) {
            foreach (SourceSpan target in click.Targets) {
                if (click.Action == ClickAction.Link)
                    links.Add((click, document.Text(target).ToString()));
                else
                    callbacks.Add((click, document.Text(target).ToString()));
            }
        }
        JsonElement[] referenceLinks = expected.GetProperty("links").EnumerateArray().ToArray();
        Assert.Equal(referenceLinks.Length, links.Count);
        for (int index = 0; index < links.Count; index++) {
            Assert.Equal(referenceLinks[index].GetProperty("id").GetString(), links[index].Target);
            Assert.Equal(referenceLinks[index].GetProperty("url").GetString(), links[index].Click.Value.ToString());
            Assert.Equal(referenceLinks[index].GetProperty("target").GetString(), links[index].Click.WindowSpan.IsEmpty ? null : document.Text(links[index].Click.WindowSpan).ToString());
        }
        JsonElement[] referenceCallbacks = expected.GetProperty("callbacks").EnumerateArray().ToArray();
        Assert.Equal(referenceCallbacks.Length, callbacks.Count);
        for (int index = 0; index < callbacks.Count; index++) {
            Assert.Equal(referenceCallbacks[index].GetProperty("id").GetString(), callbacks[index].Target);
            Assert.Equal(referenceCallbacks[index].GetProperty("name").GetString(), callbacks[index].Click.Value.ToString());
            Assert.Equal(referenceCallbacks[index].GetProperty("args").GetString(), callbacks[index].Click.Arguments.IsEmpty ? null : callbacks[index].Click.Arguments.ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        foreach (JsonElement reference in expected.GetProperty("parts").EnumerateArray()) {
            ScenePart part = Assert.Single(scene.Parts, part => part.Id == reference.GetProperty("id").GetString());
            Assert.Equal(reference.GetProperty("link").GetString(), part.Link?.Url);
            Assert.Equal(reference.GetProperty("target").GetString(), part.Link?.Target);
            Assert.Equal(reference.GetProperty("tooltip").GetString(), part.Tooltip);
            Assert.Equal(reference.GetProperty("callbacks").EnumerateArray().Select(callback => (callback.GetProperty("name").GetString(), callback.GetProperty("args").GetString())),
                part.Callbacks.Select(callback => ((string?)callback.Name, callback.Arguments)));
        }
    }
}
