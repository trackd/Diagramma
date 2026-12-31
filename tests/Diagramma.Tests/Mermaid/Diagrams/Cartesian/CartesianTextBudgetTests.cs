namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianTextBudgetTests {
    [Theory]
    [InlineData("title", false)]
    [InlineData("title", true)]
    [InlineData("xTitle", false)]
    [InlineData("xTitle", true)]
    [InlineData("yTitle", false)]
    [InlineData("yTitle", true)]
    [InlineData("category", false)]
    [InlineData("category", true)]
    [InlineData("series", false)]
    [InlineData("series", true)]
    public void LongDecodedLabels_UseHostBudgetAndBoundedPresentation(string role, bool modern) {
        using var context = new MermaidParserContext();
        string text = new('A', 600);
        string source = Source(role, text);
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxLabelLength = 600 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), options, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value.Contains('A')).ToArray();
        if (role == "series") {
            // Mermaid 13, in every theme, drops a legend too wide for the room beside the plot whole; the plot keeps its name.
            Assert.Empty(labels);
            Assert.Equal(text, scene.Chart!.Model.Series[0].Name);
            Assert.Empty(document.Diagnostics.ToArray());
            return;
        }
        Assert.True(labels.Length > 1);
        Assert.Equal(text, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.True(float.IsFinite(label.X) && float.IsFinite(label.Y));
            if (label.Rotation == 0) {
                Assert.InRange(label.Left, 0, 700);
                Assert.InRange(label.Left + label.Width, 0, 700);
            }
        });
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
        if (role == "title") {
            Assert.Equal(text, scene.Chart!.Model.Title);
            Assert.Equal(text, scene.AccessibleTitle);
        }
    }

    [Theory]
    [InlineData("title")]
    [InlineData("xTitle")]
    [InlineData("yTitle")]
    [InlineData("category")]
    [InlineData("series")]
    public void OverBudgetText_ReportsOneOriginalSpanAndAllowsLargerRetry(string role) {
        using var context = new MermaidParserContext();
        string text = new('A', 33);
        MermaidDocument document = context.ParseReused(Source(role, text));
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxLabelLength = 32 };
        Assert.Null(OrNull.Arrange(document, options));
        Assert.Null(OrNull.Arrange(document, options));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains(text, document.Text(error.Span).ToString());
        Assert.NotNull(MermaidDiagram.Arrange(document, options with { MaxLabelLength = 33 }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DecodedLengthRatherThanEntitySourceLength_ConsumesTheBudget() {
        using var context = new MermaidParserContext();
        string source = Source("title", string.Concat(Enumerable.Repeat("&#65;", 33)));
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 33 }));
        Assert.Equal(new string('A', 33), scene.Chart!.Model.Title);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DefaultPixelTextBudget_CanExceedTheCellLabelLimit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("title", new string('A', 600)));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.False(CartesianLayout.Arrange(context.ParseReused(document.SourceText), 160, null, out _));
    }

    [Fact]
    public void FrontMatterCaption_UsesTheDisplayedTextBudgetButAnExplicitBodyTitleOverridesIt() {
        using var context = new MermaidParserContext();
        string title = new('A', 33);
        string source = "---\ntitle: " + title + "\n---\nxychart\nline [1,2]";
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { MaxLabelLength = 32 };
        Assert.Null(OrNull.Arrange(document, options));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(title, document.Text(diagnostic.Span).ToString());
        PixelScene replacement = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source + "\ntitle Short"), options));
        Assert.Equal("Short", replacement.Chart!.Model.Title);
    }

    [Fact]
    public void NarrowTitleWrapping_KeepsCompleteGraphemeClustersAndAccessibleText() {
        using var context = new MermaidParserContext();
        string text = string.Concat(Enumerable.Repeat("e\u0301👩‍💻", 30));
        string source = Source("title", text).Replace("'width':700", "'width':300", StringComparison.Ordinal);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CartesianLayout.Arrange(context.ParseReused(source), options, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] labels = builder.Labels.Where(label => label.FontSize == 20).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(text, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.False(char.IsLowSurrogate(label.Value[0]));
            Assert.DoesNotContain(label.Value[0], new[] { '\u0301', '\u200d' });
            Assert.NotEqual('\u200d', label.Value[^1]);
            Assert.InRange(label.Left + label.Width, 0, 300);
        });
        Assert.Equal(text, scene.AccessibleTitle);
    }

    private static string Source(string role, string text) => "%%{init:{'xyChart':{'width':700,'height':1200}}}%%\nxychart\n"
        + (role == "title" ? "title \"" + text + "\"\n" : "")
        + "x-axis " + (role == "xTitle" ? '"' + text + "\" " : "") + "[" + (role == "category" ? text : "One") + "]\n"
        + "y-axis " + (role == "yTitle" ? '"' + text + "\" " : "") + "0 --> 10\n"
        + "line " + (role == "series" ? '"' + text + "\" " : "") + "[4]";
}
