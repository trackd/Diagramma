using System.Text;
using System.Text.Json;

namespace Diagramma.Editor.Tests;

/// <summary>Calls the engine as the page does, and reads its answers.</summary>
internal static class Page {
    /// <summary>The new source with what is selected between « and », or <c>error: …</c>.</summary>
    public static string Edit(string source, string edit) {
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.Edit(source, edit));
        JsonElement root = answer.RootElement;
        if (root.TryGetProperty("error", out JsonElement error))
            return "error: " + error.GetString();
        string changed = root.GetProperty("source").GetString()!;
        int start = root.GetProperty("select").GetProperty("start").GetInt32();
        int length = root.GetProperty("select").GetProperty("length").GetInt32();
        return length == 0 ? changed : $"{changed[..start]}«{changed.Substring(start, length)}»{changed[(start + length)..]}";
    }

    public static JsonElement Model(string source) {
        using var engine = new EditorEngine();
        return Read(engine.Model(source));
    }

    public static JsonElement Render(string source, string options = "") {
        using var engine = new EditorEngine();
        return Drawn(engine.Render(source, options));
    }

    /// <summary>The answer of a drawing as one object: the JSON on its last line, with the SVG before it as <c>svg</c>.</summary>
    public static JsonElement Drawn(byte[] answer) {
        int end = answer.AsSpan().LastIndexOf((byte)'\n');
        string svg = Encoding.UTF8.GetString(answer.AsSpan(0, end)), json = Encoding.UTF8.GetString(answer.AsSpan(end + 1));
        return Read(Encoding.UTF8.GetBytes($"{json[..^1]},\"svg\":\"{JsonEncodedText.Encode(svg)}\"}}"));
    }

    public static string Text(this JsonElement element, string name) => element.GetProperty(name).GetString()!;

    private static JsonElement Read(byte[] json) {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
