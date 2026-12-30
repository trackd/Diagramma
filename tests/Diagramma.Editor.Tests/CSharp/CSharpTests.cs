using Diagramma.Editor.Tests.Edits;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Diagramma.Editor.Tests.CSharp;

/// <summary>The C# the editor writes for each source is compiled and run, and its diagram has to mean the same.</summary>
public sealed partial class CSharpTests {
    private const string TrustedAssemblies = "TRUSTED_PLATFORM_ASSEMBLIES";
    private static readonly string[] BuilderTypes = ["flowchart", "sequence", "class", "state", "er", "gantt", "pie", "xychart", "mindmap", "timeline", "journey", "kanban", "treeview", "treemap", "ishikawa", "eventmodeling", "railroad", "json", "zenuml", "git", "quadrant", "radar", "sankey", "packet", "venn", "cynefin", "wardley", "swimlane", "block", "architecture", "requirement", "c4", "usecase", "agentflow"];
    private static readonly Lazy<Program[]> Programs = new(Compile);

    /// <summary>What differs and why. Anything else is a fault, and one that no longer happens has to go.</summary>
    private static readonly Dictionary<string, (string Difference, string Why)> Known = new(StringComparer.Ordinal) {
        ["state tricky 0"] = ("missing: A [A] state in  | B [B] state in  | A --> B:  | B --> [*]end: ; added: A_2 [A] state in  | B_2 [B] state in  | B_2 --> [*]end:  | A_2 --> B: ",
            "Mermaid reads `A;` as a name of its own beside `A`. The builder gives them ids that this test cannot join."),
        ["class features 1"] = ("missing: +Map~string, | List&lt;int~&gt;; added: +Map&lt;string, | List&lt;int&gt;&gt;", "Mermaid leaves the ~ of a generic type with a comma as it is; the program writes the type that is meant."),
        ["treeview Fixtures/treeview.mmd"] = ("missing: ; added: Project", "Mermaid draws no title for a tree. The builder's names the drawing for screen readers."),
        ["railroad Templates/railroad/date.mmd"] = ("missing: ; added: Date", "Mermaid draws no title for a railroad diagram. The builder's names the drawing for screen readers."),
        ["railroad Templates/railroad/query.mmd"] = ("missing: ; added: Search", "The same."),
        ["xychart features 2"] = ("missing: one; added: ", "The builder has no labels for values. Raw has those of a later series; the first is needed as a call, and a comment says what it lost."),
        ["venn features 0"] = ("missing: Region     A  Two words  C  Size             Text; added: Region     A  Two_words  C  Size             Text", "The text output names a set in the head of its table by its id, which has no blank in the program."),
    };

    /// <summary>With these two lines <c>dotnet run</c> takes the file as it is. The version is the one of this build.</summary>
    private static readonly string Head = $"#:property TargetFramework=net10.0\n#:package Diagramma@{typeof(DiagramEditor).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]}\n\n";

    /// <summary>As <c>dotnet run</c> reads a file.</summary>
    private static readonly CSharpParseOptions AsFile = new CSharpParseOptions(LanguageVersion.Preview).WithFeatures([new("FileBasedProgram", "true")]);

    private sealed record Program(string Name, string Type, string Source, string Code, string[] Notes) {
        public Func<string>? Run { get; set; }
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("sequence")]
    [InlineData("class")]
    [InlineData("state")]
    [InlineData("er")]
    [InlineData("gantt")]
    [InlineData("pie")]
    [InlineData("xychart")]
    [InlineData("mindmap")]
    [InlineData("timeline")]
    [InlineData("journey")]
    [InlineData("kanban")]
    [InlineData("treeview")]
    [InlineData("treemap")]
    [InlineData("ishikawa")]
    [InlineData("eventmodeling")]
    [InlineData("railroad")]
    [InlineData("json")]
    [InlineData("zenuml")]
    [InlineData("git")]
    [InlineData("quadrant")]
    [InlineData("radar")]
    [InlineData("sankey")]
    [InlineData("packet")]
    [InlineData("venn")]
    [InlineData("cynefin")]
    [InlineData("wardley")]
    [InlineData("swimlane")]
    [InlineData("block")]
    [InlineData("architecture")]
    [InlineData("requirement")]
    [InlineData("c4")]
    [InlineData("usecase")]
    [InlineData("agentflow")]
    public void Program_BuildsTheSameDiagram(string type) {
        var faults = new List<string>();
        var known = new HashSet<string>(Known.Keys.Where(key => key.StartsWith(type + " ", StringComparison.Ordinal)), StringComparer.Ordinal);
        int count = 0;
        foreach (Program program in Programs.Value.Where(program => program.Type == type)) {
            count++;
            string key = $"{type} {program.Name}", built = "", difference;
            try {
                built = program.Run!();
                difference = Corpus.Parse(built).HasErrors ? "It has errors." : Different(Model(program.Source), Model(built)) + Different(Drawing(type, program.Source), Drawing(type, built));
            }
            catch (InvalidOperationException exception) {
                difference = exception.Message;
            }
            if (key.EndsWith(", CRLF", StringComparison.Ordinal) && Known.TryGetValue(key[..^6], out (string Difference, string) same) && same.Difference == difference)
                continue;
            if (Known.TryGetValue(key, out (string Difference, string Why) expected) && expected.Difference == difference)
                known.Remove(key);
            else if (difference.Length > 0)
                faults.Add($"{key}\n{difference}\n{built}\n{program.Code}");
        }
        Assert.True(count > 0);
        Assert.True(faults.Count == 0, $"{faults.Count} of {count}:\n{string.Join("\n----\n", faults)}");
        Assert.True(known.Count == 0, "No longer different: " + string.Join(", ", known));
    }

    [Fact]
    public void Program_OfATypeWithoutBuilder_HoldsTheSource() {
        int count = 0;
        foreach (Program program in Programs.Value.Where(program => !BuilderTypes.Contains(program.Type))) {
            count++;
            Assert.Equal(program.Source.TrimEnd('\n'), program.Run!());
            Assert.Contains("no builder", Assert.Single(program.Notes), StringComparison.Ordinal);
        }
        Assert.True(count > 0);
    }

    [Fact]
    public void Program_ReadsAsAPersonWritesIt() {
        const string Source = """
            ---
            title: Orders
            config:
              theme: forest
            ---
            flowchart LR
              web-1[Web shop] -->|order| api{{API}}
              subgraph back [Back end]
                api -.-> db[("SAY")]
                q
                r
              end
              classDef hot fill:#f00
              class web-1 hot
              style db fill:gold
            """;
        string expected = Head + """"
            using Diagramma.Mermaid;
            using Diagramma.Mermaid.Diagrams.Flowchart;
            using Diagramma.Mermaid.Syntax;

            // Save as a .cs file and run with dotnet run --file <file.cs>.
            var hot = new MermaidStyle { Fill = 0xff0000 };
            var diagram = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
                .Settings(new MermaidSettings { Theme = MermaidTheme.Forest })
                .Title("Orders")
                .Node("web-1", "Web shop")
                .Subgraph("back", "Back end", back => back
                    .Node("api", "API", FlowchartNodeShape.Hexagon)
                    .Database("db", """Say "hi" now""")
                    .Nodes("q", "r"))
                .Edge("web-1", "api", "order")
                .Edge("api", "db", arrow: FlowchartArrow.Dotted)
                .Style(hot, "web-1")
                .Style(new MermaidStyle { Fill = 0xffd700 }, "db");

            File.WriteAllText("diagram.svg", diagram.ToSvg());

            """";
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp(Source.Replace("SAY", "Say #quot;hi#quot; now", StringComparison.Ordinal)));
        Assert.Equal(expected, answer.RootElement.GetProperty("code").GetString());
        Assert.Empty(answer.RootElement.GetProperty("notes").EnumerateArray());
    }

    /// <summary>A class is one variable that all its nodes share; the last class wins, also where two nodes have them the other way round, and `style` wins over all.</summary>
    [Fact]
    public void Program_NamesTheStylesThatNodesShare() {
        const string Source = """
            flowchart LR
              A:::hot --> B:::hot --> C & D
              class C,D hot,big
              class E big
              class E hot
              style A fill:#00f
              linkStyle 0,1 stroke:#0a0
              classDef hot fill:#f00,color:#fff
              classDef big stroke-width:4px,fill:#ff0
              classDef unused fill:#123456
              E
            """;
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp(Source));
        string code = answer.RootElement.GetProperty("code").GetString()!;
        Assert.Contains("""
            var line = new MermaidStyle { Stroke = 0x00aa00 };
            var hot = new MermaidStyle { Fill = 0xff0000, Text = 0xffffff };
            var big = new MermaidStyle { Fill = 0xffff00, StrokeWidth = 4 };
            var diagram
            """, code, StringComparison.Ordinal);
        Assert.Contains("""
                .Style(hot, "A", "B", "C", "D")
                .Style(big, "C", "D", "E")
                .Style(hot, "E")
                .Style(new MermaidStyle { Fill = 0x0000ff }, "A");
            """, code, StringComparison.Ordinal);
        Assert.Contains("arrow: new FlowchartArrow { Style = line }", code, StringComparison.Ordinal);
        Assert.Empty(answer.RootElement.GetProperty("notes").EnumerateArray());
    }

    /// <summary>A class that the builder cannot say stays in Raw, with those that it wins over; one it loses to does not.</summary>
    [Fact]
    public void Program_KeepsOtherClassesInRaw() {
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp("flowchart LR\n A:::hot\n class A odd\n class B odd\n class B big\n B\n classDef hot fill:#f00\n classDef big fill:#0f0\n classDef odd fill:#00f,rx:9px"));
        string code = answer.RootElement.GetProperty("code").GetString()!;
        Assert.Contains(".Style(big, \"B\")", code, StringComparison.Ordinal);
        Assert.Contains("classDef hot fill:#f00", code, StringComparison.Ordinal);
        Assert.Contains("class A hot", code, StringComparison.Ordinal);
        Assert.DoesNotContain("classDef big", code, StringComparison.Ordinal);
    }

    /// <summary>Plain arrows in a row are one call, comments stay above what they are about, and a long part has a variable.</summary>
    [Fact]
    public void Program_KeepsCommentsAndNamesLongParts() {
        string steps = string.Concat(Enumerable.Range(1, 13).Select(step => $"    s{step}[Step {step}]\n"));
        string source = $"flowchart TD\n  %% how it goes\n  Cart --> Pay --> Ship\n  subgraph Back office\n{steps}  end\n  %% the slow part\n  Pay -->|slip| s1\n  s1 --> s2\n";
        string expected = Head + $$"""
            using Diagramma.Mermaid;

            // Save as a .cs file and run with dotnet run --file <file.cs>.
            var diagram = MermaidDiagram.Flowchart()
                .Nodes("Cart", "Pay", "Ship");

            var backOffice = diagram.InSubgraph("Back office")
            {{string.Join("\n", Enumerable.Range(1, 13).Select(step => $"    .Node(\"s{step}\", \"Step {step}\")"))}};

            // how it goes
            diagram
                .Path("Cart", "Pay", "Ship")
                // the slow part
                .Edge("Pay", "s1", "slip")
                .Edge("s1", "s2");

            File.WriteAllText("diagram.svg", diagram.ToSvg());

            """;
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp(source));
        Assert.Equal(expected, answer.RootElement.GetProperty("code").GetString());

        using var small = JsonDocument.Parse(engine.CSharp("stateDiagram-v2\n  [*] --> Draft\n  Draft --> Sent\n  Sent --> Paid\n  Paid --> [*]\n"));
        Assert.Contains("StateDiagram()\n    .Start(\"Draft\")\n    .Path(\"Draft\", \"Sent\", \"Paid\")\n    .End(\"Paid\");\n", small.RootElement.GetProperty("code").GetString(), StringComparison.Ordinal);
    }

    /// <summary>Each comment names a word of the line below it, in the source and then in the program.</summary>
    [Theory]
    [InlineData("sequenceDiagram\n  %% Ann\n  participant A as Ann\n  %% Bob\n  actor B as Bob\n  %% hello\n  A->>B: hello\n  %% ready\n  alt ready\n    %% yes\n    B-->>A: yes\n  else busy\n    %% later\n    B-->>A: later\n  end\n  %% thinks\n  Note over A: thinks")]
    [InlineData("classDiagram\n  %% Order\n  class Order {\n    %% Id\n    +int Id\n    %% Pay\n    +Pay()\n  }\n  %% Line\n  class Line\n  %% has\n  Order --> Line : has\n  %% remember\n  note for Order \"remember\"")]
    [InlineData("erDiagram\n  %% ORDER\n  ORDER {\n    int id PK\n    %% total\n    int total\n  }\n  %% places\n  CUSTOMER ||--o{ ORDER : places")]
    [InlineData("gantt\n  dateFormat YYYY-MM-DD\n  %% Build\n  section Build\n  %% code\n  Write :code, 2026-01-05, 5d\n  %% test\n  Try it :test, after code, 3d")]
    [InlineData("pie\n  %% Paid\n  \"Paid\" : 42\n  %% Open\n  \"Open\" : 8")]
    [InlineData("xychart\n  %% Month\n  x-axis Month [Jan, Feb]\n  %% sales\n  bar sales [1, 2]\n  %% costs\n  line costs [2, 1]")]
    public void Program_KeepsCommentsAboveWhatTheyAreAbout(string source) {
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp(source));
        string[] lines = answer.RootElement.GetProperty("code").GetString()!.Split('\n');
        string[] said = [.. source.Split('\n').Where(line => line.TrimStart().StartsWith("%%", StringComparison.Ordinal)).Select(line => line.Trim(' ', '%'))];
        foreach (string word in said) {
            int at = Array.FindIndex(lines, line => line.Trim() == "// " + word);
            Assert.True(at >= 0 && lines[at + 1].Contains(word, StringComparison.Ordinal), $"{word}:\n{string.Join('\n', lines)}");
        }
    }

    private static string Folder([System.Runtime.CompilerServices.CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    /// <summary>
    /// The page says what every program of the corpus does without a builder's call. After a change, run this test with
    /// DIAGRAMMA_WRITE_FALLBACKS=1 to write the page, and read what is new on it.
    /// </summary>
    [Fact]
    public void FallbackPage_IsCurrent() {
        string path = Path.Combine(Folder(), "..", "..", "..", "docs", "internal", "csharp-fallbacks.md");
        string page = File.ReadAllText(path).ReplaceLineEndings("\n");
        var table = new StringBuilder();
        foreach (IGrouping<string, Program> type in Programs.Value.GroupBy(program => program.Type).OrderBy(type => type.Key, StringComparer.Ordinal)) {
            _ = table.Append(System.Globalization.CultureInfo.InvariantCulture, $"| **{type.Key}** | {type.Count(program => program.Notes.Length == 0)} of {type.Count()} | |\n");
            foreach (IGrouping<string, string> note in type.SelectMany(program => program.Notes.Distinct()).GroupBy(note => note).OrderByDescending(note => note.Count()).ThenBy(note => note.Key, StringComparer.Ordinal))
                _ = table.Append(System.Globalization.CultureInfo.InvariantCulture, $"| | {note.Count()} | {note.Key.Replace("|", "\\|", StringComparison.Ordinal)} |\n");
        }
        const string Rule = "|---|---|---|\n";
        string expected = page[..(page.IndexOf(Rule, StringComparison.Ordinal) + Rule.Length)] + table;
        if (Environment.GetEnvironmentVariable("DIAGRAMMA_WRITE_FALLBACKS") == "1")
            File.WriteAllText(path, expected);
        else
            Assert.Equal(expected, page);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("flowchart TD\n  a[")]
    public void Program_OfWhatMermaidCannotRead_IsNone(string source) {
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.CSharp(source));
        Assert.Equal("", answer.RootElement.GetProperty("code").GetString());
        Assert.Single(answer.RootElement.GetProperty("notes").EnumerateArray());
    }

    /// <summary>
    /// A diagram's text stays inside its string literals and comments, whatever closes one: the program that a reader copies runs nothing
    /// that the diagram chose (mdx-mermaid's CVE-2022-36036 is the like in JavaScript).
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nsubgraph g[\"{0}\"]\na[\"{0}\"] -->|\"{0}\"| b@{{ shape: rect, label: \"{0}\" }}\nend\nclick a href \"https://x.example/{0}\" \"{0}\"\nclick b call f({0})\nstyle a fill:{0}\nclassDef c {0}\n%% {0}")]
    [InlineData("---\ntitle: \"{0}\"\nconfig:\n  theme: \"{0}\"\n  fontFamily: \"{0}\"\n  themeVariables:\n    primaryColor: \"{0}\"\n    \"{0}\": x\n---\nflowchart LR\na --> b")]
    [InlineData("---\ntitle: '{0}'\nconfig:\n  other: '{0}'\n---\nflowchart LR\n{0} --> b\na{0}")]
    [InlineData("sequenceDiagram\ntitle {0}\nparticipant a as {0}\nactor {0}\nbox {0}\nparticipant c\nend\na->>c: {0}\nNote over a,c: {0}\nloop {0}\na->>{0}: x\nend\nlink a: {0} @ {0}")]
    [InlineData("classDiagram\nclass A[\"{0}\"] {{\n+{0} name\n+run({0}) {0}\n<<{0}>>\n}}\nA \"{0}\" --> \"{0}\" B : {0}\nnote for A \"{0}\"\nclass `{0}`\nnamespace {0} {{\nclass C\n}}")]
    [InlineData("stateDiagram-v2\nstate \"{0}\" as a\na --> b : {0}\nnote right of a : {0}\nstate {0} {{\nc --> d\n}}\nb: {0}")]
    [InlineData("erDiagram\nA[\"{0}\"] {{\nstring name PK \"{0}\"\n{0} x\n}}\nA ||--o{{ B : \"{0}\"\n\"{0}\" ||--|| B : {0}")]
    [InlineData("gantt\ntitle {0}\ndateFormat YYYY-MM-DD\naxisFormat {0}\nsection {0}\n{0} :a, 2026-01-01, 2d\nx :{0}, after a, 1d\nexcludes {0}")]
    [InlineData("pie title {0}\n\"{0}\" : 3\n'{0}' : 4")]
    [InlineData("xychart-beta\ntitle \"{0}\"\nx-axis \"{0}\" [\"{0}\", b]\ny-axis \"{0}\" 0 --> 9\nbar \"{0}\" [1, 2]")]
    [InlineData("mindmap\n  root(({0}))\n    {0}")]
    public void Program_KeepsTheTextOfADiagramInItsLiterals(string source) {
        using var engine = new EditorEngine();
        source = source.Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
        string[] lines = source.Split('\n');
        int written = 0;
        foreach (string text in (string[])["\"); Evil(); //", "\\\"); Evil(); //", "\"\"\"); Evil(); //", "\"\"\"\"\"\"); Evil(); //", "#quot;); Evil(); //", "#quot;#quot;#quot;); Evil(); //", "\\", "\\u0022); Evil(); //",
            "x\u2028Evil();", "x\u2029Evil();", "x\u0085Evil();", "x#8232;Evil();", "x#133;Evil();", "x\rEvil();", "x<br>Evil();", "x\\nEvil();", "*/ Evil(); /*", "{Evil()}", "{{Evil()}}", "$\"{Evil()}\"", "'); Evil(); //",
            "a\"\"\"\nEvil();\n\"\"\"b", "\nEvil();", "#10;Evil();", "x\fEvil();", "\\\nEvil();"])
            // Each line by itself too: a whole diagram is often refused for one of them.
            for (int line = -1; line < lines.Length; line++)
                written += ReadsAsCSharp(engine.CSharp(string.Join('\n', lines.Select((one, i) => one.Replace("{0}", line < 0 || i == line ? text : "plain", StringComparison.Ordinal))))).Length > 0 ? 1 : 0;
        Assert.True(written > lines.Length, $"{written} programs");
    }

    /// <summary>Whatever the text in a diagram is, the program is C#. Whether it compiles is for the sources that make sense.</summary>
    internal static string ReadsAsCSharp(byte[] json) {
        using var answer = JsonDocument.Parse(json);
        string code = answer.RootElement.GetProperty("code").GetString()!;
        Assert.DoesNotContain(answer.RootElement.GetProperty("notes").EnumerateArray(), note => note.GetString()!.Contains("could not be written", StringComparison.Ordinal));
        if (code.Length > 0)
            Assert.StartsWith(Head + "using ", code, StringComparison.Ordinal);
        SyntaxTree tree = CSharpSyntaxTree.ParseText(code, AsFile);
        Microsoft.CodeAnalysis.Diagnostic? fault = tree.GetDiagnostics().FirstOrDefault(fault => fault.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        Assert.True(fault is null, $"{fault}\n{code}");
        Assert.Equal(code.Length > 0 ? 2 : 0, tree.GetRoot().DescendantTrivia(descendIntoTrivia: true).Count(trivia => trivia.IsDirective));
        Assert.DoesNotContain(tree.GetRoot().DescendantTokens(), token => token.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.IdentifierToken) && token.ValueText == "Evil");
        return code;
    }

    private static string Different(List<string> expected, List<string> actual) {
        var rest = new List<string>(actual);
        List<string> missing = expected.FindAll(line => !rest.Remove(line));
        return missing.Count + rest.Count == 0 ? "" : $"missing: {string.Join(" | ", missing)}; added: {string.Join(" | ", rest)}";
    }

    /// <summary>What the designer sees, with the names as the builder makes ids of them.</summary>
    private static List<string> Model(string source) {
        var model = new SourceModel(Corpus.Parse(source), forCode: true);
        var lines = new List<string> { "direction " + model.Direction };
        foreach (Element box in model.Elements.Concat(model.Groups))
            // A builder says `Box<T>` with a label.
            lines.Add($"{Name(box.Id)} [{(model.Type == "class" ? box.Label.Split('<')[0] : box.Label)}] {box.Kind} in {Name(box.Group ?? "")}");
        foreach (Link link in model.Links) {
            // Nothing can be called `connectors` in an agentflow, and an edge to it is not drawn.
            if (model.Type != "agentflow" || (link.From != "connectors" && link.To != "connectors"))
                lines.Add(Relation(link));
        }
        return lines;

        // `a --* b` and `b *-- a` are one relation, and so are two spellings of one cardinality.
        string Relation(Link link) {
            string from = Name(link.From), to = Name(link.To), kind = link.Kind;
            if (model.Type == "er") {
                var relation = link.Node.As<EntityRelationship>();
                kind = $"{relation.FromCardinality} {(relation.IsIdentifying ? "--" : "..")} {relation.ToCardinality}";
            }
            else if (model.Type == "class" && string.CompareOrdinal(from, to) > 0) {
                char[] turned = [.. kind.Reverse().Select(c => c switch { '<' => '>', '>' => '<', _ => c })];
                (from, kind, to) = (to, new string(turned), from);
            }
            return $"{from} {kind} {to}: {link.Label.Trim()}";
        }

        string Name(string id) => id.StartsWith("box@", StringComparison.Ordinal) ? "box" + model.Groups.FindIndex(group => group.Id == id) : id.StartsWith("[*]", StringComparison.Ordinal) ? id : NoId().Replace(id.Length > 0 && char.IsAsciiDigit(id[0]) ? "n" + id : id, "_").Trim('_').Replace("namespace_", "", StringComparison.Ordinal);
    }

    /// <summary>The words and the colours of the drawing, which have what the model has not: members, notes, classes and styles.</summary>
    private static List<string> Drawing(string type, string source) {
        using var engine = new EditorEngine();
        string svg = Page.Drawn(engine.Render(source, "")).Text("svg")
            .Replace("fill=\"#000000\" fill-opacity=\"0\"", "", StringComparison.Ordinal); // what nobody sees
        var found = new List<string>();
        // The builder's title also names the drawing for screen readers; a `title` statement does not in every type.
        string words = string.Concat(Text().Matches(svg).Select(text => text.Value));
        svg = Name().Replace(svg, name => words.Contains(name.Groups[1].Value, StringComparison.Ordinal) || name.Groups[1].Value.Split(' ').All(word => words.Contains(word, StringComparison.Ordinal)) ? "" : name.Value);
        foreach (Match text in Words().Matches(svg))
            found.AddRange(text.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        found.AddRange(Colors().Matches(svg).Select(color => color.Value).Distinct());
        // A chart is its places too, and its text output has them.
        if (type is not ("flowchart" or "swimlane" or "sequence" or "class" or "state" or "er" or "eventmodeling")) // an event model's text output has the numbers of the source
            // The text output lists the details of a card in the order of the source.
            found.AddRange(EditorEngine.Text(source, 120, false).Split(type == "kanban" ? [' ', '\n'] : ['\n']));
        // Mermaid turns the quotes in a written tag.
        return found.ConvertAll(word => word.Replace("&apos;", "&quot;", StringComparison.Ordinal).Replace('\'', '"'));
    }

    [GeneratedRegex("[^A-Za-z0-9_]+")]
    private static partial Regex NoId();

    [GeneratedRegex(">([^<>]+)</(?:text|tspan|title|desc)>")]
    private static partial Regex Words();

    [GeneratedRegex("<text.*?</text>", RegexOptions.Singleline)]
    private static partial Regex Text();

    [GeneratedRegex("<title[^>]*>([^<]*)</title>")]
    private static partial Regex Name();

    [GeneratedRegex("#[0-9a-fA-F]{6}\\b")]
    private static partial Regex Colors();

    /// <summary>Writes all programs and compiles them together: one compilation takes little more time than one program.</summary>
    private static Program[] Compile() {
        using var engine = new EditorEngine();
        var programs = new List<Program>();
        var trees = new List<SyntaxTree>();
        var unread = new List<string>();
        foreach ((string name, string type, string source) in (IEnumerable<(string, string, string)>)[.. Corpus.All, .. BuilderTypes.SelectMany(Own)]) {
            if (Corpus.Parse(source) is { HasErrors: true } faulty) {
                if (name.StartsWith("features", StringComparison.Ordinal))
                    unread.Add($"{type} {name}: {faulty.Diagnostics[0]}");
                continue;
            }
            using var answer = JsonDocument.Parse(engine.CSharp(source));
            string code = answer.RootElement.GetProperty("code").GetString()!;
            string[] notes = [.. answer.RootElement.GetProperty("notes").EnumerateArray().Select(note => note.GetString()!)];
            trees.Add(CSharpSyntaxTree.ParseText(Method(code, programs.Count), new CSharpParseOptions(LanguageVersion.Latest), name));
            programs.Add(new(name, type, source, code, notes));
        }
        Assert.True(unread.Count == 0, "Cannot be read:\n" + string.Join("\n", unread));
        MetadataReference[] references = [.. ((string)AppContext.GetData(TrustedAssemblies)!).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path))];
        var compilation = CSharpCompilation.Create("Programs", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var assembly = new MemoryStream();
        Microsoft.CodeAnalysis.Emit.EmitResult result = compilation.Emit(assembly);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Where(fault => fault.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).Take(20)
            .Select(fault => $"{fault}\n{fault.Location.SourceTree?.GetText().Lines[fault.Location.GetLineSpan().StartLinePosition.Line]}")));
        assembly.Position = 0;
        Assembly loaded = AssemblyLoadContext.Default.LoadFromStream(assembly);
        for (int i = 0; i < programs.Count; i++)
            programs[i].Run = loaded.GetType($"P{i}.Program")!.GetMethod("Run")!.CreateDelegate<Func<string>>();
        return [.. programs];
    }

    private static IEnumerable<(string, string, string)> Own(string type) => [
        .. Features.Of(type).Select((source, i) => ($"features {i}, CRLF", type, source.ReplaceLineEndings("\r\n"))),
        .. CorpusEditTests.Tricky(type).Select((source, i) => ($"tricky {i}", type, source)), .. Features.Of(type).Select((source, i) => ($"features {i}", type, source)),
    ];

    /// <summary>The program as a method that gives the diagram's source where the program writes its file.</summary>
    private static string Method(string code, int number) {
        Assert.StartsWith(Head, code, StringComparison.Ordinal);
        code = code[Head.Length..];
        int body = code.IndexOf("\n\n", StringComparison.Ordinal), end = code.LastIndexOf("File.WriteAllText", StringComparison.Ordinal);
        var text = new StringBuilder("using System; using System.Collections.Generic; using System.IO;\nnamespace P").Append(number).Append(" {\n").Append(code, 0, body);
        text.Append("\nstatic class Program { public static string Run() {\n").Append(code, body, end - body);
        return text.Append("return ").Append(code.AsSpan(end).Contains("diagram.To", StringComparison.Ordinal) ? "diagram.ToMermaid()" : "source").Append("; } } }\n").ToString();
    }
}
