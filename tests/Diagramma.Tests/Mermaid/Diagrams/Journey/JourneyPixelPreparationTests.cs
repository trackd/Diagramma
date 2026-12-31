using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

public sealed class JourneyPixelPreparationTests {
    [Theory]
    [InlineData(63, true)]
    [InlineData(64, true)]
    [InlineData(64, false)]
    [InlineData(65, false)]
    public void PixelNodeBudget_PreservesSectionAndTaskBoundary(int tasks, bool section) {
        var source = new StringBuilder("journey\n");
        if (section)
            source.AppendLine("section Work");
        for (int i = 0; i < tasks; i++)
            source.AppendLine(CultureInfo.InvariantCulture, $"Task{i}: 3");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 64 });
        if (tasks + (section ? 1 : 0) <= 64) {
            Assert.NotNull(scene);
            Assert.Equal(tasks, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Equal(section ? 1 : 0, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
            Assert.Empty(document.Diagnostics.ToArray());
        }
        else {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
            Assert.Equal($"Task{tasks - 1}: 3", document.Text(diagnostic.Span).ToString());
        }
    }

    [Fact]
    public void EmptyPixelDiagram_IsDrawnAsItsTitle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\ntitle Only\nsection Empty");
        Assert.False(document.HasErrors);
        // Mermaid 13 draws a journey with no task as its title and the activity line.
        Assert.True(JourneyLayout.Arrange(document, Options(true), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("Only", builder.Heading);
    }

    [Fact]
    public void LongPixelSource_IsDrawn() {
        // A text of any length is read: pixels have no source limit, only the cell path has.
        string source = "journey\n" + new string(' ', SceneParser.MaxCellSourceLength) + "\nTask: 3";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
}
