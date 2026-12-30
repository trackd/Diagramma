# Diagramma.AspNetCore

Answers a request with a [Mermaid](https://mermaid.js.org) diagram as SVG or PNG, from minimal APIs and controllers of [ASP.NET Core](https://learn.microsoft.com/aspnet/core/).

```csharp
using Diagramma.AspNetCore;

WebApplication app = WebApplication.Create(args);
app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source));
app.Run();
```

Open `/diagram?source=pie%0A"Open":2%0A"Done":5` to see one. The text may come from anybody: it has limits, a mistake is answered with status 422, and the headers keep a browser from running anything.

Not published in 0.1. Most apps need one line of the library itself: <https://github.com/trackd/diagramma/blob/main/docs/guide/aspnet-core.md>
