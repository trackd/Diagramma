using System.Diagnostics;
using System.Runtime.InteropServices;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Sources nested deeper than any stack: a host cannot catch a stack that runs out, so each has to end in a diagnostic or a drawing.
/// They are drawn on a thread with little stack, each public way in from a process of its own.
/// </summary>
public sealed class DeepNestingTests {
    private const int SmallStack = 256 * 1024;
    private const int LargeStack = 16 * 1024 * 1024;

    private static T OnThread<T>(int stack, Func<T> body) {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() => {
            try {
                result = body();
            }
            catch (Exception thrown) {
                error = thrown;
            }
        }, stack);
        thread.Start();
        thread.Join();
        Assert.Null(error);
        return result;
    }

    private static string Nested(string open, string inner, string close, int levels) =>
        string.Concat(Enumerable.Repeat(open, levels)) + inner + string.Concat(Enumerable.Repeat(close, levels));

    private static string Kanban(string data) => $"kanban\n  a\n    b@{{ x: {data} }}\n";

    private static string Numbered(int count, Func<int, string> line) => string.Concat(Enumerable.Range(0, count).Select(line));

    /// <summary>Limits as high as a host may set them, so that nothing but the stack stops the nesting.</summary>
    private static readonly PixelLayoutOptions s_open = new() { MaxNodes = 100_000, MaxEdges = 100_000, MaxDepth = 100_000, MaxVertices = 2_000_000 };

    private const string Swimlanes = "---\nconfig:\n  layout: swimlane\n---\n";

    /// <summary>One source for each kind of layout that calls itself, 1,000 levels deep unless it says otherwise.</summary>
    private static readonly string[] s_deep = [
        "sequenceDiagram\n" + Nested("rect red\n", "A->>B: x\n", "end\n", 3_000),
        "sequenceDiagram\n" + Nested("loop x\n", "A->>B: x\n", "end\n", 1_000),
        "sequenceDiagram\n" + Nested("alt x\nA->>B: x\nelse y\n", "A->>B: x\n", "end\n", 1_000),
        "architecture-beta\ngroup g0(cloud)[G]\n" + Numbered(999, static i => $"group g{i + 1}(cloud)[G] in g{i}\n") + "service s(server)[S] in g999",
        "C4Context\n" + Numbered(1_000, static i => $"Boundary(b{i}, \"B\") {{\n") + "Person(a, \"A\")\n" + Nested("", "", "}\n", 1_000),
        "---\nconfig:\n  layout: compass\n---\nflowchart TD\n" + Numbered(3_000, static i => $"subgraph g{i}\nx{i}\n") + Nested("", "", "end\n", 3_000),
        "swimlane TD\nsubgraph lane\n" + Numbered(1_000, static i => $"subgraph g{i}\nx{i}-->y{i}\n") + Nested("", "", "end\n", 1_001),
        Swimlanes + "flowchart TD\n" + Numbered(1_000, static i => $"subgraph g{i}\nx{i}\n") + Nested("", "", "end\n", 1_000),
        Swimlanes + "classDiagram\n" + Numbered(1_000, static i => $"namespace n{i} {{\nclass C{i}\n") + Nested("", "", "}\n", 1_000),
        Swimlanes + "stateDiagram-v2\n" + Numbered(1_000, static i => $"state s{i} {{\n[*]-->a{i}\n") + Nested("", "", "}\n", 1_000),
        "ishikawa-beta\n" + Numbered(2_000, static i => new string(' ', i + 1) + "a\n"),
        "mindmap\n" + Numbered(2_000, static i => new string(' ', i + 1) + "a\n"),
        "flowchart TD\nmermaid e[\"x\"] {\nsequenceDiagram\n" + Nested("loop x\n", "A->>B: x\n", "end\n", 1_000) + "}\n",
        Kanban(Nested("[", "1", "]", 20_000)),
        "block\n" + Nested("block\n", "a\n", "end\n", 1_000),
        "block\n" + Numbered(1_000, static i => $"block:g{i}[\"G\"]\ncolumns 1\n") + "a\nb\n" + Nested("", "", "end\n", 1_000) + "a-->b\na-->g0\n",
        .. ((string[])["", "tidy-tree", "compass", "grid"]).SelectMany(static engine => s_data.Select(data => (engine.Length == 0 ? "" : $"---\nconfig:\n  layout: {engine}\n---\n") + data)),
    ];

    /// <summary>Data as deep as its parsers take it: 256 levels.</summary>
    private static string[] s_data => [
        "json\n" + Nested("[", "1", "]", 250),
        "json\n" + Nested("{\"a\":", "1", "}", 250),
        "yaml\n" + Nested("- ", "x", "", 250),
        "yaml\n" + Numbered(250, static i => new string(' ', i) + "a:\n") + new string(' ', 250) + "b: 1\n",
        "yaml\na: " + Nested("[", "1", "]", 250) + "\n",
        "yaml\na: " + Nested("{a: ", "1", "}", 250) + "\n",
    ];

    /// <summary>Ordinary sources of the same types: what they draw after a source that nests too deeply is what they draw anyway.</summary>
    private static readonly string[] s_plain = [
        "sequenceDiagram\nloop x\nrect red\nA->>B: hi\nend\nend",
        "architecture-beta\ngroup g(cloud)[G]\nservice s(server)[S] in g\nservice t(server)[T] in g\ns:R -- L:t",
        "C4Context\nBoundary(b, \"B\") {\nPerson(a, \"A\")\n}\n",
        "---\nconfig:\n  layout: compass\n---\nflowchart TD\nsubgraph A\na-->b\nend\nb-->c",
        "flowchart TD\nsubgraph A\na-->b\nend\nb-->c",
        "swimlane TD\nsubgraph lane\nsubgraph g\na-->b\nend\nend\nb-->c",
        Swimlanes + "stateDiagram-v2\nstate s {\n[*]-->a\n--\nb\n}\ns-->c",
        "ishikawa-beta\n a\n  b\n   c\n  d",
        "mindmap\n a\n  b\n   c\n  d",
        "treemap\n\"a\"\n  \"b\": 1\n  \"c\": 2",
        "kanban\n a\n  b@{ ticket: x }",
        "block\ncolumns 2\na\nblock:g\nb\nend\na --> b",
        "json\n{\"a\": [1, {\"b\": 2}]}",
        "yaml\na: &r\n  - 1\n  - b: 2\nc: *r",
        "---\nconfig:\n  layout: tidy-tree\n---\njson\n{\"a\": [1, {\"b\": 2}]}",
    ];

    private static readonly string[] s_entries = [
        "parse", "render", "render strict", "try parse", "parse text", "arrange", "arrange strict", "arrange source", "svg", "png", "sixel", "kitty", "iterm2",
        "frame", "builder", "render parsed", "arrange parsed", "chart", "chart update",
    ];

    /// <summary>
    /// Each public way in, over every deep source, on 256 KB of stack: it returns, or throws what it is documented to throw. They share
    /// one process; when that one ends early, each gets its own, to name all that fail.
    /// </summary>
    [Fact]
    public async Task No_public_call_ends_the_process_on_nesting() {
        if (await Run(s_entries) is null)
            return;
        var failed = new List<string>();
        foreach (string entry in s_entries) {
            if (await Run(entry) is { } said)
                failed.Add($"{entry}: {said}");
        }
        Assert.Fail(failed.Count == 0 ? "They fail together only." : string.Join("\n", failed));
    }

    /// <summary>What a process that tries these ways in says when it fails, else null.</summary>
    private static async Task<string?> Run(params string[] entries) {
        string host = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        var start = new ProcessStartInfo(host) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(DeepNestingTests).Assembly.Location);
        start.ArgumentList.Add("nesting");
        foreach (string entry in entries)
            start.ArgumentList.Add(entry);
        using Process child = Process.Start(start)!;
        Task<string> error = child.StandardError.ReadToEndAsync();
        string said = await child.StandardOutput.ReadToEndAsync(), failed = await error;
        await child.WaitForExitAsync();
        return child.ExitCode == 0 && entries.All(entry => said.Contains($"{entry}: done", StringComparison.Ordinal)) ? null
            : $"{said}\n{failed[..Math.Min(failed.Length, 2_000)]}";
    }

    /// <summary>The child process of <see cref="No_public_call_ends_the_process_on_nesting"/>: 0 when all is well.</summary>
    internal static int Child(string[] entries) {
        bool well = true;
        foreach (string entry in entries)
            well &= Child(entry);
        return well ? 0 : 1;
    }

    private static bool Child(string entry) {
        int refused = 0;
        string? wrong = OnThread(SmallStack, () => {
            using var fresh = new MermaidParserContext();
            string known = Plain(fresh);
            using var context = new MermaidParserContext();
            if (entry.StartsWith("chart", StringComparison.Ordinal))
                return Chart(entry == "chart update", ref refused);
            foreach (string source in s_deep) {
                try {
                    if (!Enter(entry, context, source))
                        refused++;
                }
                catch (Exception thrown) when (thrown is MermaidException or InvalidOperationException) {
                    refused++; // Parse's and the fluent API's
                }
                if (Plain(context) != known)
                    return $"What follows {source[..Math.Min(60, source.Length)]} is drawn otherwise.";
            }
            return null;
        });
        Console.WriteLine($"{entry}: {wrong ?? (refused == 0 ? "Nothing was refused." : "done")}");
        return wrong is null && refused > 0;
    }

    private static bool Enter(string entry, MermaidParserContext context, string source) {
        PixelLayoutOptions strict = s_open with { Security = SecurityProfile.Strict with { MaxSourceLength = 0 } };
        switch (entry) {
            case "parse":
                return !context.Parse(source).HasErrors;
            case "render":
                return MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 100 }) is not null;
            case "render strict":
                return MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 100, Security = strict.Security }) is not null;
            case "try parse":
                return MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 100 });
            case "parse text":
                return MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 }).ToText().Length > 0;
            case "arrange":
                return MermaidDiagram.Arrange(context.Parse(source), s_open) is not null;
            case "arrange strict":
                return MermaidDiagram.Arrange(context.Parse(source), strict) is not null;
            // Read where there is stack enough, so that the layout is what runs short.
            case "render parsed":
                return MermaidDiagram.ArrangeText(OnThread(LargeStack, () => context.Parse(source)), new TextLayoutOptions { Width = 100 }) is not null;
            case "arrange parsed":
                return MermaidDiagram.Arrange(OnThread(LargeStack, () => context.Parse(source)), s_open) is not null;
            case "arrange source":
                return MermaidDiagram.TryArrange(source, out _, s_open);
            case "builder":
                FlowchartBuilder builder = MermaidDiagram.Flowchart();
                string svg = builder.Raw(source[(source.IndexOf('\n', StringComparison.Ordinal) + 1)..]).ToSvg(layout: s_open);
                return svg.Length > 0 && builder.ToText().Length > 0;
        }
        // An encoder gets the deepest drawing of the source that this stack arranges, or nothing.
        if (MermaidDiagram.Arrange(context.Parse(source), s_open) is not { } scene)
            return false;
        var image = new ImageRenderer();
        var text = new System.Buffers.ArrayBufferWriter<char>();
        switch (entry) {
            case "svg":
                return image.TryRenderSvg(scene, out _);
            case "png":
                return image.TryRenderPng(scene, out _);
        }
        if (!image.TryRenderPng(scene, out _))
            return false; // over the raster limit, which the terminal's images throw for
        if (entry == "frame")
            new FrameRenderer().Render(scene, 1, 1, text);
        else
            image.WriteTerminal(scene, text, new ImageOptions { Protocol = entry == "sixel" ? ImageProtocol.Sixel : entry == "kitty" ? ImageProtocol.Kitty
                : entry == "iterm2" ? ImageProtocol.ITerm2 : throw new ArgumentException($"No way in is called {entry}.") });
        return text.WrittenCount > 0;
    }

    /// <summary>A treemap of a host's own items, which no source limit holds; the chart API throws for data that it cannot draw.</summary>
    private static string? Chart(bool update, ref int refused) {
        static ChartModel Model(int levels) {
            var content = new TreeContent();
            for (int i = 0; i < levels; i++)
                content.Items.Add(new TreeItem("a", i - 1, i == levels - 1 ? 1 : 0));
            return new ChartModel { Content = content };
        }

        string known = new ImageRenderer().RenderSvg(Model(5).Arrange().Scene);
        ChartModel model = Model(update ? 5 : 20_000);
        ChartView? view = update ? model.Arrange() : null;
        if (update) {
            foreach (TreeItem item in ((TreeContent)Model(20_000).Content!).Items.Skip(5))
                ((TreeContent)model.Content!).Items.Add(item);
        }
        try {
            if (view is null)
                model.Arrange();
            else
                view.Update();
        }
        catch (InvalidOperationException) {
            refused++;
        }
        return new ImageRenderer().RenderSvg(Model(5).Arrange().Scene) == known ? null : "What follows is drawn otherwise.";
    }

    private static string Plain(MermaidParserContext context) {
        var all = new System.Text.StringBuilder();
        var image = new ImageRenderer();
        foreach (string source in s_plain) {
            MermaidDocument document = context.Parse(source);
            all.Append(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 100 })?.ToText());
            if (MermaidDiagram.Arrange(document) is { } scene)
                all.Append(image.RenderSvg(scene)).Append(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(image.RenderPng(scene))));
        }
        return all.ToString();
    }

    /// <summary>The check asks for 128 KB: what is left of a small stack still holds ordinary nesting, in every type that nests.</summary>
    [Theory]
    [InlineData("flowchart TD\n", "subgraph g#\n", "a-->b\n", "end\n")]
    [InlineData("---\nconfig:\n  layout: compass\n---\nflowchart TD\n", "subgraph g#\n", "a-->b\n", "end\n")]
    [InlineData("stateDiagram-v2\n", "state s# {\n", "a-->b\n", "}\n")]
    [InlineData("swimlane TD\n", "subgraph g#\n", "a-->b\n", "end\n")]
    [InlineData(Swimlanes + "flowchart TD\n", "subgraph g#\n", "a-->b\n", "end\n")]
    [InlineData(Swimlanes + "stateDiagram-v2\n", "state s# {\n", "[*]-->a\n", "}\n")]
    [InlineData(Swimlanes + "classDiagram\n", "namespace n# {\n", "class A\n", "}\n")]
    [InlineData("classDiagram\n", "namespace n# {\n", "class A\n", "}\n")]
    [InlineData("erDiagram\n", "subgraph g#\n", "A ||--|| B : x\n", "end\n")]
    [InlineData("agentflow-beta\n", "flow g#\n", "a-->b\n", "end\n")]
    [InlineData("C4Context\n", "Boundary(b#, \"B\") {\n", "Person(a, \"A\")\n", "}\n")]
    [InlineData("sequenceDiagram\n", "loop x\n", "A->>B: x\n", "end\n")]
    [InlineData("sequenceDiagram\n", "rect red\n", "A->>B: x\n", "end\n")]
    [InlineData("block\n", "block:g#\n", "a\n", "end\n")]
    [InlineData("zenuml\n", "if(x){\n", "A.b()\n", "}\n")]
    [InlineData("json\n", "[", "1", "]")]
    [InlineData("yaml\n", "- ", "x", "")]
    [InlineData("railroad-ebnf-beta\na = ", "(", "b", ")")]
    [InlineData("mindmap\n", "> a\n", "", "")]
    [InlineData("treeView-beta\n", "> \"a\"\n", "", "")]
    [InlineData("ishikawa-beta\n", "> a\n", "", "")]
    [InlineData("treemap\n", "> \"a\"\n", "                      \"x\": 1\n", "")]
    [InlineData("architecture-beta\ngroup g(cloud)[G]\ngroup g0(cloud)[G] in g\n", "group g+(cloud)[G] in g#\n", "service s(server)[S] in g20", "")]
    public void Twenty_levels_are_drawn_on_a_small_stack(string header, string open, string inner, string close) {
        string source = header + Numbered(20, i => open.Replace("#", $"{i}").Replace("+", $"{i + 1}").Replace(">", new string(' ', i + 1)))
            + inner + Nested("", "", close, 20) + (header.StartsWith("railroad", StringComparison.Ordinal) ? " ;" : "");
        string? wrong = OnThread(SmallStack, () => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            return MermaidDiagram.Arrange(document) is null ? string.Join(", ", document.Diagnostics.ToArray().Select(static found => found.Code)) : null;
        });
        Assert.Null(wrong);
    }

    [Theory]
    [InlineData(SmallStack, 1_000)]
    [InlineData(1536 * 1024, 5_000)]
    public void Nesting_past_the_stack_is_reported_at_the_innermost_statement(int stack, int levels) {
        string source = "C4Context\n" + Numbered(levels, static i => $"Boundary(b{i}, \"B\") {{\n") + "Person(a, \"A\")\n" + Nested("", "", "}\n", levels);
        Diagnostic error = OnThread(stack, () => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            Assert.Null(MermaidDiagram.Arrange(document, s_open));
            return document.Diagnostics.ToArray().Last(static found => found.Severity == DiagnosticSeverity.Error);
        });
        Assert.Equal(DiagnosticCode.NestingTooDeep, error.Code);
        Assert.Equal("Person(a, \"A\")", source.Substring(error.Span.Start, error.Span.Length).Trim());
    }

    [Theory]
    [InlineData("[", "]")]
    [InlineData("{a: ", "}")]
    [InlineData("[[", "")]
    [InlineData("!a ", "")]
    public void Kanban_data_nested_too_deeply_is_an_error_with_its_place(string open, string close) {
        string source = Kanban(Nested(open, "1", close, 20_000));
        foreach (int stack in (int[])[SmallStack, 0]) {
            Diagnostic error = OnThread(stack, () => {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(source);
                Assert.Null(MermaidDiagram.ArrangeText(document));
                Assert.Null(MermaidDiagram.Arrange(document));
                return document.Diagnostics.ToArray().First(static found => found.Severity == DiagnosticSeverity.Error);
            });
            Assert.Equal(DiagnosticCode.InvalidYaml, error.Code);
            Assert.Contains("too deeply", error.Message);
            Assert.InRange(error.Span.Start, source.IndexOf(open, StringComparison.Ordinal) + 100, source.Length);
        }
    }

    /// <summary>Lists only: the data ends at its first <c>}</c>, as in Mermaid.</summary>
    [Fact]
    public void Kanban_data_nests_as_deep_as_json() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Kanban(Nested("[", "1", "]", 250)));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static found => found.Severity == DiagnosticSeverity.Error);
    }
}
