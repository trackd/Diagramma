using System.Globalization;
using System.Text;

namespace Diagramma.Profiling;

/// <summary>
/// Hostile sources at the size caps: Mermaid 13's limits (50,000 characters, 10,000 nodes, 5,000 edges, 100 levels) and the
/// tighter per-type caps of deliberate-differences.json ("Size limits"). Each generator stops adding lines before the source
/// passes 50,000 characters, so a source is as large as the cap or the source limit allows.
/// </summary>
internal static class Generators {
    internal const int SourceLimit = 50_000, LabelLimit = 16_384;

    internal sealed record Case(string Id, string Type, string Source);

    internal static IEnumerable<Case> All() {
        foreach (var (type, cases) in Table()) {
            foreach (var (name, source) in cases)
                yield return new Case($"gen/{type}/{name}", type, source);
        }
    }

    private static string I(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>The header, then <paramref name="line"/>(0..) until <paramref name="count"/> lines or the source limit.</summary>
    /// With <paramref name="unbounded"/>, past the source limit too: pixels read a source of any length.
    private static string Lines(string header, int count, Func<int, string> line, string footer = "", bool unbounded = false) {
        var source = new StringBuilder(header);
        if (!header.EndsWith('\n'))
            source.Append('\n');
        for (int i = 0; i < count; i++) {
            string next = line(i);
            if (!unbounded && source.Length + next.Length + 1 + footer.Length > SourceLimit)
                break;
            source.Append(next).Append('\n');
        }
        return source.Append(footer).ToString();
    }

    /// <summary><paramref name="depth"/> opening lines, a body, and the closing lines.</summary>
    private static string Nest(string header, int depth, Func<int, string> open, string body, Func<int, string> close) {
        var source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < depth; i++)
            source.Append(open(i)).Append('\n');
        source.Append(body).Append('\n');
        for (int i = depth - 1; i >= 0; i--)
            source.Append(close(i)).Append('\n');
        return source.ToString();
    }

    private static string Long(int length) => new('x', length);
    private static string Hostile(int length) {
        var text = new StringBuilder(length);
        while (text.Length + 6 <= length)
            text.Append("<a b=\"");
        return text.ToString();
    }

    private static string Front(string layout, string header) => $"---\nconfig:\n  layout: {layout}\n---\n{header}";

    private static IEnumerable<(string Type, (string Name, string Source)[] Cases)> Table() {
        yield return ("flowchart", [
            ("nodes", Lines("flowchart TD", 10_000, i => I($"n{i}"))),
            ("edges", Lines("flowchart TD", 5_000, i => I($"n{i % 2000}-->n{((i * 7) + 1) % 2000}"))),
            ("chain", Lines("flowchart LR", 5_000, i => I($"n{i}-->n{i + 1}"))),
            ("tall", Lines("flowchart TD", 1_000, i => I($"n{i}-->n{i + 1}"))),
            ("deep", Nest("flowchart TD", 100, i => I($"subgraph g{i}"), "a-->b\nb-->c\nc-->a", _ => "end")),
            ("clusters", Lines("flowchart TD", 2_000, i => i % 10 == 0 ? I($"subgraph s{i / 10}\nn{i}-->n{i + 1}\nend") : I($"n{i}-->n{((i * 13) + 5) % 2000}"))),
            ("label", I($"flowchart TD\na[\"{Long(LabelLimit)}\"]-->b\n")),
            ("tidy", Lines(Front("tidy-tree", "flowchart TD"), 5_000, i => I($"n{i / 3}-->n{i + 1}"))),
            ("grid", Lines(Front("grid", "flowchart TD"), 5_000, i => I($"n{i % 2000}-->n{((i * 7) + 1) % 2000}"))),
            ("random", Random("flowchart TD", 10_000, 5_000, (a, b) => $"{a}-->{b}", n => n)),
            ("nodes-over", Lines("flowchart TD", 10_001, i => I($"n{i}"), unbounded: true)),
        ]);
        yield return ("swimlane", [
            ("lanes", Lines("swimlane LR", 1_000, i => i % 50 == 0 ? I($"subgraph L{i / 50}\nn{i}\nend") : I($"n{i - 1}-->n{i}"))),
            ("edges", Lines("swimlane LR\nsubgraph A\na0\nend\nsubgraph B\nb0\nend", 5_000, i => I($"n{i % 1000}-->n{((i * 7) + 1) % 1000}"))),
        ]);
        yield return ("class", [
            ("nodes", Lines("classDiagram", 10_000, i => I($"class C{i}"))),
            ("edges", Lines("classDiagram", 5_000, i => I($"C{i % 2000} <|-- C{((i * 7) + 1) % 2000}"))),
            ("members", Lines("classDiagram", 5_000, i => I($"C{i % 100} : +int m{i}()"))),
            ("namespaces", Lines("classDiagram", 3_000, i => i % 10 == 0 ? I($"namespace N{i} {{\nclass A{i}\nclass B{i}\n}}") : I($"A{i / 10 * 10} --> B{i * 7 / 10 * 10 % 3000}"))),
            ("tall", Lines("classDiagram\ndirection TB", 1_000, i => I($"C{i} --> C{i + 1}"))),
            ("label", I($"classDiagram\nclass A[\"{Long(LabelLimit)}\"]\nA --> B\n")),
            ("random", Random("classDiagram", 10_000, 5_000, (a, b) => $"{a} --> {b}", n => $"class {n}")),
        ]);
        yield return ("state", [
            ("nodes", Lines("stateDiagram-v2", 10_000, i => I($"s{i}"))),
            ("edges", Lines("stateDiagram-v2", 5_000, i => I($"s{i % 2000} --> s{((i * 7) + 1) % 2000}"))),
            ("tall", Lines("stateDiagram-v2", 1_000, i => I($"s{i} --> s{i + 1}"))),
            ("deep", Nest("stateDiagram-v2", 100, i => I($"state c{i} {{"), "[*] --> a\na --> b\nb --> [*]", _ => "}")),
            ("composites", Lines("stateDiagram-v2", 3_000, i => i % 10 == 0 ? I($"state c{i} {{\n a{i} --> b{i}\n}}") : I($"c{i / 10 * 10} --> c{i * 7 / 10 * 10 % 3000}"))),
            ("random", Random("stateDiagram-v2", 10_000, 5_000, (a, b) => $"{a} --> {b}", n => n)),
        ]);
        yield return ("er", [
            ("entities", Lines("erDiagram", 2_000, i => I($"E{i} {{\nint a\n}}"))),
            ("relations", Lines("erDiagram", 2_000, i => I($"E{i % 2000} ||--o{{ E{((i * 7) + 1) % 2000} : r"))),
            ("label", I($"erDiagram\nA ||--o{{ B : \"{Long(LabelLimit)}\"\n")),
            ("cap", Random("erDiagram", 10_000, 4_000, (a, b) => $"{a} ||--o{{ {b} : r", n => n)),
            ("over", Random("erDiagram", 10_000, 4_001, (a, b) => $"{a} ||--o{{ {b} : r", n => n)),
            ("grid-over", Random(Front("grid", "erDiagram"), 2_000, 2_001, (a, b) => $"{a} ||--o{{ {b} : r", n => n)),
        ]);
        yield return ("requirement", [
            ("definitions", Lines("requirementDiagram", 2_000, i => I($"requirement r{i} {{\nid: {i}\n}}"))),
            ("relations", Lines("requirementDiagram", 4_000, i => i < 1000 ? I($"element e{i} {{\n}}") : I($"e{i % 1000} - satisfies -> e{((i * 7) + 1) % 1000}"))),
            ("cap", Random("requirementDiagram", 10_000, 4_000, (a, b) => $"{a} - satisfies -> {b}", n => $"element {n} {{\n}}")),
            ("over", Random("requirementDiagram", 10_000, 4_001, (a, b) => $"{a} - satisfies -> {b}", n => $"element {n} {{\n}}")),
        ]);
        yield return ("architecture", [
            ("services", Lines("architecture-beta", 2_000, i => I($"service s{i}(server)[S]"))),
            ("edges", Lines("architecture-beta", 4_000, i => i < 1000 ? I($"service s{i}(server)[S]") : I($"s{i % 1000}:R -- L:s{((i * 7) + 1) % 1000}"))),
            ("random", RandomArchitecture(1_000, 4_000)),
            ("layered", Front("layered", RandomArchitecture(10_000, 5_000))),
            ("compass-over", Lines("architecture-beta", 2_001, i => I($"service s{i}(server)[S]"), unbounded: true)),
            ("groups", Lines("architecture-beta\ngroup g0(cloud)[G]", 2_000, i => i % 20 == 0 ? I($"group g{(i / 20) + 1}(cloud)[G] in g{i / 20}") : I($"service s{i}(server)[S] in g{(i / 20) + 1}"))),
        ]);
        yield return ("c4", [
            ("elements", Lines("C4Context", 10_000, i => I($"Person(p{i},\"P\")"))),
            ("relations", Lines("C4Context", 2_400, i => i < 400 ? I($"System(s{i},\"S\")") : I($"Rel(s{i % 400},s{((i * 7) + 1) % 400},\"u\")"))),
            ("loops", Lines("C4Context", 2_010, i => i < 10 ? I($"System(s{i},\"S\")") : I($"Rel(s{i % 10},s{(i + 1) % 10},\"u\")"))),
            ("column", Lines("C4Context", 4_000, i => i < 2_000 ? I($"System(s{i},\"S\")") : I($"Rel(s{i % 2000},s{i * 997 % 2000},\"u\")"))),
            ("deep", Nest("C4Context", 100, i => I($"Boundary(b{i},\"B\") {{"), "System(a,\"A\")\nSystem(b,\"B\")\nRel(a,b,\"u\")", _ => "}")),
        ]);
        yield return ("block", [
            ("blocks", Lines("block-beta\ncolumns 8", 1_000, i => I($"b{i}"))),
            ("edges", Lines("block-beta\ncolumns 8", 1_250, i => i < 1000 ? I($"b{i}") : I($"b{i % 1000} --> b{((i * 7) + 1) % 1000}"))),
            ("nested", NestedBlocks(830, 250)),
            ("deep", Nest("block-beta", 100, i => I($"block:g{i}"), "a b c", _ => "end")),
        ]);
        yield return ("sequence", [
            ("tall", Lines("sequenceDiagram", 5_000, i => I($"a->>b: m{i}"))),
            ("messages", Lines("sequenceDiagram", 5_000, i => I($"p{i % 50}->>p{((i * 7) + 1) % 50}: m"))),
            ("participants", Lines("sequenceDiagram", 5_000, i => I($"participant p{i}"))),
            ("deep", Nest("sequenceDiagram", 100, i => I($"loop l{i}"), "a->>b: m", _ => "end")),
            ("notes", Lines("sequenceDiagram", 5_000, i => i % 2 == 0 ? I($"Note over p{i % 20}: n") : I($"p{i % 20}->>p{(i + 1) % 20}: m"))),
        ]);
        yield return ("gantt", [
            ("tasks", Lines("gantt\ndateFormat YYYY-MM-DD\nsection S", 5_000, i => I($"t{i} :t{i}, 2024-01-01, {1 + (i % 30)}d"))),
        ]);
        yield return ("git", [
            ("commits", Lines("gitGraph", 5_000, _ => "commit")),
            ("branches", Lines("gitGraph", 10_000, i => (i % 3) switch { 0 => I($"branch b{i}"), 1 => "commit", _ => "checkout main" })),
        ]);
        yield return ("mindmap", [
            ("wide", Lines("mindmap\nroot", 5_000, i => I($"  n{i}"))),
            ("deep", Lines("mindmap", 100, i => new string(' ', i + 1) + I($"n{i}"))),
            ("tree", Lines("mindmap\nroot", 5_000, i => new string(' ', 2 + (i % 8)) + I($"n{i}"))),
            ("tidy", Lines(Front("tidy-tree", "mindmap\nroot"), 5_000, i => new string(' ', 2 + (i % 8)) + I($"n{i}"))),
        ]);
        yield return ("timeline", [
            ("events", Lines("timeline", 2_500, i => I($"{i} : e"))),
        ]);
        yield return ("journey", [
            ("tasks", Lines("journey\nsection S", 5_000, i => I($"t{i}: 3: A"))),
        ]);
        yield return ("kanban", [
            ("items", Lines("kanban\ncol[C]", 10_000, i => i % 100 == 0 ? I($"c{i}[C]") : I($"  t{i}[T]"))),
        ]);
        yield return ("pie", [
            ("slices", Lines("pie", 32, i => I($"\"s{i}\" : {1 + (i % 9)}"))),
        ]);
        yield return ("packet", [
            ("fields", Lines("packet", 64, i => I($"{i * 64}-{(i * 64) + 63}: \"{Long(200)}\""))),
        ]);
        yield return ("quadrant", [
            ("points", Lines("quadrantChart", 60, i => I($"p{i}: [0.{i % 10}, 0.{i / 10 % 10}]"))),
        ]);
        yield return ("radar", [
            ("axes", "radar-beta\naxis " + string.Join(", ", Enumerable.Range(0, 32).Select(i => I($"a{i}"))) + "\ncurve c{" + string.Join(",", Enumerable.Range(0, 32).Select(i => (i % 9).ToString(CultureInfo.InvariantCulture))) + "}\n"),
            ("curves", Lines("radar-beta\naxis a, b, c, d, e", 64, i => I($"curve c{i}{{1,2,3,4,5}}"))),
        ]);
        yield return ("sankey", [
            ("flows", Lines("sankey-beta", 128, i => I($"n{i % 32},n{(((i * 7) + 1) % 32) + 32},{1 + (i % 9)}"))),
        ]);
        yield return ("treemap", [
            ("leaves", Lines("treemap-beta\n\"root\"", 10_000, i => i % 100 == 0 ? I($"  \"g{i}\"") : I($"    \"l{i}\": {1 + (i % 9)}"))),
            ("deep", Lines("treemap-beta", 100, i => new string(' ', i) + (i == 99 ? "\"leaf\": 1" : I($"\"g{i}\"")))),
        ]);
        yield return ("xychart", [
            ("points", "xychart\nx-axis [" + string.Join(",", Enumerable.Range(0, 64).Select(i => I($"\"{i}\""))) + "]\n" + string.Concat(Enumerable.Range(0, 8).Select(s => "line [" + string.Join(",", Enumerable.Range(0, 64).Select(i => (i * s % 97).ToString(CultureInfo.InvariantCulture))) + "]\n"))),
        ]);
        yield return ("cynefin", [
            ("items", Lines("cynefin\ncomplex", 10_000, i => I($"  \"i{i}\""))),
            ("hostile", "cynefin\ncomplex\n  " + Hostile(SourceLimit - 20) + "\n"),
            ("hostile-quoted", "cynefin\ncomplex\n  \"" + Hostile(LabelLimit).Replace("\"", "'", StringComparison.Ordinal) + "\"\n"),
            ("hostile-lines", Lines("cynefin\ncomplex", 10_000, _ => "  <a b=\"")),
            ("hostile-many", Lines("cynefin\ncomplex", 5_000, _ => "  \"<a b=\"")),
        ]);
        yield return ("railroad", [
            ("rules", Lines("railroad-ebnf", 5_000, i => I($"r{i} = \"a\" | r{(i + 1) % 5000} ;"))),
            ("hostile", "railroad-ebnf\nr = " + Hostile(SourceLimit - 30) + "\n"),
            ("hostile-lines", Lines("railroad-ebnf", 10_000, _ => "<a b=\"")),
            ("hostile-quoted", "railroad-ebnf\nr = \"" + Hostile(LabelLimit).Replace("\"", "'", StringComparison.Ordinal) + "\" ;\n"),
            ("hostile-title", "railroad-ebnf\ntitle \"" + Hostile(LabelLimit) + "\"\nr = \"a\" ;\n"),
            ("deep", "railroad-ebnf\nr = " + new string('(', 100) + "\"a\"" + new string(')', 100) + " ;\n"),
            ("abnf", Lines("railroad-abnf", 5_000, i => I($"r{i} = \"a\" / r{(i + 1) % 5000} ;"))),
            ("peg", Lines("railroad-peg", 5_000, i => I($"R{i} <- \"a\" / R{(i + 1) % 5000} ;"))),
        ]);
        yield return ("eventmodeling", [
            ("frames", Lines("eventmodeling", 99, i => (i % 3) switch { 0 => I($"tf {i + 1:00} ui U{i}"), 1 => I($"tf {i + 1:00} cmd C{i}"), _ => I($"tf {i + 1:00} evt E{i}") })),
        ]);
        yield return ("ishikawa", [
            ("wide", Lines("ishikawa\nProblem", 10_000, i => i % 20 == 0 ? I($"    C{i}") : I($"        c{i}"))),
            ("deep", Lines("ishikawa\nProblem", 100, i => new string(' ', 4 * (i + 1)) + I($"c{i}"))),
        ]);
        yield return ("json", [
            ("array", "json\n[" + string.Join(",", Enumerable.Range(0, 9_000).Select(i => (i % 10).ToString(CultureInfo.InvariantCulture))) + "]\n"),
            ("deep", "json\n" + new string('[', 100) + "1" + new string(']', 100) + "\n"),
            ("objects", "json\n{" + string.Join(",", Enumerable.Range(0, 4_000).Select(i => I($"\"k{i}\":{i % 10}"))) + "}\n"),
        ]);
        yield return ("yaml", [
            ("list", Lines("yaml\nitems:", 10_000, i => I($"  - {i}"))),
        ]);
        yield return ("treeview", [
            ("wide", Lines("treeView", 10_000, i => i % 50 == 0 ? I($"  d{i}/") : I($"    f{i}"))),
            ("deep", Lines("treeView", 100, i => new string(' ', 2 * (i + 1)) + I($"d{i}/"))),
        ]);
        yield return ("usecase", [
            ("cases", Lines("usecase\nactor A", 5_000, i => I($"A --> U{i}"))),
        ]);
        yield return ("venn", [
            ("sets", Lines("venn-beta", 32, i => I($"set S{i}"))),
        ]);
        yield return ("wardley", [
            ("components", Lines("wardley", 5_000, i => I($"component C{i} [0.{i % 100:00}, 0.{i / 100 % 100:00}]"))),
            ("links", Lines("wardley", 5_000, i => i < 1000 ? I($"component C{i} [0.{i % 100:00}, 0.{i / 10 % 100:00}]") : I($"C{i % 1000}->C{((i * 7) + 1) % 1000}"))),
        ]);
        yield return ("zenuml", [
            ("messages", Lines("zenuml", 5_000, i => I($"A{i % 50}->A{((i * 7) + 1) % 50}: m"))),
            ("deep", Nest("zenuml", 100, i => I($"if(c{i}) {{"), "A->B: m", _ => "}")),
        ]);
        yield return ("agentflow", [
            ("steps", Lines("agentflow", 5_000, i => I($"s{i} --> s{i + 1}"))),
            ("random", Random("agentflow", 10_000, 4_000, (a, b) => $"{a} --> {b}", n => n)),
        ]);
    }

    /// <summary>
    /// Services joined by edges between random services and sides, laid out by the compass engine (architecture's own). Past the
    /// 50,000 characters of the cell path, as pixels read a source of any length: 4,000 edges took about a minute to route.
    /// </summary>
    private static string RandomArchitecture(int services, int edges) {
        var source = new StringBuilder("architecture-beta\n");
        for (int i = 0; i < services; i++)
            source.Append(I($"service s{i}(server)[S]\n"));
        uint seed = 1;
        // The high bits: the low two repeat every four numbers, which gave every edge the same sides.
        int Next(int n) {
            return (int)((seed = (seed * 1103515245) + 12345) >> 16) % n;
        }

        const string Sides = "LRTB";
        for (int i = 0; i < edges; i++) {
            int a = Next(services), b = Next(services);
            if (a == b)
                b = (b + 1) % services;
            source.Append(I($"s{a}:{Sides[Next(4)]} -- {Sides[Next(4)]}:s{b}\n"));
        }
        return source.ToString();
    }

    /// <summary>
    /// <paramref name="nodes"/> declared nodes with short ids, then <paramref name="edges"/> edges between random ones: the worst
    /// case for the graph layouts at the counts, a little over 50,000 characters at Mermaid's limits.
    /// </summary>
    private static string Random(string header, int nodes, int edges, Func<string, string, string> edge, Func<string, string> node) {
        var source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < nodes; i++)
            source.Append(node(Id(i))).Append('\n');
        uint seed = 1;
        int Next(int n) {
            return (int)((seed = (seed * 1103515245) + 12345) % 2147483648u % (uint)n);
        }

        for (int i = 0; i < edges; i++) {
            int a = Next(nodes), b = Next(nodes);
            if (a == b)
                b = (b + 1) % nodes;
            source.Append(edge(Id(a), Id(b))).Append('\n');
        }
        return source.ToString();

        static string Id(int i) {
            const string Digits = "abcdefghijklmnopqrstuvwxyz0123456789";
            var id = new StringBuilder("x").Append(Digits[i % 26]);
            for (i /= 26; i > 0; i /= 36)
                id.Append(Digits[i % 36]);
            return id.ToString();
        }
    }

    /// <summary>Composite blocks of ten, nested two deep, with edges between blocks of different composites.</summary>
    private static string NestedBlocks(int blocks, int edges) {
        var source = new StringBuilder("block-beta\ncolumns 4\n");
        int made = 0, group = 0;
        while (made < blocks) {
            source.Append(I($"block:o{group}:2\n  block:i{group}\n"));
            for (int k = 0; k < 10 && made < blocks; k++, made++)
                source.Append(I($"    b{made}\n"));
            source.Append("  end\nend\n");
            group++;
        }
        for (int i = 0; i < edges; i++)
            source.Append(I($"b{i * 37 % blocks} --> b{((i * 113) + 11) % blocks}\n"));
        return source.ToString();
    }
}
