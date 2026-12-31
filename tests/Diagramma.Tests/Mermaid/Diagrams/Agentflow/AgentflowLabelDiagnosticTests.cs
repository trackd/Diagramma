using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowLabelDiagnosticTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "label-diagnostics.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void VisibleLabelLosses_MatchPinnedWarningsAndRetainSourceLocations(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        string source = entry.GetProperty("source").GetString()!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), IsLabelWarning);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(IsLabelWarning).ToArray();
        string[] expected = entry.GetProperty("warnings").EnumerateArray().Select(item => item.GetProperty("code").GetString()!).Order().ToArray();
        Assert.Equal(expected, warnings.Select(item => item.Code switch {
            DiagnosticCode.MathNotRendered => "MATH_NOT_RENDERED", _ => "ICON_NOT_RENDERED",
        }).Order());
        foreach (Diagnostic warning in warnings) {
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.True(warning.Span.Length > 0);
            Assert.InRange(warning.Span.End, warning.Span.Start, source.Length);
            if (id == "repeated") {
                Assert.Single(warning.Related.ToArray());
                Assert.True(warning.Related.Span[0].Span.Start > warning.Span.Start);
            }
        }
        int count = document.Diagnostics.Length;
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal(count, document.Diagnostics.Length);
        Assert.Contains("<svg", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.False(document.HasErrors);
        MermaidDocument fresh = context.ParseReused("agentflow-beta\nFresh[Fresh]");
        Assert.NotNull(MermaidDiagram.Arrange(fresh));
        Assert.DoesNotContain(fresh.Diagnostics.ToArray(), IsLabelWarning);
    }

    [Fact]
    public void UnsupportedLabelFeatures_KeepReadableTextAndShowOtherTagsAsWritten() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("agentflow-beta\nA@{label: '<u>Under</u> $$x$$ fa:fa-user'}\nB@{label: '<span>Span</span>'}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Under $$x$$ fa:fa-user", Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.Equal("<span>Span</span>", Assert.Single(scene.Parts, part => part.Id == "B").Text);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.NotRendered);
    }

    private static bool IsLabelWarning(Diagnostic item) => item.Code is DiagnosticCode.MathNotRendered or DiagnosticCode.IconNotRendered;
}
