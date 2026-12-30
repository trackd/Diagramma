using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Guide;

/// <summary>docs/guide/troubleshooting.md: its examples, and each message that it quotes, as the library writes it.</summary>
public sealed class TroubleshootingExamples {
    private const string PageName = "troubleshooting.md";

    [Fact]
    public void SeeEveryMessage() {
        var written = new StringWriter();
        TextWriter Console = written;
        // example: SeeEveryMessage
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA[\"$$x^2$$\"] --> B");
        MermaidDiagram.TryArrange(document, out _);

        foreach (Diagnostic message in document.Diagnostics)
            Console.WriteLine($"{message.Severity}: {message.Message}");
        // end
        GuidePageTests.Matches(PageName, nameof(SeeEveryMessage), written.ToString().ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ChangeOneLimit() {
        // example: ChangeOneLimit
        var profile = SecurityProfile.Strict with { MaxSourceLength = 200_000 };
        string svg = MermaidDiagram.ToSvg("flowchart LR\nCart --> Paid", layout: new PixelLayoutOptions { Security = profile });
        // end
        GuidePageTests.Matches(PageName, nameof(ChangeOneLimit), "");
        Assert.StartsWith("<svg ", svg);
    }

    [Theory]
    [InlineData("flowchrt LR\nA --> B", "Expected a diagram header such as 'flowchart TD'. Did you mean 'flowchart'?")]
    [InlineData("Flowchart LR\nA --> B", "This is drawn as 'flowchart'. Mermaid 13 tells large and small letters apart here, so other Mermaid tools will not draw this diagram.")]
    [InlineData("```mermaid\nflowchart LR\nA --> B\n```", "Expected a diagram header such as 'flowchart TD'.")]
    [InlineData("", "Expected a diagram header such as 'flowchart TD'.")]
    [InlineData("flow.mmd", "Expected a diagram header such as 'flowchart TD'.")]
    [InlineData("flowchart lr\nA --> B", "Direction must be TD, TB, BT, LR or RL.")]
    [InlineData(@"flowchart LR\nA --> B", "Direction must be TD, TB, BT, LR or RL.")]
    [InlineData("flowchart LR\nA[Pay (card)]", "Unquoted node labels cannot contain brackets.")]
    [InlineData("flowchart LR\nA[Start --> B", "Unbalanced bracket.")]
    [InlineData("flowchart LR\nA --> end", "A keyword cannot be used as an identifier here.")]
    [InlineData("pie\nOpen: 2", "Expected a slice such as '\"label\" : value' with a value of zero or more.")]
    [InlineData("---\nconfig:\n  flowchart:\n    rankSpacng: 90\n---\nflowchart LR\nA --> B", "Unknown config key \"flowchart.rankSpacng\"; ignored.")]
    [InlineData("flowchart LR\nA[\"$$x$$\"]", "Math syntax is not rendered; its source is shown as text.")]
    [InlineData("flowchart LR\nA[\"<img src='a.png'/>\"]", "HTML in labels is not drawn (for <img>, set imageLabels: true): tags are shown as written.")]
    [InlineData("flowchart LR\nA[\"**Paid**\"]", "Markdown is read only in \"`…`\" or with markdownAlwaysOn: true.")]
    public void AMessage_IsQuotedAsItIsWritten(string source, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        MermaidDiagram.TryArrange(document, out _);
        Assert.Contains(message, document.Diagnostics.ToArray().Select(static found => found.Message));
        Assert.Contains("`" + message + "`", GuidePageTests.Page(PageName));
    }

    [Theory]
    [InlineData("flowchart LR\nA[\"Pay (card)\"]")]
    [InlineData("flowchart LR\nA --> done[\"end\"]")]
    [InlineData("flowchart LR\nA[\"`**Paid**`\"]")]
    [InlineData("pie\n\"Open\": 2")]
    [InlineData("---\nconfig:\n  theme: dark\n---\nflowchart LR\nA --> B")]
    public void TheAnswer_HasNoMessage(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.True(MermaidDiagram.TryArrange(document, out _));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AnUnknownTheme_IsQuotedAsTheMessageStarts() {
        const string Start = "Theme \"drak\" is not available; using default.";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("---\nconfig:\n  theme: drak\n---\nflowchart LR\nA --> B");
        Assert.True(MermaidDiagram.TryArrange(document, out _));
        Assert.StartsWith(Start, Assert.Single(document.Diagnostics.ToArray()).Message);
        Assert.Contains("`" + Start + "`", GuidePageTests.Page(PageName));
    }

    [Fact]
    public void AClassInAnotherCase_IsQuotedAsItIsWritten() {
        using var context = new MermaidParserContext();
        Diagnostic said = Assert.Single(context.Parse("flowchart LR\nA --> B\nclass A Red\nclassDef red fill:#f00").Diagnostics.ToArray());
        Assert.Contains("`" + said.Message + "`", GuidePageTests.Page(PageName));
    }

    [Fact]
    public void ARefusal_IsQuotedAsItIsWritten() {
        string flow = "flowchart LR\nA --> B", text = "flowchart LR\n" + new string('A', 60_000);
        string many = "flowchart LR\n" + new StringBuilder().Insert(0, "A --> B\n", 5001);
        Refused("At most 5,000 links are drawn (MaxEdges).", () => MermaidDiagram.ToSvg(many));
        Refused("A source drawn as text has at most 50,000 characters; this one has 60,013.", () => MermaidDiagram.ToText(text));
        Refused("Diagram raster exceeds 16 megapixels, or the security profile's pixel cap.",
            () => MermaidDiagram.ToPng("flowchart LR\n" + string.Join('\n', Enumerable.Range(1, 60).Select(static i => $"N{i} --> N{i + 1}")), scale: 8));
        Refused("A source has at most 50,000 characters (SecurityProfile.MaxSourceLength); this one has 60,013.", () => Draw(text, SecurityProfile.Strict));
        Refused("The security profile does not allow diagrams of the type PieChart (SecurityProfile.AllowedTypes).",
            () => Draw("pie\n\"a\": 1", SecurityProfile.Strict with { AllowedTypes = [DiagramType.Flowchart] }));
        Refused("The SVG is longer than the security profile allows.", () => Draw(flow, SecurityProfile.Strict with { MaxOutputLength = 100 }));
        Refused("Arranging took longer than the security profile allows; nothing is drawn.",
            () => Draw(many[..^8], SecurityProfile.Strict with { Deadline = TimeSpan.FromTicks(1) }));
        Assert.StartsWith("The scale is a number above 0 and at most 8.", Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.ToPng(flow, scale: 9)).Message);
        Assert.Contains("`The scale is a number above 0 and at most 8.`", GuidePageTests.Page(PageName));

        static void Draw(string source, SecurityProfile profile) => MermaidDiagram.ToSvg(source, layout: new PixelLayoutOptions { Security = profile });

        static void Refused(string message, Action draw) {
            MermaidException error = Assert.Throws<MermaidException>(draw);
            Assert.Contains(message, error.Message);
            Assert.Contains("`" + message + "`", GuidePageTests.Page(PageName));
        }
    }

    [Fact]
    public void AWideText_IsNamedWithBothWidths() {
        string source = "sequenceDiagram\n" + string.Join('\n', Enumerable.Range(1, 8).Select(static i => $"Participant{i}->>Participant{i + 1}: Message {i}"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.True(MermaidDiagram.TryArrangeText(document, out _, new TextLayoutOptions { Width = 60 }));
        string message = Assert.Single(document.Diagnostics.ToArray()).Message;
        Assert.Contains("`" + message + "`", GuidePageTests.Page(PageName));
    }
}
