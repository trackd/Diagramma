using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Layout;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Diagramma.Markdig.Tests;

public sealed partial class MarkdownTests {
    private const string Flow = "```mermaid\nflowchart LR\nA -->|yes| B\n```\n";

    private static MarkdownPipeline Pipeline(DiagrammaMarkdownOptions? options = null) => new MarkdownPipelineBuilder().UseDiagramma(options).Build();

    private static string Html(string markdown, DiagrammaMarkdownOptions? options = null) => Markdown.ToHtml(markdown, Pipeline(options));

    [GeneratedRegex(" id=\"([^\"]*)\"")]
    private static partial Regex Id();

    [GeneratedRegex(@"url\(#([^)]*)\)")]
    private static partial Regex Reference();

    private static string[] Ids(string html) => [.. Id().Matches(html).Select(static match => match.Groups[1].Value)];

    [Fact]
    public void ADiagram_IsDrawnInItsPlace() {
        string html = Html("Before\n\n" + Flow + "\nAfter");
        Assert.StartsWith("<p>Before</p>\n<div class=\"diagramma\">\n<svg ", html);
        Assert.EndsWith("</svg>\n</div>\n<p>After</p>\n", html);
        Assert.Contains(">yes</text>", html);
        XDocument.Parse("<x>" + html + "</x>");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APage_NeverHoldsTheSource(bool asked) {
        var options = new DiagrammaMarkdownOptions { DarkTheme = DiagramTheme.Mermaid13Dark, Layout = asked ? new() { IncludeSource = true } : null };
        string html = Html("```mermaid\nflowchart LR\n%% a secret\nA -->|yes| B\n```\n", options);
        Assert.Contains("<svg ", html);
        Assert.DoesNotContain("secret", html);
        Assert.DoesNotContain("flowchart LR", html);
        Assert.DoesNotContain("<metadata>", html);
    }

    [Theory]
    [InlineData("```mermaid")]
    [InlineData("```Mermaid")]
    [InlineData("~~~~ mermaid title=\"x\"")]
    [InlineData("```{.mermaid}")]
    [InlineData("```{ .mermaid }")]
    [InlineData("```{mermaid}")]
    [InlineData("```mermaid {#one .two}")]
    public void EveryWayToAskForADiagram_IsOne(string fence) {
        string markdown = fence + "\npie\n\"a\" : 1\n" + fence[..(fence[0] == '~' ? 4 : 3)];
        Assert.Contains("<svg ", Html(markdown));
        Assert.Contains("<svg ", Markdown.ToHtml(markdown, new MarkdownPipelineBuilder().UseAdvancedExtensions().UseDiagramma().Build()));
        Assert.Contains("<svg ", Markdown.ToHtml(markdown, new MarkdownPipelineBuilder().UseDiagramma().UseAdvancedExtensions().Build()));
    }

    [Theory]
    [InlineData("```cs\nvar a = \"<b>\";\n```")]
    [InlineData("```\nmermaid\n```")]
    [InlineData("```mermaid-js\npie\n```")]
    [InlineData("```mermaids\npie\n```")]
    [InlineData("    mermaid\n    pie")]
    [InlineData("$$\nx^2\n$$")]
    [InlineData("```{.cs}\nx\n```")]
    public void OtherCode_StaysAsItWas(string markdown) {
        Assert.Equal(Markdown.ToHtml(markdown), Html(markdown));
        Assert.Equal(Markdown.ToHtml(markdown, new MarkdownPipelineBuilder().UseAdvancedExtensions().Build()),
            Markdown.ToHtml(markdown, new MarkdownPipelineBuilder().UseAdvancedExtensions().UseDiagramma().Build()));
    }

    private sealed class Loud : CodeBlockRenderer {
        protected override void Write(HtmlRenderer renderer, CodeBlock obj) => renderer.WriteLine("LOUD");
    }

    private sealed class LoudExtension : IMarkdownExtension {
        public void Setup(MarkdownPipelineBuilder pipeline) {
        }

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer) => renderer.ObjectRenderers.ReplaceOrAdd<CodeBlockRenderer>(new Loud());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHighlighter_KeepsTheOtherCode_BeforeOrAfter(bool isFirst) {
        var builder = new MarkdownPipelineBuilder();
        if (isFirst)
            builder.Extensions.Add(new LoudExtension());
        builder.UseDiagramma();
        if (!isFirst)
            builder.Extensions.Add(new LoudExtension());
        string html = Markdown.ToHtml("```cs\nx\n```\n\n" + Flow, builder.Build());
        Assert.StartsWith("LOUD\n<div class=\"diagramma\">\n<svg ", html);
    }

    [Fact]
    public void InAListAndAQuote_TheMarksAreNotPartOfTheDiagram() {
        string html = Html("- a\n\n  > ```mermaid\n  > flowchart LR\n  > A -->|yes| B\n  > ```\n");
        Assert.Contains("<svg ", html);
        Assert.Contains("</div>\n</blockquote>\n</li>", html);
    }

    [Fact]
    public void AMistake_ShowsItsMessageAndItsText_AndTheRestIsWritten() {
        string html = Html("```mermaid\nflowchart LR\nA[\"<script>x</script>\"] -->\n```\n\n" + Flow);
        Assert.StartsWith("<div class=\"diagramma-error\">\n<p>Line 2: ", html);
        Assert.Contains("<pre><code class=\"language-mermaid\">flowchart LR\nA[&quot;&lt;script&gt;x&lt;/script&gt;&quot;] --&gt;\n</code></pre>\n</div>\n<div class=\"diagramma\">\n<svg ", html);
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public void TheAttributesOfTheBlock_StandOnItsElement() {
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseGenericAttributes().UseDiagramma(new() { CssClass = "wide" }).Build();
        Assert.StartsWith("<div class=\"diagramma wide big\" id=\"my\" data-x=\"1\">\n<svg ", Markdown.ToHtml(Flow.Replace("mermaid\n", "mermaid {#my .big data-x=1}\n", StringComparison.Ordinal), pipeline));
        Assert.StartsWith("<div class=\"diagramma-error big\" id=\"my\">", Markdown.ToHtml("```mermaid {#my .big}\nx\n```", pipeline));
        Assert.StartsWith("<div class=\"diagramma a&quot;b\">", Html(Flow, new() { CssClass = "a\"b" }));
    }

    [Fact]
    public void Ids_AreEachDrawingsOwn_AndTheSameEveryTime() {
        string gradient = "```mermaid\n---\nconfig:\n  theme: neo\n---\nflowchart LR\nA --> B\n```\n\n";
        string two = gradient + gradient;
        MarkdownPipeline pipeline = Pipeline();
        string html = Markdown.ToHtml(two, pipeline);
        string[] ids = Ids(html);
        Assert.True(ids.Length >= 2);
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.Matches("^d[0-9a-f]{8}-1$", ids[0]);
        // Every reference leads to an id that is there.
        Assert.All(Reference().Matches(html).Select(static match => match.Groups[1].Value), id => Assert.Contains(id, ids));
        // Another run of the pipeline, a parsed text written twice, and more prose around it.
        Assert.Equal(html, Markdown.ToHtml(two, pipeline));
        Assert.Equal(html, Html(two));
        MarkdownDocument parsed = Markdown.Parse(two, pipeline);
        Assert.Equal(html, parsed.ToHtml(pipeline));
        Assert.Equal(html, parsed.ToHtml(pipeline));
        Assert.Equal(ids, Ids(Markdown.ToHtml("Hello\n\n" + two, pipeline)));
        // Another text on the same page.
        Assert.Empty(ids.Intersect(Ids(Markdown.ToHtml(two + Flow, pipeline))));
    }

    [Fact]
    public void Ids_DifferWithTheOptions_ButNotWithTheCulture() {
        string[] ids = [
            Ids(Html(Flow))[0],
            Ids(Html(Flow, new() { Theme = DiagramTheme.Forest }))[0],
            Ids(Html(Flow, new() { Theme = DiagramTheme.Forest with { Background = 0x123456 } }))[0],
            Ids(Html(Flow, new() { Theme = DiagramTheme.Forest with { Pie = [1, 2] } }))[0],
            Ids(Html(Flow, new() { Layout = new() { WrapWidth = 99.5f } }))[0],
            Ids(Html(Flow, new() { Security = SecurityProfile.Stricter }))[0],
        ];
        Assert.Equal(ids.Length, ids.Distinct().Count());
        CultureInfo culture = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = new("de-DE");
            Assert.Equal(ids[4], Ids(Html(Flow, new() { Layout = new() { WrapWidth = 99.5f } }))[0]);
        }
        finally {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ADarkTheme_DrawsBoth_AndHidesTheDarkOne() {
        string html = Html(Flow, new() { DarkTheme = DiagramTheme.Mermaid13Dark });
        Assert.StartsWith("<div class=\"diagramma\">\n<div class=\"diagramma-light\">\n<svg ", html);
        int dark = html.IndexOf("</svg>\n</div>\n<div class=\"diagramma-dark\" hidden>\n<svg ", StringComparison.Ordinal);
        Assert.True(dark > 0);
        Assert.Contains("#ffffff", html[..dark]);
        Assert.Contains("#13141f", html[dark..]);
        Assert.EndsWith("</svg>\n</div>\n</div>\n", html);
        string[] ids = Ids(html);
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.StartsWith("<div class=\"diagramma-error\">", Html("```mermaid\nx\n```", new() { DarkTheme = DiagramTheme.Mermaid13Dark }));
    }

    [Fact]
    public void ATheme_WinsOverTheOneInTheDiagram() {
        const string dark = "```mermaid\n---\nconfig:\n  theme: dark\n---\nflowchart LR\nA --> B\n```";
        Assert.Contains("fill=\"#13141f\"", Html(dark));
        Assert.DoesNotContain("fill=\"#13141f\"", Html(dark, new() { Theme = DiagramTheme.Mermaid13 }));
    }

    [Fact]
    public void WithoutHtml_ADiagramIsItsText() {
        Assert.Equal(Markdown.ToPlainText(Flow), Markdown.ToPlainText(Flow, Pipeline()));
        Assert.DoesNotContain("<", Markdown.ToPlainText(Flow, Pipeline()));
    }

    [Fact]
    public void TheOptionsOfASecondCall_ReplaceTheFirst() {
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(new() { CssClass = "one" }).UseDiagramma(new() { CssClass = "two" }).Build();
        Assert.StartsWith("<div class=\"diagramma two\">", Markdown.ToHtml(Flow, pipeline));
        Assert.Single(pipeline.Extensions);
    }

    [Fact]
    public void WrongOptions_AreRefusedAtOnce() {
        var builder = new MarkdownPipelineBuilder();
        Assert.Throws<ArgumentException>(() => builder.UseDiagramma(new() { Layout = new() { Security = SecurityProfile.Stricter } }));
        Assert.Throws<ArgumentException>(() => builder.UseDiagramma(new() { Security = null! }));
        Assert.Throws<ArgumentNullException>(() => DiagrammaMarkdigExtensions.UseDiagramma(null!));
    }

    [Theory]
    [InlineData("", " style=\"max-width:100%;height:auto\"")]
    [InlineData("%%{init: {\"flowchart\": {\"useMaxWidth\": true}}}%%\n", "width:100%;height:auto\"")]
    [InlineData("%%{init: {\"flowchart\": {\"useMaxWidth\": false}}}%%\n", null)]
    public void AWideDiagram_ShrinksWithItsPlaceUnlessItSaysOtherwise(string config, string? style) {
        string html = Html(Flow.Replace("mermaid\n", "mermaid\n" + config, StringComparison.Ordinal));
        int start = html.IndexOf("<svg ", StringComparison.Ordinal);
        string root = html[start..html.IndexOf('>', start)];
        if (style is null)
            Assert.DoesNotContain("style=", root);
        else
            Assert.Contains(style, root);
        Assert.True(root.Split("style=").Length <= 2);
    }
}
