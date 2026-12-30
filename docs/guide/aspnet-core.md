# Diagrams from ASP.NET Core

`Diagramma.AspNetCore` answers a request with the picture of a diagram, as SVG or PNG. It works in minimal APIs and in controllers.

```text
dotnet new web -o shop
cd shop
dotnet add package Diagramma.AspNetCore
```

In a web app that you have, only the last line is needed.

## Answer with a diagram

This is a whole `Program.cs`:

```csharp
using Diagramma.AspNetCore;

WebApplication app = WebApplication.Create(args);
app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source));
app.Run();
```

Run it with `dotnet run`, which shows an address such as `http://localhost:5000`. Open it with `/diagram?source=pie%0A"Open":2%0A"Done":5` behind it
to see a pie, or name such an address in an `<img>`. `%0A` is a new line.

To draw a diagram inside an HTML page, use [the Blazor component](blazor.md) or [Markdown](markdown.md) instead.

A [builder](builders.md) can stand in place of the text, and so can [the diagram of an EF Core model](entity-framework.md):

```csharp
using Diagramma.AspNetCore;
using Diagramma.Mermaid;

app.MapGet("/tickets.png", () => {
    PieChartBuilder tickets = MermaidDiagram.PieChart().Title("Tickets").Slice("Open", 2).Slice("Done", 5);
    return Results.Extensions.Diagram(tickets, DiagramFormat.Png);
});
```

The other arguments are those of `MermaidDiagram.ToPng`: `theme`, `width`, `scale` and `layout`. The width has to be a positive number, and the scale of a PNG
one above 0 and at most 8. Check them when they come from the request.

## SVG or PNG

Without a `format`, the `Accept` header of the request decides. The answer is an SVG unless the client prefers PNG, as with `Accept: image/png`.

## A longer text

The address of a request has room for a few thousand characters. Take a longer text from the body:

```csharp
using Diagramma.AspNetCore;

app.MapPost("/diagram", async (HttpRequest request) => {
    using var body = new StreamReader(request.Body);
    return Results.Extensions.Diagram(await body.ReadToEndAsync());
}).WithMetadata(new RequestSizeLimitAttribute(200_000));
```

## In a controller

An action returns the same result. Its type is `IResult`, not `IActionResult`:

```csharp
using Diagramma.AspNetCore;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase {
    [HttpGet("diagram")]
    public IResult Diagram() => Results.Extensions.Diagram("flowchart LR\nCart --> Order --> Invoice");
}
```

## When a diagram can't be drawn

The answer has status 422 and a body of type `application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
  "title": "Unprocessable Entity",
  "status": 422,
  "detail": "Expected an identifier of 1-512 letters, digits, '_' or '-'.",
  "code": "SYNTAX",
  "line": 2,
  "column": 6
}
```

`code` is `LIMIT` when the diagram is too large, and `line` and `column` are only there for a mistake in the text. If your
program calls `AddProblemDetails`, its own additions to such answers are there too.

## Diagrams from strangers

A diagram is drawn under `SecurityProfile.Strict`, and a PNG has at most 4,194,304 pixels, which is 2,048 by 2,048. The text of a builder may have any length,
since your own program wrote it. A `Security` in `layout` replaces all of this: [Limits and security](limits-and-security.md) has the details.

Drawing uses the processor for up to a few seconds. On a public address, also limit how many requests may draw at the same time:

```csharp
using Diagramma.AspNetCore;
using Microsoft.AspNetCore.RateLimiting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddRateLimiter(limiter => {
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddConcurrencyLimiter("drawing", drawing => drawing.PermitLimit = Environment.ProcessorCount);
});

WebApplication app = builder.Build();
app.UseRateLimiter();
app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source)).RequireRateLimiting("drawing");
app.Run();
```

Drawing stops when the client goes away.

## Headers and caching

| Header | Value |
|---|---|
| `ETag` | changes when the picture changes. A client that has the picture already gets status 304 and no body |
| `Cache-Control` | `no-cache`: a browser may keep the picture, but asks each time whether it is still the same |
| `X-Content-Type-Options` | `nosniff` |
| `Content-Security-Policy` | for an SVG, `default-src 'none'; style-src 'unsafe-inline'; img-src data:`: nothing in it runs or loads |
| `Vary` | `Accept`, when that header chose the format |

If your program sets `Cache-Control` or `Content-Security-Policy` before the result runs, its own value stays.

An `ETag` saves sending the picture, not drawing it. ASP.NET Core's output cache saves both. It has to know that the format depends on `Accept`:

```csharp
using Diagramma.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddOutputCache();

WebApplication app = builder.Build();
app.UseOutputCache();
app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source))
    .CacheOutput(cache => cache.Expire(TimeSpan.FromMinutes(10)).SetVaryByHeader("Accept"));
app.Run();
```

## What a picture gives away

The picture holds [the Mermaid text that it was drawn from](output-formats.md#a-picture-that-holds-its-diagram), with its comments (`%%`). Set
`IncludeSource = false` in `layout` to leave it out.

## Native AOT

A minimal API with this package can be published as native code, with `PublishAot`.
