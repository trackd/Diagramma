using Diagramma.Rendering;

namespace Diagramma.Tests.Rendering.Cells;

/// <summary>Scene cells pass one gate that turns what a terminal acts on into U+FFFD (security audit findings 10 and 11).</summary>
public sealed class TerminalSafetyTests {
    [Theory]
    [InlineData("a\u001B[31mb", "a\uFFFD[31mb")]
    [InlineData("\u009B31m\u009D52;c;x\u0007", "\uFFFD31m\uFFFD52;c;x\uFFFD")]
    [InlineData("tab\there\r\nnext\u007F\u0000", "tab\uFFFDhere\uFFFD\nnext\uFFFD\uFFFD")]
    public void Controls_BecomeReplacementCharacters(string cells, string safe) => Assert.Equal(safe, TextScene.TerminalSafe(cells));

    [Theory]
    [InlineData("┌─┐\n│A│\n└─┘")]
    [InlineData("é \u00A0 \u00A0\u00FF\u0100 \u202E")]
    public void TextWithNone_IsTheSameString(string cells) => Assert.Same(cells, TextScene.TerminalSafe(cells));

    [Fact]
    public void EveryScene_PassesTheGate() {
        var scene = new TextScene(3, 1, "", "a\u001Bb", [], [], [], [], []);
        Assert.Equal("a\uFFFDb", scene.ToText());
        Assert.Equal("a\uFFFDb", scene.ToText(CellCharset.Unicode));
        Assert.DoesNotContain('\u001B', scene.ToText(CellCharset.Ascii));
    }
}
