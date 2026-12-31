using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

public sealed class CutTextTests {
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("x %%{a}%% y", "x  y")]
    [InlineData("x %%{}%% y", "x %%{}%% y")]
    [InlineData("x\n%%{ : 1}%%\ny", "x\n%%{ : 1}%%\ny")]
    [InlineData("x %%{}%% %%{a}%%y", "x %%{}%% y")]
    [InlineData("x\n%% c\ny", "x\ny")]
    [InlineData("x\r\n  %% c\r\ny", "x\r\ny")]
    [InlineData("x\r%% c\ry", "x\ry")]
    [InlineData("x\n%%{a}%%%% c\ny", "x\ny")]
    [InlineData("x\n  %%{a}%% %% c\ny", "x\ny")]
    [InlineData("x\n%% c %%{a:\n1}%% d\ny", "x\ny")]
    [InlineData("x %% c", "x %% c")]
    [InlineData("%% c\ny", "%% c\ny")]
    [InlineData("x %%{a: 1", "x ")]
    [InlineData("hi %%{wrap: foo bar", "hi bar")]
    [InlineData("hi %%{wrap foo bar", "hi bar")]
    [InlineData("hi %%{wrap: -foo\u2028 bar", "hi bar")]
    [InlineData("hi %%{wrap: foo %%{wrap: foo bar", "hi bar")]
    [InlineData("hi %%{ : foo bar", "hi %%{ : foo bar")]
    public void Cooked_CutsDirectivesThenCommentLines(string raw, string expected) => Assert.Equal(expected, CutText.Cooked(raw));

    [Theory]
    [InlineData("stateDiagram-v2\nA: x{0}y")]
    [InlineData("journey\nx{0}y: 3: Me")]
    [InlineData("timeline\nx{0}y : e")]
    [InlineData("mindmap\n  a[x{0}y]")]
    [InlineData("kanban\n  a[x{0}y]")]
    [InlineData("gantt\ndateFormat YYYY-MM-DD\nx{0}y: a, 2026-01-01, 3d")]
    public void EntityCode_IsReadOverTheDirectivesInside(string source) {
        Assert.Contains("x#y", Draw("#3%%{a}%%5;"), StringComparison.Ordinal);
        Assert.Contains("x&y", Draw("#%%{a}%%amp;"), StringComparison.Ordinal);
        Assert.Contains("x&y", Draw("#a%%{a}%%%%{b}%%mp%%{c}%%;"), StringComparison.Ordinal);

        string Draw(string code) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source.Replace("{0}", code, StringComparison.Ordinal));
            Assert.False(document.HasErrors);
            return MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 200 }).ToText();
        }
    }
}
