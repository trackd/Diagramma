using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>What a fragment's header says: Mermaid 13 draws the kind, its number, and the condition with the written loop word.</summary>
public sealed class ZenUmlFragmentHeaderTests {
    [Theory]
    [InlineData("if(ready){A->B: x}", "1|ALT|IF|ready")]
    [InlineData("if(a){A->B: x}else if(b){A->B: y}else{A->B: z}", "1|ALT|IF|a|ELSE IF|b|ELSE")]
    [InlineData("while(ready){A->B: x}", "1|LOOP|WHILE|ready")]
    [InlineData("for(item)\n{A->B: x}", "1|LOOP|FOR|item")]
    [InlineData("forEach(item){A->B: x}", "1|LOOP|FOREACH|item")]
    [InlineData("foreach(\"each item\"){A->B: x}", "1|LOOP|FOREACH|\"each item\"")]
    [InlineData("loop(ready){A->B: x}", "1|LOOP|LOOP|ready")]
    [InlineData("loop{A->B: x}", "1|LOOP")]
    [InlineData("// note\nwhile(ready){A->B: x}", "1|LOOP|WHILE|ready")]
    [InlineData("opt(ready){A->B: x}", "1|OPT|IF|ready")]
    [InlineData("opt{A->B: x}", "1|OPT")]
    [InlineData("par{A->B: x}", "1|PAR")]
    [InlineData("critical(lock){A->B: x}", "1|CRITICAL|lock")]
    [InlineData("section(Read){A->B: x}", "1|Read")]
    [InlineData("frame(Read){A->B: x}", "1|Read")]
    [InlineData("try{A->B: x}catch(e){A->B: y}finally{A->B: z}", "1|TRY|CATCH|e|FINALLY")]
    public void Header_ShowsKindNumberAndCondition(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        // Mermaid 13 writes the kind in a tab and the keyword and condition of each branch under it (diagram-zenuml/src/render/core-fragment.ts).
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(expected, string.Join('|', drawing.Labels.Where(label => label.Value is not ("A" or "B" or "x" or "y" or "z" or "note") && !label.Value.StartsWith("1.", StringComparison.Ordinal)).Select(label => label.Value)));
    }
}
