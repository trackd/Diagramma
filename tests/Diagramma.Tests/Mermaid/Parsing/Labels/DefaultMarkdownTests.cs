using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

/// <summary>Types whose <c>markdownAlwaysOn</c> Mermaid 13.0.0 sets by default read every label as markdown, with no backticks.</summary>
public sealed class DefaultMarkdownTests {
    [Theory]
    [InlineData("erDiagram\n\"This **is** _Markdown_\"", ScenePartKind.Node, "This is Markdown")]
    [InlineData("erDiagram\nA[\"**b** c\"] {\nint x\n}", ScenePartKind.Node, "b c\nint x")]
    [InlineData("erDiagram\nA {\nint x PK \"a **b** c\"\n}", ScenePartKind.Node, "A\nint x PK \"a b c\"")]
    [InlineData("erDiagram\nA ||--o{ B : \"**has** it\"", ScenePartKind.Edge, "has it")]
    [InlineData("erDiagram\nsubgraph S [\"**t** x\"]\nA\nend", ScenePartKind.Group, "t x")]
    [InlineData("requirementDiagram\nrequirement \"__a__\" {\ntext: \"*it* **bold**\"\n}", ScenePartKind.Node, "<<Requirement>>\na\nText: it bold")]
    [InlineData("requirementDiagram\nrequirement a {\nid: \"__i__\"\ntext: some *bold* text\n}", ScenePartKind.Node, "<<Requirement>>\na\nID: i\nText: some bold text")]
    [InlineData("erDiagram\n__proto__ ||--|{ ORDER : place", ScenePartKind.Node, "proto")]
    [InlineData("erDiagram\nsubgraph __s__\nA\nend", ScenePartKind.Group, "s")]
    [InlineData("erDiagram\nsubgraph S [__t__ \"x\"]\nA\nend", ScenePartKind.Group, "t x")]
    [InlineData("erDiagram\nBOOK {\nstring author-ref[name](1)\n}", ScenePartKind.Node, "BOOK\nstring author-refname")]
    [InlineData("erDiagram\nA {\n**int** _x_ PK, FK \"c\"\nint order_item\n}", ScenePartKind.Node, "A\nint x PK, FK \"c\"\nint order_item")]
    [InlineData("erDiagram\nA {\n`*t*` `__n__` UK\n}", ScenePartKind.Node, "A\nt n UK")]
    [InlineData("requirementDiagram\nelement __proto__ {\ntype: __t__\ndocref: src/_a_.cs\n}", ScenePartKind.Node, "<<Element>>\nproto\nType: t\nDoc Ref: src/a.cs")]
    [InlineData("requirementDiagram\nrequirement r {\nid: __i__\nrisk: high\n}", ScenePartKind.Node, "<<Requirement>>\nr\nID: i\nRisk: High")]
    [InlineData("architecture-beta\nservice a(server)[\"a\\\\\"]", ScenePartKind.Node, "a\\")]
    [InlineData("architecture-beta\nservice a(server)[\"C:\\\\dir \\_y\\_ \\\"q\\\"\"]", ScenePartKind.Node, "C:\\dir _y_ \"q\"")]
    [InlineData("architecture-beta\nservice a(server)[**A** b]", ScenePartKind.Node, "A b")]
    [InlineData("architecture-beta\ngroup g(cloud)[__G__]\nservice a(server)[A] in g", ScenePartKind.Group, "G")]
    [InlineData("architecture-beta\nservice a(server)[A]\nservice b(server)[B]\na:R -[\"_e_\"]- L:b", ScenePartKind.Edge, "e")]
    [InlineData("stateDiagram-v2\nA : **b** \\*c\\*", ScenePartKind.Node, "b *c*")]
    [InlineData("stateDiagram-v2\nstate \"a *b*\" as X", ScenePartKind.Node, "a b")]
    [InlineData("stateDiagram-v2\nA : **t**\nA : - x", ScenePartKind.Node, "t\n• x")]
    [InlineData("stateDiagram-v2\nstate \"__c__ d\" as X {\nA\n}", ScenePartKind.Group, "c d")]
    [InlineData("stateDiagram-v2\nA --> B : **go** [on](https://x.y)", ScenePartKind.Edge, "go on")]
    [InlineData("stateDiagram-v2\nnote left of A : a _b_", ScenePartKind.Note, "a b")]
    [InlineData("stateDiagram-v2\nnote left of A\n **a**\n - b\nend note", ScenePartKind.Note, "a\n• b")]
    [InlineData("stateDiagram-v2\nA : `**b** c`", ScenePartKind.Node, "**b** c")]
    [InlineData("stateDiagram-v2\nA : \"`**b** c`\"", ScenePartKind.Node, "b c")]
    [InlineData("stateDiagram-v2\nA : \"b c\"", ScenePartKind.Node, "\"b c\"")]
    [InlineData("stateDiagram-v2\nA --> B : \"b c\"", ScenePartKind.Edge, "\"b c\"")]
    [InlineData("kanban\n  **todo** x", ScenePartKind.Group, "todo x")]
    [InlineData("kanban\n  a[\"_b_ c\"]", ScenePartKind.Group, "b c")]
    [InlineData("kanban\n  a\n    b[**c** `d`]", ScenePartKind.Node, "c d")]
    [InlineData("kanban\n  a\n    \"q **r**\"", ScenePartKind.Node, "\"q r\"")]
    [InlineData("kanban\n  a\n    b[c]@{ label: \"*d* e\", ticket: \"**T** 1\", assigned: '_me_ too' }", ScenePartKind.Node, "d e\nticket: T 1\nassigned: me too")]
    [InlineData("mindmap\n  root((**a** b))", ScenePartKind.Node, "a b")]
    [InlineData("mindmap\n  a[\"*b*\"]", ScenePartKind.Node, "b")]
    [InlineData("mindmap\n  a{{__b__}}", ScenePartKind.Node, "b")]
    [InlineData("mindmap\n  a))\"[b](https://x.y)\"((", ScenePartKind.Node, "b")]
    [InlineData("mindmap\n  a)- b(", ScenePartKind.Node, "• b")]
    [InlineData("mindmap\n  a **b**", ScenePartKind.Node, "a b")]
    public void Labels_AreMarkdown(string source, ScenePartKind kind, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Kind == kind && part.Text == expected);

    /// <summary>Mermaid draws these as markdown too, which loses part of a name; Diagramma draws them as written. Math stays as written in every type.</summary>
    [Theory]
    [InlineData("erDiagram\nA ||--|| B : \"$$a\\,b$$\"", ScenePartKind.Edge, "$$a\\,b$$")]
    [InlineData("architecture-beta\nservice __a__(server)", ScenePartKind.Node, "__a__")]
    [InlineData("architecture-beta\nservice a(server)[\"$$a\\,b$$\"]", ScenePartKind.Node, "$$a\\,b$$")]
    [InlineData("stateDiagram-v2\n__init__ --> _a_", ScenePartKind.Node, "__init__")]
    [InlineData("stateDiagram-v2\nA : $$x\\,y$$ *z*", ScenePartKind.Node, "$$x\\,y$$ *z*")]
    [InlineData("kanban\n  _todo_", ScenePartKind.Group, "_todo_")]
    [InlineData("kanban\n  a\n    b[c]@{ assigned: __me__ }", ScenePartKind.Node, "c\nassigned: __me__")]
    [InlineData("kanban\n  a\n    b[$$x\\,y$$]", ScenePartKind.Node, "$$x\\,y$$")]
    [InlineData("mindmap\n  src/__init__.py", ScenePartKind.Node, "src/__init__.py")]
    [InlineData("mindmap\n  a[$$x\\,y$$]", ScenePartKind.Node, "$$x\\,y$$")]
    public void BareNamesAndMath_StayAsWritten(string source, ScenePartKind kind, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Kind == kind && part.Text == expected);

    [Theory]
    [InlineData("---\nconfig:\n  er:\n    markdownAlwaysOn: false\n---\nerDiagram\n\"**x**\"", "**x**")]
    [InlineData("%%{init: {\"markdownAlwaysOn\": false}}%%\nerDiagram\n\"**x**\"", "**x**")]
    [InlineData("%%{init: {\"er\": {\"markdownAlwaysOn\": false}}}%%\nerDiagram\nA[\"`**x**`\"]", "x")]
    [InlineData("---\nconfig:\n  er:\n    markdownAlwaysOn: true\n---\nerDiagram\n\"**x**\"", "x")]
    [InlineData("%%{init: {\"flowchart\": {\"markdownAlwaysOn\": false}}}%%\nerDiagram\n\"**x**\"", "x")]
    [InlineData("%%{init: {\"markdownAlwaysOn\": false, \"er\": {\"nodeSpacing\": 90, \"markdownAlwaysOn\": true}}}%%\nerDiagram\n\"**x**\"", "x")]
    [InlineData("---\nconfig:\n  flowchart:\n    markdownAlwaysOn: false\n---\nerDiagram\n\"**x**\"", "x")]
    [InlineData("---\nconfig:\n  er:\n    # markdownAlwaysOn: false\n    nodeSpacing: 90\n---\nerDiagram\n\"**x**\"", "x")]
    [InlineData("---\nconfig:\n  er: { nodeSpacing: 90, markdownAlwaysOn: false }\n---\nerDiagram\n\"**x**\"", "**x**")]
    [InlineData("---\nconfig:\n  er:\n    nodeSpacing: 90\n---\nerDiagram\n\"**x**\"", "x")]
    [InlineData("---\nconfig:\n  er:\n    markdownAlwaysOn: false\n---\nerDiagram\n__a__ {\n**int** x\n}", "__a__\n**int** x")]
    [InlineData("%%{init: {\"requirement\": {\"markdownAlwaysOn\": false}}}%%\nrequirementDiagram\nelement __e__ {\ntype: _t_\n}", "<<Element>>\n__e__\nType: _t_")]
    [InlineData("---\nconfig:\n  requirement:\n    markdownAlwaysOn: false\n---\nrequirementDiagram\nrequirement \"**x**\" {\nid: 1\n}", "<<Requirement>>\n**x**\nID: 1")]
    [InlineData("%%{init: {\"architecture\": {\"markdownAlwaysOn\": false}}}%%\narchitecture-beta\nservice a(server)[\"a\\\\ **b**\"]", "a\\\\ **b**")]
    [InlineData("---\nconfig:\n  state:\n    markdownAlwaysOn: false\n---\nstateDiagram-v2\nA : **x**", "**x**")]
    [InlineData("%%{init: {\"markdownAlwaysOn\": false}}%%\nstateDiagram-v2\nA : `x`", "`x`")]
    [InlineData("%%{init: {\"state\": {\"markdownAlwaysOn\": false}}}%%\nstateDiagram-v2\nA : \"`**x**`\"", "x")]
    [InlineData("---\nconfig:\n  kanban:\n    markdownAlwaysOn: false\n---\nkanban\n  a\n    b[**x**]", "**x**")]
    [InlineData("%%{init: {\"mindmap\": {\"markdownAlwaysOn\": false}}}%%\nmindmap\n  a[**x**]", "**x**")]
    public void Configuration_TurnsMarkdownOff(string source, string expected) =>
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Kind == ScenePartKind.Node && part.Text == expected);

    [Theory]
    [InlineData("stateDiagram-v2\nA : **xy** z")]
    [InlineData("stateDiagram-v2\nA --> B : **xy** z")]
    [InlineData("stateDiagram-v2\nB : t\nB : **xy** z\nA --> B : c")]
    [InlineData("kanban\n  **xy** z")]
    [InlineData("kanban\n  a\n    b[**xy** z]")]
    [InlineData("kanban\n  a\n    b[c]@{ ticket: \"**xy** z\" }")]
    [InlineData("mindmap\n  a[**xy** z]")]
    public void Marks_StyleTheirText(string source) {
        Assert.Contains(Labels(source), static label => label.Value.Trim() == "xy" && (label.Decoration & LabelDecoration.Bold) != 0);
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA : **xy** z\nA --> B : **xy** z\nnote left of B : **xy** z")]
    [InlineData("kanban\n  **xy** z\n    b[**xy** z]")]
    [InlineData("mindmap\n  a[**xy** z]")]
    public void Cells_DrawNoMarks(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.Contains("xy z", scene.ToText());
        Assert.DoesNotContain("**", scene.ToText());
    }

    [Fact]
    public void KanbanTicketLink_NamesTheTicketAsWritten() {
        const string source = "%%{init: {\"kanban\": {\"ticketBaseUrl\": \"https://x.y/#TICKET#\"}}}%%\nkanban\n  a\n    b[c]@{ ticket: \"*T* 1\" }";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Contains(scene.Parts, static part => part.Text == "T 1" && part.Link?.Url == "https://x.y/*T* 1");
    }

    /// <summary>A card is as high as its wrapped bold title needs, and the next one starts below it.</summary>
    [Fact]
    public void KanbanCards_GrowWithStyledText() {
        const string source = "kanban\n  a\n    b[**one two three four five six seven eight nine ten eleven**]\n    c[plain]";
        GeometryLabel[] labels = Labels(source);
        var bold = labels.Where(static label => (label.Decoration & LabelDecoration.Bold) != 0).ToArray();
        float plain = labels.Single(static label => label.Value == "plain").Y;
        Assert.True(bold.Select(static label => label.Y).Distinct().Count() > 1);
        Assert.All(bold, label => Assert.True(label.Y + label.LineHeight < plain));
    }

    private static GeometryLabel[] Labels(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelSceneBuilder scene;
        Assert.True(source[0] switch {
            's' => StateLayout.Arrange(document, options, null, out scene, out _),
            'k' => KanbanLayout.Arrange(document, options, null, out scene, out _),
            _ => MindmapLayout.Arrange(document, options, null, out scene, out _),
        });
        return [.. scene.Labels];
    }
}
