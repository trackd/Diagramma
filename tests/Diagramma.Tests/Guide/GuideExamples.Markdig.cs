using Diagramma.Layout;
using Diagramma.Markdig;
using Markdig;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Diagramma.Tests.Guide;

/// <summary>The examples of docs/guide/markdown.md. Diagramma.Markdig.Tests compiles and runs them, for they need Markdig and ASP.NET Core.</summary>
public sealed class MarkdigExamples {
    [Fact]
    public void MarkdownToHtml() {
        // example: MarkdownToHtml
        string markdown = """
            # Orders

            ```mermaid
            flowchart LR
            Cart --> Order --> Invoice
            ```
            """;

        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();
        string html = Markdown.ToHtml(markdown, pipeline);
        // end
        GuidePageTests.Matches("markdown.md", nameof(MarkdownToHtml), "");
        Assert.StartsWith("<h1>Orders</h1>\n<div class=\"diagramma\">\n<svg ", html);
        Assert.EndsWith("</svg>\n</div>\n", html);
    }

    [Fact]
    public async Task MarkdownWebSite() {
        string[] args = [];
        // example: MarkdownWebSite
        WebApplication app = WebApplication.CreateBuilder(args).Build();
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().UseDiagramma().Build();

        app.MapGet("/", async () => {
            string markdown = await File.ReadAllTextAsync("index.md");
            return Results.Content(Markdown.ToHtml(markdown, pipeline), "text/html; charset=utf-8");
        });
        // end
        GuidePageTests.Matches("markdown.md", nameof(MarkdownWebSite), "");
        await using (app) {
            Endpoint page = Assert.Single(((IEndpointRouteBuilder)app).DataSources.SelectMany(static source => source.Endpoints));
            using var body = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = app.Services, Response = { Body = body } };
            await page.RequestDelegate!(context);
            Assert.Contains("<svg ", System.Text.Encoding.UTF8.GetString(body.ToArray()));
        }
    }

    // What the web site's example reads.
    private static class File {
        internal static Task<string> ReadAllTextAsync(string path) => Task.FromResult(path == "index.md" ? "```mermaid\npie\n\"a\" : 1\n```" : "");
    }

    [Fact]
    public void MarkdownOptions() {
        // example: MarkdownOptions
        var options = new DiagrammaMarkdownOptions {
            Theme = DiagramTheme.Mermaid13,
            DarkTheme = DiagramTheme.Mermaid13Dark,
            Layout = new PixelLayoutOptions { WrapWidth = 160 },
            CssClass = "wide",
        };
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(options).Build();
        // end
        GuidePageTests.Matches("markdown.md", nameof(MarkdownOptions), "");
        Assert.Contains("<div class=\"diagramma wide\">\n<div class=\"diagramma-light\">", Markdown.ToHtml("```mermaid\npie\n\"a\" : 1\n```", pipeline));
    }

    [Fact]
    public void TrustedMarkdown() {
        // example: TrustedMarkdown
        MarkdownPipeline pipeline = new MarkdownPipelineBuilder()
            .UseDiagramma(new DiagrammaMarkdownOptions { Security = SecurityProfile.Standard })
            .Build();
        // end
        GuidePageTests.Matches("markdown.md", nameof(TrustedMarkdown), "");
        Assert.Contains("<svg ", Markdown.ToHtml("```mermaid\npie\n\"a\" : 1\n```", pipeline));
    }

    [Fact]
    public void AMistake_LooksAsThePageSays() {
        string html = Markdown.ToHtml("```mermaid\nflowchart LR\nCart -->\n```", new MarkdownPipelineBuilder().UseDiagramma().Build());
        Assert.Contains("```html\n" + html + "```\n", GuidePageTests.Page("markdown.md"));
    }
}
