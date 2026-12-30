using Diagramma.Blazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Diagramma.Tests.Guide;

/// <summary>The C# example of docs/guide/blazor.md. Diagramma.Blazor.Tests compiles and runs it, and has the Razor ones in its folder Examples.</summary>
public sealed class BlazorExamples {
    [Fact]
    public async Task DiagramOutsideAPage() {
        using ServiceProvider services = new ServiceCollection().AddLogging().BuildServiceProvider();
        ILoggerFactory loggers = services.GetRequiredService<ILoggerFactory>();
        // example: DiagramOutsideAPage
        await using var renderer = new HtmlRenderer(services, loggers);
        string html = await renderer.Dispatcher.InvokeAsync(async () => {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Source"] = "flowchart LR\nCart --> Order" });
            return (await renderer.RenderComponentAsync<Diagram>(parameters)).ToHtmlString();
        });
        // end
        GuidePageTests.Matches("blazor.md", nameof(DiagramOutsideAPage), "");
        Assert.StartsWith("<div><svg ", html);
    }
}
