namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>Mermaid 13's label warnings (core/src/text/markdown-warning.ts): once per render, at the first label that has one.</summary>
public sealed class LabelWarningTests {
    private const string MarkdownMessage = "Markdown is read only in \"`…`\" or with markdownAlwaysOn: true.";
    private const string HtmlMessage =
        "HTML in labels is not drawn (for <img>, set imageLabels: true): tags are shown as written.";

    [Theory]
    [InlineData("flowchart LR\nA[\"<div>x</div>\"]", "<div>x</div>")]
    [InlineData("flowchart LR\nA[<table>x]", "<table>x")]
    [InlineData("flowchart LR\nA[\"<img src='a.png'>\"]", "<img src='a.png'>")]
    [InlineData("flowchart LR\nA[\"<Table border=1>\"]", "<Table border=1>")]
    [InlineData("flowchart LR\nA[\"</Table>\"]", "</Table>")]
    [InlineData("flowchart LR\nA -- \"<span>e</span>\" --> B", "<span>e</span>")]
    [InlineData("sequenceDiagram\nA->>B: <code>x</code>", "<code>x</code>")]
    [InlineData("sequenceDiagram\nNote over A: <p>x</p>", "<p>x</p>")]
    [InlineData("classDiagram\nclass A[\"<div>x</div>\"]", "<div>x</div>")]
    [InlineData("stateDiagram-v2\nA : <kbd>x</kbd>", "<kbd>x</kbd>")]
    [InlineData("architecture-beta\nservice a(server)[<ul>x]", "<ul>x")]
    [InlineData("mindmap\nroot((<h1>x</h1>))", "<h1>x</h1>")]
    public void HtmlOnlyTag_WarnsOnceAtTheFirstLabelInPixelOutput(string source, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(HtmlMessage, warning.Message);
        Assert.Contains(label, source.Substring(warning.Span.Start, warning.Span.Length), StringComparison.Ordinal);
        // Arranging the retained document again keeps the one warning.
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Theory]
    [InlineData("flowchart LR\nA[\"<b>bold</b> <i>it</i> <u>u</u> <s>s</s> <sub>1</sub><sup>2</sup>\"]")]
    [InlineData("flowchart LR\nA[\"a<br>b<br/>c\"]")]
    [InlineData("flowchart LR\nA[\"<a href='https://example.com'>link</a>\"]")]
    [InlineData("flowchart LR\nA[\"<custom>x</custom>\"]")]
    [InlineData("flowchart LR\nA[\"<Table>\"]")]
    [InlineData("flowchart LR\nA[\"&lt;div&gt;x&lt;/div&gt;\"]")]
    [InlineData("flowchart LR\nA[\"<<div>>\"]")]
    [InlineData("flowchart LR\nA[\"<div\"]")]
    [InlineData("flowchart LR\nA[\"`\\<div>`\"]")]
    [InlineData("flowchart LR\nA[\"`[x](https://a.b/<div>)`\"]")]
    [InlineData("flowchart LR\nA[\"code `<div>` span\"]")]
    [InlineData("flowchart LR\nA[\"math $$<div>$$\"]")]
    public void TagsTheSvgTextDraws_AndTagsThatAreNotHtml_DoNotWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Theory]
    [InlineData("pie\n\"<div>x</div>\" : 1")]
    [InlineData("pie title <div>x</div>\n\"a\" : 1")]
    [InlineData("quadrantChart\nquadrant-1 \"<div>x</div>\"")]
    [InlineData("quadrantChart\nA: [0.3, 0.6]\ntitle <div>x</div>")]
    [InlineData("gantt\nsection S\n<div>x</div> :a1, 2024-01-01, 1d")]
    [InlineData("journey\nsection S\n<div>x</div>: 5: Me")]
    [InlineData("timeline\n2020 : <div>x</div>")]
    [InlineData("kanban\ncol[<div>x</div>]\n  t[task]")]
    [InlineData("kanban\ncol[c]\n  t[<div>x</div>]")]
    [InlineData("erDiagram\nA[\"<div>x</div>\"]")]
    [InlineData("requirementDiagram\nrequirement r {\ntext: \"<div>x</div>\"\n}")]
    [InlineData("treemap\n\"<div>x</div>\": 1")]
    [InlineData("C4Context\nPerson(a, \"<div>x</div>\")")]
    [InlineData("block-beta\nA[\"<div>x</div>\"]")]
    [InlineData("xychart-beta\ntitle \"<div>x</div>\"\nx-axis [a, b]\nbar [1, 2]")]
    [InlineData("sankey-beta\n<div>x</div>,B,6")]
    [InlineData("packet\n0-15: \"<div>x</div>\"")]
    [InlineData("radar-beta\naxis A[\"<div>x</div>\"],B,C\ncurve a{1,2,3}")]
    [InlineData("venn\nset A[\"<div>x</div>\"]")]
    [InlineData("ishikawa\n<div>x</div>\n  cause")]
    [InlineData("treeView-beta\n<div>x</div>\n  a")]
    [InlineData("usecase-beta\nactor \"<div>x</div>\"")]
    [InlineData("cynefin-beta\ntitle <div>x</div>")]
    [InlineData("zenuml\nA.m(\"<div>x</div>\")")]
    [InlineData("stateDiagram-v2\nstate \"<div>x</div>\" as A")]
    [InlineData("classDiagram\nclass A {\n+<div>x</div>\n}")]
    [InlineData("architecture-beta\ngroup g(cloud)[<div>x</div>]")]
    [InlineData("C4Context\ntitle <div>x</div>")]
    [InlineData("railroad-ebnf-beta\nexpr = ? <div>x</div> ? ;")]
    public void HtmlOnlyTag_WarnsInEveryTypeWhoseLabelsMermaidReads(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Theory]
    [InlineData("gitGraph\ncommit id: \"<div>x</div>\"")]
    [InlineData("railroad-ebnf-beta\nexpr = '<div>x</div>' ;")]
    public void TypesThatDrawTextAsWritten_DoNotWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Theory]
    [InlineData("flowchart LR\nA[**bold**]", "**bold**")]
    [InlineData("flowchart LR\nA[\"a _it_ b\"]", "a _it_ b")]
    [InlineData("flowchart LR\nA[\"__init__\"]", "__init__")]
    [InlineData("flowchart LR\nA[\"see [docs](https://x.y)\"]", "see [docs](https://x.y)")]
    [InlineData("flowchart LR\nA[\"mail [me](mailto:a@b)\"]", "mail [me](mailto:a@b)")]
    [InlineData("flowchart LR\nA[\"[file](a.md)\"]", "[file](a.md)")]
    [InlineData("flowchart LR\nA[\"[up](../x)\"]", "[up](../x)")]
    [InlineData("flowchart LR\nA[\"[sec](#s)\"]", "[sec](#s)")]
    [InlineData("flowchart LR\nA -- \"**e**\" --> B", "**e**")]
    [InlineData("sequenceDiagram\nparticipant __init__", "__init__")]
    [InlineData("sequenceDiagram\nA->>B: a *b* c", "a *b* c")]
    [InlineData("classDiagram\nclass A {\n+_id_\n}", "+_id_")]
    [InlineData("pie\n\"**x**\" : 1", "**x**")]
    [InlineData("gantt\nsection S\n**t** :a1, 2024-01-01, 1d", "**t**")]
    [InlineData("journey\nsection S\n*t*: 5: Me", "*t*")]
    public void MarkdownInAPlainLabel_WarnsOnceAtTheFirstLabel(string source, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(MarkdownMessage, warning.Message);
        Assert.Contains(label, source.Substring(warning.Span.Start, warning.Span.Length), StringComparison.Ordinal);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
    }

    [Theory]
    [InlineData("flowchart LR\nA[\"`**bold**`\"]")]
    [InlineData("%%{init: {\"markdownAlwaysOn\": true}}%%\nflowchart LR\nA[**bold**]")]
    [InlineData("flowchart LR\nA[snake_case]")]
    [InlineData("flowchart LR\nA[my_file_name.ts]")]
    [InlineData("flowchart LR\nA[__init__.py]")]
    [InlineData("flowchart LR\nA[2*3*4]")]
    [InlineData("flowchart LR\nA[\"a * b * c\"]")]
    [InlineData("flowchart LR\nA[\"[*]\"]")]
    [InlineData("flowchart LR\nA[\"* lone\"]")]
    [InlineData("flowchart LR\nA[\"see [1](2)\"]")]
    [InlineData("flowchart LR\nA[\"[TODO](later)\"]")]
    [InlineData("flowchart LR\nA[\"x[a](b.md)\"]")]
    [InlineData("flowchart LR\nA[\"[](b.md)\"]")]
    [InlineData("flowchart LR\nA[\"![pic](a.png)\"]")]
    [InlineData("flowchart LR\nA[\"code `**x**` span\"]")]
    [InlineData("flowchart LR\nA[\"math $$a_b_c$$\"]")]
    [InlineData("flowchart LR\nA[\"\\[a](b.md)\"]")]
    [InlineData("classDiagram\nclass A {\n- String id\n+List~int~ items\n}")]
    [InlineData("stateDiagram-v2\nA : **b**")]
    [InlineData("erDiagram\n\"This **is** _Markdown_\"")]
    [InlineData("gitGraph\ncommit id: \"**x**\"")]
    public void MarkdownThatIsReadOrIsNoMarkdown_DoesNotWarn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
    }

    [Fact]
    public void TextOutput_AlsoWarnsMarkdownNotRead() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"**a**\"] --> B[\"_b_\"]");
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
    }

    [Fact]
    public void ImageLabels_IsOffByDefault_AndAMarkdownImageInAPlainLabelWarnsOnlyWhenOn() {
        Assert.False(new PixelLayoutOptions().ImageLabels);
        const string Source = "flowchart LR\nA[\"![pic](a.png)\"]";
        using var context = new MermaidParserContext();
        MermaidDocument off = context.ParseReused(Source);
        Assert.NotNull(MermaidDiagram.Arrange(off));
        Assert.DoesNotContain(off.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
        MermaidDocument on = context.ParseReused(Source);
        Assert.NotNull(MermaidDiagram.Arrange(on, new PixelLayoutOptions { ImageLabels = true }));
        Assert.Single(on.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
        // The setting lasts only for its own arrangement.
        MermaidDocument after = context.ParseReused(Source);
        Assert.NotNull(MermaidDiagram.Arrange(after));
        Assert.DoesNotContain(after.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.MarkdownNotRead);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImgTag_IsShownAsWrittenWithAWarning_UnlessImagesAreDrawn(bool imageLabels) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"<img src='a.png'>\"]");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ImageLabels = imageLabels }));
        Assert.Equal(imageLabels ? "" : "<img src='a.png'>", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.Equal(imageLabels ? 0 : 1, document.Diagnostics.ToArray().Count(item => item.Code == DiagnosticCode.HtmlNotRendered));
    }

    [Fact]
    public void ManyLabels_GiveOneWarningAtTheFirst() {
        const string Source = "flowchart LR\nA[\"<div>a</div>\"] --> B[\"<table>b</table>\"]\nB --> C[\"<p>c</p>\"]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
        Assert.Equal("<div>a</div>", Source.Substring(warning.Span.Start, warning.Span.Length).Trim('"'));
    }

    [Fact]
    public void TextOutput_ShowsTheTagWithoutWarning() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"<div>x</div>\"]");
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(document));
        Assert.Contains("<div>x</div>", scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }

    [Fact]
    public void PixelSceneFromCells_StillWarns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"<div>x</div>\"]");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells }));
        Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.HtmlNotRendered);
    }
}
