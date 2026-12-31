using System.Buffers;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Diagramma.Shared.Mcp;

/// <summary>
/// The Model Context Protocol over stdin and stdout: a JSON-RPC message on each line. It speaks 2026-07-28, where each request says its
/// version, and the versions before it, which start with <c>initialize</c>.
/// </summary>
internal sealed class McpServer(Stream input, Stream output) : IDisposable {
    internal const string Version = "2026-07-28", VersionKey = "io.modelcontextprotocol/protocolVersion", CapabilitiesKey = "io.modelcontextprotocol/clientCapabilities";

    private const int ParseError = -32700, InvalidRequest = -32600, NoMethod = -32601, InvalidParameters = -32602, InternalError = -32603, WrongVersion = -32022;

    // Far more than the largest source that is drawn.
    private const int MaxMessage = 4 * 1024 * 1024;

    // The tools are the same for as long as the server runs.
    private const int KeepFor = 3_600_000;

    // The first is what a client gets that asks for one that is not here.
    private static readonly string[] s_older = ["2025-11-25", "2025-06-18", "2024-11-05"];

    private static readonly JsonWriterOptions s_json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new(StringComparer.Ordinal);
    private readonly Lock _writing = new();
    private readonly SemaphoreSlim _free = new(Math.Clamp(Environment.ProcessorCount, 1, 4));
    private bool _isOlder;

    /// <summary>Answers until the client closes its end.</summary>
    internal void Run() {
        var calls = new List<Task>();
        foreach (ReadOnlyMemory<byte>? line in Lines()) {
            if (line is null) {
                Fail(null, InvalidRequest, $"A message has at most {MaxMessage} bytes.");
            }
            else if (Handle(line.Value) is { } call) {
                calls.RemoveAll(static done => done.IsCompleted);
                calls.Add(call);
            }
        }
        // Nobody is there to read what is still being drawn.
        foreach (CancellationTokenSource call in _running.Values)
            call.Cancel();
        Task.WaitAll([.. calls]);
    }

    /// <summary>The lines of the input; null for one that is too long.</summary>
    private IEnumerable<ReadOnlyMemory<byte>?> Lines() {
        byte[] part = new byte[16384];
        var line = new ArrayBufferWriter<byte>();
        bool isTooLong = false;
        for (int read; (read = input.Read(part)) > 0;) {
            for (int at = 0; at < read;) {
                int end = part.AsSpan(at, read - at).IndexOf((byte)'\n');
                int length = end < 0 ? read - at : end;
                isTooLong |= line.WrittenCount + length > MaxMessage;
                if (!isTooLong)
                    line.Write(part.AsSpan(at, length));
                at += length + 1;
                if (end < 0)
                    continue;
                if (isTooLong)
                    yield return null;
                else if (!line.WrittenSpan.Trim(" \t\r"u8).IsEmpty)
                    yield return line.WrittenMemory.ToArray();
                line.ResetWrittenCount();
                isTooLong = false;
            }
        }
        if (!isTooLong && !line.WrittenSpan.Trim(" \t\r"u8).IsEmpty)
            yield return line.WrittenMemory.ToArray();
    }

    /// <summary>Answers a message; gives the work when it goes on behind the next one.</summary>
    private Task? Handle(ReadOnlyMemory<byte> message) {
        JsonElement? id = null;
        try {
            using var json = JsonDocument.Parse(message);
            JsonElement root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || Text(root, "method") is not { } method) {
                // An answer: the server asks nothing, so it is of no use.
                if (root.ValueKind != JsonValueKind.Object || (!root.TryGetProperty("result", out _) && !root.TryGetProperty("error", out _)))
                    Fail(null, InvalidRequest, "Not a JSON-RPC request.");
                return null;
            }
            JsonElement parameters = root.TryGetProperty("params", out JsonElement given) && given.ValueKind == JsonValueKind.Object ? given.Clone() : default;
            if (!root.TryGetProperty("id", out JsonElement own)) {
                if (method == "notifications/cancelled" && parameters.ValueKind == JsonValueKind.Object && parameters.TryGetProperty("requestId", out JsonElement cancelled)
                    && _running.TryGetValue(cancelled.GetRawText(), out CancellationTokenSource? call)) {
                    Cancel(call);
                }

                return null;
            }
            if (own.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)) {
                Fail(null, InvalidRequest, "The id of a request is a string or a number.");
                return null;
            }
            id = own.Clone();
            return Answer(id.Value, method, parameters);
        }
        catch (JsonException exception) {
            Fail(id, ParseError, $"Not JSON: {exception.Message}");
        }
        catch (InvalidOperationException exception) {
            // A string that is no text, such as half of a surrogate pair.
            Fail(id, InvalidParameters, exception.Message);
        }
        return null;
    }

    private Task? Answer(JsonElement id, string method, JsonElement parameters) {
        if (method == "initialize") {
            _isOlder = true;
            string? asked = Text(parameters, "protocolVersion");
            Result(id, json => {
                json.WriteString("protocolVersion"u8, s_older.Contains(asked) ? asked : s_older[0]);
                Capabilities(json);
                json.WritePropertyName("serverInfo"u8);
                Server(json);
                json.WriteString("instructions"u8, McpTools.Instructions);
            });
            return null;
        }
        if (method == "ping") {
            Result(id, static _ => { });
            return null;
        }
        bool hasMeta = parameters.ValueKind == JsonValueKind.Object && parameters.TryGetProperty("_meta", out JsonElement meta) && meta.ValueKind == JsonValueKind.Object
            && Text(meta, VersionKey) is not null;
        bool isNew = hasMeta || !_isOlder;
        if (isNew) {
            if (!hasMeta) {
                Fail(id, InvalidParameters, $"A request says its version in params._meta as {VersionKey}: {Version}. Older clients start with initialize.");
                return null;
            }
            meta = parameters.GetProperty("_meta");
            string version = Text(meta, VersionKey)!;
            if (version != Version) {
                Fail(id, WrongVersion, "Unsupported protocol version", json => {
                    json.WriteStartArray("supported"u8);
                    json.WriteStringValue(Version);
                    json.WriteEndArray();
                    json.WriteString("requested"u8, version);
                });
                return null;
            }
            if (!meta.TryGetProperty(CapabilitiesKey, out JsonElement capabilities) || capabilities.ValueKind != JsonValueKind.Object) {
                Fail(id, InvalidParameters, $"params._meta has no {CapabilitiesKey}.");
                return null;
            }
        }
        switch (method) {
            case "server/discover" when isNew:
                Result(id, static json => {
                    json.WriteString("resultType"u8, "complete"u8);
                    json.WriteStartArray("supportedVersions"u8);
                    json.WriteStringValue(Version);
                    json.WriteEndArray();
                    Capabilities(json);
                    json.WriteStartObject("_meta"u8);
                    json.WritePropertyName("io.modelcontextprotocol/serverInfo"u8);
                    Server(json);
                    json.WriteEndObject();
                    json.WriteString("instructions"u8, McpTools.Instructions);
                    Keep(json);
                });
                return null;
            case "tools/list":
                Result(id, json => {
                    if (isNew) {
                        json.WriteString("resultType"u8, "complete"u8);
                        Keep(json);
                    }
                    McpTools.List(json);
                });
                return null;
            case "tools/call":
                if (Text(parameters, "name") is not { } name || !McpTools.Has(name)) {
                    Fail(id, InvalidParameters, $"There is no such tool. The tools are {string.Join(", ", McpTools.Names)}.");
                    return null;
                }
                return Call(id, name, parameters.TryGetProperty("arguments", out JsonElement arguments) ? arguments : default, isNew);
            default:
                Fail(id, NoMethod, "There is no such method here.");
                return null;
        }
    }

    /// <summary>Runs a tool beside the reading of what comes next, so that it can be cancelled.</summary>
    private Task? Call(JsonElement id, string name, JsonElement arguments, bool isNew) {
        string key = id.GetRawText();
        var stop = new CancellationTokenSource();
        if (!_running.TryAdd(key, stop)) {
            stop.Dispose();
            Fail(id, InvalidRequest, "A request with this id is still running.");
            return null;
        }
        return Task.Run(() => {
            bool isMine = false;
            try {
                _free.Wait(stop.Token);
                isMine = true;
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                limit.CancelAfter(McpTools.MaxTime);
                ToolResult result;
                try {
                    result = McpTools.Call(name, arguments, limit.Token);
                }
                catch (OperationCanceledException) when (!stop.IsCancellationRequested) {
                    result = ToolResult.Mistake("The diagram takes too long to draw. Make it smaller.");
                }
                if (!stop.IsCancellationRequested) {
                    Result(id, json => {
                        if (isNew)
                            json.WriteString("resultType"u8, "complete"u8);
                        result.Write(json);
                    });
                }
            }
            catch (OperationCanceledException) {
                // The client does not wait for an answer.
            }
            catch (Exception exception) when (exception is InvalidOperationException or JsonException) {
                Fail(id, InvalidParameters, exception.Message);
            }
#pragma warning disable CA1031 // One diagram must not end the server.
            catch (Exception exception) when (exception is not OutOfMemoryException) {
                Fail(id, InternalError, $"Diagramma failed: {exception.GetType().Name}.");
            }
#pragma warning restore CA1031
            finally {
                if (isMine)
                    _free.Release();
                _running.TryRemove(key, out _);
                stop.Dispose();
            }
        });
    }

    private static void Cancel(CancellationTokenSource call) {
        try {
            call.Cancel();
        }
        catch (ObjectDisposedException) {
            // It was done just now.
        }
    }

    public void Dispose() => _free.Dispose();

    private static string? Text(JsonElement map, string name) =>
        map.ValueKind == JsonValueKind.Object && map.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static void Capabilities(Utf8JsonWriter json) {
        json.WriteStartObject("capabilities"u8);
        json.WriteStartObject("tools"u8);
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void Server(Utf8JsonWriter json) {
        json.WriteStartObject();
        json.WriteString("name"u8, "diagramma"u8);
        json.WriteString("title"u8, "Diagramma"u8);
        json.WriteString("version"u8, typeof(McpServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]);
        json.WriteEndObject();
    }

    private static void Keep(Utf8JsonWriter json) {
        json.WriteNumber("ttlMs"u8, KeepFor);
        json.WriteString("cacheScope"u8, "public"u8);
    }

    private void Result(JsonElement id, Action<Utf8JsonWriter> content) => Send(id, json => {
        json.WriteStartObject("result"u8);
        content(json);
        json.WriteEndObject();
    });

    private void Fail(JsonElement? id, int code, string message, Action<Utf8JsonWriter>? data = null) => Send(id, json => {
        json.WriteStartObject("error"u8);
        json.WriteNumber("code"u8, code);
        json.WriteString("message"u8, message);
        if (data is not null) {
            json.WriteStartObject("data"u8);
            data(json);
            json.WriteEndObject();
        }
        json.WriteEndObject();
    });

    private void Send(JsonElement? id, Action<Utf8JsonWriter> content) {
        var line = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(line, s_json)) {
            json.WriteStartObject();
            json.WriteString("jsonrpc"u8, "2.0"u8);
            json.WritePropertyName("id"u8);
            if (id is { } own)
                own.WriteTo(json);
            else
                json.WriteNullValue();
            content(json);
            json.WriteEndObject();
        }
        line.Write("\n"u8);
        lock (_writing) {
            output.Write(line.WrittenSpan);
            output.Flush();
        }
    }
}
