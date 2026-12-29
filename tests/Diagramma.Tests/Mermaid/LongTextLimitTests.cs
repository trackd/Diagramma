using Diagramma.Layout;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// The size limit of a sequence or ZenUML text drawing (2,048 rows, 262,144 cells): the longest one within it is drawn, one message
/// more is refused with a diagnostic, and other types keep the smaller limit.
/// </summary>
public sealed class LongTextLimitTests {
    private static string Source(string type, int participants, int messages, string title) {
        var source = new StringBuilder(type).Append('\n');
        if (title.Length > 0)
            source.Append("title ").Append(title).Append('\n');
        for (int i = 0; i < participants; i++)
            source.Append(CultureInfo.InvariantCulture, $"{(type == "zenuml" ? "" : "participant ")}Person{i:00}\n");
        for (int i = 0; i < messages; i++)
            source.Append(CultureInfo.InvariantCulture, $"Person{i % (participants - 1):00}{(type == "zenuml" ? "->" : "->>")}Person{(i % (participants - 1)) + 1:00}: m{i}\n");
        return source.ToString();
    }

    private static TextScene? Draw(string source, out Diagnostic[] errors) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 240 });
        errors = [.. document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Error)];
        return scene;
    }

    // Few participants meet the limit on rows, many the one on cells.
    [Theory]
    [InlineData("sequenceDiagram", 3, "")]
    [InlineData("sequenceDiagram", 3, "A title")]
    [InlineData("sequenceDiagram", 13, "")]
    [InlineData("zenuml", 3, "")]
    [InlineData("zenuml", 3, "A title")]
    [InlineData("zenuml", 13, "")]
    public void LongestDrawing_IsDrawn_AndOneMessageMoreIsRefused(string type, int participants, string title) {
        TextScene a = Draw(Source(type, participants, 60, title), out _)!, b = Draw(Source(type, participants, 70, title), out _)!;
        int perMessage = (b.Height - a.Height) / 10, rows = Math.Min(MermaidLimits.MaxLongTextRows, MermaidLimits.MaxLongTextCells / b.Width);
        // The numbers get longer, so the drawing may be a column or two wider than the short one: look near what the short ones say.
        int most = 70 + ((rows - b.Height) / perMessage) + 5;
        TextScene? scene = null;
        Diagnostic[] errors;
        for (int tries = 0; tries < 60 && scene is null; tries++)
            scene = Draw(Source(type, participants, --most, title), out errors);
        Assert.NotNull(scene);
        Assert.True(MermaidLimits.FitsLongText(scene.Width, scene.Height));
        Assert.True(scene.Height > MermaidLimits.MaxTextRows && scene.Width * scene.Height > MermaidLimits.MaxTextCells);
        // Nothing smaller was refused on the way: the next message would not fit.
        Assert.False(MermaidLimits.FitsLongText(scene.Width, scene.Height + perMessage), $"{scene.Width} x {scene.Height}");
        Assert.Contains($"m{most - 1}", scene.ToText(), StringComparison.Ordinal);
        Assert.Equal(title.Length > 0, scene.ToText().Contains("A title", StringComparison.Ordinal));

        Assert.Null(Draw(Source(type, participants, most + 1, title), out errors));
        Assert.Equal(DiagnosticCode.DrawingTooLarge, Assert.Single(errors).Code);
    }

    [Fact]
    public void OtherTypes_KeepTheSmallerLimit() {
        var source = new StringBuilder("kanban\n  todo[Todo]\n");
        for (int i = 0; i < 300; i++)
            source.Append(CultureInfo.InvariantCulture, $"    t{i}[Task {i}]\n");
        Assert.Null(Draw(source.ToString(), out Diagnostic[] errors));
        Assert.Equal(DiagnosticCode.DrawingTooLarge, Assert.Single(errors).Code);
    }
}
