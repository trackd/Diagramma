using Diagramma.Editor.Tests.CSharp;
using Diagramma.Mermaid;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Diagramma.Editor.Tests.Edits;

/// <summary>Whatever a shared link or a page out of step sends: no call throws, each answers in its form, and none takes long.</summary>
[Collection(TimedTests.Name)]
public sealed class HostileInputTests {
    private const int Megabyte = 1 << 20;

    private static readonly string[] Edits = [
        """{"op":"add","label":"New","kind":"group"}""", """{"op":"add","label":"N"}""", """{"op":"connect","from":"A1","to":"A2","label":"x"}""", """{"op":"rename","id":"A1","label":"x"}""",
        """{"op":"kind","id":"A1","kind":"actor"}""", """{"op":"kind","id":"A1","kind":"choice"}""",
        """{"op":"group","id":"A1","label":"G"}""", """{"op":"group","id":"A1","group":"G"}""", """{"op":"group","id":"A1"}""", """{"op":"group","id":"G"}""", """{"op":"color","id":"A1","fill":"red"}""", """{"op":"delete","id":"A1"}""",
        """{"op":"delete","id":"G"}""", """{"op":"deleteLink","index":0}""", """{"op":"reverse","index":1}""", """{"op":"linkLabel","index":1,"label":"x"}""", """{"op":"linkKind","index":1,"kind":"-->"}""",
        """{"op":"direction","direction":"LR"}""", """{"op":"config","key":"theme","value":"dark"}""", """{"op":"config","key":"flowchart.curve","value":"linear"}""",
        """{"op":"settings","settings":{"theme":"dark","flowchart":{"curve":"step"},"nonsense":{"a":[1]}}}""",
    ];

    [Theory]
    [InlineData(49_900)]
    [InlineData(Megabyte)]
    public void LongSources_AnswerInASecond(int length) {
        var slow = new List<string>();
        foreach (string header in (string[])["flowchart TD\n", "sequenceDiagram\n", "classDiagram\n", "stateDiagram-v2\n", "erDiagram\n"]) {
            string arrow = header[0] switch { 's' when header[1] == 'e' => "->>", 'e' => "||--||", _ => "-->" }, text = header[0] is 'e' or 's' && header[1] is 'r' or 'e' ? " : x" : "";
            string open = header[0] switch { 'f' => "subgraph G\n", 'c' => "namespace G {\nclass", 'e' => "subgraph G\n", 's' when header[1] == 'e' => "box G\nparticipant", _ => "state G {\n" };
            string close = open.Contains('{', StringComparison.Ordinal) ? "\n}\n" : "\nend\n";
            Run("links", Repeat(header, i => $"A{i} {arrow} A{i + 1}{text}\n", length), slow);
            Run("one hub", Repeat(header, i => $"A1 {arrow} A{i}{text}\n", length), slow);
            Run("one pair", Repeat(header, _ => $"A1 {arrow} A2{text}\n", length), slow);
            Run("groups", Repeat(header, i => $"{open} A{i}{close}".Replace("G", i == 0 ? "G" : "G" + i, StringComparison.Ordinal), length), slow);
            Run("one line", Repeat(header, i => $"A{i} {arrow} A{i + 1}{text}; ", length), slow);
            Run("styles", Repeat(header + $"A1 {arrow} A2{text}\n", _ => "style A1 fill:#f00\n", length), slow);
            Run("nested", Repeat(header, i => $"{open} A{i}\n".Replace("G", "G" + i, StringComparison.Ordinal), length), slow);
            Run("errors", Repeat(header, _ => "]]{{\"\n", length), slow);
            Run("quote", header + "A1[\"" + new string('x', length), slow);
        }
        Run("front matter", "---\n" + Repeat("config:\n", i => $"  k{i}: 1\n", length), slow);
        Run("directive", "%%{init: " + new string('{', length), slow);
        Run("blank", new string(' ', length), slow);
        Run("lines", new string('\n', length) + "flowchart TD\nA1 --> A2", slow);
        Run("chain", Repeat("flowchart TD\nA1", i => $" --> A{i}", length), slow);
        Run("fan", Repeat("flowchart TD\nA1", i => $" & A{i}", length) + " --> A2", slow);
        Assert.True(slow.Count == 0, string.Join('\n', slow));
    }

    private static readonly string[] Odd = ["\ud800", "\udc00x", "a\0b", "\u0001\u001b[31m", "\"", "\"\"\"", "`", "'", "\\", "%%", "%%{init: {", "---\n", "\u2028", "\u202e", "\ufeff", "\r", ";", "#", "#quot;", "#x110000;", "<br", "</svg><script>", "@{", ":::", "|", "end", "{", "}", "[*]", "😀", ""];

    [Fact]
    public void OddText_ThrowsNothing() {
        using var engine = new EditorEngine();
        foreach (string type in (string[])["flowchart", "swimlane", "sequence", "class", "state", "er"]) {
            string source = Corpus.Of(type).First().Source;
            int middle = source.IndexOf('\n', source.Length / 2);
            foreach (string text in Odd) {
                foreach (string whole in (string[])[text + source, source + text, source.Insert(middle, text), source.Insert(middle + 3, text), source[..middle] + text])
                    All(engine, whole, Edits);
                // And as what the page sends.
                string first = new SourceModel(Corpus.Parse(source)).Elements[0].Id;
                foreach (string op in (string[])["add", "connect", "rename", "kind", "linkLabel", "linkKind", "group", "color", "delete", "direction", "config"]) {
                    foreach (string id in (string[])[first, text])
                        Answers(engine.Edit(source, JsonSerializer.Serialize(new { op, id, from = id, to = first, label = text, kind = text, group = text, fill = text, direction = text, key = text, value = text, index = 0, after = 0 })), "source", "error");
                    Answers(engine.Edit(source, JsonSerializer.Serialize(new { op, id = first, from = first, to = first, label = text, index = 0, fill = text, key = "title", value = text })), "source", "error");
                }
            }
        }
    }

    [Fact]
    public void OddText_InCharts_IsStillCSharp() {
        using var engine = new EditorEngine();
        foreach (string type in (string[])["gantt", "pie", "xychart", "timeline"]) {
            foreach ((_, string source) in Corpus.Of(type)) {
                foreach (string text in Odd) {
                    for (int line = source.IndexOf('\n', StringComparison.Ordinal); line >= 0; line = source.IndexOf('\n', line + 1)) {
                        CSharpTests.ReadsAsCSharp(engine.CSharp(source.Insert(line, text)));
                        CSharpTests.ReadsAsCSharp(engine.CSharp(source.Insert(Math.Max(0, line - 4), text)));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("1")]
    [InlineData("\"add\"")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("{\"op\":1}")]
    [InlineData("{\"op\":null}")]
    [InlineData("{\"op\":\"add\",\"label\":[],\"kind\":{},\"group\":7}")]
    [InlineData("{\"op\":\"rename\",\"id\":1,\"label\":true}")]
    [InlineData("{\"op\":\"reverse\",\"index\":-5}")]
    [InlineData("{\"op\":\"reverse\",\"index\":1e99}")]
    [InlineData("{\"op\":\"reverse\",\"index\":\"0\"}")]
    [InlineData("{\"op\":\"connect\",\"from\":\"A\",\"to\":\"A\",\"after\":-99}")]
    [InlineData("{\"op\":\"config\",\"key\":\"\",\"value\":{}}")]
    [InlineData("{\"op\":\"config\",\"key\":\"a..b.\",\"value\":\"x\"}")]
    [InlineData("{\"op\":\"add\",\"label\":\"\\ud800\"}")]
    [InlineData("{\"theme\":1,\"width\":\"x\",\"security\":[]}")]
    [InlineData("{\"theme\":\"\\ud800\",\"width\":-1e30}")]
    [InlineData("{\"width\":1e-30}")]
    [InlineData("{\"width\":3e38}")]
    public void WrongJson_IsAnswered(string json) {
        using var engine = new EditorEngine();
        foreach (string source in (string[])["flowchart LR\nA --> B", "sequenceDiagram\nA->>B: x", "pie\n\"a\": 1", ""]) {
            Answers(engine.Edit(source, json), "source", "error");
            Assert.NotNull(Page.Drawn(engine.Render(source, json)).Text("svg"));
        }
        Answers(engine.Edit("flowchart LR\nA", string.Concat(Enumerable.Repeat("[", 100_000))), "error", "error");
        Assert.NotNull(Page.Drawn(engine.Render("flowchart LR\nA", string.Concat(Enumerable.Repeat("{\"a\":", 100_000)))).Text("svg"));
        Answers(engine.Edit(null!, null!), "error", "error");
        Assert.NotNull(Page.Drawn(engine.Render(null!, null!)).Text("svg"));
    }

    private static string Repeat(string start, Func<int, string> line, int length) {
        var text = new StringBuilder(start, length + 200);
        for (int i = 0; ; i++) {
            string next = line(i);
            if (text.Length + next.Length > length)
                break;
            text.Append(next);
        }
        return text.ToString();
    }

    private static void Run(string name, string source, List<string> slow) {
        using var engine = new EditorEngine();
        string kind = $"{source.Length} {source.AsSpan(0, 12).Trim()} {name}";
        Time("model", () => Answers(engine.Model(source), "type", "type"));
        Time("render", () => Assert.NotNull(Page.Drawn(engine.Render(source, "")).Text("svg")));
        foreach (string edit in Edits)
            Time(edit, () => Answers(engine.Edit(source, edit), "source", "error"));
        Time("csharp", () => Answers(engine.CSharp(source), "code", "code"));
        Time("text", () => Assert.NotNull(EditorEngine.Text(source, 80, false)));
        Time("png", () => Assert.NotNull(engine.Png(source, 1, "theme")));

        void Time(string call, Action run) {
            long start = Stopwatch.GetTimestamp();
            run();
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            // Again, for a machine that was busy: code that is too slow is so every time.
            for (int again = 0; ms > 1000 && again < 4; again++) {
                start = Stopwatch.GetTimestamp();
                run();
                ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            if (ms > 1000)
                slow.Add($"{kind}: {call}: {ms:F0} ms");
        }
    }

    private static void All(EditorEngine engine, string source, string[] edits) {
        Answers(engine.Model(source), "type", "type");
        Assert.NotNull(Page.Drawn(engine.Render(source, "")).Text("svg"));
        foreach (string edit in edits)
            Answers(engine.Edit(source, edit), "source", "error");
        CSharpTests.ReadsAsCSharp(engine.CSharp(source));
        Assert.NotNull(EditorEngine.Text(source, 80, true));
        Assert.NotNull(engine.Terminal(source, "sixel"));
    }

    private static void Answers(byte[] json, string name, string other) {
        using var answer = JsonDocument.Parse(json);
        Assert.True(answer.RootElement.TryGetProperty(name, out _) || answer.RootElement.TryGetProperty(other, out _), Encoding.UTF8.GetString(json));
    }
}
