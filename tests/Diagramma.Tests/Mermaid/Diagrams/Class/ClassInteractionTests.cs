using System.Numerics;
using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassInteractionTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Class", "interactions.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(row => row.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void InteractionIdentityAndPrecedence_MatchBothNativeModels(string id) {
        JsonElement row = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(row => row.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(row.GetProperty("source").GetString()!);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            foreach (JsonElement expected in row.GetProperty("classes").EnumerateArray()) {
                ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == expected.GetProperty("id").GetString());
                Assert.Equal(expected.GetProperty("link").GetString(), part.Link?.Url);
                Assert.Equal(expected.GetProperty("target").GetString(), part.Link?.Target);
                Assert.Equal(expected.GetProperty("tooltip").GetString(), part.Tooltip);
                Assert.Equal(expected.GetProperty("callback").GetBoolean(), part.Callbacks.Count > 0);
                Assert.Equal(row.GetProperty("callbacks").EnumerateArray().Where(callback => callback.GetProperty("id").GetString() == part.Id).Select(callback => callback.GetProperty("name").GetString()), part.Callbacks.Select(callback => callback.Name));
            }
            Assert.All(scene.Parts.Where(part => part.Kind != ScenePartKind.Node), part => {
                Assert.Null(part.Link);
                Assert.Null(part.Tooltip);
                Assert.Empty(part.Callbacks);
            });
        }
        // Without the interactions plugin Mermaid 13 warns CALLBACK_IGNORED once when its model keeps a callback.
        Assert.Equal(row.GetProperty("callbacks").GetArrayLength() > 0 ? [DiagnosticCode.CallbackIgnored] : [], document.Diagnostics.ToArray().Select(item => item.Code));
    }

    [Theory]
    [InlineData("<a href='https://mermaid.js.org/' target=\"_blank\"><code>note about mermaid</code></a>", "https://mermaid.js.org/", "_blank")]
    [InlineData("see <a href='/docs'>docs</a>", "/docs", null)]
    [InlineData("<abbr title='x'>plain</abbr>", null, null)]
    public void NoteAnchors_AreLinksAsInMermaid(string text, string? url, string? target) {
        string source = "classDiagram\nclass test { }\nnote for test \"" + text + "\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(url, note.Link?.Url);
        Assert.Equal(target, note.Link?.Target);
        if (note.Link?.SourceSpan is { } span)
            Assert.Equal(url, source[span.Start..span.End]);
        Assert.Null(Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Link);
    }

    [Fact]
    public void RetainedActionsAndTooltipHits_PreserveSourceSpansAfterParserReuse() {
        const string link = "link A \"/orders\" \"Open orders\"";
        const string callback = "click A call inspect(42, \"detail\") \"Inspect orders\"";
        string source = "classDiagram\nnamespace N { class A }\n" + link + "\n" + callback;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        int index = scene.Parts.ToList().FindIndex(part => part.Id == "A");
        ScenePart part = scene.Parts[index];
        Assert.Equal(link, source[part.Link!.SourceSpan!.Value.Start..part.Link.SourceSpan.Value.End]);
        SceneCallback action = Assert.Single(part.Callbacks);
        Assert.Equal(callback, source[action.SourceSpan!.Value.Start..action.SourceSpan.Value.End]);
        Assert.Equal("42, \"detail\"", action.Arguments);
        Assert.Equal("Inspect orders", source[part.TooltipSourceSpan!.Value.Start..part.TooltipSourceSpan.Value.End]);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        Assert.Equal("Inspect orders", scene.DescribeAt((bounds.Min + bounds.Max) / 2));
        IList<SceneCallback> actions = Assert.IsAssignableFrom<IList<SceneCallback>>(part.Callbacks);
        Assert.True(actions.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => actions.Add(new("other")));
        context.ParseReused("classDiagram\nclass Other");
        Assert.Equal("/orders", part.Link.Url);
        Assert.Equal("inspect", action.Name);
        Assert.Equal("Inspect orders", part.Tooltip);
    }

    [Theory]
    [InlineData("_blank")]
    [InlineData("_self")]
    [InlineData("_parent")]
    [InlineData("_top")]
    public void ExplicitLinkTargets_ReachSvgWithoutChangingClassText(string target) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"classDiagram\nclass A\nclick A href \"/orders?a=1&b=2\" \"Orders <detail>\" {target}"));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions());
        Assert.Contains("href=\"/orders?a=1&amp;b=2\"", svg);
        Assert.Contains("target=\"" + target + "\"", svg);
        Assert.Contains("<title>Orders &lt;detail&gt;</title>", svg);
        Assert.Equal("A", Assert.Single(scene.Parts).Text);
        Assert.Equal(target == "_blank", svg.Contains("noopener noreferrer", StringComparison.Ordinal));
    }

    [Fact]
    public void CallbacksRemainInertAndSvgPolicyFiltersLinks_WhileCpuPaintStaysReadable() {
        const string body = "classDiagram\nclass A { +run() }";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "\nlink A \"javascript:launch()\" \"Details\"\ncallback A \"launch\""));
        Assert.Equal("javascript:launch()", actual.Parts[0].Link!.Url);
        var options = new RasterOptions { Labels = RasterLabels.Bake };
        var disabled = new SvgOptions { Links = LinkPolicy.None };
        Assert.Equal(SvgEncoder.EncodeToString(baseline, options, disabled), SvgEncoder.EncodeToString(actual, options, disabled));
        string svg = SvgEncoder.EncodeToString(actual, options, new SvgOptions());
        Assert.DoesNotContain("javascript:", svg);
        Assert.DoesNotContain("onclick", svg);
        Assert.Contains("<title>Details</title>", svg);
        var before = new RgbaRaster();
        var after = new RgbaRaster();
        baseline.Rasterize(before, options);
        actual.Rasterize(after, options);
        Assert.Equal(before.Pixels.ToArray(), after.Pixels.ToArray());
    }

    [Theory]
    [InlineData("class A")]
    [InlineData("link A \"/a\"\nclass A")]
    [InlineData("class A\nlink Missing \"/a\"")]
    public void ReusedInteractionParsingAndNoOpAttachment_DoNotAllocate(string body) {
        const string source = "classDiagram\nclass `A B`\nlink `A B` \"/a\" \"Details\"\ncallback `A B` \"inspect\"";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions())!;
        var builder = new PixelSceneBuilder();
        Assert.Equal(0, Allocations.Measure(() => ClassInteractions.Attach(document, graph, builder)));
    }

    [Theory]
    [InlineData("/orders", true, true)]
    [InlineData("https://example.test/orders", false, true)]
    [InlineData("https://example.test/orders", true, false)]
    [InlineData("javascript:launch()", false, false)]
    public void SvgLinkPolicy_PreservesMetadataAndFiltersUnusableAnchors(string url, bool relativeOnly, bool anchor) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"classDiagram\nclass A\nlink A \"{url}\""));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions { Links = relativeOnly ? LinkPolicy.RelativeOnly : LinkPolicy.Default });
        Assert.Equal(url, Assert.Single(scene.Parts).Link!.Url);
        Assert.Equal(anchor, svg.Contains("<a data-id", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("link `A B \"/a\"")]
    [InlineData("link A")]
    [InlineData("callback A")]
    public void MalformedInteractionTargets_RetainPreciseErrorsAndRecover(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A\n" + statement + "\nclass B");
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidClick, error.Code);
        Assert.Equal(statement, document.Text(error.Span).ToString());
        Assert.Null(OrNull.Arrange(document));
        bool recovered = false;
        foreach (ClassNode node in document.Descendants<ClassNode>())
            recovered |= node.Id.SequenceEqual("B");
        Assert.True(recovered);
    }

    [Theory]
    [InlineData("link")]
    [InlineData("callback")]
    public void EmptyActionValues_PreserveAuthoredFieldsInsteadOfNativeEmptyTokenShift(string action) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"classDiagram\nclass A\n{action} A \"\" \"Details\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart part = Assert.Single(scene.Parts);
        Assert.Equal("Details", part.Tooltip);
        if (action == "link")
            Assert.Equal("", part.Link!.Url);
        else
            Assert.Equal("", Assert.Single(part.Callbacks).Name);
        Assert.Equal(action == "callback" ? [DiagnosticCode.CallbackIgnored] : [], document.Diagnostics.ToArray().Select(item => item.Code));
    }
}
