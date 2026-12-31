using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Diagramma.Editor.Web;
using Microsoft.Extensions.FileProviders;

// POST /engine/<call> with a JSON array of the arguments gives what the WebAssembly export of that name gives.
int port = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 5173;
WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, port));
await using WebApplication app = builder.Build();

string pages = Path.Combine(Folder(), "..", "wwwroot");
Directory.CreateDirectory(pages);
using var files = new PhysicalFileProvider(Path.GetFullPath(pages));
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
// The page is being worked on: always the newest file.
app.UseStaticFiles(new StaticFileOptions { FileProvider = files, ServeUnknownFileTypes = true, OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-store" });

using var engine = new EditorEngine();
var turn = new Lock();
app.MapPost("/engine/{call}", async (string call, HttpRequest request) => {
    string body = await new StreamReader(request.Body).ReadToEndAsync().ConfigureAwait(false);
    object? answer;
    try {
        using var arguments = JsonDocument.Parse(body);
        lock (turn)
            answer = Answer(engine, call, arguments.RootElement);
    }
    catch (Exception exception) when (exception is JsonException or InvalidOperationException or IndexOutOfRangeException or FormatException) {
        return Results.BadRequest(exception.Message);
    }
    return answer switch {
        string text => Results.Text(text),
        byte[] bytes => Results.Bytes(bytes, call == "png" ? "image/png" : "text/plain; charset=utf-8"),
        _ => Results.NotFound(),
    };
});
Console.WriteLine($"http://127.0.0.1:{port}/");
await app.RunAsync().ConfigureAwait(false);

static object? Answer(EditorEngine engine, string call, JsonElement a) {
    return call switch {
        "render" => engine.Render(a[0].GetString()!, a.GetArrayLength() > 1 ? a[1].GetString() ?? "" : ""),
        "model" => engine.Model(a[0].GetString()!),
        "edit" => engine.Edit(a[0].GetString()!, a[1].GetString()!),
        "text" => EditorEngine.Text(a[0].GetString()!, a[1].GetInt32(), a[2].GetBoolean()),
        "terminal" => engine.Terminal(a[0].GetString()!, a[1].GetString()!),
        "png" => engine.Png(a[0].GetString()!, a[1].GetInt32(), a[2].GetString() ?? "", a.GetArrayLength() > 3 && a[3].GetBoolean()),
        "readSource" => engine.ReadSource([.. a[0].EnumerateArray().Select(value => value.GetByte())]),
        "fixes" => engine.Fixes(a[0].GetString()!),
        "complete" => engine.Complete(a[0].GetString()!, a[1].GetInt32()),
        "settings" => engine.Settings(a[0].GetString()!),
        "findId" => engine.FindId(a[0].GetString()!, a[1].GetInt32()),
        "csharp" => engine.CSharp(a[0].GetString()!),
        _ => null,
    };
}

static string Folder([CallerFilePath] string file = "") {
    return Path.GetDirectoryName(file)!;
}
