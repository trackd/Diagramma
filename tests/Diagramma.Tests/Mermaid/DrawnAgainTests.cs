using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary>Each layout or render of a document replaces what the one before it reported; what the parse found stays.</summary>
public sealed class DrawnAgainTests {
    private const string Source = "flowchart LR\na[Start] --> b[End]";

    /// <summary>One that reads no source this long, and one no layout is quick enough for.</summary>
    private static SecurityProfile Refusing(string reason) => reason == "length"
        ? SecurityProfile.Standard with { MaxSourceLength = 10 }
        : SecurityProfile.Standard with { Deadline = TimeSpan.FromTicks(1) };

    public static TheoryData<bool, string, bool, bool> Refusals() {
        var all = new TheoryData<bool, string, bool, bool>();
        for (int i = 0; i < 16; i++)
            all.Add((i & 1) > 0, (i & 2) > 0 ? "length" : "deadline", (i & 4) > 0, (i & 8) > 0);
        return all;
    }

    private static bool Draw(MermaidDocument document, bool text, SecurityProfile? security) => text
        ? MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Security = security }) is not null
        : MermaidDiagram.Arrange(document, new PixelLayoutOptions { Security = security }) is not null;

    [Theory]
    [MemberData(nameof(Refusals))]
    public void RefusedDocument_DrawsUnderALooserProfile(bool text, string reason, bool loose, bool drawnFirst) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        if (drawnFirst)
            Assert.True(Draw(document, text, null));
        Diagnostic[] before = document.Diagnostics.ToArray();
        for (int i = 0; i < 2; i++) {
            Assert.False(Draw(document, text, Refusing(reason)));
            Diagnostic error = Assert.Single(document.Diagnostics[before.Length..].ToArray());
            Assert.Equal(reason == "length" ? DiagnosticCode.SourceOverSecurityLimit : DiagnosticCode.DeadlineExceeded, error.Code);
            Assert.True(document.HasErrors);
        }
        Assert.True(Draw(document, text, loose ? SecurityProfile.Standard : null));
        Assert.Equal(before, document.Diagnostics.ToArray());
        Assert.False(document.HasErrors);
    }

    /// <summary>The string overloads keep the last documents they read, which must not keep a refusal either.</summary>
    [Fact]
    public void RefusedSource_IsReadAgain() {
        const string source = "flowchart LR\nc[Once refused] --> d[Then drawn]";
        Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Security = Refusing("deadline") }));
        Assert.True(MermaidDiagram.TryArrangeText(source, out _));
        Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { Security = Refusing("deadline") }));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    /// <summary>What the layout of an embedded diagram warns of is said again after a refusal, once.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarningsOfAnEmbeddedDiagram_AreSaidOnce(bool drawnFirst) {
        const string source = "flowchart LR\n  a --> x\n  mermaid x[\"Inner\"] {\n    architecture-beta\n      service api(server)[API]\n      service db(database)[DB]\n      api:R -- L:db\n  }\n";
        using var context = new MermaidParserContext();
        Diagnostic[] expected;
        {
            MermaidDocument fresh = context.Parse(source);
            Assert.True(Draw(fresh, true, null));
            expected = fresh.Diagnostics.ToArray();
            Assert.NotEmpty(expected);
        }
        MermaidDocument document = context.Parse(source);
        if (drawnFirst)
            Assert.True(Draw(document, true, null));
        Assert.False(Draw(document, true, Refusing("deadline")));
        Assert.True(Draw(document, true, null));
        Assert.Equal(expected, document.Diagnostics.ToArray());
    }

    /// <summary>A budget of the host's own for the SVG says nothing about the text, nor about the SVG under a larger one.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SvgRefusedForABudget_IsSaidOnceUntilTheNextDraw(bool drawnFirst, bool text) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        if (drawnFirst)
            Assert.True(Draw(document, text, null));
        for (int i = 0; i < 3; i++) {
            Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = 1 }));
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
            Assert.True(document.HasErrors);
        }
        Assert.True(Draw(document, text, null));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.False(document.HasErrors);
    }

    /// <summary>A setting that does not read is found once, when the settings are cached, and said by every draw that reads them.</summary>
    [Theory]
    [InlineData("xyChart", "\"xAxis\":{\"tickLength\":\"bad\"}", "xychart-beta\nbar [1, 2]")]
    [InlineData("gitGraph", "\"titleTopMargin\":\"bad\"", "gitGraph\ncommit")]
    [InlineData("state", "\"nodeSpacing\":\"bad\"", "stateDiagram-v2\na --> b")]
    [InlineData("json", "\"maxValueWidth\":\"bad\"", "json-beta\n{\"a\": 1}")]
    [InlineData("zenuml", "\"actorMargin\":\"bad\"", "zenuml\nA->B: hi")]
    [InlineData("c4beta", "\"diagramPadding\":\"bad\"", "c4-beta\nperson a \"A\"")]
    public void UnreadableSetting_IsSaidByEveryDrawThatReadsIt(string section, string setting, string diagram) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"%%{{init:{{\"{section}\":{{{setting}}}}}}}%%\n{diagram}");
        Assert.True(Draw(document, false, null));
        Diagnostic[] first = document.Diagnostics.ToArray();
        Assert.Contains(first, static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.True(Draw(document, false, SecurityProfile.Standard with { HonourDiagramConfig = false }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        for (int i = 0; i < 2; i++) {
            Assert.True(Draw(document, false, null));
            Assert.Equal(first, document.Diagnostics.ToArray());
        }
    }

    /// <summary>A render that lays out several times, narrower or with other limits, says it once too.</summary>
    [Theory]
    [InlineData("flowchart", "\"nodeSpacing\":\"bad\"", "flowchart LR\na[A long label for the first box] --> b[A long label for the second box]\nb --> c[A long label for the third box]")]
    [InlineData("state", "\"nodeSpacing\":\"bad\"", "stateDiagram-v2\ndirection LR\nFirstStateOfAll --> SecondStateOfAll : a long label\nSecondStateOfAll --> ThirdStateOfAll")]
    [InlineData("class", "\"nodeSpacing\":\"bad\"", "classDiagram\ndirection LR\nFirstClassOfAll --> SecondClassOfAll : a long label\nSecondClassOfAll --> ThirdClassOfAll")]
    public void UnreadableSetting_IsSaidOncePerDraw(string section, string setting, string diagram) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"%%{{init:{{\"{section}\":{{{setting}}}}}}}%%\n{diagram}");
        for (int width = 8; width <= 160; width += 8) {
            _ = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width });
            Diagnostic[] text = document.Diagnostics.ToArray();
            Assert.Equal(text.Distinct(), text);
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells, CellColumns = width }) ?? MermaidDiagram.Arrange(document));
            Assert.NotNull(MermaidDiagram.Arrange(document));
            Diagnostic[] pixels = document.Diagnostics.ToArray();
            Assert.Equal(pixels.Distinct(), pixels);
            Assert.Single(pixels, static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        }
    }

    public static TheoryData<string> SharedSources => [
        "flowchart LR\nsubgraph S\na[Start] --> b{Paid?}\nend\nb -->|yes| c\nb -->|no| d\nc --> a",
        "%%{init:{\"xyChart\":{\"width\":500,\"xAxis\":{\"tickLength\":\"bad\"}}}}%%\nxychart-beta\nbar [1, 2, 3]",
        "%%{init:{\"state\":{\"nodeSpacing\":\"bad\"},\"theme\":\"nowhere\"}}%%\nstateDiagram-v2\n[*] --> A\nA --> B: x\nB --> [*]",
        "%%{init:{\"zenuml\":{\"actorMargin\":\"bad\"},\"themeVariables\":{\"zenumlActorRadius\":\"bad\"}}}%%\nzenuml\nA->B: hi\nB->C: there",
        "flowchart LR\n  a --> x\n  mermaid x[\"Inner\"] {\n    architecture-beta\n      service api(server)[API]\n      service db(database)[DB]\n      api:R -- L:db\n  }\n",
    ];

    /// <summary>
    /// Eight threads draw one document, some of them refused by a budget or a profile. Each drawing is the one a single thread gets, and
    /// each list that is read is that of one whole draw. A new document each round, so that the threads meet at its caches.
    /// </summary>
    [Theory]
    [MemberData(nameof(SharedSources))]
    public async Task ThreadsSharingADocument_DrawAsOneDoes(string source) {
        var refusing = new PixelLayoutOptions { MaxNodes = 1, MaxLabelLength = 1 };
        var calls = new Func<MermaidDocument, string>[] {
            static document => SvgEncoder.EncodeToString(MermaidDiagram.Arrange(document)!, new RasterOptions()),
            static document => MermaidDiagram.ArrangeText(document)!.ToText(),
            document => MermaidDiagram.Arrange(document, refusing) is null ? "refused" : "drawn",
            static document => MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Security = Refusing("deadline") }) is null ? "refused" : "drawn",
        };
        using var context = new MermaidParserContext();
        string[] drawn = new string[calls.Length], said = new string[calls.Length];
        for (int i = 0; i < calls.Length; i++) {
            drawn[i] = calls[i](context.Parse(source));
            said[i] = Said(context.Parse(source), calls[i]);
        }
        Assert.Equal(["refused", "refused"], drawn[2..]);
        string parsed = Said(context.Parse(source), static _ => "");
        for (int round = 0; round < 12; round++) {
            MermaidDocument document = context.Parse(source);
            using var start = new Barrier(8);
            await Task.WhenAll(Enumerable.Range(0, 8).Select(worker => Task.Factory.StartNew(() => {
                start.SignalAndWait();
                for (int i = 0; i < 4; i++) {
                    int call = (worker + i) % calls.Length;
                    Assert.Equal(drawn[call], calls[call](document));
                    string seen = Said(document, static _ => "");
                    Assert.True(seen == parsed || said.Contains(seen), seen);
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
            for (int call = 0; call < calls.Length; call++)
                Assert.Equal(said[call], Said(document, calls[call]));
        }

        static string Said(MermaidDocument document, Func<MermaidDocument, string> call) {
            _ = call(document);
            return string.Join('\n', document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.ToString()));
        }
    }

    /// <summary>What reading the source reports stays, however often it is drawn.</summary>
    [Fact]
    public void ErrorOfTheSource_Stays() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\na -->");
        Diagnostic[] before = document.Diagnostics.ToArray();
        Assert.True(document.HasErrors);
        for (int i = 0; i < 2; i++) {
            Assert.False(Draw(document, true, null));
            Assert.False(Draw(document, false, null));
            Assert.Equal(before, document.Diagnostics.ToArray());
        }
    }

    /// <summary>A size limit of the text says nothing about the SVG, and a wider text may fit it.</summary>
    [Fact]
    public void TextRefusedForItsSize_LeavesNoErrorOnTheSvg() {
        string source = "gitGraph\n" + string.Concat(Enumerable.Repeat("commit\n", 120));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.Null(MermaidDiagram.ArrangeText(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.DrawingTooLarge);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.False(document.HasErrors);
    }
}
