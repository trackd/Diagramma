# Diagrams from ASP.NET Core

`MermaidDiagram.ToSvg` gives you text and `ToPng` gives you bytes, which a minimal API or a controller can answer with. You need no package beside
`Diagramma`.

```text
dotnet new web -o shop
cd shop
dotnet add package Diagramma
```

In a web app that you have, only the last line is needed. To draw a diagram inside an HTML page, use [the Blazor component](blazor.md) or
[Markdown](markdown.md) instead.

## Answer with a diagram

This is a whole `Program.cs`:

```csharp
using Diagramma.Mermaid;

WebApplication app = WebApplication.Create(args);
app.MapGet("/order", () => Results.Text(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml"));
app.Run();
```

Run it with `dotnet run`, which shows an address such as `http://localhost:5000`. Open it with `/order` behind it, or name that address in an `<img>`.

A [builder](builders.md) has the same methods, and so has [the diagram of an EF Core model](entity-framework.md). This one answers with a PNG:

```csharp
using Diagramma.Mermaid;

app.MapGet("/tickets.png", () => {
    PieChartBuilder tickets = MermaidDiagram.PieChart().Title("Tickets").Slice("Open", 2).Slice("Done", 5);
    return Results.Bytes(tickets.ToPng(scale: 2), "image/png");
});
```

## In a controller

```csharp
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase {
    [HttpGet("diagram")]
    public ContentResult Diagram() => Content(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml");
}
```

## Diagrams from strangers

When the text comes from the request, anyone can write it. This program draws it under `SecurityProfile.Strict`, answers a mistake with status 422,
and lets only as many requests draw at the same time as there are processors:

```csharp
using Diagramma.Layout;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.RateLimiting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddRateLimiter(limiter => {
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddConcurrencyLimiter("drawing", drawing => drawing.PermitLimit = Environment.ProcessorCount);
});

WebApplication app = builder.Build();
app.UseRateLimiter();

var strict = new PixelLayoutOptions { Security = SecurityProfile.Strict };
app.MapGet("/diagram", (string source, HttpResponse response, CancellationToken stop) => {
    try {
        string svg = MermaidDiagram.ToSvg(source, layout: strict, cancellationToken: stop);
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:";
        return Results.Text(svg, "image/svg+xml");
    }
    catch (MermaidException mistake) {
        return Results.Problem(mistake.ShortMessage, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}).RequireRateLimiting("drawing");
app.Run();
```

Open it with `/diagram?source=pie%0A"Open":2%0A"Done":5` behind the address to see a pie. `%0A` is a new line.

- `stop` ends the drawing when the client goes away.
- The headers keep the SVG from running or loading anything when somebody opens it at its own address.
- A PNG takes more memory than an SVG. `SecurityProfile.Strict with { MaxRasterPixels = 4_194_304 }` allows 2,048 by 2,048 pixels.
- Check a width or a scale that comes from the request before you pass it on. A scale is above 0 and at most 8.

[Limits and security](limits-and-security.md) has the details.

## Draw once, answer often

The output cache of ASP.NET Core keeps an answer, so that the next request for it draws nothing:

```csharp
using Diagramma.Mermaid;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddOutputCache();

WebApplication app = builder.Build();
app.UseOutputCache();
app.MapGet("/order", () => Results.Text(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml"))
    .CacheOutput(cache => cache.Expire(TimeSpan.FromMinutes(10)));
app.Run();
```

## What a picture gives away

The picture holds [the Mermaid text that it was drawn from](output-formats.md#a-picture-that-holds-its-diagram), with its comments (`%%`). Set
`IncludeSource = false` in `layout` to leave it out.
