using System.Text.Json;
using Diagramma.Editor.Web;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Xunit;

namespace Diagramma.Editor.Tests.Edits;

/// <summary>The corrections that the editor offers.</summary>
public sealed class FixTests {
    [Theory]
    [InlineData("flowchart LR\nsubgraph Shop\nA --> B", "Add 'end'")]
    // Only the drawing knows which layouts there are.
    [InlineData("---\nconfig:\n  layout: tidy-tre\n---\nflowchart LR\nA --> B", "Change to 'tidy-tree'")]
    [InlineData("flowchart LR\nA --> B", null)]
    [InlineData("", null)]
    public void GetFixes_AlsoKnowsWhatTheDrawingFinds(string source, string? title) {
        using var editor = new DiagramEditor();
        IReadOnlyList<DiagnosticFix> fixes = editor.GetFixes(source);
        Assert.Equal(title, fixes.Count == 0 ? null : Assert.Single(fixes).Title);
        if (title is not null)
            Assert.Empty(editor.GetFixes(fixes[0].Apply(source)));
    }

    [Fact]
    public void ATextThatIsTooLong_HasNone() {
        using var editor = new DiagramEditor();
        Assert.Empty(editor.GetFixes("flowchart LR\nA -> B\n" + new string(' ', 60_000)));
    }

    /// <summary>Each fix has the code and the place of a mistake that the drawing's answer lists, which is how a page brings them together.</summary>
    [Fact]
    public void TheAnswer_BelongsToTheMistakesOfTheDrawing() {
        const string source = "erDiagram\nA --> B : \"x\"";
        using var engine = new EditorEngine();
        using var answer = JsonDocument.Parse(engine.Fixes(source));
        byte[] drawing = engine.Render(source, "");
        using var drawn = JsonDocument.Parse(drawing.AsMemory(drawing.AsSpan().LastIndexOf((byte)'\n') + 1));
        JsonElement mistake = drawn.RootElement.GetProperty("diagnostics")[0];
        JsonElement[] fixes = [.. answer.RootElement.GetProperty("fixes").EnumerateArray()];
        Assert.Equal(["||--o{", "||--||", "}o--o{"], fixes.Select(fix => fix.GetProperty("changes")[0].GetProperty("text").GetString()));
        Assert.All(fixes, fix => {
            foreach (string name in (string[])["code", "start", "length"])
                Assert.Equal(mistake.GetProperty(name).ToString(), fix.GetProperty(name).ToString());
            JsonElement change = fix.GetProperty("changes")[0];
            Assert.Equal((12, 3), (change.GetProperty("start").GetInt32(), change.GetProperty("length").GetInt32()));
        });
    }
}
