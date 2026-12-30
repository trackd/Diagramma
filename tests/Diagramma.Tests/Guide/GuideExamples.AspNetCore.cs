using System.Net;
using Diagramma.AspNetCore;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Diagramma.Tests.Guide {
    /// <summary>
    /// The examples of docs/guide/aspnet-core.md. Diagramma.AspNetCore.Tests compiles them. The whole programs run on a port of this machine, for as long
    /// as their test asks them something.
    /// </summary>
    public sealed class AspNetCoreExamples {
        private const string Page = "aspnet-core.md", Pie = "/diagram?source=pie%0A%22Open%22:2";

        /// <summary>Runs a program of the page, which ends when its app is stopped.</summary>
        private static async Task Ask(Action<string[]> program, Func<HttpClient, Task> ask) {
            string address = $"http://127.0.0.1:{FreePort()}";
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            // The program has no end of its own, so its thread ends with the tests.
            var thread = new Thread(() => program(["--urls", address, "--Logging:LogLevel:Default=Warning"])) { IsBackground = true };
            thread.Start();
            using var client = new HttpClient { BaseAddress = new Uri(address) };
            while (true) {
                try {
                    using HttpResponseMessage up = await client.GetAsync(new Uri("/up", UriKind.Relative), stop.Token);
                    break;
                }
                catch (HttpRequestException) {
                    await Task.Delay(50, stop.Token);
                }
            }
            await ask(client);
        }

        private static int FreePort() {
            using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        [Fact]
        public async Task DiagramFromAnAddress() {
            GuidePageTests.Matches(Page, nameof(DiagramFromAnAddress), "");
            await Ask(Program, static async client => Assert.StartsWith("<svg ", await client.GetStringAsync(new Uri(Pie, UriKind.Relative))));
            static void Program(string[] args) {
                // example: DiagramFromAnAddress
                WebApplication app = WebApplication.Create(args);
                app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source));
                app.Run();
                // end
            }
        }

        [Fact]
        public async Task DiagramsWithALimitOnRequests() {
            GuidePageTests.Matches(Page, nameof(DiagramsWithALimitOnRequests), "");
            await Ask(Program, static async client => Assert.StartsWith("<svg ", await client.GetStringAsync(new Uri(Pie, UriKind.Relative))));
            static void Program(string[] args) {
                // example: DiagramsWithALimitOnRequests
                WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
                builder.Services.AddRateLimiter(limiter => {
                    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                    limiter.AddConcurrencyLimiter("drawing", drawing => drawing.PermitLimit = Environment.ProcessorCount);
                });

                WebApplication app = builder.Build();
                app.UseRateLimiter();
                app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source)).RequireRateLimiting("drawing");
                app.Run();
                // end
            }
        }

        [Fact]
        public async Task DiagramsFromTheOutputCache() {
            GuidePageTests.Matches(Page, nameof(DiagramsFromTheOutputCache), "");
            await Ask(Program, static async client => {
                using HttpResponseMessage first = await client.GetAsync(new Uri(Pie, UriKind.Relative)), second = await client.GetAsync(new Uri(Pie, UriKind.Relative));
                Assert.Null(first.Headers.Age);
                // Only an answer from the cache has an age.
                Assert.NotNull(second.Headers.Age);
                using var asPng = new HttpRequestMessage(HttpMethod.Get, new Uri(Pie, UriKind.Relative)) { Headers = { { "Accept", "image/png" } } };
                using HttpResponseMessage png = await client.SendAsync(asPng);
                Assert.Equal("image/png", png.Content.Headers.ContentType?.MediaType);
                using var again = new HttpRequestMessage(HttpMethod.Get, new Uri(Pie, UriKind.Relative)) { Headers = { { "If-None-Match", first.Headers.ETag!.Tag } } };
                using HttpResponseMessage same = await client.SendAsync(again);
                Assert.Equal(HttpStatusCode.NotModified, same.StatusCode);
            });
            static void Program(string[] args) {
                // example: DiagramsFromTheOutputCache
                WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
                builder.Services.AddOutputCache();

                WebApplication app = builder.Build();
                app.UseOutputCache();
                app.MapGet("/diagram", (string source) => Results.Extensions.Diagram(source))
                    .CacheOutput(cache => cache.Expire(TimeSpan.FromMinutes(10)).SetVaryByHeader("Accept"));
                app.Run();
                // end
            }
        }

        [Fact]
        public async Task DiagramOfABuilder() {
            GuidePageTests.Matches(Page, nameof(DiagramOfABuilder), "");
            await AspNetCore.Server.Ask(Map, static async client => Assert.Equal([0x89, 0x50, 0x4E, 0x47], (await client.GetByteArrayAsync(new Uri("/tickets.png", UriKind.Relative)))[..4]));
            static void Map(WebApplication app) {
                // example: DiagramOfABuilder
                app.MapGet("/tickets.png", () => {
                    PieChartBuilder tickets = MermaidDiagram.PieChart().Title("Tickets").Slice("Open", 2).Slice("Done", 5);
                    return Results.Extensions.Diagram(tickets, DiagramFormat.Png);
                });
                // end
            }
        }

        [Fact]
        public async Task DiagramFromTheBody() {
            GuidePageTests.Matches(Page, nameof(DiagramFromTheBody), "");
            await AspNetCore.Server.Ask(Map, static async client => {
                using var text = new StringContent("flowchart LR\nCart --> Order");
                using HttpResponseMessage answer = await client.PostAsync(new Uri("/diagram", UriKind.Relative), text);
                Assert.Contains("Cart", await answer.Content.ReadAsStringAsync());
            });
            static void Map(WebApplication app) {
                // example: DiagramFromTheBody
                app.MapPost("/diagram", async (HttpRequest request) => {
                    using var body = new StreamReader(request.Body);
                    return Results.Extensions.Diagram(await body.ReadToEndAsync());
                }).WithMetadata(new RequestSizeLimitAttribute(200_000));
                // end
            }
        }

        [Fact]
        public async Task DiagramFromAController() {
            GuidePageTests.Matches(Page, nameof(DiagramFromAController), "");
            await AspNetCore.Server.Ask(static app => app.MapControllers(), static async client =>
                Assert.Contains("Invoice", await client.GetStringAsync(new Uri("/orders/diagram", UriKind.Relative))),
                static services => services.AddControllers().AddApplicationPart(typeof(Shop.OrdersController).Assembly));
        }
    }
}

namespace Diagramma.Tests.Guide.Shop {
    // example: DiagramFromAController
    [ApiController]
    [Route("orders")]
    public sealed class OrdersController : ControllerBase {
        [HttpGet("diagram")]
        public IResult Diagram() => Results.Extensions.Diagram("flowchart LR\nCart --> Order --> Invoice");
    }
    // end
}
