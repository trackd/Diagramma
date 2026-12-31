using System.Text.RegularExpressions;
using Diagramma.Blazor;
using Diagramma.Blazor.Tests.Examples;
using Diagramma.Mermaid;
using Diagramma.Tests.Guide;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Diagramma.Tests.Blazor;

/// <summary>What <c>&lt;Diagram&gt;</c> writes, and when it draws again.</summary>
public sealed partial class DiagramTests {
    private const string Flow = "flowchart LR\nA[<Cart>] --> B";

    [Fact]
    public async Task ADiagram_IsAnSvgInADivWithTheAttributes() {
        string html = await Html(new() { ["Source"] = Flow, ["class"] = "wide", ["Id"] = "cart" });
        Assert.StartsWith("<div class=\"wide\"><svg ", html);
        Assert.EndsWith("</svg></div>", html.Replace("\n", "", StringComparison.Ordinal));
        Assert.Contains(" id=\"cart\"", html);
        Assert.Contains("&lt;Cart&gt;", html);
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public async Task NoDiagram_IsNothing() => Assert.Equal("", await Html([]));

    [Fact]
    public async Task TwoOfThem_HaveIdsOfTheirOwn() {
        string first = SvgId().Match(await Html(new() { ["Source"] = Flow })).Value, second = SvgId().Match(await Html(new() { ["Source"] = Flow })).Value;
        Assert.NotEqual("", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task ABuilder_ThemeAndWidth_AreDrawnAsByTheLibrary() {
        PieChartBuilder pie = MermaidDiagram.PieChart().Slice("a", 1);
        string html = await Html(new() { ["Builder"] = pie, ["Theme"] = DiagramTheme.Dark, ["Width"] = 300f, ["Id"] = "pie" });
        string svg = pie.ToSvg(DiagramTheme.Dark, 300, new() { IdPrefix = "pie", IncludeSource = false, Security = SecurityProfile.Strict });
        Assert.Equal($"<div>{svg.Replace("<svg", "<svg style=\"max-width:100%;height:auto\"", StringComparison.Ordinal)}</div>", html);
    }

    [Theory]
    [InlineData("", "max-width:100%;height:auto")]
    [InlineData("%%{init: {\"flowchart\": {\"useMaxWidth\": true}}}%%\n", "max-width:[0-9.]+px;width:100%;height:auto")]
    [InlineData("%%{init: {\"flowchart\": {\"useMaxWidth\": false}}}%%\n", null)]
    public async Task AWideDiagram_ShrinksWithItsPlaceUnlessItSaysOtherwise(string config, string? style) {
        string root = Root().Match(await Html(new() { ["Source"] = config + Flow })).Value;
        Assert.Matches(" width=\"[0-9.]+\" height=\"[0-9.]+\" viewBox=", root);
        if (style is null)
            Assert.DoesNotContain("style=", root);
        else
            Assert.Single(Regex.Matches(root, $" style=\"{style}\""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    public async Task ThePage_NeverHasTheSource(bool? includeSource) {
        var parameters = new Dictionary<string, object?> { ["Source"] = "flowchart LR\n%% a secret\nA --> B" };
        if (includeSource is { } include)
            parameters["Layout"] = new PixelLayoutOptions { IncludeSource = include };
        string html = await Html(parameters);
        Assert.Contains("<svg ", html);
        Assert.DoesNotContain("secret", html);
        Assert.Null(MermaidDiagram.TryReadSource(System.Text.Encoding.UTF8.GetBytes(html), out string? source) ? source : null);
    }

    [Fact]
    public async Task AMistake_IsShownWithItsLine() {
        Assert.Matches("^<div><pre class=\"diagramma-error\" role=\"alert\">Line 2: [^<]+</pre></div>$", await Html(new() { ["Source"] = "flowchart LR\nA -->" }));
        Assert.Equal("<div><p>2</p></div>", await Html(new() {
            ["Source"] = "flowchart LR\nA -->",
            ["ErrorContent"] = (RenderFragment<MermaidException>)(static mistake => builder => builder.AddMarkupContent(0, $"<p>{mistake.Line}</p>")),
        }));
    }

    [Fact]
    public async Task TextIsDrawnUnderStrictLimits_ABuilderOfAnyLength() {
        string label = new('a', 200);
        PieChartBuilder pie = MermaidDiagram.PieChart();
        for (int i = 0; i < 300; i++)
            pie.Slice($"{label}{i}", 1);
        Assert.True(pie.ToMermaid().Length > SecurityProfile.Strict.MaxSourceLength);
        Assert.Contains("diagramma-error", await Html(new() { ["Source"] = pie.ToMermaid() }));
        Assert.Contains("<svg ", await Html(new() { ["Builder"] = pie }));
        Assert.Contains("<svg ", await Html(new() { ["Source"] = pie.ToMermaid(), ["Layout"] = new PixelLayoutOptions { Security = SecurityProfile.Standard } }));
        // What a page may do is the profile's to say too.
        const string script = "flowchart LR\nA --> B\nclick A \"javascript:alert(1)\"";
        Assert.DoesNotContain("javascript:", await Html(new() { ["Source"] = script }));
    }

    [Fact]
    public async Task ASourceAndABuilder_AreRefused() =>
        await Assert.ThrowsAsync<InvalidOperationException>(static () => Html(new() { ["Source"] = Flow, ["Builder"] = MermaidDiagram.PieChart() }));

    /// <summary>A page whose diagram gets its parameters again at every render, as those of a Razor page do.</summary>
    private sealed class Page : ComponentBase {
        internal static Page? Last { get; private set; }
        internal Dictionary<string, object> Parameters { get; } = [];
        protected override void OnInitialized() => Last = this;
        internal void Render() => StateHasChanged();
        protected override void BuildRenderTree(RenderTreeBuilder builder) {
            builder.OpenComponent<Diagram>(0);
            builder.AddMultipleAttributes(1, Parameters);
            builder.CloseComponent();
        }
    }

    /// <summary>Counts how often a component's content is made.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "BL0006:Do not use RenderTree types", Justification = "Nothing else says which components were rendered.")]
    private sealed class CountingRenderer(IServiceProvider services, ILoggerFactory log) : StaticHtmlRenderer(services, log) {
        internal int Diagrams { get; private set; }
        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) {
            for (int i = 0; i < renderBatch.UpdatedComponents.Count; i++) {
                if (GetComponentState(renderBatch.UpdatedComponents.Array[i].ComponentId).Component is Diagram)
                    Diagrams++;
            }
            return base.UpdateDisplayAsync(renderBatch);
        }
    }

    [Fact]
    public async Task ItIsDrawnAgain_OnlyWhenSomethingChanged() {
        await using ServiceProvider services = Services();
        await using var renderer = new CountingRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(() => {
            HtmlRootComponent root = renderer.BeginRenderingComponent(typeof(Page), ParameterView.Empty);
            Page page = Page.Last!;
            FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("Cart");
            int count = renderer.Diagrams;
            // The same again changes nothing, though the options are an object of their own each time.
            void Expect(bool isDrawn, Action change) {
                change();
                page.Render();
                Assert.Equal(count += isDrawn ? 1 : 0, renderer.Diagrams);
                page.Parameters["Layout"] = new PixelLayoutOptions { WrapWidth = 160, Security = SecurityProfile.Strict };
                page.Render();
                Assert.Equal(count, renderer.Diagrams);
            }
            page.Parameters["Layout"] = new PixelLayoutOptions { WrapWidth = 160, Security = SecurityProfile.Strict };
            Expect(true, () => page.Parameters["Builder"] = flow);
            Expect(true, () => flow.Node("Order"));
            Assert.Contains("Order", root.ToHtmlString());
            Expect(true, () => page.Parameters["Theme"] = DiagramTheme.Dark);
            Expect(true, () => page.Parameters["class"] = "wide");
            Expect(false, () => { });
            Expect(true, () => page.Parameters["Builder"] = null!);
            Assert.Equal("", root.ToHtmlString());
        });
    }

    [Theory]
    [InlineData(typeof(FromText), "Invoice")]
    [InlineData(typeof(FromCode), "places")]
    [InlineData(typeof(WhileYouType), "Order")]
    public async Task TheExamplesOfTheGuide_AreOnThePageAndDraw(Type example, string text) {
        string code = GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "..", "..", "tests", "Diagramma.Blazor.Tests", "Examples", example.Name + ".razor"));
        Assert.Contains("```razor\n" + code + "```\n", GuidePageTests.Page("blazor.md"));
        string html = await Html([], example);
        Assert.Contains("<svg ", html);
        Assert.Contains(text, html);
    }

    [GeneratedRegex("(?<=<svg [^>]*)id=\"[^\"]+\"")]
    private static partial Regex SvgId();

    [GeneratedRegex("<svg [^>]*>")]
    private static partial Regex Root();

    private static ServiceProvider Services() => new ServiceCollection().AddLogging().BuildServiceProvider();

    private static async Task<string> Html(Dictionary<string, object?> parameters, Type? component = null) {
        await using ServiceProvider services = Services();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync(component ?? typeof(Diagram), ParameterView.FromDictionary(parameters))).ToHtmlString());
    }
}
