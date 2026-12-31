using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Editor.Web;

/// <summary>
/// What the page calls: strings in, strings or bytes out, and never an exception. JSON and SVG go out as the bytes of their UTF-8, which
/// a browser reads many times faster than a .NET string. docs/internal/live-editor.md has the contract.
/// One engine serves one thread: it keeps the memory of the reader and of the renderer for the next call.
/// </summary>
public sealed partial class EditorEngine : IDisposable {
    // A page can show no more than this, and a long broken source has a message on every line.
    private const int MaxDiagnostics = 200;
    private readonly MermaidParserContext _reader = new();
    private readonly DiagramEditor _editor = new();
    private readonly ImageRenderer _images = new();
    private readonly JsonOutput _json = new();
    // The source that _reader read last, and what it gave. A page asks for the model of what it has just drawn.
    private string? _drawnSource;
    private MermaidDocument? _drawn;

    /// <inheritdoc/>
    public void Dispose() {
        _reader.Dispose();
        _editor.Dispose();
    }

    /// <summary>
    /// Draws the source. <paramref name="options"/> is <c>{theme?, width?, security?, includeSource?}</c>, or empty. The answer is the SVG as it is,
    /// or nothing, and on the line after it the JSON: nobody need write or read the SVG as a JSON string, with all its quotes.
    /// </summary>
    public byte[] Render(string source, string options) {
        long started = Stopwatch.GetTimestamp();
        JsonOutput json = _json;
        json.Clear();
        string type = "";
        PixelScene? scene = null;
        MermaidDocument? document = null;
        bool isTooLong = false;
        string? failure = null;
        try {
            (DiagramTheme theme, float? width, SecurityProfile security, bool includeSource) = ReadOptions(options);
            if (security.MaxSourceLength > 0 && source.Length > security.MaxSourceLength) {
                isTooLong = true;
            }
            else {
                (_drawnSource, _drawn) = (null, null);
                document = _reader.ParseReused(source);
                (_drawnSource, _drawn) = (source, document);
                type = Name(document.Type);
                if (MermaidDiagram.TryArrange(document, out scene, new PixelLayoutOptions { DefaultTheme = theme, Width = width, Security = security, IncludeSource = includeSource }))
                    _images.WriteSvg(scene, json, new ImageOptions { Security = security });
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            // A part of the SVG may be written.
            json.Clear();
            (scene, failure) = (null, exception.Message);
        }
        (int Width, int Height) size = scene?.GetSize() ?? default;
        json.StartLine();
        json.Text("type", type);
        json.Number("width", size.Width);
        json.Number("height", size.Height);
        json.StartArray("diagnostics");
        if (isTooLong)
            WriteDiagnostic(json, DiagnosticSeverity.Error, DiagnosticCode.SourceTooLarge, default, 1, 1, "Source is too large to render.");
        if (document is not null) {
            int written = 0;
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (written++ == MaxDiagnostics)
                    break;
                (int line, int column) = document.GetLineColumn(diagnostic.Span.Start);
                WriteDiagnostic(json, diagnostic.Severity, diagnostic.Code, diagnostic.Span, line, column, diagnostic.Message);
            }
        }
        if (failure is not null)
            WriteDiagnostic(json, DiagnosticSeverity.Error, null, default, 1, 1, failure);
        json.EndArray();
        json.StartArray("parts");
        if (scene is not null)
            WriteParts(json, scene, type == "state" ? DiagramModel.From(document!) : null, Grips.Read(scene, document!));
        json.EndArray();
        json.Decimal("ms", Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return json.Finish();
    }

    /// <summary>What the designer shows and changes: groups, elements and links with their places in the source, and the kinds there are.</summary>
    public byte[] Model(string source) {
        DiagramModel model = ReadModel(source);
        JsonOutput json = _json;
        json.Start();
        json.Text("type", Name(model.Type));
        json.Boolean("editable", model.HasLinks);
        // Its elements are statements, each with the `actions` it takes.
        json.Boolean("items", model.IsEditable && !model.HasLinks);
        json.Text("direction", model.Direction switch {
            DiagramDirection.TopToBottom => "TB",
            DiagramDirection.BottomToTop => "BT",
            DiagramDirection.LeftToRight => "LR",
            DiagramDirection.RightToLeft => "RL",
            _ => "",
        });
        json.Text("theme", model.Theme ?? "");
        json.Text("look", model.Look ?? "");
        json.Text("layout", model.LayoutEngine ?? "");
        _forms.Clear();
        Write(json, "groups", model.Groups);
        Write(json, "elements", model.Elements);
        json.StartArray("links");
        foreach (DiagramLink link in model.Links) {
            json.StartObject();
            json.Number("index", link.Index);
            json.Text("from", link.From);
            json.Text("to", link.To);
            json.Text("label", link.Label);
            json.Text("kind", link.Kind);
            json.Span("span", link.Span);
            json.Span("labelSpan", link.LabelSpan);
            json.EndObject();
        }
        json.EndArray();
        // Which kinds each kind can be moved into; an empty one is the diagram itself.
        json.StartObject("homes");
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (DiagramElement element in model.Elements) {
            if (element.Homes.Count == 0 || !known.Add(element.Kind))
                continue;
            json.StartArray(element.Kind);
            foreach (string home in element.Homes)
                json.Text(home);
            json.EndArray();
        }
        json.EndObject();
        // What an element can become, in the lists that `forms` of each element counts.
        json.StartArray("forms");
        foreach (IReadOnlyList<DiagramKind> forms in _forms)
            Write(json, null, forms);
        json.EndArray();
        Write(json, "kinds", model.ElementKinds);
        Write(json, "linkKinds", model.LinkKinds);
        return json.Finish();
    }

    private DiagramModel ReadModel(string source) {
        // What the strict profile finds too long has no model, however it was drawn.
        if (_drawn is not null && source == _drawnSource && source.Length <= SecurityProfile.Strict.MaxSourceLength) {
            try {
                return DiagramModel.From(_drawn);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException) {
                // The editor gives what it gives for a source without a model.
            }
        }
        return _editor.Read(source);
    }

    // The few lists of forms that the elements of one model share.
    private readonly List<IReadOnlyList<DiagramKind>> _forms = [];

    private void Write(JsonOutput json, string name, IReadOnlyList<DiagramElement> elements) {
        json.StartArray(name);
        foreach (DiagramElement element in elements) {
            json.StartObject();
            json.Text("id", element.Id);
            json.Text("label", element.Label);
            json.Text("kind", element.Kind);
            if (element.Group is null)
                json.Null("group");
            else
                json.Text("group", element.Group);
            json.Span("span", element.Span);
            json.Span("labelSpan", element.LabelSpan);
            if (element.Actions != DiagramElementActions.None)
                json.Number("actions", (int)element.Actions);
            if (element.Form is not null) {
                int at = _forms.IndexOf(element.Forms);
                if (at < 0) {
                    at = _forms.Count;
                    _forms.Add(element.Forms);
                }
                json.Text("form", element.Form);
                json.Number("forms", at);
            }
            if (element.Values.Count > 0) {
                json.StartArray("values");
                foreach (DiagramValue value in element.Values) {
                    json.StartObject();
                    json.Text("name", value.Name);
                    json.Text("kind", value.Kind switch { DiagramValueKind.Date => "date", DiagramValueKind.Duration => "duration", DiagramValueKind.Text => "text", _ => "number" });
                    json.Text("text", value.Text);
                    if (double.IsFinite(value.Number))
                        json.Text("number", value.Number.ToString("R", CultureInfo.InvariantCulture));
                    if (double.IsFinite(value.Minimum))
                        json.Text("min", value.Minimum.ToString("R", CultureInfo.InvariantCulture));
                    if (double.IsFinite(value.Maximum))
                        json.Text("max", value.Maximum.ToString("R", CultureInfo.InvariantCulture));
                    json.EndObject();
                }
                json.EndArray();
            }
            json.EndObject();
        }
        json.EndArray();
    }

    private static void Write(JsonOutput json, string? name, IReadOnlyList<DiagramKind> kinds) {
        if (name is null)
            json.StartArray();
        else
            json.StartArray(name);
        foreach (DiagramKind kind in kinds) {
            json.StartObject();
            json.Text("id", kind.Id);
            json.Text("name", kind.Name);
            json.EndObject();
        }
        json.EndArray();
    }

    /// <summary>The name the page knows a type by.</summary>
    private static string Name(DiagramType? type) => type switch {
        null => "",
        DiagramType.ClassDiagram => "class",
        DiagramType.StateDiagram => "state",
        DiagramType.EntityDiagram => "er",
        DiagramType.PieChart => "pie",
        DiagramType.GitGraph => "git",
        DiagramType.Requirements => "requirement",
        _ => type.Value.ToString().ToLowerInvariant(),
    };

    /// <summary>Makes one change and gives the new source with what to select, or <c>{error}</c>.</summary>
    public byte[] Edit(string source, string edit) {
        string? error = null;
        JsonOutput json = _json;
        json.Start();
        try {
            using var read = JsonDocument.Parse(edit);
            JsonElement root = read.RootElement;
            EditResult? result = root.TryGetProperty("op", out JsonElement op) && op.ValueKind == JsonValueKind.String && op.ValueEquals("settings")
                ? _editor.MergeSettings(source, Settings(root)) : ReadEdit(root, out error) is { } change ? _editor.Apply(source, change) : null;
            error ??= result?.Error;
            if (result is { IsApplied: true }) {
                json.Text("source", result.Source);
                json.Span("select", result.Selection);
                if (result.LeftOut is { Count: > 0 } leftOut) {
                    json.StartArray("leftOut");
                    foreach (string name in leftOut)
                        json.Text(name);
                    json.EndArray();
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            error = "This change cannot be made here."; // no JSON, or not an object
        }
        if (error is not null)
            json.Text("error", error);
        return json.Finish();
    }

    /// <summary>The settings in <c>settings</c>, an object with objects in it, by their names with dots. A list is no setting that can be written: its value is empty.</summary>
    private static List<KeyValuePair<string, string>> Settings(JsonElement root) {
        var found = new List<KeyValuePair<string, string>>();
        if (root.TryGetProperty("settings", out JsonElement settings) && settings.ValueKind == JsonValueKind.Object)
            Collect(settings, "", found);
        return found;

        // JsonDocument reads 64 levels at most.
        static void Collect(JsonElement map, string outer, List<KeyValuePair<string, string>> found) {
            foreach (JsonProperty entry in map.EnumerateObject()) {
                if (found.Count == MaxSettings)
                    return;
                // A name that has a dot itself is none of Mermaid's.
                string name = entry.Name.Length > MaxSettingName ? string.Concat(entry.Name.AsSpan(0, MaxSettingName), "…") : entry.Name.Contains('.') ? $"\"{entry.Name}\"" : entry.Name;
                string key = outer.Length == 0 ? name : $"{outer}.{name}";
                if (key.Length > 4 * MaxSettingName)
                    key = string.Concat(key.AsSpan(0, 4 * MaxSettingName), "…");
                if (entry.Value.ValueKind == JsonValueKind.Object && !key.EndsWith('…'))
                    Collect(entry.Value, key, found);
                else if (entry.Value.ValueKind != JsonValueKind.Null)
                    found.Add(new(key, entry.Value.ValueKind switch { JsonValueKind.String => entry.Value.GetString()!, JsonValueKind.Array or JsonValueKind.Object => "", _ => entry.Value.GetRawText() }));
            }
        }
    }

    private const int MaxSettings = 300, MaxSettingName = 60;

    private static DiagramEdit? ReadEdit(JsonElement root, out string? error) {
        // What is missing is an id, kind or index that no diagram has, and so gets the library's own message.
        string id = Text("id") ?? "", label = Text("label") ?? "", kind = Text("kind") ?? "";
        int index = Number("index") ?? -1;
        string? op = Text("op");
        error = null;
        DiagramEdit? found = op switch {
            "add" => DiagramEdit.Add(Text("label"), kind, id, Text("group"), Text("from"), Number("after")),
            "connect" => DiagramEdit.Connect(Text("from") ?? "", Text("to") ?? "", kind, Text("label"), Number("after"), Text("sides")),
            "rename" => DiagramEdit.Rename(id, label),
            "renameId" => DiagramEdit.RenameId(index, id),
            "kind" => DiagramEdit.ChangeKind(id, kind),
            "linkLabel" => DiagramEdit.RenameLink(index, label),
            "linkKind" => DiagramEdit.ChangeLinkKind(index, kind),
            "reverse" => DiagramEdit.ReverseLink(index),
            "group" => DiagramEdit.MoveToGroup(id, Text("group"), Text("label")),
            "color" => DiagramEdit.SetColors(id, Text("fill"), Text("stroke"), Text("color")),
            "delete" => DiagramEdit.Delete(id),
            "addAfter" => DiagramEdit.AddAfter(id, label),
            "values" => DiagramEdit.SetValues(id, Texts("values")),
            "moveInto" => DiagramEdit.MoveInto(id, Text("group"), Text("before")),
            "moveUp" => DiagramEdit.MoveUp(id),
            "moveDown" => DiagramEdit.MoveDown(id),
            "deleteLink" => DiagramEdit.DeleteLink(index),
            "direction" => Direction(Text("direction")) is { } direction ? DiagramEdit.SetDirection(direction) : null,
            "setting" => DiagramEdit.SetSetting(Text("key") ?? "", Scalar("value")),
            "config" => DiagramEdit.SetSettingUnchecked(Text("key") ?? "", Scalar("value")),
            _ => null,
        };
        if (found is null)
            error = op == "direction" ? "There is no such direction." : "There is no such edit.";
        return found;

        Dictionary<string, string> Texts(string name) {
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (root.TryGetProperty(name, out JsonElement found) && found.ValueKind == JsonValueKind.Object) {
                foreach (JsonProperty text in found.EnumerateObject())
                    texts[text.Name] = text.Value.ValueKind == JsonValueKind.String ? text.Value.GetString()! : text.Value.GetRawText();
            }
            return texts;
        }

        static DiagramDirection? Direction(string? name) {
            return name switch {
                "TB" or "TD" => DiagramDirection.TopToBottom,
                "BT" => DiagramDirection.BottomToTop,
                "LR" => DiagramDirection.LeftToRight,
                "RL" => DiagramDirection.RightToLeft,
                _ => null,
            };
        }

        int? Number(string name) {
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : null;
        }

        string? Scalar(string name) {
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False
                    ? value.GetRawText() : Text(name);
        }

        string? Text(string name) {
            return root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
    }

    /// <summary>The drawing as terminal text, or an empty string when there is none.</summary>
    public static string Text(string source, int width, bool ascii) {
        try {
            return MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Width = Math.Clamp(width, 8, 1000), Security = SecurityProfile.Strict })
                ? scene.ToText(ascii ? CellCharset.Ascii : CellCharset.Unicode)
                : "";
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return "";
        }
    }

    /// <summary>The escape sequence that shows the drawing in a terminal; <paramref name="protocol"/> is sixel, kitty or iterm2.</summary>
    public string Terminal(string source, string protocol) {
        ImageProtocol? wanted = protocol switch {
            "sixel" => ImageProtocol.Sixel,
            "kitty" => ImageProtocol.Kitty,
            "iterm2" => ImageProtocol.ITerm2,
            _ => null,
        };
        try {
            if (wanted is null || Arrange(source) is not { } scene)
                return "";
            // The drawing's own background: a light drawing's dark text would be lost on a dark terminal.
            var options = new ImageOptions {
                Protocol = wanted.Value,
                Security = SecurityProfile.Strict,
                Raster = new RasterOptions { Background = Background(scene, "theme") },
            };
            var output = new ArrayBufferWriter<char>();
            _images.WriteTerminal(scene, output, options);
            return output.WrittenSpan.ToString();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return "";
        }
    }

    /// <summary>
    /// The drawing as PNG, or no bytes when there is none. <paramref name="background"/> is <c>#rrggbb</c>, <c>theme</c>, or
    /// <c>transparent</c>, as is anything else. With <paramref name="includeSource"/> the file holds the Mermaid source too.
    /// </summary>
    public byte[] Png(string source, int scale, string background, bool includeSource = false) {
        try {
            if (Arrange(source, includeSource) is not { } scene)
                return [];
            var options = new ImageOptions {
                Security = SecurityProfile.Strict,
                Raster = new RasterOptions { Scale = Math.Clamp(scale, 1, 8), Background = Background(scene, background) },
            };
            return _images.TryRenderPng(scene, out byte[]? png, options) ? png : [];
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return [];
        }
    }

    /// <summary>The Mermaid source inside an SVG or PNG file: <c>{source}</c>, or <c>{}</c> when it holds none. The file may be a stranger's.</summary>
    public byte[] ReadSource(byte[] picture) {
        JsonOutput json = _json;
        json.Start();
        if (MermaidDiagram.TryReadSource(picture, out string? source))
            json.Text("source", source);
        return json.Finish();
    }

    /// <summary>
    /// The corrections for the mistakes that <see cref="Render"/> gives: <c>{fixes: [{code, start, length, title, changes: [{start, length, text}]}]}</c>. The first
    /// three are those of the mistake; several with the same ones are a choice.
    /// </summary>
    public byte[] Fixes(string source) {
        IReadOnlyList<DiagnosticFix> fixes = _editor.GetFixes(source);
        JsonOutput json = _json;
        json.Start();
        json.StartArray("fixes");
        foreach (DiagnosticFix fix in fixes) {
            json.StartObject();
            json.Text("code", fix.Diagnostic.Code.ToString());
            json.Range(fix.Diagnostic.Span);
            json.Text("title", fix.Title);
            json.StartArray("changes");
            foreach (DiagnosticFixChange change in fix.Changes) {
                json.StartObject();
                json.Range(change.Span);
                json.Text("text", change.Text);
                json.EndObject();
            }
            json.EndArray();
            json.EndObject();
        }
        json.EndArray();
        return json.Finish();
    }

    /// <summary>What may be written at a place: <c>{start, length, choice, items: [{kind, text, name?, insert?}]}</c>.</summary>
    public byte[] Complete(string source, int position) {
        CompletionList found = _editor.Complete(source, position);
        JsonOutput json = _json;
        json.Start();
        json.Range(found.Span);
        json.Boolean("choice", found.IsChoice);
        json.StartArray("items");
        foreach (Completion item in found.Items) {
            json.StartObject();
            json.Text("kind", item.Kind switch {
                CompletionKind.Type => "type",
                CompletionKind.Keyword => "keyword",
                CompletionKind.Setting => "setting",
                CompletionKind.Value => "value",
                CompletionKind.Shape => "shape",
                CompletionKind.Link => "link",
                CompletionKind.Element => "element",
                _ => "icon",
            });
            json.Text("text", item.Text);
            if (item.Name.Length > 0)
                json.Text("name", item.Name);
            if (item.Insert != item.Text)
                json.Text("insert", item.Insert);
            json.EndObject();
        }
        json.EndArray();
        return json.Finish();
    }

    /// <summary>The settings of the diagram's type: <c>{settings: [{key, type, values?, minimum?, maximum?, usual?, value?}]}</c>.</summary>
    public byte[] Settings(string source) {
        JsonOutput json = _json;
        IReadOnlyList<DiagramSetting> settings = _editor.GetSettings(source);
        json.Start();
        json.StartArray("settings");
        foreach (DiagramSetting written in settings) {
            MermaidSetting setting = written.Setting;
            json.StartObject();
            json.Text("key", setting.Key);
            json.Text("type", setting.Type switch {
                MermaidSettingType.Number => "number",
                MermaidSettingType.Boolean => "boolean",
                MermaidSettingType.Choice => "choice",
                _ => "text",
            });
            if (setting.Values.Count > 0) {
                json.StartArray("values");
                foreach (string value in setting.Values)
                    json.Text(value);
                json.EndArray();
            }
            if (double.IsFinite(setting.Minimum))
                json.Text("minimum", setting.Minimum.ToString(CultureInfo.InvariantCulture));
            if (double.IsFinite(setting.Maximum))
                json.Text("maximum", setting.Maximum.ToString(CultureInfo.InvariantCulture));
            if (setting.Default is { Length: > 0 } usual)
                json.Text("usual", usual);
            if (written.Value.Length > 0)
                json.Text("value", written.Value);
            json.EndObject();
        }
        json.EndArray();
        return json.Finish();
    }

    /// <summary>The id at a place and all its uses: <c>{id, start, length, uses: [{start, length}]}</c>, or <c>{}</c>.</summary>
    public byte[] FindId(string source, int position) {
        DiagramId? found = _editor.FindId(source, position);
        JsonOutput json = _json;
        json.Start();
        if (found is not null) {
            json.Text("id", found.Id);
            json.Range(found.Span);
            json.StartArray("uses");
            foreach (SourceSpan use in found.Uses) {
                json.StartObject();
                json.Range(use);
                json.EndObject();
            }
            json.EndArray();
        }
        return json.Finish();
    }

    /// <summary>The C# program that builds the diagram, with notes on what the builders have no call for: <c>{code, notes}</c>.</summary>
    public byte[] CSharp(string source) {
        CSharpProgram program = _editor.WriteCSharp(source);
        JsonOutput json = _json;
        json.Start();
        json.Text("code", program.Code);
        json.StartArray("notes");
        foreach (string note in program.Notes)
            json.Text(note);
        json.EndArray();
        return json.Finish();
    }

    private static PixelScene? Arrange(string source, bool includeSource = false) =>
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { Security = SecurityProfile.Strict, ForPicture = true, IncludeSource = includeSource });

    private static int? Background(PixelScene scene, string name) => name switch {
        "theme" => (scene.Theme?.Background ?? 0xffffff).Rgb,
        ['#', .. { Length: 6 } digits] when int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int color) => color,
        _ => null,
    };

    private static (DiagramTheme Theme, float? Width, SecurityProfile Security, bool IncludeSource) ReadOptions(string options) {
        DiagramTheme theme = DiagramTheme.Default;
        float? width = null;
        SecurityProfile security = SecurityProfile.Strict;
        if (string.IsNullOrWhiteSpace(options))
            return (theme, width, security, false);
        using var json = JsonDocument.Parse(options);
        if (json.RootElement.ValueKind != JsonValueKind.Object)
            return (theme, width, security, false);
        if (json.RootElement.TryGetProperty("theme", out JsonElement name) && name.ValueKind == JsonValueKind.String) {
            theme = name.GetString() switch {
                null or "" or "mermaid13" => theme,
                "mermaid13-dark" => DiagramTheme.Dark,
                { } other => DiagramTheme.FromMermaid(other) ?? theme,
            };
        }
        if (json.RootElement.TryGetProperty("width", out JsonElement number) && number.ValueKind == JsonValueKind.Number
            && number.TryGetSingle(out float pixels) && pixels >= 1 && float.IsFinite(pixels)) {
            width = pixels;
        }
        // Anything but the exact word stays strict.
        if (json.RootElement.TryGetProperty("security", out JsonElement level) && level.ValueKind == JsonValueKind.String && level.ValueEquals("standard"))
            security = SecurityProfile.Standard;
        return (theme, width, security, json.RootElement.TryGetProperty("includeSource", out JsonElement include) && include.ValueKind == JsonValueKind.True);
    }

    private static void WriteDiagnostic(JsonOutput json, DiagnosticSeverity severity, DiagnosticCode? code, SourceSpan span, int line, int column, string message) {
        json.StartObject();
        json.Text("severity", severity switch { DiagnosticSeverity.Error => "error", DiagnosticSeverity.Warning => "warning", _ => "info" });
        json.Text("code", code is { } known ? known.ToString() : "Failed");
        json.Text("id", code is { } numbered ? string.Create(CultureInfo.InvariantCulture, $"DGM{(int)numbered}") : "");
        json.Range(span);
        json.Number("line", line);
        json.Number("column", column);
        json.Text("message", message);
        json.EndObject();
    }

    private static void WriteParts(JsonOutput json, PixelScene scene, DiagramModel? states, Grips? grips) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            ScenePart part = scene.Parts[i];
            (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(i);
            json.StartObject();
            // A start or an end has no id in the drawing; the model gives it one.
            json.Text("id", part is { Id.Length: 0, Kind: ScenePartKind.Node } && states?.FindElement(scene, i) is { } marker ? marker.Id : part.Id);
            json.Text("kind", part.Kind switch { ScenePartKind.Edge => "edge", ScenePartKind.Group => "group", ScenePartKind.Note => "note", _ => "node" });
            json.Range(part.SourceSpan ?? default);
            json.Decimal("x", min.X);
            json.Decimal("y", min.Y);
            json.Decimal("w", max.X - min.X);
            json.Decimal("h", max.Y - min.Y);
            grips?.Write(json, i);
            json.EndObject();
        }
    }
}
