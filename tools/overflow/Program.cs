// Sources that push the layouts to their numbers' limits. From the repository's root, before a release:
//   dotnet run --project tools/overflow -c Release --artifacts-path <temp> -p:CheckForOverflowUnderflow=true -- overflow
//     builds the library with checked arithmetic and draws deep, wide and huge sources, and the tests' fixtures, as text, SVG, PNG and sixel. It lists where a sum passed
//     int's range, or a source took over 5 s. A wrap that is meant is marked `unchecked` in the library, with its reason.
//   dotnet run --project tools/overflow -c Release --artifacts-path <temp> -- sweep [type]
//     nests every type 1 to 100 levels deep, two members a level with links, as SVG and as text at three widths, each in a child
//     process that is stopped after 5 s, six at a time. It lists what took over a second or did not end.
using System.Collections.Concurrent;
using System.Diagnostics;
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

string N(int n, Func<int, string> f) {
    return string.Concat(Enumerable.Range(0, n).Select(f));
}

string W(int n) {
    return new('w', n);
}

return args switch {
    ["overflow"] => Overflow(),
    ["sweep"] => Sweep(""),
    ["sweep", var only] => Sweep(only),
    ["one", var type, var level, var output] => One(type, int.Parse(level), output),
    _ => throw new ArgumentException("overflow or sweep [type]"),
};

int Overflow() {
    var all = new List<(string, string)>();
    void A(string n, string s) {
        all.Add((n, s));
    }

    foreach (int D in new[] { 20, 32, 60, 100 }) {
        A($"block{D}", "block-beta\n" + N(D, i => $"block\na{i}\n") + N(D, _ => "end\n") + N(9, i => $"a{i}-->a{((i * 3) + 1) % D}\n"));
        A($"blockcols{D}", "block-beta\n" + N(D, i => $"block:g{i}:9\ncolumns 40\na{i}:40\nb{i}\n") + N(D, _ => "end\n"));
        A($"state{D}", "stateDiagram-v2\n" + N(D, i => $"state s{i} {{\na{i} --> b{i} : t\n--\nc{i} --> d{i}\n") + N(D, _ => "}\n"));
        A($"flow{D}", "flowchart LR\n" + N(D, i => $"subgraph g{i}\na{i} -- text --> b{i}\n") + N(D, _ => "end\n"));
        A($"flowTD{D}", "flowchart TD\n" + N(D, i => $"subgraph g{i}\ndirection {(i % 2 == 0 ? "LR" : "TB")}\na{i} --> b{i}\n") + N(D, _ => "end\n"));
        A($"c4{D}", "C4Context\n" + N(D, i => $"Boundary(b{i}, \"B\") {{\nPerson(p{i}, \"P\")\nPerson(q{i}, \"P\")\n") + N(D, _ => "}\n"));
        A($"arch{D}", "architecture-beta\ngroup g0(cloud)[G]\n" + N(D - 1, i => $"group g{i + 1}(cloud)[G] in g{i}\n") + N(D, i => $"service s{i}(server)[S] in g{i}\nservice t{i}(server)[S] in g{i}\ns{i}:R --> L:t{i}\n"));
        A($"tree{D}", "treemap-beta\n" + N(D, i => new string(' ', i) + $"\"n{i}\"\n" + new string(' ', i + 1) + $"\"l{i}\": 5\n"));
        A($"json{D}", "json\n" + N(D, _ => "{\"k\":1,\"a\":") + "1" + N(D, _ => "}"));
        A($"jsona{D}", "json\n" + N(D, _ => "[[1,2,3],") + "1" + N(D, _ => "]"));
        A($"yaml{D}", "yaml\n" + N(D, i => new string(' ', i * 2) + "- a: 1\n" + new string(' ', (i * 2) + 2) + "b:\n" + "") + new string(' ', D * 2) + "- 1\n");
        A($"seq{D}", "sequenceDiagram\n" + N(D, i => $"alt x{i}\nA->>B: y\nelse z\nB->>A: q\n") + N(D, _ => "end\n"));
        A($"mind{D}", "mindmap\n" + N(D, i => new string(' ', i + 1) + $"a{i}\n" + new string(' ', i + 2) + $"b{i}\n"));
        A($"ish{D}", "ishikawa-beta\n" + N(D, i => new string(' ', i + 1) + $"a{i}\n"));
        A($"view{D}", "treeView-beta\n" + N(D, i => new string(' ', i + 1) + $"\"a{i}\"\n"));
        A($"class{D}", "classDiagram\n" + N(D, i => $"namespace n{i} {{\nclass A{i} {{\n+int x\n}}\n") + N(D, _ => "}\n"));
        A($"er{D}", "erDiagram\n" + N(D, i => $"subgraph g{i}\nA{i} ||--|| B{i} : x\n") + N(D, _ => "end\n"));
        A($"zen{D}", "zenuml\n" + N(D, _ => "if(x){\nA.b()\n") + N(D, _ => "}\n"));
        A($"rail{D}", "railroad-ebnf-beta\na = " + N(D, _ => "(b, {") + "c" + N(D, _ => "} | d)") + " ;\n");
        A($"agent{D}", "agentflow-beta\n" + N(D, i => $"flow g{i}\na{i}-->b{i}\n") + N(D, _ => "end\n"));
        A($"use{D}", "usecaseDiagram\n" + N(D, i => $"package p{i} {{\nactor a{i}\n") + N(D, _ => "}\n"));
    }
    foreach (string v in new[] { "2147483647", "2000000000", "1000000000", "1073741824", "-2147483648" }) {
        A("blockspan" + v, $"block-beta\ncolumns {v}\na:{v}\nb:{v}\nspace:{v}\nc");
        A("blockspans" + v, "block-beta\n" + N(300, i => $"a{i}:1000\n"));
        A("packet" + v, $"packet-beta\n0-{v}: \"x\"");
        A("packet+" + v, $"packet-beta\n+{v}: \"x\"\n+{v}: \"y\"");
        A("gantt" + v, $"gantt\ndateFormat X\nsection s\na :a1, {v}, 1d\nb :after a1, {v}d");
        A("quad" + v, $"quadrantChart\na: [{v}, 0.5]");
        A("xy" + v, $"xychart-beta\nx-axis [a, b]\ny-axis \"y\" -{v.TrimStart('-')} --> {v.TrimStart('-')}\nbar [{v}, 1]\nline [1, {v}]");
        A("pie" + v, $"pie showData\n\"a\" : {v}\n\"b\" : {v}\n");
        A("sankey" + v, $"sankey-beta\na,b,{v}\nb,c,{v}\na,c,{v}");
        A("radar" + v, $"radar-beta\naxis a, b, c\ncurve k{{{v}, 1, 2}}\nmax {v}\nticks {v}");
        A("treemap" + v, $"treemap-beta\n\"a\": {v}\n\"b\": {v}");
        A("venn" + v, $"venn-beta\nset A: {v}\nset B: {v}\nunion A,B: {v}");
        A("wardley" + v, $"wardley-beta\nsize [{v}, {v}]\ncomponent A [0.5, 0.5]\n");
        A("git" + v, $"gitGraph\ncommit\nbranch b order: {v}\ncommit\n");
        A("journey" + v, $"journey\ntitle t\nsection s\nx: {v}: A");
        A("tl" + v, $"timeline\n{v} : a : b");
        A("seqn" + v, $"sequenceDiagram\nautonumber {v} {v}\nA->>B: x\nB->>A: y\nA->>B: z");
        A("c4row" + v, $"C4Context\nPerson(a,\"A\")\nPerson(b,\"B\")\nUpdateLayoutConfig($c4ShapeInRow=\"{v}\", $c4BoundaryInRow=\"{v}\")");
        A("kan" + v, $"kanban\n a\n  b@{{ priority: {v}, ticket: {v} }}");
        A("evt" + v, "eventmodeling\ntf 1 cmd A\ntf " + v + " evt B\n");
        foreach ((string? t, string? body) in new[] { ("flowchart", "flowchart TD\na-->|x|b\nsubgraph g\nc\nend"), ("sequence", "sequenceDiagram\nA->>B: hello there\nnote over A,B: hi\nloop x\nA->>B: y\nend"), ("class", "classDiagram\nA-->B : x"), ("er", "erDiagram\nA ||--|{ B : x"), ("state", "stateDiagram-v2\na-->b : x\nstate c {\nd\n}"), ("block", "block-beta\ncolumns 2\na b\na-->b"), ("gantt", "gantt\ndateFormat YYYY-MM-DD\nsection s\na :2024-01-01, 3d"), ("packet", "packet-beta\n0-15: \"a\"\n16-31: \"b\""), ("mindmap", "mindmap\n a\n  b"), ("timeline", "timeline\n2020 : a"), ("journey", "journey\nsection s\nx: 3: A"), ("kanban", "kanban\n a\n  b"), ("architecture", "architecture-beta\nservice a(server)[A]\nservice b(server)[B]\na:R -- L:b"), ("pie", "pie\n\"a\" : 1"), ("gitGraph", "gitGraph\ncommit\nbranch x\ncommit"), ("c4", "C4Context\nPerson(a,\"A\")\nPerson(b,\"B\")\nRel(a,b,\"x\")"), ("requirement", "requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: x\n}\ne - satisfies -> r"), ("treemap", "treemap-beta\n\"a\": 1"), ("json", "json\n{\"a\":[1,{\"b\":2}]}"), ("xyChart", "xychart-beta\nx-axis [a,b]\nbar [1,2]"), ("quadrantChart", "quadrantChart\na: [0.5,0.5]"), ("treeView", "treeView-beta\n \"a\"\n  \"b\"") })
            foreach (string k in new[] { "padding", "nodeSpacing", "rankSpacing", "width", "height", "wrappingWidth", "actorMargin", "boxMargin", "messageMargin", "noteMargin", "diagramPadding", "barHeight", "barGap", "leftPadding", "topPadding", "fontSize", "bitWidth", "bitsPerRow", "rowHeight", "paddingX", "paddingY", "minEntityWidth", "minEntityHeight", "entityPadding", "iconSize", "maxNodeWidth", "maxLabelWidth", "sectionWidth", "taskMargin", "tickInterval", "nodeWidth", "c4ShapeInRow", "maxTextWidth" })
                A($"cfg {t}.{k}={v}", $"---\nconfig:\n  {t}:\n    {k}: {v}\n---\n{body}");
    }
    foreach (int L in new[] { 5000, 40000 }) {
        A("flowlabel" + L, $"flowchart LR\na[{W(L)}]-->|{W(L)}|b\na-->c[{W(L)}]\nb-->d[{W(L)}]");
        A("blocklabel" + L, "block-beta\ncolumns 30\n" + N(60, i => $"a{i}[\"{W(L / 60)}\"]:9\n"));
        A("seqlabel" + L, "sequenceDiagram\n" + N(20, i => $"P{i}->>P{i + 1}: {W(L / 20)}\n"));
        A("classlabel" + L, $"classDiagram\nclass A {{\n+{W(L)} x\n}}\nA --> B : {W(L)}");
        A("jsonlabel" + L, $"json\n{{\"a\":[\"{W(L)}\",[\"{W(L)}\"]]}}");
    }
    foreach (string file in Directory.GetFiles("tests/Diagramma.Tests/Fixtures/Comparison", "*.mmd"))
        A(Path.GetFileName(file), File.ReadAllText(file));
    var seen = new Dictionary<string, (int Count, string Example)>();
    int slow = 0, thrown = 0;
    foreach ((string name, string source) in all) {
        foreach (int width in (int[])[80, 8, 2000, int.MaxValue, -1, -2, -3]) {
            string where = "";
            var thread = new Thread(() => {
                try {
                    Draw(source, width);
                }
                catch (OverflowException error) {
                    where = string.Join(" < ", (error.StackTrace ?? "").Split('\n').Where(static line => line.Contains("Diagramma.")).Take(3).Select(static line =>
                        line.Trim().Split('(')[0].Replace("at Diagramma.", "") + (line.Contains(":line") ? line[line.LastIndexOf(":line")..].Trim() : "")));
                }
            }, 4 << 20) { IsBackground = true };
            thread.Start();
            if (!thread.Join(5000)) {
                Console.WriteLine($"SLOW {name} width {width}");
                if (++slow > 12)
                    return 1;
            }
            else if (where != "") {
                thrown++;
                seen[where] = seen.TryGetValue(where, out (int Count, string Example) before) ? (before.Count + 1, before.Example) : (1, $"{name} width {width}");
            }
        }
    }

    Console.WriteLine($"{all.Count} sources, slow {slow}, overflowed {thrown}");
    foreach ((string where, (int count, string example)) in seen.OrderByDescending(static one => one.Value.Count))
        Console.WriteLine($"{count} x {where}   e.g. {example}");
    return slow + thrown == 0 ? 0 : 1;
}

// Text at a width, SVG for -1, PNG for -2 and sixel for -3.
static bool Draw(string source, int width) {
    using var context = new MermaidParserContext();
    MermaidDocument document = context.ParseReused(source);
    bool drawn = Drawn(document, width);
    if (!drawn)
        State.Code = string.Join(' ', document.Diagnostics.ToArray().Select(static one => one.Code).Distinct().Take(3));
    return drawn;
}

static bool Drawn(MermaidDocument document, int width) {
    if (width >= 0)
        return MermaidDiagram.TryArrangeText(document, out _, new TextLayoutOptions { Width = width });
    var options = new PixelLayoutOptions { MaxDepth = 1_000, MaxNodes = 10_000, MaxEdges = 10_000 };
    if (!MermaidDiagram.TryArrange(document, out PixelScene? scene, options))
        return false;
    if (width == -3) {
        try {
            new ImageRenderer().RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Sixel });
            return true;
        }
        catch (MermaidException) { // more pixels than the cap; PNG's Try says false
            return false;
        }
    }
    return width == -1 ? new ImageRenderer().TryRenderSvg(scene, out _) : new ImageRenderer().TryRenderPng(scene, out _);
}

int Sweep(string only) {
    int[] levels = [.. Enumerable.Range(1, 24), 28, 32, 40, 50, 64, 80, 100];
    var found = new ConcurrentBag<(string Type, string Output, int Level, string Said)>();
    int run = 0;
    IEnumerable<(string Type, string Output)> work = Nests().Where(one => one.Key.StartsWith(only, StringComparison.Ordinal)).SelectMany(static one => new[] { "svg", "40", "80", "2000" }.Select(output => (Type: one.Key, Output: output)));
    // One type and output at a time goes deeper until it runs out of time.
    Parallel.ForEach(Partitioner.Create(work, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = 6 }, job => {
        foreach (int level in levels) {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (string argument in (string[])["one", job.Type, $"{level}", job.Output])
                start.ArgumentList.Add(argument);
            using Process child = Process.Start(start)!;
            Task<string> said = child.StandardOutput.ReadToEndAsync(), error = child.StandardError.ReadToEndAsync();
            Interlocked.Increment(ref run);
            if (!child.WaitForExit(5000)) {
                child.Kill();
                found.Add((job.Type, job.Output, level, "over 5 s"));
                return;
            }
            child.WaitForExit();
            if (child.ExitCode != 0)
                found.Add((job.Type, job.Output, level, $"exit {child.ExitCode}: {error.Result.Split('\n')[0].Trim()}"));
            // One refused in its first levels is a fault of this script.
            else if (int.Parse(said.Result.Split(' ')[0]) > 1000 || (level <= 3 && said.Result.Contains("refused")))
                found.Add((job.Type, job.Output, level, said.Result.Trim()));
        }
    });
    foreach ((string? type, string? output, int level, string? said) in found.OrderBy(static one => one.Type, StringComparer.Ordinal).ThenBy(static one => one.Output).ThenBy(static one => one.Level))
        Console.WriteLine($"{type} | {output} | {level} | {said}");
    Console.WriteLine($"{run} drawings, {found.Count} listed");
    return found.IsEmpty ? 0 : 1;
}

int One(string type, int level, string output) {
    string source = Nests()[type](level);
    var watch = Stopwatch.StartNew();
    bool drawn = Draw(source, output == "svg" ? -1 : int.Parse(output));
    Console.WriteLine($"{watch.ElapsedMilliseconds} ms{(drawn ? "" : $", refused {State.Code}")}");
    return 0;
}

// Two members a level and links between them, alone and with a second construct in turn.
Dictionary<string, Func<int, string>> Nests() {
    return new() {
        ["flowchart LR"] = d => "flowchart LR\n" + N(d, i => $"subgraph g{i}\na{i} -- text --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["flowchart turning"] = d => "flowchart TD\n" + N(d, i => $"subgraph g{i}\ndirection {(i % 2 == 0 ? "LR" : "TB")}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> g{i + 1}\n"),
        ["flowchart two groups"] = d => "flowchart TD\n" + N(d, i => $"subgraph g{i}\nsubgraph h{i}\na{i} --> b{i}\nend\n") + N(d, _ => "end\n") + N(d - 1, i => $"h{i} --> g{i + 1}\n"),
        ["flowchart compass"] = d => "---\nconfig:\n  layout: compass\n---\nflowchart LR\n" + N(d, i => $"subgraph g{i}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["flowchart grid"] = d => "---\nconfig:\n  layout: grid\n---\nflowchart LR\n" + N(d, i => $"subgraph g{i}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["flowchart tidy-tree"] = d => "---\nconfig:\n  layout: tidy-tree\n---\nflowchart LR\n" + N(d, i => $"subgraph g{i}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["swimlane"] = d => "swimlane-beta\n" + N(d, i => $"subgraph g{i}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["agentflow"] = d => "agentflow-beta\n" + N(d, i => $"flow g{i}\na{i} --> b{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} --> b{i + 1}\n"),
        ["state"] = d => "stateDiagram-v2\n" + N(d, i => $"state s{i} {{\na{i} --> b{i} : t\n") + N(d, _ => "}\n"),
        ["state turning"] = d => "stateDiagram-v2\n" + N(d, i => $"state s{i} {{\ndirection {(i % 2 == 0 ? "LR" : "TB")}\na{i} --> b{i}\nb{i} --> s{i + 1}\n") + N(d, _ => "}\n"),
        ["state regions"] = d => "stateDiagram-v2\n" + N(d, i => $"state s{i} {{\na{i} --> b{i} : t\n--\nc{i} --> d{i}\n") + N(d, _ => "}\n"),
        ["state in the first region"] = d => "stateDiagram-v2\n" + N(d, i => $"state s{i} {{\na{i} --> b{i}\n") + N(d, i => $"--\nc{i} --> d{i}\n}}\n"),
        ["class"] = d => "classDiagram\n" + N(d, i => $"namespace n{i} {{\nclass A{i} {{\n+int x\n}}\nclass B{i}\n") + N(d, _ => "}\n") + N(d, i => $"A{i} --> B{i} : r\n"),
        ["er"] = d => "erDiagram\n" + N(d, i => $"subgraph g{i}\nA{i} ||--|{{ B{i} : x\n") + N(d, _ => "end\n"),
        ["c4"] = d => "C4Context\n" + N(d, i => $"Boundary(b{i}, \"B\") {{\nPerson(p{i}, \"P\")\nSystem(q{i}, \"Q\")\n") + N(d, _ => "}\n") + N(d, i => $"Rel(p{i}, q{i}, \"r\")\n"),
        ["c4 two boundaries"] = d => "C4Context\n" + N(d, i => $"Boundary(b{i}, \"B\") {{\nBoundary(c{i}, \"C\") {{\nPerson(p{i}, \"P\")\n}}\n") + N(d, _ => "}\n") + N(d - 1, i => $"Rel(p{i}, p{i + 1}, \"r\")\n"),
        ["architecture"] = d => "architecture-beta\ngroup g0(cloud)[G]\n" + N(d - 1, i => $"group g{i + 1}(cloud)[G] in g{i}\n") + N(d, i => $"service s{i}(server)[S] in g{i}\nservice t{i}(server)[T] in g{i}\n") + N(d, i => $"s{i}:R --> L:t{i}\n"),
        ["block"] = d => "block-beta\n" + N(d, i => $"block:g{i}\ncolumns 2\na{i} b{i}\n") + N(d, _ => "end\n") + N(d, i => $"a{i} --> b{i}\n"),
        ["block in one column"] = d => "block-beta\n" + N(d, i => $"block:g{i}\ncolumns 1\na{i}\nb{i}\n") + N(d, _ => "end\n") + N(d - 1, i => $"a{i} -- \"t\" --> b{i + 1}\n"),
        ["sequence loop"] = d => "sequenceDiagram\n" + N(d, i => $"loop x{i}\nA->>B: y\nB->>A: z\n") + N(d, _ => "end\n"),
        ["sequence alt in par"] = d => "sequenceDiagram\n" + N(d, i => i % 2 == 0 ? $"alt x{i}\nA->>B: y\nelse z\nB->>A: q\n" : $"par x{i}\nA->>B: y\nand z\nB->>A: q\n") + N(d, _ => "end\n"),
        ["zenuml if in while"] = d => "zenuml\n" + N(d, i => i % 2 == 0 ? "if(x) {\nA.b()\n" : "while(y) {\nB.c()\n") + N(d, _ => "}\n"),
        ["zenuml calls"] = d => "zenuml\n" + N(d, i => $"A{i % 3}.m{i}() {{\nB.n()\n") + N(d, _ => "}\n"),
        ["railroad repetition"] = d => "railroad-ebnf-beta\na = " + N(d, _ => "{ b , ") + "c" + N(d, _ => " }") + " ;\n",
        ["railroad choice"] = d => "railroad-ebnf-beta\na = " + N(d, _ => "( b | ") + "c" + N(d, _ => " )") + " ;\n",
        ["railroad option in choice"] = d => "railroad-ebnf-beta\na = " + N(d, _ => "( b | [ ") + "c" + N(d, _ => " ] )") + " ;\n",
        ["mindmap"] = d => "mindmap\n" + N(d, i => new string(' ', i + 1) + $"a{i}\n" + new string(' ', i + 2) + $"b{i}\n"),
        ["ishikawa"] = d => "ishikawa-beta\n" + N(d, i => new string(' ', i + 1) + $"a{i}\n" + (i > 0 ? new string(' ', i + 1) + $"b{i}\n" : "")),
        ["treemap"] = d => "treemap-beta\n" + N(d, i => new string(' ', i) + $"\"n{i}\"\n" + new string(' ', i + 1) + $"\"l{i}\": 5\n"),
        ["treeView"] = d => "treeView-beta\n" + N(d, i => new string(' ', i + 1) + $"\"a{i}\"\n" + new string(' ', i + 2) + $"\"b{i}\"\n"),
        ["json objects"] = d => "json\n" + N(d, i => $"{{\"k{i}\":1,\"a\":") + "1" + N(d, _ => "}"),
        ["json objects in arrays"] = d => "json\n" + N(d, i => i % 2 == 0 ? "[1,[2,3]," : "{\"k\":[1],\"a\":") + "1" + N(d, i => (d - 1 - i) % 2 == 0 ? "]" : "}"),
        ["yaml with references"] = d => "yaml\n" + N(d, i => new string(' ', i) + $"k{i}: &r{i}\n" + new string(' ', i + 1) + $"a{i}: {(i > 0 ? $"*r{i - 1}" : "1")}\n"),
    };
}

internal static class State {
    internal static string Code = "";
}
