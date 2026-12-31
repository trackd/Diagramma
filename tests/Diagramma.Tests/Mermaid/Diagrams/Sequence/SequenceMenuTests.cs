using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Participant menus (<c>links</c>, <c>link</c>, <c>properties</c>, <c>details</c>) as Mermaid 13.0.0 reads them: accepted and kept
/// as statements a host can read, with nothing in the drawing (13.0.0's SVG holds no menu; its interactions plugin builds one in the
/// page), and a <c>SEQUENCE_MENU_DATA</c> warning where the text of <c>links</c> or <c>properties</c> is not JSON (diagram-sequence
/// parser/parser.ts menu, parser/normalise.ts menuData; probed with tools/mermaid-comparison).
/// </summary>
public sealed class SequenceMenuTests {
    private const string Menus = "links A: {\"Dashboard\": \"https://dashboard.contoso.com/alice\", \"Wiki\": \"https://wiki.contoso.com/alice\"}\n"
        + "link A: Repo @ https://repo.contoso.com/\nproperties A: {\"class\": \"internal-service-actor\", \"icon\": \"@clock\"}\ndetails A: {\"x\":1}\n";

    private static string Svg(string source) =>
        SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());

    private static List<Setting> Settings(MermaidDocument document) {
        var list = new List<Setting>();
        foreach (Setting setting in document.Descendants<Setting>())
            list.Add(setting);
        return list;
    }

    [Fact]
    public void Menus_AreKeptAsStatementsAndDrawNothing() {
        const string body = "sequenceDiagram\nparticipant A\n";
        using MermaidDocument document = SceneParser.Parse(body + Menus + "A->>A: hi");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Severity >= DiagnosticSeverity.Warning);
        Assert.Equal(["links", "link", "properties", "details"], Settings(document).Select(static s => s.Name.ToString()));
        Assert.Equal("A: Repo @ https://repo.contoso.com/", Settings(document)[1].Value.ToString());
        Assert.Equal(Svg(body + "A->>A: hi"), Svg(body + Menus + "A->>A: hi"));
    }

    [Fact]
    public void Menu_AddsTheParticipantItNames() {
        // 13.0.0 adds B where the menu names it, before the message that also does.
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\nlinks B: {\"a\": \"https://b.example/\"}\nA->>B: hi");
        SequenceDiagram diagram = default;
        foreach (SequenceDiagram item in document.Descendants<SequenceDiagram>())
            diagram = item;
        Assert.True(diagram.TryFindParticipant("B", out SequenceParticipant b));
        Assert.True(b.IsImplicit);
    }

    [Theory]
    // Text the parser reads with a directive or comment cut out of it, so its offsets are not the source's (fuzz, seed 1).
    [InlineData("sequenceDiagram\n%%{init: {}}%%\nparticipant A\nlinks A: {\"a\": \"https://a.example/\"}\nA->>A: hi")]
    [InlineData("\n  sequenceDiagram\n  %% a comment\n  participant a as Alice\n  links a: { \"Repo\": \"https://repo.example/\" }\n")]
    public void MenuData_AfterCutText_IsReadWhereTheParserReadsIt(string source) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Severity >= DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("links A: not json")]
    [InlineData("properties A: [1,")]
    // JSON.parse is strict: no single quotes, no unquoted keys, no trailing commas.
    [InlineData("links A: {'a': 'b'}")]
    [InlineData("properties A: {a: 1}")]
    [InlineData("links A: {\"a\": \"b\",}")]
    [InlineData("links A:")]
    public void MenuData_ThatIsNotJson_WarnsAndStillDraws(string menu) {
        string source = "sequenceDiagram\nparticipant A\n" + menu + "\nA->>A: hi";
        using MermaidDocument document = SceneParser.Parse(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.InvalidMenuData);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(source.IndexOf(':', StringComparison.Ordinal), warning.Span.Start);
        Assert.Equal(menu.Length - menu.IndexOf(':', StringComparison.Ordinal), warning.Span.Length);
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
    }

    [Theory]
    // Valid JSON of any kind merges as 13.0.0 merges it (a string by character, a number into nothing): no warning.
    [InlineData("links A: \"ab\"")]
    [InlineData("properties A: 3")]
    [InlineData("links A: wrap:{\"a\": \"it's\"}")]
    [InlineData("properties A: [1, 2]")]
    // `link` and `details` take any text.
    [InlineData("link A: no at sign")]
    [InlineData("details A: element-id")]
    public void MenuData_ThatIsJsonOrFreeText_DoesNotWarn(string menu) {
        using MermaidDocument document = SceneParser.Parse("sequenceDiagram\nparticipant A\n" + menu + "\nA->>A: hi");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Severity >= DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Menu_WithoutText_IsAnErrorAndTheRestIsStillRead() {
        // 13.0.0: "Error at line 3, column 8: Expected a message text such as `: Hello`, got a line".
        const string source = "sequenceDiagram\nparticipant A\nlinks A\nA->>B: next\nlinks B: {\"a\": \"b\"";
        using MermaidDocument document = SceneParser.Parse(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.InvalidMessage, error.Code);
        Assert.Equal(source.IndexOf("links A", StringComparison.Ordinal), error.Span.Start);
        // The statements after the bad one are still read: the message and the second menu, whose data is not JSON.
        int messages = 0;
        foreach (SequenceMessage _ in document.Descendants<SequenceMessage>())
            messages++;
        Assert.Equal(1, messages);
        Assert.Contains(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.InvalidMenuData);
    }
}
