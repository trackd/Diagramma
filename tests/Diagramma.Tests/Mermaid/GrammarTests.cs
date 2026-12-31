using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid;

/// <summary>Syntax Mermaid accepts, across types: what is read, and that both layouts draw it.</summary>
[Collection(SerialImaging.Name)]
public sealed class GrammarTests {
    private static MermaidDocument Parse(MermaidParserContext context, string source) {
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return document;
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<string> Labels(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, source);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out Vector2 _),
            string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        return [.. scene.Labels.Select(static label => label.Value)];
    }

    private static void Draws(string source) {
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
        Assert.Null(MermaidDiagram.Arrange(source).Cells);
    }

    // ----- entity cardinalities

    [Theory]
    [InlineData("A ||--o{ B : has", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, true)]
    [InlineData("A one or more to zero or many B : has", EntityCardinality.OneOrMore, EntityCardinality.ZeroOrMore, true)]
    [InlineData("A only one optionally to many(0) B : has", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, false)]
    [InlineData("A one to one B : has", EntityCardinality.ExactlyOne, EntityCardinality.ExactlyOne, true)]
    [InlineData("A many to one B : has", EntityCardinality.ZeroOrMore, EntityCardinality.ExactlyOne, true)]
    [InlineData("A zero or one to many(1) B : has", EntityCardinality.ZeroOrOne, EntityCardinality.OneOrMore, true)]
    [InlineData("A one or zero to one or many B : has", EntityCardinality.ZeroOrOne, EntityCardinality.OneOrMore, true)]
    [InlineData("A 1 to zero or more B : has", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, true)]
    [InlineData("A 1+ to 0+ B : has", EntityCardinality.OneOrMore, EntityCardinality.ZeroOrMore, true)]
    [InlineData("A one or more -- only one B : has", EntityCardinality.OneOrMore, EntityCardinality.ExactlyOne, true)]
    [InlineData("A many .. 1 B : has", EntityCardinality.ZeroOrMore, EntityCardinality.ExactlyOne, false)]
    [InlineData("A ||.-o{ B : has", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, false)]
    [InlineData("A ||-.o{ B : has", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, false)]
    [InlineData("\"A\" one to many \"B\" : \"has one to many\"", EntityCardinality.ExactlyOne, EntityCardinality.ZeroOrMore, true)]
    public void EntityCardinalities(string line, EntityCardinality from, EntityCardinality to, bool identifying) {
        using var context = new MermaidParserContext();
        EntityRelationship relationship = Assert.Single(All<EntityRelationship>(Parse(context, "erDiagram\n" + line)));
        Assert.Equal((from, to, identifying), (relationship.FromCardinality, relationship.ToCardinality, relationship.IsIdentifying));
        Assert.Equal(["A", "B"], All<EntityNode>(context.ParseReused("erDiagram\n" + line)).Select(static node => node.Name.ToString()));
        Draws("erDiagram\n" + line);
    }

    [Fact]
    public void EntityNames_MayBeCardinalityWords() {
        using var context = new MermaidParserContext();
        Assert.Equal(["one", "many"], All<EntityNode>(Parse(context, "erDiagram\none\nmany {\nint id\n}")).Select(static node => node.Name.ToString()));
    }

    // ----- git

    [Theory]
    // Mermaid 13 labels a commit with its id, never its message: an unnamed first commit shows its derived id.
    [InlineData("commit \"first one\"", "0-9e3779b")]
    [InlineData("commit msg: \"first one\"", "0-9e3779b")]
    [InlineData("commit id: \"a\" msg: \"hidden\"", "a")]
    [InlineData("commit \"hidden\" id: \"a\"", "a")]
    public void GitMessages(string line, string label) {
        Assert.Contains(label, Labels("gitGraph\n" + line));
        using var context = new MermaidParserContext();
        GitCommit commit = Assert.Single(All<GitCommit>(Parse(context, "gitGraph\n" + line)));
        Assert.Contains(commit.Message.ToString(), (string[])["first one", "hidden"]);
        Draws("gitGraph\n" + line);
    }

    [Fact]
    public void GitCommits_HaveSeveralTags() {
        const string source = "gitGraph\ncommit tag: \"v1\" tag: \"stable\" tag: \"lts\"\nbranch b\ncommit\ncheckout main\nmerge b tag: \"v2\" tag: \"now\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, source);
        Assert.Equal("v1", All<GitCommit>(document)[0].Tag.ToString());
        Assert.Equal(["stable", "lts", "now"], All<GitTag>(document).Select(static tag => tag.Text.ToString()));
        Assert.Equal(SyntaxKind.GitMerge, All<GitTag>(document)[2].Node.Parent.Kind);
        List<string> labels = Labels(source);
        Assert.All((string[])["v1", "stable", "lts", "v2", "now"], tag => Assert.Contains(tag, labels));
        Draws(source);
    }

    [Theory]
    [InlineData("gitGraph\nmerge x msg: \"no\"")]
    [InlineData("gitGraph\ncommit id: a id: b")]
    public void GitStillRejects(string source) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
    }

    // ----- sequence

    [Theory]
    [InlineData("participant", SequenceParticipantKind.Participant)]
    [InlineData("actor", SequenceParticipantKind.Actor)]
    [InlineData("boundary", SequenceParticipantKind.Boundary)]
    [InlineData("control", SequenceParticipantKind.Control)]
    [InlineData("entity", SequenceParticipantKind.Entity)]
    [InlineData("database", SequenceParticipantKind.Database)]
    [InlineData("collections", SequenceParticipantKind.Collections)]
    [InlineData("queue", SequenceParticipantKind.Queue)]
    public void SequenceParticipantTypes(string type, SequenceParticipantKind kind) {
        string source = $"sequenceDiagram\nparticipant A@{{ \"type\": \"{type}\" }} as The A\nA->>B: hi";
        using var context = new MermaidParserContext();
        SequenceParticipant participant = All<SequenceParticipant>(Parse(context, source))[0];
        Assert.Equal(("A", "The A", kind), (participant.Id.ToString(), participant.Label.ToString(), participant.Kind));
        Assert.Contains("The A", Labels(source));
        Draws(source);
    }

    [Fact]
    public void SequenceAliases_MayBeInTheSettings() =>
        Assert.Contains("Shown", Labels("sequenceDiagram\nparticipant A@{ \"type\": \"queue\", \"alias\": \"Shown\" }\nA->>B: hi"));

    [Theory]
    [InlineData("participant A@{ \"type\": \"queue\"")]
    [InlineData("participant A@{ } extra")]
    public void SequenceStillRejects(string line) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused("sequenceDiagram\n" + line).HasErrors);
    }

    [Fact]
    public void SequenceUnknownParticipantType_WarnsAndUsesParticipant() {
        const string source = "sequenceDiagram\nactor A@{ \"type\": \"spaceship\" }\nA->>B: Read";
        using var context = new MermaidParserContext();
        var document = Parse(context, source);
        var warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.InvalidSetting, warning.Code);
        Assert.Equal("spaceship", document.Text(warning.Span).ToString());
        Assert.Equal(SequenceParticipantKind.Participant, All<SequenceParticipant>(document)[0].Kind);
        Draws(source);
    }

    [Theory]
    [InlineData("Alice Smith->>Bob: hi", "Alice Smith", "Bob")]
    [InlineData("web-server->>db.main: hi", "web-server", "db.main")]
    [InlineData("A->> +B: hi", "A", "B")]
    [InlineData("Q&A-->>O'Hara: hi", "Q&A", "O'Hara")]
    public void SequenceNames(string line, string from, string to) {
        using var context = new MermaidParserContext();
        SequenceMessage message = Assert.Single(All<SequenceMessage>(Parse(context, "sequenceDiagram\n" + line)));
        Assert.Equal((from, to), (message.From.Id.ToString(), message.To.Id.ToString()));
        Draws("sequenceDiagram\n" + line);
    }

    [Theory]
    [InlineData("A->>B: wrap: text here")]
    [InlineData("A->>B:nowrap: text here")]
    [InlineData("A->>B: text here")]
    [InlineData("Note over A: wrap: text here")]
    public void SequenceWrapPrefixes(string line) => Assert.Contains("text here", Labels("sequenceDiagram\nparticipant A\n" + line));

    [Fact]
    public void SequenceMenus_AreSkipped() {
        const string source = "sequenceDiagram\nparticipant A\nlink A: Docs @ https://example.org\nlinks A: {\"a\": \"b\"}\nproperties A: {\"c\": \"d\"}\nA->>B: hi\npar_over both\nA->>B: x\nend";
        Draws(source);
        Assert.DoesNotContain(Labels(source), static label => label.Contains("Docs", StringComparison.Ordinal));
    }

    // ----- gantt

    [Theory]
    [InlineData("%Y-%m-%d", "2026-01-05")]
    [InlineData("%d %b %Y", "05 Jan 2026")]
    [InlineData("%A %e %B", "Monday  5 January")]
    [InlineData("%-d/%-m", "5/1")]
    [InlineData("%H:%M:%S.%L", "14:07:09.030")]
    [InlineData("%I %p", "02 PM")]
    [InlineData("week %V", "week 02")]
    [InlineData("%U %W %j %u %w %q", "01 01 005 1 1 1")]
    [InlineData("%y %%", "26 %")]
    [InlineData("%x", "1/5/2026")]
    [InlineData("%X", "2:07:09 PM")]
    [InlineData("%c", "1/5/2026, 2:07:09 PM")]
    public void GanttAxisFormats(string format, string expected) {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.True(GanttFormats.IsAxis(format));
            Assert.Equal(expected, GanttFormats.Axis(new DateTime(2026, 1, 5, 14, 7, 9, 30), format));
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void GanttAxisNames_AreEnglishWhateverTheCulture() {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.DateTimeFormat.AbbreviatedMonthNames = ["jän", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", ""];
            culture.DateTimeFormat.DateSeparator = ".";
            CultureInfo.CurrentCulture = culture;
            Assert.Contains("05 Jan", Labels("gantt\ndateFormat YYYY-MM-DD\naxisFormat %d %b\nA: a, 2026-01-05, 7d"));
            Assert.Contains("05/01", Labels("gantt\ndateFormat YYYY-MM-DD\naxisFormat %d/%m\nA: a, 2026-01-05, 7d"));
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("%x", "05.01.2026")]
    [InlineData("%X", "14:07:09")]
    [InlineData("%d/%m %H:%M", "05.01 14:07")]
    public void GanttAxisFormats_InAChosenCulture(string format, string expected) {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("de-DE").Clone();
        culture.DateTimeFormat.DateSeparator = ".";
        culture.DateTimeFormat.TimeSeparator = ":";
        culture.DateTimeFormat.ShortDatePattern = "dd/MM/yyyy";
        culture.DateTimeFormat.LongTimePattern = "HH:mm:ss";
        Assert.Equal(expected, GanttFormats.Axis(new DateTime(2026, 1, 5, 14, 7, 9, 30), format, culture));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%")]
    [InlineData("%k")]
    [InlineData("100%")]
    [InlineData("%-")]
    public void NotAxisFormats(string format) => Assert.False(GanttFormats.IsAxis(format));

    [Theory]
    [InlineData("YYYY-MM-DD", "2026-01-05", true)]
    [InlineData("DD MMM YYYY", "05 Jan 2026", true)]
    [InlineData("D/M/YY", "5/1/26", true)]
    [InlineData("YYYY/MM/DD", "2026/01/05", true)]
    [InlineData("MMMM D, YYYY", "January 5, 2026", true)]
    [InlineData("YYYY-MM-DDTHH:mm", "2026-01-05T00:00", true)]
    [InlineData("[on] YYYY-MM-DD", "on 2026-01-05", true)]
    [InlineData("YYYY", "2026", true)]
    [InlineData("X", "1767571200", false)]
    [InlineData("QQ", "01", false)]
    public void GanttDateFormats(string format, string date, bool accepted) {
        string? known = GanttFormats.Date(format);
        Assert.Equal(accepted, known is not null);
        if (accepted) {
            DateTime parsed = DateTime.ParseExact(date, known!, CultureInfo.InvariantCulture);
            Assert.Equal(2026, parsed.Year);
        }
    }

    [Fact]
    public void GanttDateFormats_AllocateNothingOnceKnown() {
        using var context = new MermaidParserContext();
        const string source = "gantt\ndateFormat DD MMM YYYY\naxisFormat %d %b\nA: a, 05 Jan 2026, 7d";
        Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }

    // ----- labels

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B: x < 3 and y > 5", "x < 3 and y > 5")]
    [InlineData("sequenceDiagram\nA->>B: a -> b <c>", "a -> b <c>")]
    [InlineData("pie\n\"a < b\": 1\n\"c\": 2", "a < b")]
    [InlineData("classDiagram\nA : List<int> items", "List<int> items")]
    [InlineData("mindmap\n  r[x > y]", "x > y")]
    [InlineData("timeline\n2020 : <b>bold</b> text", "bold")]
    [InlineData("kanban\n  t[Todo]\n    a[use `code`]", "code")]
    [InlineData("journey\nx < y: 3", "x < y")]
    [InlineData("xychart\nx-axis \"<b>Months</b>\" [a]\nbar [1]", "Months")]
    [InlineData("quadrantChart\n\"A > B\": [0.1, 0.2]", "A > B")]
    [InlineData("block-beta\na[\"1 < 2\"]", "1 < 2")]
    [InlineData("architecture-beta\nservice a(server)[A > B]", "A > B")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nx > y: a, 2026-01-01, 3d", "x > y")]
    [InlineData("requirementDiagram\nrequirement r {\ntext: \"latency < 5 ms\"\n}", "Text: latency < 5 ms")]
    [InlineData("mindmap\n  r[\"`**Bold** root`\"]", "Bold")]
    [InlineData("block-beta\na[\"`*slanted*`\"]", "slanted")]
    public void AngleBracketsAndMarkup(string source, string label) {
        Assert.Contains(label, Labels(source));
        Draws(source);
    }

    [Theory]
    [InlineData("a <b>b</b> c", "a b c")]
    [InlineData("<span style=\"x\">y</span>", "<span style='x'>y</span>")]
    [InlineData("<img src=\"a\"/>z", "<img src='a'/>z")]
    [InlineData("<i>a</i> <code>b</code> <sub>c</sub>", "a <code>b</code> c")]
    [InlineData("List<int>", "List<int>")]
    [InlineData("Map<String, List<int>>", "Map<String, List<int>>")]
    [InlineData("a < b > c", "a < b > c")]
    [InlineData("a <b", "a <b")]
    [InlineData("<", "<")]
    [InlineData("one<br>two", "one\ntwo")]
    [InlineData("#lt;b#gt;", "<b>")]
    public void Markup(string text, string expected) => Assert.Equal(expected, SyntaxReader.Decode(text));

    [Fact]
    public void ControlCharacters_AreStillRejected() {
        Assert.False(SyntaxReader.ValidDiagramLabel("a\u001bb"));
        Assert.True(SyntaxReader.ValidDiagramLabel("a\nb"));
    }

    [Fact]
    public void SvgStaysWellFormed() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("flowchart TD\nA[\"<script>alert(1)</script> & x < y\"]"), new RasterOptions());
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(System.Xml.Linq.XDocument.Parse(svg).Root);
    }
}
