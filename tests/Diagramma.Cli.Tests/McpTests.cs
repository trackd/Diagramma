using System.Text.Json;
using Diagramma.Shared.Mcp;

namespace Diagramma.Cli.Tests;

public sealed class McpTests {
    private const string Meta = """ "_meta": { "io.modelcontextprotocol/protocolVersion": "2026-07-28", "io.modelcontextprotocol/clientCapabilities": {} } """;

    private static Dictionary<string, JsonElement> Talk(params string[] messages) {
        Result run = Folder.RunWith(string.Join('\n', messages) + "\n", false, "mcp");
        Assert.Equal((0, ""), (run.Code, run.Error));
        return run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line => JsonDocument.Parse(line).RootElement)
            .ToDictionary(static answer => answer.GetProperty("id").GetRawText(), static answer => answer);
    }

    /// <summary>A call with a ping behind it: the end of the input stops what still runs.</summary>
    private static JsonElement Call(string name, object arguments) {
        ToolResult tool = McpTools.Call(name, JsonSerializer.SerializeToElement(arguments), CancellationToken.None);
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes)) {
            json.WriteStartObject();
            tool.Write(json);
            json.WriteEndObject();
        }
        return JsonDocument.Parse(bytes.ToArray()).RootElement;
    }

    private static string Text(JsonElement result) => result.GetProperty("content")[0].GetProperty("text").GetString()!;

    [Fact]
    public void TheNewestVersion_NeedsNoStart() {
        Dictionary<string, JsonElement> answers = Talk(
            $$$"""{"jsonrpc":"2.0","id":"d","method":"server/discover","params":{ {{{Meta}}} }}""",
            $$$"""{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{ {{{Meta}}} }}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/list"}""",
            """{"jsonrpc":"2.0","id":4,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"1900-01-01"}}}""",
            $$$"""{"jsonrpc":"2.0","id":5,"method":"nosuch","params":{ {{{Meta}}} }}""",
            $$$"""{"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"nosuch", {{{Meta}}} }}""");
        JsonElement found = answers["\"d\""].GetProperty("result"), list = answers["2"].GetProperty("result");
        Assert.Equal("2026-07-28", Assert.Single(found.GetProperty("supportedVersions").EnumerateArray()).GetString());
        foreach (JsonElement result in (JsonElement[])[found, list]) {
            Assert.Equal("complete", result.GetProperty("resultType").GetString());
            Assert.Equal("public", result.GetProperty("cacheScope").GetString());
            Assert.True(result.GetProperty("ttlMs").GetInt32() > 0);
        }
        Assert.Equal(McpTools.Names, list.GetProperty("tools").EnumerateArray().Select(static tool => tool.GetProperty("name").GetString()));
        Assert.Equal([-32602, -32022, -32601, -32602], ((string[])["3", "4", "5", "6"]).Select(id => answers[id].GetProperty("error").GetProperty("code").GetInt32()));
        Assert.Equal("1900-01-01", answers["4"].GetProperty("error").GetProperty("data").GetProperty("requested").GetString());
    }

    [Theory]
    [InlineData("2025-11-25", "2025-11-25")]
    [InlineData("2025-06-18", "2025-06-18")]
    [InlineData("2099-01-01", "2025-11-25")]
    public void AnOlderClient_StartsWithInitialize(string asked, string given) {
        Dictionary<string, JsonElement> answers = Talk(
            $$$"""{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"{{{asked}}}","capabilities":{},"clientInfo":{"name":"t","version":"1"} } }""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":1,"method":"ping"}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
        Assert.Equal(3, answers.Count);
        Assert.Equal(given, answers["0"].GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal("diagramma", answers["0"].GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.False(answers["2"].GetProperty("result").TryGetProperty("resultType", out _));
    }

    [Fact]
    public void WhatIsNoRequest_GetsAnErrorAndTheServerGoesOn() {
        Result run = Folder.RunWith("nonsense\n[]\n{\"jsonrpc\":\"2.0\",\"id\":null,\"method\":\"ping\"}\n{\"jsonrpc\":\"2.0\",\"id\":9,\"result\":{}}\n" + new string('x', 5_000_000) + "\n{\"id\":1,\"method\":\"ping\"}", false, "mcp");
        string[] answers = run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(5, answers.Length);
        Assert.Contains("-32700", answers[0], StringComparison.Ordinal);
        Assert.Contains("-32600", answers[1], StringComparison.Ordinal);
        Assert.Contains("-32600", answers[2], StringComparison.Ordinal);
        Assert.Contains("-32600", answers[3], StringComparison.Ordinal);
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"result":{}}""", answers[4]);
    }

    [Fact]
    public async Task ACall_IsAnsweredWhileTheClientWaits() {
        using var input = new System.IO.Pipes.AnonymousPipeServerStream(System.IO.Pipes.PipeDirection.Out);
        using var toServer = new System.IO.Pipes.AnonymousPipeClientStream(System.IO.Pipes.PipeDirection.In, input.ClientSafePipeHandle);
        using var output = new System.IO.Pipes.AnonymousPipeServerStream(System.IO.Pipes.PipeDirection.In);
        using var fromServer = new System.IO.Pipes.AnonymousPipeClientStream(System.IO.Pipes.PipeDirection.Out, output.ClientSafePipeHandle);
        using var server = new McpServer(toServer, fromServer);
        var run = Task.Run(server.Run);
        await input.WriteAsync(System.Text.Encoding.UTF8.GetBytes($$$"""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"check_diagram","arguments":{"source":"pie\n\"a\" : 1"}, {{{Meta}}} }}""" + "\n"));
        using var reader = new StreamReader(output);
        string answer = (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)))!;
        Assert.Contains("\"resultType\":\"complete\"", answer, StringComparison.Ordinal);
        Assert.Contains("\"valid\":true", answer, StringComparison.Ordinal);
        input.Dispose();
        await run.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void Check_FindsTheMistakes() {
        JsonElement good = Call("check_diagram", new { source = Folder.Flow }), bad = Call("check_diagram", new { source = "flowchart LR\nA[x --> B" });
        Assert.True(good.GetProperty("structuredContent").GetProperty("valid").GetBoolean());
        Assert.Equal("The diagram is correct.", Text(good));
        JsonElement finding = bad.GetProperty("structuredContent").GetProperty("findings")[0];
        Assert.Equal(("error", 2, 2, "DGM102"), (finding.GetProperty("severity").GetString(), finding.GetProperty("line").GetInt32(), finding.GetProperty("column").GetInt32(), finding.GetProperty("code").GetString()));
        Assert.Contains("line 2, column 2: error DGM102: ", Text(bad), StringComparison.Ordinal);
        Assert.False(bad.GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void Draw_GivesAPictureOrSvg() {
        JsonElement png = Call("draw_diagram", new { source = Folder.Flow }), svg = Call("draw_diagram", new { source = Folder.Flow, format = "svg", theme = "dark" });
        JsonElement image = Assert.Single(png.GetProperty("content").EnumerateArray());
        Assert.Equal(("image", "image/png"), (image.GetProperty("type").GetString(), image.GetProperty("mimeType").GetString()));
        Assert.Equal(0x89, image.GetProperty("data").GetBytesFromBase64()[0]);
        Assert.StartsWith("<svg", Text(svg), StringComparison.Ordinal);
        foreach (object wrong in (object[])[new { }, new { source = "flowchart LR\nA[x" }, new { source = Folder.Flow, format = "pdf" }, new { source = Folder.Flow, theme = "nosuch" }, new { source = new string('x', 60_000) }])
            Assert.True(Call("draw_diagram", wrong).GetProperty("isError").GetBoolean());
    }

    [Fact]
    public void Types_HaveCorrectExamples() {
        string[] types = Text(Call("diagram_types", new { }))["The types: ".Length..].Split('.')[0].Split(", ");
        Assert.True(types.Length > 30);
        foreach (string type in types) {
            JsonElement check = Call("check_diagram", new { source = Text(Call("diagram_types", new { type })) });
            Assert.True(Text(check) == "The diagram is correct.", $"{type}: {Text(check)}");
        }
        Assert.Contains("Did you mean flowchart?", Text(Call("diagram_types", new { type = "flowchrt" })), StringComparison.Ordinal);
    }
}
