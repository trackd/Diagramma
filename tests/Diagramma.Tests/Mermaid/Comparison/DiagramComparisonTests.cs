using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Comparison;

/// <summary><see cref="MermaidDiagram.Compare"/>: which part of the newer version each part of the older one is, for every type.</summary>
public sealed class DiagramComparisonTests {
    private static string List(string before, string after) => string.Join("; ", MermaidDiagram.Compare(before, after).Changes);

    [Theory]
    [InlineData("flowchart LR\nA[Start] --> B[Pay]", "flowchart LR\nA[Start] --> B[Pay by card]", "Changed Element Pay by card")]
    [InlineData("flowchart LR\nA --> B", "flowchart LR\nA --> B\nB -->|ok| C", "Added Element C; Added Link B --> C: ok")]
    [InlineData("flowchart LR\nA -->|yes| B", "flowchart LR\nA -->|no| B", "Changed Link A --> B: no")]
    [InlineData("flowchart LR\nA --> B", "flowchart LR\nA -.-> B", "Changed Link A --> B")]
    [InlineData("flowchart LR\nA[Pay]", "flowchart LR\nA(Pay)", "Changed Element Pay")]
    [InlineData("flowchart LR\nA --> B", "flowchart LR\nB --> A", "Removed Link A --> B; Added Link B --> A")]
    [InlineData("flowchart LR\nsubgraph g[Shop]\nA\nend\nB", "flowchart LR\nsubgraph g[Shop]\nB\nend\nA", "Moved Element B; Moved Element A")]
    [InlineData("flowchart LR\nsubgraph g[Shop]\nA\nend", "flowchart LR\nA", "Removed Group Shop; Moved Element A")]
    [InlineData("swimlane-beta LR\nsubgraph L1[One]\nA --> B\nend", "swimlane-beta LR\nsubgraph L1[One]\nA\nend\nsubgraph L2[Two]\nB\nend\nA --> B", "Added Group Two; Moved Element B")]
    [InlineData("agentflow\nflow f[\"F\"]\na[\"Ask\"] --> b[\"Do\"]\nend", "agentflow\nflow f[\"F\"]\na[\"Ask me\"] --> b[\"Do\"]\nend", "Changed Element Ask me")]
    [InlineData("classDiagram\nclass Order {\n+int id\n}\nOrder --> Customer : has", "classDiagram\nclass Order {\n+int id\n+pay()\n}\nOrder *-- Customer : has", "Changed Element Order; Added Member Order.pay; Changed Link Order --> Customer: has")]
    [InlineData("classDiagram\nnamespace N {\nclass X\n}", "classDiagram\nclass X", "Removed Group N; Moved Element X")]
    [InlineData("stateDiagram-v2\n[*] --> Idle\nIdle --> Busy : start", "stateDiagram-v2\n[*] --> Idle\nIdle --> Busy : go\nBusy --> [*]", "Changed Link Idle --> Busy: go; Added Element [*]; Added Link Busy --> [*]")]
    [InlineData("erDiagram\nCUSTOMER ||--o{ ORDER : places\nCUSTOMER {\nstring name\n}", "erDiagram\nCUSTOMER ||--|{ ORDER : places\nCUSTOMER {\nstring name\nint age\n}", "Changed Element CUSTOMER; Added Member CUSTOMER.age; Changed Link CUSTOMER --> ORDER: places")]
    [InlineData("architecture-beta\ngroup api(cloud)[API]\nservice s(server)[Server]", "architecture-beta\ngroup api(cloud)[API]\nservice s(disk)[Server] in api", "Changed Element Server")]
    [InlineData("block-beta\na[\"A\"] b space\na --> b", "block-beta\nb a[\"A\"]\na -- \"x\" --> b", "Moved Element b; Removed Element space; Changed Link A --> b: x")]
    [InlineData("C4Context\nPerson(u, \"User\")\nSystem(s, \"Core\")\nRel(u, s, \"Uses\")", "C4Context\nPerson(u, \"User\", \"A person\")\nSystem(s, \"Core\")\nRel(u, s, \"Uses\", \"HTTP\")", "Changed Element User; Changed Link User --> Core: Uses")]
    [InlineData("requirementDiagram\nrequirement r1 {\nid: 1\ntext: hello\n}\nelement e1 {\ntype: sim\n}\ne1 - satisfies -> r1", "requirementDiagram\nrequirement r1 {\nid: 1\ntext: hello you\n}\nelement e1 {\ntype: sim\n}\ne1 - verifies -> r1", "Changed Element r1; Changed Link e1 --> r1: verifies")]
    [InlineData("usecase-beta\nactor U\nU --> Pay", "usecase-beta\nactor U(\"User\")\nU --> Pay\nU --> Ship", "Changed Element User; Added Link User --> Ship; Added Element Ship")]
    [InlineData("mindmap\n  root((Plan))\n    One\n      a\n      b\n    Two", "mindmap\n  root((Plan))\n    First\n      a\n    Two\n      b", "Changed Element First; Moved Element b")]
    [InlineData("treeView-beta\n  src\n    a.cs\n    b.cs", "treeView-beta\n  src\n    b.cs\n  a.cs", "Moved Element a.cs")]
    [InlineData("ishikawa\nProblem\n  Cause\n    Sub", "ishikawa\nProblem\n  Reason\n    Sub\n    Other", "Changed Element Reason; Added Element Other")]
    [InlineData("treemap-beta\n\"A\"\n  \"x\": 10", "treemap-beta\n\"A\"\n  \"x\": 12\n  \"y\": 1", "Changed Element x; Added Element y")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nsection Build\nPlan :a1, 2024-01-01, 3d\nMake :after a1, 5d\nTest :2024-01-10, 2d", "gantt\ndateFormat YYYY-MM-DD\nsection Building\nPlan :a1, 2024-01-01, 4d\nTest :2024-01-10, 2d\nMake :after a1, 5d", "Changed Group Building; Changed Element Plan; Moved Element Test")]
    [InlineData("pie\n\"Dogs\" : 30\n\"Cats\" : 20", "pie\n\"Hounds\" : 30\n\"Cats\" : 25\n\"Birds\" : 5", "Changed Element Hounds; Changed Element Cats; Added Element Birds")]
    [InlineData("xychart-beta\nx-axis [jan, feb]\ny-axis \"Sales\" 0 --> 10\nbar [1, 2]", "xychart-beta\nx-axis [jan, feb, mar]\ny-axis \"Revenue\" 0 --> 10\nbar [1, 2, 4]", "Added Element mar; Changed Element Revenue; Changed Element bar")]
    [InlineData("gitGraph\ncommit id: \"a\"\nbranch dev\ncommit id: \"b\"\ncheckout main\nmerge dev", "gitGraph\ncommit id: \"a\"\ncommit id: \"b\"\nbranch dev\ncommit id: \"c\"\ncheckout main\nmerge dev tag: \"v1\"", "Moved Element b; Added Element c; Changed Element dev")]
    [InlineData("kanban\ntodo[Todo]\n  t1[Write]\n  t2[Draw]\ndone[Done]", "kanban\ntodo[Todo]\n  t2[Draw]@{ assigned: 'me' }\ndone[Done]\n  t1[Write]", "Changed Element Draw; Moved Element Write")]
    [InlineData("timeline\nsection S\n2002 : LinkedIn\n2004 : Facebook : Google", "timeline\nsection S\n2002 : LinkedIn : More\n2005 : Facebook : Google", "Added Element More; Changed Element 2005")]
    [InlineData("journey\nsection Go\nMake tea: 5: Me", "journey\nsection Go\nMake tea: 3: Me", "Changed Element Make tea")]
    [InlineData("json\n{ \"a\": 1, \"b\": [1, 2] }", "json\n{ \"a\": 2, \"b\": [1, 3, 2], \"c\": true }", "Changed Element a; Added Element 3; Added Element c")]
    [InlineData("radar-beta\naxis a[\"A\"], b[\"B\"]\ncurve x[\"X\"]{1, 2}", "radar-beta\naxis a[\"A\"], b[\"Bee\"]\ncurve x[\"X\"]{1, 3}", "Changed Element Bee; Changed Element X")]
    [InlineData("quadrantChart\nx-axis Low --> High\nquadrant-1 Good\nP: [0.1, 0.2]", "quadrantChart\nx-axis Lower --> High\nquadrant-1 Better\nP: [0.1, 0.3]", "Changed Element x-axis; Changed Element Better; Changed Element P")]
    [InlineData("sankey-beta\na,b,10\nb,c,5", "sankey-beta\na,b,12\nb,d,5", "Changed Link a --> b: 12; Removed Element c; Removed Link b --> c: 5; Added Element d; Added Link b --> d: 5")]
    [InlineData("venn-beta\nset A[\"Alpha\"]:20\nset B:10\nunion A,B:3", "venn-beta\nset A[\"Alef\"]:20\nset B:12\nunion A,B[\"both\"]:3", "Changed Element Alef; Changed Element B; Changed Element both")]
    [InlineData("wardley-beta\ncomponent Tea [0.5, 0.5]\ncomponent Cup [0.4, 0.5]\nTea -> Cup", "wardley-beta\ncomponent Tea [0.5, 0.6]\ncomponent Cup [0.4, 0.5]", "Changed Element Tea; Removed Link Tea --> Cup")]
    [InlineData("packet\n0-15: \"Source\"", "packet\n0-15: \"Source port\"\n16-31: \"More\"", "Changed Element Source port; Added Element More")]
    [InlineData("railroad-beta\nr = terminal(\"a\") ;", "railroad-beta\nr = terminal(\"b\") ;", "Changed Element r")]
    [InlineData("eventmodeling\ntf 01 ui Cart\ntf 02 cmd Add", "eventmodeling\ntf 01 ui Basket\ntf 02 cmd Add\ntf 03 evt Added", "Changed Element Basket; Added Element Added")]
    [InlineData("cynefin-beta\ncomplex\n \"x\"\nclear\n \"y\"", "cynefin-beta\ncomplex\n \"x\"\n \"y\"\nclear\n \"z\"", "Moved Element y; Added Element z")]
    [InlineData("zenuml\nA->B: hello\nA.pay(1) {\nB.do()\n}", "zenuml\nA->B: hello you\nA.pay(2) {\nB.do()\nC.x()\n}", "Changed Link A --> B: hello you; Changed Link A: pay; Added Element C; Added Link A --> C: x")]
    public void EachType_HasItsChanges(string before, string after, string changes) => Assert.Equal(changes, List(before, after));

    [Fact]
    public void Sequence_TellsAMovedMessageFromAChangedOne() => Assert.Equal(
        "Added Element C; Changed Link Alice --> B: Hello there; Added Link Alice --> C: new; Changed Group every week; Moved Link B --> Alice: ok; Changed Element done",
        List("""
            sequenceDiagram
              participant A as Alice
              A->>B: Hello
              B-->>A: ok
              loop every day
                A->>B: ping
                B-->>A: ok
              end
              Note over A,B: done
            """, """
            sequenceDiagram
              participant A as Alice
              participant C
              A->>B: Hello there
              B-->>A: ok
              A->>C: new
              loop every week
                B-->>A: ok
                A->>B: ping
              end
              Note over A: done
            """));

    /// <summary>All ids were written anew; the texts and the links are the same.</summary>
    [Fact]
    public void RenamedIds_AreChanges() => Assert.Equal("Changed Element Start; Changed Element Pay; Changed Element Ship",
        List("flowchart LR\na[Start] --> b[Pay]\nb --> c[Ship]", "flowchart LR\nn1[Start] --> n2[Pay]\nn2 --> n3[Ship]"));

    /// <summary>The same text with other links is another box.</summary>
    [Fact]
    public void SameTextWithOtherLinks_IsAnother() => Assert.Equal("Removed Element Pay; Removed Link A --> Pay; Added Element Pay; Added Link Pay --> A",
        List("flowchart LR\nA --> b[Pay]", "flowchart LR\nA\nc[Pay] --> A"));

    [Fact]
    public void RenamedClass_IsKnownByItsMembers() => Assert.Equal("Changed Element Purchase",
        List("classDiagram\nclass Order {\n+int id\n+pay()\n}\nOrder --> Customer", "classDiagram\nclass Purchase {\n+int id\n+pay()\n}\nPurchase --> Customer"));

    [Theory]
    [InlineData("+int total\n+pay()\n+old()", "+pay()\n+decimal total\n+ship()", "Changed Member A.total; Added Member A.ship; Removed Member A.old")]
    [InlineData("+find(int id)\n+find(string name)", "+find(string name)\n+find(int id, int max)", "Changed Member A.find")]
    [InlineData("+total: int\n-List~Item~ items", "+total: long\n-List~Line~ items", "Changed Member A.total; Changed Member A.items")]
    [InlineData("+a\n+b", "+b\n+a", "")]
    public void Members_AreSaidByName(string before, string after, string members) {
        IReadOnlyList<DiagramChange> changes = MermaidDiagram.Compare($"classDiagram\nclass A {{\n{before}\n}}", $"classDiagram\nclass A {{\n{after}\n}}").Changes;
        Assert.Equal("Changed Element A", changes[0].ToString());
        Assert.Equal(members, string.Join("; ", changes.Skip(1)));
    }

    [Fact]
    public void Places_AreThoseOfTheTwoSources() {
        const string before = "flowchart LR\n  A --> B[Pay]", after = "flowchart LR\n  New\n  A -->|now| B[Pay]";
        IReadOnlyList<DiagramChange> changes = MermaidDiagram.Compare(before, after).Changes;
        Assert.Equal(2, changes.Count);
        Assert.Equal((DiagramChangeKind.Added, DiagramPartKind.Element, "New", null), (changes[0].Kind, changes[0].Part, changes[0].Name, changes[0].Before));
        Assert.Equal("New", Text(after, changes[0].After));
        Assert.Equal((DiagramChangeKind.Changed, DiagramPartKind.Link, "A --> Pay: now"), (changes[1].Kind, changes[1].Part, changes[1].Name));
        Assert.Equal(("A --> B", "A -->|now| B"), (Text(before, changes[1].Before), Text(after, changes[1].After)));

        static string Text(string source, SourceSpan? span) {
            return source.Substring(span!.Value.Start, span.Value.Length);
        }
    }

    /// <summary>The title, the look and how a text is written are no part of the comparison.</summary>
    [Fact]
    public void LookAndLayout_AreNotCompared() => Assert.Equal("", List(
        "flowchart LR\nA[\"Pay &amp; go\"] --> B",
        "---\ntitle: Shop\nconfig:\n  theme: dark\n---\nflowchart TB\n%% later\nA[Pay   & go]\nclassDef hot fill:#f00\nclass A hot\nstyle B fill:#0f0\nA --> B\nclick A \"https://example.com\""));

    [Fact]
    public void TwoTypes_AreRefused() {
        ArgumentException refused = Assert.Throws<ArgumentException>(() => MermaidDiagram.Compare("pie\n\"a\": 1", "flowchart LR\nA"));
        Assert.StartsWith("The diagrams are of two types, PieChart and Flowchart.", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("flowchart LR\nA --> [", "flowchart LR\nA")]
    [InlineData("flowchart LR\nA", "flowchart LR\nA --> [")]
    [InlineData("", "flowchart LR\nA")]
    [InlineData("flowchart LR\nA", "no diagram")]
    public void Mistakes_AreSaidAsElsewhere(string before, string after) {
        string wrong = after.EndsWith('A') ? before : after;
        Assert.Equal(Assert.Throws<MermaidException>(() => MermaidDiagram.ToSvg(wrong)).Message, Assert.Throws<MermaidException>(() => MermaidDiagram.Compare(before, after)).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecurityProfile_IsForBothSources(bool older) {
        const string small = "flowchart LR\nA", large = "flowchart LR\nA --> B";
        var length = new SecurityProfile { MaxSourceLength = small.Length };
        Assert.Contains(nameof(SecurityProfile.MaxSourceLength), Assert.Throws<MermaidException>(() => MermaidDiagram.Compare(older ? large : small, older ? small : large, length)).Message, StringComparison.Ordinal);
        var types = new SecurityProfile { AllowedTypes = [DiagramType.PieChart] };
        Assert.Contains(nameof(SecurityProfile.AllowedTypes), Assert.Throws<MermaidException>(() => MermaidDiagram.Compare(small, small, types)).Message, StringComparison.Ordinal);
    }

    private static string[] Fixtures() => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd");

    /// <summary>
    /// Every sample against itself without one of its lines, both ways round: what one way removes, the other adds.
    /// </summary>
    [Fact]
    public void Samples_AreTheSameBothWaysRound() {
        int pairs = 0;
        foreach (string file in Fixtures()) {
            string source = File.ReadAllText(file);
            Assert.True(MermaidDiagram.Compare(source, source).Changes.Count == 0, Path.GetFileName(file));
            string[] lines = source.Split('\n');
            // Three lines of each, in turn with the file.
            for (int i = 1 + (pairs % 3); i < lines.Length; i += Math.Max(1, lines.Length / 3)) {
                string shorter = string.Join('\n', lines.Where((_, at) => at != i));
                DiagramComparison there, back;
                try {
                    (there, back) = (MermaidDiagram.Compare(source, shorter), MermaidDiagram.Compare(shorter, source));
                }
                catch (Exception refused) when (refused is MermaidException or ArgumentException) {
                    continue;
                }
                pairs++;
                Assert.True(Count(there, DiagramChangeKind.Removed) == Count(back, DiagramChangeKind.Added) && Count(there, DiagramChangeKind.Added) == Count(back, DiagramChangeKind.Removed)
                    && Count(there, DiagramChangeKind.Changed) == Count(back, DiagramChangeKind.Changed), $"{Path.GetFileName(file)}, line {i + 1}: {string.Join("; ", there.Changes)} / {string.Join("; ", back.Changes)}");
            }
        }
        Assert.InRange(pairs, 150, 500);

        static int Count(DiagramComparison comparison, DiagramChangeKind kind) {
            return comparison.Changes.Count(change => change.Kind == kind);
        }
    }

    private static string Lines(string header, int count, int without, Func<int, string> line) {
        StringBuilder source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < count; i++) {
            if (i % 50 != without)
                source.Append(line(i)).Append('\n');
        }
        return source.ToString();
    }

    /// <summary>50,000 characters of names that differ in a digit, texts that are all the same, or none: twice as many take about twice the memory, and no pass over all for each.</summary>
    [Theory]
    [InlineData("near names")]
    [InlineData("one text")]
    [InlineData("new ids")]
    [InlineData("messages")]
    [InlineData("tree")]
    [InlineData("states")]
    public void Large_GrowsWithItsSize(string kind) {
        Compared(kind, 100);
        long one = Compared(kind, 2000), two = Compared(kind, 4000);
        Assert.True(two < one * 3, string.Create(CultureInfo.InvariantCulture, $"{one} bytes for 2,000 and {two} for 4,000"));

        static long Compared(string kind, int count) {
            string before = Source(kind, count, 1), after = Source(kind, count, 2);
            long started = GC.GetAllocatedBytesForCurrentThread();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            MermaidDiagram.Compare(before, after);
            Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
            return GC.GetAllocatedBytesForCurrentThread() - started;
        }

        static string Source(string kind, int count, int version) {
            return kind switch {
                "near names" => Lines("flowchart LR", count, version, static i => string.Create(CultureInfo.InvariantCulture, $"aaaaa{i}[x]")),
                "one text" => Lines("pie", count, version, static i => "\"same\" : 1"),
                "new ids" => Lines("flowchart LR", count, -1, i => string.Create(CultureInfo.InvariantCulture, $"{(version == 1 ? 'a' : 'b')}{i}[same]")),
                "messages" => Lines("sequenceDiagram", count, version, static i => "A->>B: ok"),
                "tree" => Lines("mindmap\n root", count, version, static i => string.Create(CultureInfo.InvariantCulture, $"  a{i % 3}")),
                _ => Lines("stateDiagram-v2", count, version, i => string.Create(CultureInfo.InvariantCulture, $"s{i} --> s{i * 7 % count}")),
            };
        }
    }

    [Fact]
    public void Cancelled_Stops() {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => MermaidDiagram.Compare("flowchart LR\nA", "flowchart LR\nB", cancellationToken: stop.Token));
    }
}
