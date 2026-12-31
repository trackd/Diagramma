using System.Globalization;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonConfigurationTests {
    [Theory]
    [InlineData("---\nconfig:\n  json:\n    maxValueWidth: 80\n    collapseDepth: 1\n---\n")]
    [InlineData("---\nconfig: {json: {maxValueWidth: 80, collapseDepth: 1}}\n---\n")]
    [InlineData("%%{init: {\"json\":{\"maxValueWidth\":80,\"collapseDepth\":1}}}%%\n")]
    [InlineData("%%{initialize: {\"json\":{\"maxValueWidth\":\"80\",\"collapseDepth\":\"1\"}}}%%\n")]
    [InlineData("%%{init: {\"\\u006ason\":{\"max\\u0056alueWidth\":80,\"collapseDepth\":1}}}%%\n")]
    public void ConfigurationForms_ResolveTypedJsonSettings(string prefix) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(prefix + "json\n{\"a\":{\"b\":{\"c\":1}}}");
        ThemeReader.JsonSettings settings = ThemeReader.JsonGeometry(document);
        Assert.Equal(80, settings.MaxValueWidth);
        Assert.Equal(1, settings.CollapseDepth);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void DepthLimit_CountsVisibleTableLevelsAndKeepsTheBoundary(int depth, int edges) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", depth.ToString(CultureInfo.InvariantCulture)) + "json\n{\"a\":{\"b\":{\"c\":1}}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(edges, scene.Parts.Count(p => p.Kind == ScenePartKind.Edge));
        Assert.Equal(depth == 2, scene.Parts.Any(p => p.Text == "c: 1"));
        if (depth < 2)
            Assert.Contains(scene.Parts, p => p.Text == (depth == 0 ? "a: {1 key} …" : "b: {1 key} …"));
    }

    [Theory]
    [InlineData("$", 2)]
    [InlineData("a", 2)]
    [InlineData("a.b", 0)]
    public void Expansion_OpensItsSubtreeButCannotOpenAHiddenAncestor(string path, int edges) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", "0") + "json\n{\"a\":{\"b\":{\"c\":1}}}\n" + path + "@{ view: expanded }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(edges, scene.Parts.Count(p => p.Kind == ScenePartKind.Edge));
        Assert.Equal(edges == 2, scene.Parts.Any(p => p.Text == "c: 1"));
    }

    [Fact]
    public void ExplicitDescendantCollapse_WinsInsideAnExpandedSubtree() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", "0") + "json\n{\"a\":{\"b\":{\"c\":1}}}\na@{ view: expanded }\na.b@{ view: collapsed }");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Single(scene.Parts.Where(p => p.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, p => p.Text == "b: {1 key} …");
        Assert.DoesNotContain(scene.Parts, p => p.Text == "c: 1");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void FoldedContent_DoesNotConsumeVisibleGraphBudgets() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", "0") + "json\n{\"a\":{\"nested\":{\"long\":\"A long hidden string below the folded branch\"}}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { MaxNodes = 2, MaxEdges = 0, MaxDepth = 0, MaxLabelLength = 20 }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle));
        Assert.Contains(builder.Labels, l => l.Value == "{1 key}");
        Assert.Equal(3, builder.Commands.Count(c => c.Kind == PixelCommandKind.FillEllipse && c.B.X == 2));
        Assert.DoesNotContain(builder.Labels, l => l.Value.Contains("hidden", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("256")]
    [InlineData("257")]
    [InlineData("2147483647")]
    [InlineData("1e99")]
    public void DepthBeyondTheSyntaxLimit_RemainsFullyOpenWithoutOverflow(string depth) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", depth) + "json\n{\"a\":{\"b\":1}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(scene.Parts.Where(p => p.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, p => p.Text == "b: 1");
    }

    [Theory]
    [InlineData(0, "", 0, false)]
    [InlineData(1, "", 2, true)]
    [InlineData(0, "items[0]@{ view: expanded }", 1, true)]
    [InlineData(0, "items[0]@{ view: collapsed }", 0, false)]
    [InlineData(1, "items[0]@{ view: collapsed }", 2, false)]
    [InlineData(0, "items@{ view: expanded }", 2, true)]
    public void FanOutDepth_UsesVisibleLevelsAndOnlyKeepsEligibleItemStubs(int depth, string statement, int edges, bool firstContents) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", depth.ToString(CultureInfo.InvariantCulture)) + "json\n{\"items\":[{\"first\":1},{\"second\":2}]}\n" + statement);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(edges, scene.Parts.Count(p => p.Kind == ScenePartKind.Edge));
        Assert.Equal(firstContents, scene.Parts.Any(p => p.Text == "first: 1"));
        if (edges == 0)
            Assert.Contains(scene.Parts, p => p.Text == "items: [2 items] …");
    }

    [Fact]
    public void AutomaticallyFoldedCollections_UseTheirAuthoredSummaryBandStyle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config("collapseDepth", "0") + "json\n{\"a\":{\"b\":1}}\nstyle a fill:#abcdef");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillPolygon && c.Ink.Rgb == 0xabcdef);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>Mermaid 13 wraps values, never a key; one a host's width breaks starts each line at the box's left.</summary>
    [Theory]
    [InlineData(null, 1)]
    [InlineData(200f, 3)]
    public void LongKey_StaysWholeUnlessTheHostWraps(float? hostWidth, int lines) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"A key long enough that it has to wrap somewhere, or run past the box it was written for\": 1}");
        PixelLayoutOptions options = hostWidth is { } width ? new() { WrapWidth = width } : new();
        Assert.True(JsonLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] drawn = builder.Labels.Where(l => l.Value != "1").ToArray();
        Assert.Equal(lines, drawn.Length);
        Assert.All(drawn, line => Assert.Equal((GeometryAnchor.Start, drawn[0].X), (line.Anchor, line.X)));
    }

    [Theory]
    [InlineData(64, 1000, 64)]
    [InlineData(300, 40, 40)]
    public void ValueWidth_WrapsValuesWithinTheSourceAndHostLimits(int sourceWidth, int hostWidth, int maximum) {
        using var context = new MermaidParserContext();
        string value = new('W', 80);
        MermaidDocument document = context.ParseReused(Config("maxValueWidth", sourceWidth.ToString(CultureInfo.InvariantCulture)) + "json\n{\"LongTableHeader\":{\"KeyThatStaysWhole\":\"" + value + "\"}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = hostWidth }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] lines = builder.Labels.Where(l => l.Value.Length > 0 && l.Value.All(c => c == 'W')).ToArray();
        Assert.True(lines.Length > 1);
        Assert.All(lines, line => Assert.InRange(line.Width, 0, maximum + 0.01f));
        Assert.Equal(value, string.Concat(lines.Select(l => l.Value)));
        // Wrapped lines start at the value column (render.ts text-anchor="start").
        Assert.All(lines, line => Assert.Equal(GeometryAnchor.Start, line.Anchor));
        Assert.Single(lines.Select(line => line.X).Distinct());
        if (hostWidth == 1000) {
            Assert.True(Assert.Single(builder.Labels.Where(l => l.Value == "KeyThatStaysWhole")).Width > maximum);
            GeometryLabel[] headers = builder.Labels.Where(l => l.Value == "LongTableHeader").ToArray();
            Assert.Equal(2, headers.Length);
            Assert.All(headers, l => Assert.True(l.Width > maximum));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MissingValueWidth_UsesTheNativeDefaultOf300Pixels() {
        using var context = new MermaidParserContext();
        string value = new('W', 80);
        MermaidDocument document = context.ParseReused("json\n\"" + value + "\"");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 1000 }, null, out PixelSceneBuilder? builder, out _));
        Assert.True(builder.Labels.Count > 1);
        Assert.All(builder.Labels, l => Assert.InRange(l.Width, 0, 300.01f));
        Assert.Equal(value, string.Concat(builder.Labels.Select(l => l.Value)));
    }

    [Fact]
    public void ThemeVariableNames_AreReadWithoutAllocating() {
        bool read = true;
        Assert.Equal(0, Allocations.Measure(() => read &= JsonAppearance.IsOption("jsonBorder11") && JsonAppearance.IsOption("jsonHeaderBkg0")));
        Assert.True(read);
        Assert.False(JsonAppearance.IsOption("jsonBorder1x"));
        Assert.False(JsonAppearance.IsOption("jsonBorder12"));
    }

    [Fact]
    public void DirectivePrecedence_NullOmissionAndReparseKeepTheCacheCorrect() {
        using var context = new MermaidParserContext();
        const string prefix = "---\nconfig: {json: {maxValueWidth: 80, collapseDepth: 0}}\n---\n";
        MermaidDocument document = context.ParseReused(prefix + Config("maxValueWidth", "120") + Config("maxValueWidth", "null") + "json\n{}");
        Assert.Equal(new ThemeReader.JsonSettings(120, 0), ThemeReader.JsonGeometry(document));
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++)
                _ = ThemeReader.JsonGeometry(document);
        }));
        MermaidDocument next = context.ParseReused("json\n{}");
        Assert.Equal(default, ThemeReader.JsonGeometry(next));
        Assert.Empty(next.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("maxValueWidth", "0")]
    [InlineData("maxValueWidth", "-1")]
    [InlineData("maxValueWidth", "{}")]
    [InlineData("maxValueWidth", "1000001")]
    [InlineData("collapseDepth", "\"x\"")]
    [InlineData("collapseDepth", "{}")]
    public void InvalidSettings_WarnOnceAndUseTheFallback(string key, string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Config(key, value) + "json\n{\"a\":{\"b\":1}}");
        Assert.Equal(default, ThemeReader.JsonGeometry(document));
        Assert.Equal(default, ThemeReader.JsonGeometry(document));
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.InRange(warning.Span.Start, 0, document.SourceText.Length);
        Assert.InRange(warning.Span.End, warning.Span.Start + 1, document.SourceText.Length);
    }

    private static string Config(string key, string value) => "%%{init: {\"json\":{\"" + key + "\":" + value + "}}}%%\n";
}
