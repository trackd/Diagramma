using System.Net;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace Diagramma.Tests.Guide {
    /// <summary>
    /// The examples of docs/guide/aspnet-core.md. Diagramma.AspNetCore.Tests compiles them. The whole programs run on a port of this machine, for as long
    /// as their test asks them something.
    /// </summary>
    public sealed class AspNetCoreExamples {
        private const string Page = "aspnet-core.md";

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
            await Ask(Program, static async client => Assert.Contains("Invoice", await client.GetStringAsync(new Uri("/order", UriKind.Relative))));
            static void Program(string[] args) {
                // example: DiagramFromAnAddress
                WebApplication app = WebApplication.Create(args);
                app.MapGet("/order", () => Results.Text(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml"));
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
                    return Results.Bytes(tickets.ToPng(scale: 2), "image/png");
                });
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

        [Fact]
        public async Task DiagramsFromStrangers() {
            GuidePageTests.Matches(Page, nameof(DiagramsFromStrangers), "");
            await Ask(Program, static async client => {
                using HttpResponseMessage drawn = await client.GetAsync(new Uri("/diagram?source=pie%0A%22Open%22:2", UriKind.Relative));
                Assert.StartsWith("<svg ", await drawn.Content.ReadAsStringAsync());
                Assert.Equal("image/svg+xml", drawn.Content.Headers.ContentType?.MediaType);
                Assert.Contains("default-src 'none'", Assert.Single(drawn.Headers.GetValues("Content-Security-Policy")));
                using HttpResponseMessage refused = await client.GetAsync(new Uri("/diagram?source=flowchart%0AA--%3E", UriKind.Relative));
                Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
                Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
            });
            static void Program(string[] args) {
                // example: DiagramsFromStrangers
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
                // end
            }
        }

        [Fact]
        public async Task DiagramFromTheOutputCache() {
            GuidePageTests.Matches(Page, nameof(DiagramFromTheOutputCache), "");
            await Ask(Program, static async client => {
                using HttpResponseMessage first = await client.GetAsync(new Uri("/order", UriKind.Relative)), second = await client.GetAsync(new Uri("/order", UriKind.Relative));
                Assert.Null(first.Headers.Age);
                // Only an answer from the cache has an age.
                Assert.NotNull(second.Headers.Age);
            });
            static void Program(string[] args) {
                // example: DiagramFromTheOutputCache
                WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
                builder.Services.AddOutputCache();

                WebApplication app = builder.Build();
                app.UseOutputCache();
                app.MapGet("/order", () => Results.Text(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml"))
                    .CacheOutput(cache => cache.Expire(TimeSpan.FromMinutes(10)));
                app.Run();
                // end
            }
        }
    }
}

namespace Diagramma.Tests.Guide.Shop {
    // example: DiagramFromAController
    [ApiController]
    [Route("orders")]
    public sealed class OrdersController : ControllerBase {
        [HttpGet("diagram")]
        public ContentResult Diagram() => Content(MermaidDiagram.ToSvg("flowchart LR\nCart --> Order --> Invoice"), "image/svg+xml");
    }
    // end
}
