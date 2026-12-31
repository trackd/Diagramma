using System.Diagnostics;
using System.Text.Json;
using Diagramma;
using Diagramma.Mermaid;

/// <summary>For refusals.mjs: which of a list of growing sources is the first that is not drawn.</summary>
internal static class Refusals {
    // Reads [{ "id", "text", "sources": […] }] and writes [{ "id", "refused", "message", "slowest", "slowestAt" }]: the index of the first
    // source with no drawing (text at 160 columns, or arranged for SVG), -1 when all draw, and the slowest drawing's milliseconds.
    public static int Run(string input, string output) {
        using FileStream stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        using var context = new MermaidParserContext();
        using FileStream file = File.Create(output);
        using var writer = new Utf8JsonWriter(file);
        writer.WriteStartArray();
        foreach (JsonElement entry in cases.RootElement.EnumerateArray()) {
            bool text = entry.GetProperty("text"u8).GetBoolean();
            int index = 0, refused = -1, slowestAt = 0;
            long slowest = 0;
            string message = string.Empty;
            foreach (JsonElement source in entry.GetProperty("sources"u8).EnumerateArray()) {
                MermaidDocument document = context.ParseReused(source.GetString() ?? string.Empty);
                long start = Stopwatch.GetTimestamp();
                bool drawn = text ? MermaidDiagram.TryArrangeText(document, out _, new TextLayoutOptions { Width = 160, Now = Clock.Now }) : MermaidDiagram.TryArrange(document, out _);
                long time = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (time > slowest)
                    (slowest, slowestAt) = (time, index);
                if (!drawn) {
                    refused = index;
                    foreach (Diagnostic diagnostic in document.Diagnostics) {
                        if (diagnostic.Severity == DiagnosticSeverity.Error)
                            message = $"{diagnostic.Code}: {diagnostic.Message}";
                    }

                    break;
                }
                index++;
            }
            writer.WriteStartObject();
            writer.WriteString("id"u8, entry.GetProperty("id"u8).GetString());
            writer.WriteNumber("refused"u8, refused);
            writer.WriteString("message"u8, message);
            writer.WriteNumber("slowest"u8, slowest);
            writer.WriteNumber("slowestAt"u8, slowestAt);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        return 0;
    }
}
