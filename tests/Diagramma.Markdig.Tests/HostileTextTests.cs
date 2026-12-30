using System.Diagnostics;
using System.Text;
using Diagramma.Layout;
using Markdig;

namespace Diagramma.Markdig.Tests;

/// <summary>Texts from strangers: nothing throws, nothing gets out of its element, and the time stays in proportion.</summary>
public sealed class HostileTextTests {
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();

    private static string Block(string source) => "```mermaid\n" + source + "\n```\n\n";

    [Theory]
    [InlineData("")]
    [InlineData("\0\u0001\uFFFF")]
    [InlineData("\uD800 lone")]
    [InlineData("flowchart LR\nA[</svg></div><script>alert(1)</script>]")]
    [InlineData("flowchart LR\nA[\"</text></svg><img src=x onerror=alert(1)>\"] --> B")]
    [InlineData("flowchart LR\nA --> B\nclick A href \"javascript:alert(1)\"")]
    [InlineData("flowchart LR\nA --> B\nclick A call alert(1)")]
    [InlineData("%%{init: {\"themeCSS\": \"</style><script>alert(1)</script>\", \"securityLevel\": \"loose\"}}%%\nflowchart LR\nA --> B")]
    [InlineData("---\ntitle: </svg><script>alert(1)</script>\n---\nflowchart LR\nA --> B")]
    [InlineData("</code></pre><script>alert(1)</script>")]
    public void NothingGetsOut(string source) {
        string html = Markdown.ToHtml(Block(source), Pipeline);
        Assert.StartsWith("<div class=\"diagramma", html);
        Assert.EndsWith("</div>\n", html);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("=\"javascript:", html, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(html.Split("<div").Length, html.Split("</div>").Length);
        Assert.Equal(html.Split("<svg").Length, html.Split("</svg>").Length);
    }

    [Fact]
    public void TooLongADiagram_IsShownAsText() {
        string html = Markdown.ToHtml(Block("flowchart LR\nA[" + new string('x', 60_000) + "]") + "End", Pipeline);
        Assert.StartsWith("<div class=\"diagramma-error\">\n<p>A source has at most 50,000 characters", html);
        Assert.EndsWith("<p>End</p>\n", html);
    }

    [Fact]
    public void TooLargeADrawing_IsShownAsText() {
        MarkdownPipeline small = new MarkdownPipelineBuilder().UseDiagramma(new() { Security = SecurityProfile.Strict with { MaxOutputLength = 200 } }).Build();
        Assert.StartsWith("<div class=\"diagramma-error\">\n<p>The SVG is longer than the security profile allows.</p>\n<pre>", Markdown.ToHtml(Block("flowchart LR\nA --> B"), small));
    }

    [Fact]
    public void ADiagramWithoutEnd_GoesToTheEndOfTheText() =>
        Assert.StartsWith("<div class=\"diagramma\">\n<svg ", Markdown.ToHtml("```mermaid\nflowchart LR\nA --> B", Pipeline));

    private sealed class Broken : IDiagramIconResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, Mermaid.Syntax.SourceSpan span, out DiagramIcon icon) => throw new FormatException("secret path");
    }

    [Fact]
    public void AResolverThatThrows_CostsItsDiagramAlone_AndTellsNoSecret() {
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(new() { Layout = new() { IconResolver = new Broken() } }).Build();
        string html = Markdown.ToHtml(Block("architecture-beta\nservice a(cloud)[A]\nservice b(my:icon)[B]\na:R -- L:b") + Block("pie\n\"a\" : 1"), pipeline);
        Assert.DoesNotContain("secret", html);
        Assert.StartsWith("<div class=\"diagramma-error\">\n<p>This diagram can't be drawn (FormatException).</p>", html);
        Assert.Contains("<svg ", html);
    }

    [Fact]
    public void TheDiagramsOfOneText_ShareATime_WhichStartsAgainWithTheNext() {
        // One tick for a layout: ten for the text, which the first one takes.
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(new() { Security = SecurityProfile.Strict with { Deadline = TimeSpan.FromTicks(1) } }).Build();
        for (int i = 0; i < 2; i++) {
            string[] blocks = Markdown.ToHtml(Block("pie\n\"a\" : 1") + Block("pie\n\"a\" : 2") + Block("pie\n\"a\" : 3"), pipeline).Split("<div class=\"diagramma")[1..];
            Assert.Equal(3, blocks.Length);
            Assert.DoesNotContain("took all the time", blocks[0]);
            Assert.All(blocks[1..], static block => Assert.Contains("took all the time that a text may take", block));
        }
    }

    [Fact]
    public void ManyDiagrams_TakeTimeInProportion() {
        // Warm, so that the first measure is not of the compiler.
        Measure(200);
        double small = Enumerable.Range(0, 3).Min(static _ => Measure(500)), large = Enumerable.Range(0, 3).Min(static _ => Measure(4_000));
        Assert.True(large < small * 8 * 4, $"500 diagrams took {small:N1} ms, 4,000 took {large:N1} ms");

        static double Measure(int count) {
            var text = new StringBuilder();
            for (int i = 0; i < count; i++)
                text.Append(Block("x" + i));
            string markdown = text.ToString();
            long start = Stopwatch.GetTimestamp();
            string html = Markdown.ToHtml(markdown, Pipeline);
            double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(count + 1, html.Split("diagramma-error").Length);
            return time;
        }
    }

    [Fact]
    public async Task OnePipeline_ServesManyThreads() {
        string[] texts = [.. Enumerable.Range(0, 8).Select(static i => Block($"flowchart LR\nA{i} --> B") + Block($"pie\n\"a\" : {i + 1}"))];
        string[] expected = [.. texts.Select(static text => Markdown.ToHtml(text, Pipeline))];
        await Parallel.ForAsync(0, 400, (i, _) => {
            Assert.Equal(expected[i % 8], Markdown.ToHtml(texts[i % 8], Pipeline));
            return ValueTask.CompletedTask;
        });
    }

    private static readonly string Drawn = Block("flowchart LR\nA --> B\nB --> C\nC --> D");

    [Fact]
    public void TheRendererAddsLittle_ToWhatTheDrawingTakes() {
        // The page as a string is what the caller asked for. What stands between it and the drawing is measured here.
        Markdown.ToHtml(Drawn, Pipeline);
        long before = GC.GetAllocatedBytesForCurrentThread();
        string html = Markdown.ToHtml(Drawn, Pipeline);
        long all = GC.GetAllocatedBytesForCurrentThread() - before;
        string source = Drawn[11..^6];
        var layout = new PixelLayoutOptions { Security = SecurityProfile.Strict, IncludeSource = false };
        Mermaid.MermaidDiagram.ToSvg(source, layout: layout);
        before = GC.GetAllocatedBytesForCurrentThread();
        string svg = Mermaid.MermaidDiagram.ToSvg(source, layout: layout);
        long drawing = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(html.Length > svg.Length);
        Assert.True(all < drawing + 16_000, $"The page took {all:N0} bytes, the drawing alone {drawing:N0}");
    }
}
