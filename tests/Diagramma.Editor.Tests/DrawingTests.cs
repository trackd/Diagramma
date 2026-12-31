using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Diagramma.Editor.Tests;

public sealed class DrawingTests {
    private const string Source = "flowchart LR\n  A[Start] -->|go| B\n";

    [Fact]
    public void Render_GivesTheDrawingAndItsParts() {
        JsonElement drawn = Page.Render(Source);
        Assert.Equal("flowchart", drawn.Text("type"));
        Assert.StartsWith("<svg", drawn.Text("svg"), StringComparison.Ordinal);
        Assert.True(drawn.GetProperty("width").GetInt32() > 50);
        Assert.Equal(0, drawn.GetProperty("diagnostics").GetArrayLength());
        JsonElement start = drawn.GetProperty("parts").EnumerateArray().Single(part => part.Text("id") == "A");
        Assert.Equal("node", start.Text("kind"));
        Assert.Equal(Source.IndexOf('A', StringComparison.Ordinal), start.GetProperty("start").GetInt32());
        Assert.True(start.GetProperty("w").GetDouble() > 10);
    }

    [Fact]
    public void Render_TakesTheThemeOfThePage() {
        string light = Page.Render(Source, """{"theme":"mermaid13"}""").Text("svg");
        Assert.Equal(light, Page.Render(Source).Text("svg"));
        Assert.NotEqual(light, Page.Render(Source, """{"theme":"mermaid13-dark"}""").Text("svg"));
        Assert.NotEqual(light, Page.Render(Source, """{"theme":"forest"}""").Text("svg"));
    }

    [Fact]
    public void Render_TellsWhereAMistakeIs() {
        JsonElement drawn = Page.Render("flowchart LR\n  A --> B\n  C[open\n");
        JsonElement mistake = drawn.GetProperty("diagnostics").EnumerateArray().First(item => item.Text("severity") == "error");
        Assert.Equal(3, mistake.GetProperty("line").GetInt32());
        Assert.NotEqual("", mistake.Text("message"));
        Assert.Matches("^DGM[1-9][0-9]{2}$", mistake.Text("id"));
    }

    [Fact]
    public void Text_AndTerminal_AndPng() {
        Assert.Contains("Start", EditorEngine.Text(Source, 80, false), StringComparison.Ordinal);
        Assert.DoesNotContain(EditorEngine.Text(Source, 80, true), c => c > '~');
        using var engine = new EditorEngine();
        Assert.StartsWith("\eP", engine.Terminal(Source, "sixel"), StringComparison.Ordinal);
        Assert.StartsWith("\e_G", engine.Terminal(Source, "kitty"), StringComparison.Ordinal);
        Assert.StartsWith("\e]1337;", engine.Terminal(Source, "iterm2"), StringComparison.Ordinal);
        Assert.Equal("", engine.Terminal(Source, "other"));
        byte[] once = engine.Png(Source, 1, "#ffffff"), twice = engine.Png(Source, 2, "transparent");
        Assert.Equal(2, Width(twice) / (double)Width(once), 0.02);
        Assert.Empty(engine.Png("no diagram", 1, "theme"));

        static int Width(byte[] png) => BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
    }

    [Fact]
    public void PicturesHoldTheirSource_WhenAsked() {
        const string source = "%% ours: \"<b>\" & 🧀\nflowchart LR\nA --> B";
        using var engine = new EditorEngine();
        foreach (byte[] picture in new[] { Svg("{\"includeSource\":true}"), engine.Png(source, 1, "theme", includeSource: true) })
            Assert.Equal(source, Read(picture));
        foreach (byte[] picture in new[] { Svg(""), Svg("{\"includeSource\":\"true\"}"), engine.Png(source, 1, "theme"), [], "flowchart LR"u8.ToArray() })
            Assert.Null(Read(picture));

        byte[] Svg(string options) {
            byte[] answer = engine.Render(source, options);
            return answer[..answer.AsSpan().LastIndexOf((byte)'\n')];
        }
        string? Read(byte[] picture) {
            using var answer = System.Text.Json.JsonDocument.Parse(engine.ReadSource(picture));
            return answer.RootElement.TryGetProperty("source", out System.Text.Json.JsonElement found) ? found.GetString() : null;
        }
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B", "flowchart", true)]
    [InlineData("swimlane-beta\nA --> B", "swimlane", true)]
    [InlineData("sequenceDiagram\nA->>B: x", "sequence", true)]
    [InlineData("classDiagram\nA --> B", "class", true)]
    [InlineData("stateDiagram-v2\nA --> B", "state", true)]
    [InlineData("erDiagram\nA ||--o{ B : x", "er", true)]
    [InlineData("pie\n\"a\" : 1", "pie", false)]
    [InlineData("no diagram", "", false)]
    public void Model_NamesTheType(string source, string type, bool editable) {
        JsonElement model = Page.Model(source);
        Assert.Equal(type, model.Text("type"));
        Assert.Equal(editable, model.GetProperty("editable").GetBoolean());
        Assert.Equal(editable ? "A,B" : type == "pie" ? "slice@4" : "", string.Join(',', model.GetProperty("elements").EnumerateArray().Select(element => element.Text("id"))));
        Assert.Equal(type == "pie", model.GetProperty("items").GetBoolean());
        Assert.Equal(editable ? 1 : 0, model.GetProperty("links").GetArrayLength());
    }

    [Fact]
    public void Model_JoinsThePartsOfTheDrawing() {
        const string source = "flowchart LR\n  subgraph G [One]\n    A[Start]\n  end\n  A -->|go| B\n";
        JsonElement model = Page.Model(source);
        JsonElement[] parts = [.. Page.Render(source).GetProperty("parts").EnumerateArray()];
        JsonElement start = model.GetProperty("elements")[0];
        Assert.Equal(("A", "Start", "rect", "G"), (start.Text("id"), start.Text("label"), start.Text("kind"), start.Text("group")));
        Assert.Contains(parts, part => part.Text("id") == "A" && part.Text("kind") == "node");
        Assert.Contains(parts, part => part.Text("id") == "G" && part.Text("kind") == "group");
        JsonElement link = model.GetProperty("links")[0];
        Assert.Equal(("A", "B", "go", "-->"), (link.Text("from"), link.Text("to"), link.Text("label"), link.Text("kind")));
        Assert.Contains(parts, part => part.Text("kind") == "edge" && part.GetProperty("start").GetInt32() == link.GetProperty("span").GetProperty("start").GetInt32());
    }

    [Fact]
    public void Model_HasTheLookOfTheSource() {
        JsonElement model = Page.Model("---\nconfig:\n  theme: dark # night\n  look: \"handDrawn\"\n---\n%%{init: {'layout': 'elk'}}%%\nflowchart LR\nA");
        Assert.Equal(("dark", "handDrawn", "elk"), (model.Text("theme"), model.Text("look"), model.Text("layout")));
    }

    [Theory]
    [InlineData("flowchart LR\n  A[\"One\"] --> B\n  subgraph S\n    C\n  end\n")]
    [InlineData("stateDiagram-v2\n  [*] --> Idle\n  Idle --> [*]\n")]
    [InlineData("sequenceDiagram\n  A->>B: Hi\n")]
    [InlineData("flowchart LR\n  A[open\n")]
    public void Model_IsTheSameAfterTheDrawing(string source) {
        // The page asks for both of every text, so the engine reads it once.
        byte[] alone, after, other;
        using (var engine = new EditorEngine())
            alone = engine.Model(source);
        using (var engine = new EditorEngine()) {
            engine.Render(source, "");
            after = engine.Model(source);
            other = engine.Model("flowchart LR\n  X\n");
        }
        Assert.Equal(alone, after);
        Assert.Contains("\"X\"", Encoding.UTF8.GetString(other), StringComparison.Ordinal);
    }

    [Fact]
    public void Json_KeepsEveryCharacter() {
        string label = "a\\ \u0001\t<é日本> 😀 \ud83d";
        using var engine = new EditorEngine();
        string answer = Encoding.UTF8.GetString(engine.Edit("flowchart LR\n  A[One]\n  %% " + label + "\n  A --> B\n", """{"op":"rename","id":"A","label":"Two"}"""));
        Assert.DoesNotContain('\n', answer);
        // Half of a pair is no text that a JSON reader for .NET gives back; JavaScript's does.
        Assert.Contains("a\\\\ \\u0001\\u0009<é日本> 😀 \\ud83d", answer, StringComparison.Ordinal);
    }

    /// <summary>The page knows each type by a name of its own, whatever <see cref="DiagramType"/> calls it.</summary>
    [Fact]
    public void Type_IsThePagesNameForEveryType() {
        var seen = new HashSet<string>();
        foreach ((string name, string type, string source) in Corpus.All) {
            if (type.Length > 0 && seen.Add(type))
                Assert.Equal((name, type), (name, Page.Model(source).Text("type")));
        }
        Assert.Superset(new HashSet<string> { "class", "state", "er", "pie", "git", "requirement", "usecase", "eventmodeling", "zenuml" }, seen);
    }
}
