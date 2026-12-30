using System.Net;
using System.Text.Json;
using Diagramma.AspNetCore;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Diagramma.Tests.AspNetCore;

/// <summary>What a client gets from <c>Results.Extensions.Diagram</c>.</summary>
public sealed class DiagramResultTests {
    private const string Flow = "flowchart LR\nCart --> Order";

    private static readonly JsonSerializerOptions s_indented = new() { WriteIndented = true, NewLine = "\n", Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>One answer to one request.</summary>
    private sealed record Answer(HttpStatusCode Status, Dictionary<string, string> Headers, byte[] Body) {
        internal string? this[string header] => Headers.GetValueOrDefault(header);
        internal string Text => System.Text.Encoding.UTF8.GetString(Body);
    }

    private static async Task<Answer> Send(HttpClient client, HttpMethod method, string? accept = null, string? ifNoneMatch = null) {
        using var request = new HttpRequestMessage(method, new Uri("/", UriKind.Relative));
        if (accept is not null)
            request.Headers.TryAddWithoutValidation("Accept", accept);
        if (ifNoneMatch is not null)
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
        using HttpResponseMessage answer = await client.SendAsync(request);
        return new(answer.StatusCode, answer.Headers.Concat(answer.Content.Headers).ToDictionary(static h => h.Key, static h => string.Join(", ", h.Value)),
            await answer.Content.ReadAsByteArrayAsync());
    }

    private static async Task<Answer> Get(Func<DiagramHttpResult> diagram, string? accept = null) {
        Answer? answer = null;
        await Server.Ask(app => app.MapGet("/", () => diagram()), async client => answer = await Send(client, HttpMethod.Get, accept));
        return answer!;
    }

    [Fact]
    public async Task AnSvg_HasTheBytesOfTheLibraryAndSafeHeaders() {
        Answer answer = await Get(static () => Results.Extensions.Diagram(Flow, DiagramFormat.Svg, DiagramTheme.Dark));
        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(MermaidDiagram.ToSvg(Flow, DiagramTheme.Dark, layout: new() { Security = SecurityProfile.Strict }), answer.Text);
        Assert.Equal("image/svg+xml", answer["Content-Type"]);
        Assert.Equal(answer.Body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), answer["Content-Length"]);
        Assert.Equal("nosniff", answer["X-Content-Type-Options"]);
        Assert.Equal("no-cache", answer["Cache-Control"]);
        Assert.Equal("default-src 'none'; style-src 'unsafe-inline'; img-src data:", answer["Content-Security-Policy"]);
        Assert.Matches("^\"[A-Za-z0-9_-]{22}\"$", answer["ETag"]);
        Assert.Null(answer["Vary"]);
        Assert.True(MermaidDiagram.TryReadSource(answer.Body, out string? source));
        Assert.Equal(Flow, source);
    }

    [Fact]
    public async Task APng_HasTheBytesOfTheLibrary() {
        PieChartBuilder pie = MermaidDiagram.PieChart().Slice("a", 1);
        Answer answer = await Get(() => TypedResults.Extensions.Diagram(pie, DiagramFormat.Png, width: 300, layout: new() { IncludeSource = false }));
        Assert.Equal("image/png", answer["Content-Type"]);
        Assert.Equal(pie.ToPng(width: 300, layout: new() { IncludeSource = false }), answer.Body);
        Assert.Equal(pie.ToPng(scale: 2), (await Get(() => Results.Extensions.Diagram(pie, DiagramFormat.Png, scale: 2))).Body);
        Assert.Equal(MermaidDiagram.ToPng(Flow, scale: 2), (await Get(static () => Results.Extensions.Diagram(Flow, DiagramFormat.Png, scale: 2))).Body);
        Assert.Equal("nosniff", answer["X-Content-Type-Options"]);
        Assert.Null(answer["Content-Security-Policy"]);
        Assert.False(MermaidDiagram.TryReadSource(answer.Body, out _));
    }

    [Theory]
    [InlineData(null, "image/svg+xml")]
    [InlineData("*/*", "image/svg+xml")]
    [InlineData("image/avif,image/webp,image/apng,image/svg+xml,image/*,*/*;q=0.8", "image/svg+xml")]
    [InlineData("image/*", "image/svg+xml")]
    [InlineData("image/png", "image/png")]
    [InlineData("IMAGE/PNG, */*;q=0.5", "image/png")]
    [InlineData("image/svg+xml;q=0.5, image/*", "image/png")]
    [InlineData("image/svg+xml;q=0, */*", "image/png")]
    [InlineData("image/png;q=0.4, image/svg+xml;q=0.5", "image/svg+xml")]
    [InlineData("image/png;q=0, */*", "image/svg+xml")]
    [InlineData("text/html", "image/svg+xml")]
    [InlineData("not a type,;;", "image/svg+xml")]
    public async Task TheClientChoosesTheFormat_WhenThePageDoesNot(string? accept, string type) {
        Answer answer = await Get(static () => Results.Extensions.Diagram(Flow), accept);
        Assert.Equal(type, answer["Content-Type"]);
        Assert.Equal("Accept", answer["Vary"]);
        Assert.Equal("image/svg+xml", (await Get(static () => Results.Extensions.Diagram(Flow, DiagramFormat.Svg), accept))["Content-Type"]);
    }

    [Fact]
    public async Task AClientThatHasThePicture_GetsNoBody() {
        string text = Flow;
        await Server.Ask(app => app.MapMethods("/", ["GET", "HEAD", "POST"], () => Results.Extensions.Diagram(text)), async client => {
            Answer first = await Send(client, HttpMethod.Get);
            string tag = first["ETag"]!;
            Assert.Equal(tag, (await Send(client, HttpMethod.Get))["ETag"]);
            Assert.NotEqual(tag, (await Send(client, HttpMethod.Get, "image/png"))["ETag"]);
            foreach (string known in new[] { tag, $"W/{tag}", $"\"other\", {tag}", "*" }) {
                Answer same = await Send(client, HttpMethod.Get, ifNoneMatch: known);
                Assert.Equal(HttpStatusCode.NotModified, same.Status);
                Assert.Empty(same.Body);
                Assert.Equal((tag, "no-cache", "Accept"), (same["ETag"], same["Cache-Control"], same["Vary"]));
                Assert.Null(same["Content-Type"]);
            }
            Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Get, ifNoneMatch: "\"other\"")).Status);
            Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, ifNoneMatch: tag)).Status);
            Answer head = await Send(client, HttpMethod.Head);
            Assert.Empty(head.Body);
            Assert.Equal((first["Content-Length"], tag), (head["Content-Length"], head["ETag"]));
            text += " --> Paid";
            Answer changed = await Send(client, HttpMethod.Get, ifNoneMatch: tag);
            Assert.Equal(HttpStatusCode.OK, changed.Status);
            Assert.NotEqual(tag, changed["ETag"]);
        });
    }

    [Fact]
    public async Task HeadersOfTheApp_Stay() => await Server.Ask(static app => app.MapGet("/", static (HttpResponse response) => {
        response.Headers.CacheControl = "public, max-age=60";
        response.Headers.ContentSecurityPolicy = "sandbox";
        response.Headers.Vary = "Origin";
        return Results.Extensions.Diagram(Flow);
    }), static async client => {
        Answer answer = await Send(client, HttpMethod.Get);
        Assert.Equal(("public, max-age=60", "sandbox", "Origin, Accept"), (answer["Cache-Control"], answer["Content-Security-Policy"], answer["Vary"]));
    });

    [Theory]
    [InlineData("flowchart LR\nA -->", "SYNTAX", 2)]
    [InlineData("nonsense", null, null)]
    [InlineData(null, "LIMIT", null)]
    public async Task ADiagramThatCannotBeDrawn_IsAProblem(string? source, string? code, int? line) {
        source ??= "flowchart LR\n" + new string('A', 50_000);
        foreach (DiagramFormat format in new[] { DiagramFormat.Svg, DiagramFormat.Png }) {
            Answer answer = await Get(() => Results.Extensions.Diagram(source, format));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, answer.Status);
            Assert.Equal("application/problem+json", answer["Content-Type"]);
            Assert.Null(answer["ETag"]);
            using JsonDocument problem = JsonDocument.Parse(answer.Body);
            JsonElement root = problem.RootElement;
            Assert.Equal(422, root.GetProperty("status").GetInt32());
            Assert.NotEqual("", root.GetProperty("detail").GetString());
            if (code is not null)
                Assert.Equal(code, root.GetProperty("code").GetString());
            if (line is not null)
                Assert.Equal(line, root.GetProperty("line").GetInt32());
            if (code == "LIMIT")
                Assert.False(root.TryGetProperty("line", out _));
        }
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("image/png", false)]
    public async Task TheAppsOwnProblemDetails_AreUsedWhenTheClientTakesThem(string? accept, bool isTheApps) => await Server.Ask(
        static app => app.MapGet("/", static () => Results.Extensions.Diagram("flowchart LR\nA -->")),
        async client => {
            Answer answer = await Send(client, HttpMethod.Get, accept);
            Assert.Equal((HttpStatusCode.UnprocessableEntity, "application/problem+json"), (answer.Status, answer["Content-Type"]));
            using JsonDocument problem = JsonDocument.Parse(answer.Body);
            Assert.Equal(("SYNTAX", 2), (problem.RootElement.GetProperty("code").GetString(), problem.RootElement.GetProperty("line").GetInt32()));
            Assert.Equal(isTheApps, problem.RootElement.TryGetProperty("app", out _));
        },
        static services => services.AddProblemDetails(static options => options.CustomizeProblemDetails = static context => context.ProblemDetails.Extensions["app"] = "shop"));

    [Fact]
    public async Task AProblem_NeedsNoJsonSettings() => await Server.Ask(
        static app => app.MapGet("/", static () => Results.Extensions.Diagram("flowchart LR\nA -->")),
        static async client => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(client, HttpMethod.Get)).Status),
        // As in an app of native code.
        static services => services.ConfigureHttpJsonOptions(static options => options.SerializerOptions.TypeInfoResolver = System.Text.Json.Serialization.Metadata.JsonTypeInfoResolver.Combine()));

    [Fact]
    public async Task AProblem_SaysWhatAndWhere() {
        Answer answer = await Get(static () => Results.Extensions.Diagram("flowchart LR\nA -->"));
        string json = JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(answer.Body), s_indented);
        Assert.Equal("""
            {
              "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
              "title": "Unprocessable Entity",
              "status": 422,
              "detail": "Expected an identifier of 1-512 letters, digits, '_' or '-'.",
              "code": "SYNTAX",
              "line": 2,
              "column": 6
            }
            """.ReplaceLineEndings("\n"), json);
    }

    [Fact]
    public async Task APictureThatTurnsOutTooLarge_IsAProblemToo() {
        // The length of an SVG is known only when it has been written.
        Answer svg = await Get(static () => Results.Extensions.Diagram(Flow, DiagramFormat.Svg, layout: new() { Security = SecurityProfile.Strict with { MaxOutputLength = 200 } }));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, true), (svg.Status, svg.Text.Contains("\"code\":\"LIMIT\"", StringComparison.Ordinal)));
        // About 9 million pixels: the library's own limit and Strict's allow it, a web app's default doesn't.
        const string large = "%%{init: {\"flowchart\": {\"diagramPadding\": 1400}}}%%\nflowchart LR\nA --> B";
        Assert.Equal(HttpStatusCode.OK, (await Get(static () => Results.Extensions.Diagram(large, DiagramFormat.Png, layout: new() { Security = SecurityProfile.Strict }))).Status);
        Answer png = await Get(static () => Results.Extensions.Diagram(large, DiagramFormat.Png));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, true), (png.Status, png.Text.Contains("\"code\":\"LIMIT\"", StringComparison.Ordinal)));
        // A scale makes no way around it.
        const string middling = "%%{init: {\"flowchart\": {\"diagramPadding\": 700}}}%%\nflowchart LR\nA --> B";
        Assert.Equal(HttpStatusCode.OK, (await Get(static () => Results.Extensions.Diagram(middling, DiagramFormat.Png))).Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get(static () => Results.Extensions.Diagram(middling, DiagramFormat.Png, scale: 2))).Status);
    }

    [Fact]
    public async Task ABuilder_MayHaveAnyLengthAndIsReadAtOnce() {
        string label = new('a', 200);
        PieChartBuilder pie = MermaidDiagram.PieChart();
        for (int i = 0; i < 300; i++)
            pie.Slice($"{label}{i}", 1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get(() => Results.Extensions.Diagram(pie.ToMermaid()))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Get(() => Results.Extensions.Diagram(pie))).Status);
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("Cart");
        DiagramHttpResult result = Results.Extensions.Diagram(flow);
        flow.Node("Order");
        Assert.DoesNotContain("Order", (await Get(() => result)).Text);
    }

    [Fact]
    public async Task ALargePicture_ArrivesWhole() {
        var flow = MermaidDiagram.Flowchart();
        for (int i = 0; i < 900; i++)
            flow.Node($"Order{i}");
        Answer answer = await Get(() => Results.Extensions.Diagram(flow));
        Assert.InRange(answer.Body.Length, 100_000, 10_000_000);
        Assert.Equal(flow.ToSvg(), answer.Text);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AWidthThatIsNone_IsRefusedAtOnce(float width) =>
        Assert.Throws<ArgumentOutOfRangeException>(nameof(width), () => Results.Extensions.Diagram(Flow, width: width));

    [Theory]
    [InlineData(0f)]
    [InlineData(8.5f)]
    [InlineData(float.NaN)]
    public void AScaleThatIsNone_IsRefusedAtOnce(float scale) =>
        Assert.Throws<ArgumentOutOfRangeException>(nameof(scale), () => Results.Extensions.Diagram(Flow, scale: scale));

    [Fact]
    public async Task AClientThatLeaves_StopsTheDrawing() {
        using var gone = new CancellationTokenSource();
        await gone.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = gone.Token };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Results.Extensions.Diagram(Flow).ExecuteAsync(context));
        Assert.Null(context.Response.ContentType);
    }

    [Fact]
    public async Task TheDescriptionOfTheApi_KnowsTheAnswers() => await Server.Ask(static app => {
        app.MapGet("/", static () => Results.Extensions.Diagram(Flow));
        Endpoint endpoint = Assert.Single(((IEndpointRouteBuilder)app).DataSources.SelectMany(static source => source.Endpoints));
        Assert.Equal(["200 image/svg+xml image/png", "304 ", "422 application/problem+json"],
            endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().Select(static answer => $"{answer.StatusCode} {string.Join(' ', answer.ContentTypes)}"));
    }, static _ => Task.CompletedTask);
}
