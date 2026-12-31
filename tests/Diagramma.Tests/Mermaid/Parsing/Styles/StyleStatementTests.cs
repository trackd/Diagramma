using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

/// <summary>The shared classDef, class, style, :::, linkStyle and click statements.</summary>
public sealed class StyleStatementTests {
    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T node in document.Descendants<T>())
            list.Add(node);
        return list;
    }

    private static List<string> Names(MermaidDocument document, NameList list) {
        var names = new List<string>();
        foreach (SourceSpan name in list)
            names.Add(document.Text(name).ToString());
        return names;
    }

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    public static TheoryData<string> StyledTypes => new() {
        "flowchart TD\nA --> B\nclassDef hot fill:#f00 , stroke-width : 2px !important\nclass A,B hot\nstyle A color:#fff",
        "stateDiagram-v2\nA --> B\nclassDef hot fill:#f00 , stroke-width : 2px !important\nclass A,B hot\nstyle A color:#fff",
        "classDiagram\nA --> B\nclassDef hot fill:#f00 , stroke-width : 2px !important\ncssClass \"A,B\" hot\nstyle A color:#fff",
        "erDiagram\nA ||--o{ B : has\nclassDef hot fill:#f00 , stroke-width : 2px\nclass A,B hot\nstyle A color:#fff",
        "block-beta\nA B\nclassDef hot fill:#f00 , stroke-width : 2px !important\nclass A,B hot\nstyle A color:#fff",
    };

    [Fact]
    public void Requirement_UsesTheSharedStatements() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("requirementDiagram\nrequirement A {\nid: 1\n}\nrequirement B {\nid: 2\n}\nclassDef hot fill:#f00, stroke-width : 2px\nclass A,B hot\nstyle A color:#fff");
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Equal(["hot"], Names(document, Assert.Single(All<StyleClassDefinition>(document)).Names));
        Assert.Equal(3, All<StyleDeclaration>(document).Count);
        StyleClassAssignment assignment = Assert.Single(All<StyleClassAssignment>(document));
        Assert.Equal(["A", "B"], Names(document, assignment.Targets));
        Assert.Equal(["hot"], Names(document, assignment.Classes));
        Assert.Equal(["A"], Names(document, Assert.Single(All<StyleStatement>(document)).Targets));
    }

    [Theory]
    [MemberData(nameof(StyledTypes))]
    public void EveryStyledType_UsesTheSharedStatements(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));

        StyleClassDefinition classDef = Assert.Single(All<StyleClassDefinition>(document));
        Assert.Equal(["hot"], Names(document, classDef.Names));
        Assert.False(classDef.IsDefault);
        List<StyleDeclaration> declarations = All<StyleDeclaration>(document);
        Assert.Equal(3, declarations.Count);
        Assert.Equal(("fill", "#f00", false), (declarations[0].Property.ToString(), declarations[0].Value.ToString(), declarations[0].IsImportant));
        // Mermaid 13's ER style state has no `!`, so its row leaves `!important` out.
        bool important = !source.StartsWith("erDiagram", StringComparison.Ordinal);
        Assert.Equal(("stroke-width", "2px", important), (declarations[1].Property.ToString(), declarations[1].Value.ToString(), declarations[1].IsImportant));
        Assert.Equal(classDef.Node, declarations[0].Node.Parent);

        StyleClassAssignment assignment = Assert.Single(All<StyleClassAssignment>(document));
        Assert.Equal(["A", "B"], Names(document, assignment.Targets));
        Assert.Equal(["hot"], Names(document, assignment.Classes));
        StyleStatement style = Assert.Single(All<StyleStatement>(document));
        Assert.Equal(["A"], Names(document, style.Targets));
        Assert.Equal(style.Node, declarations[2].Node.Parent);
    }

    [Theory]
    [InlineData("flowchart TD\nA:::hot --> B\nclassDef hot fill:#f00", "A", SyntaxKind.FlowchartNode)]
    [InlineData("stateDiagram-v2\nA:::hot --> B\nclassDef hot fill:#f00", "A", SyntaxKind.StateNode)]
    [InlineData("classDiagram\nclass A:::hot\nclassDef hot fill:#f00", "A", SyntaxKind.ClassNode)]
    [InlineData("erDiagram\nA:::hot {\nint x\n}\nclassDef hot fill:#f00", "A", SyntaxKind.EntityNode)]
    public void ClassRefs_NameTheirOwner(string source, string owner, SyntaxKind ownerKind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        StyleClassReference reference = Assert.Single(All<StyleClassReference>(document));
        Assert.Equal("hot", reference.Name.ToString());
        Assert.Equal(ownerKind, reference.Owner.Kind);
        Assert.StartsWith(owner, reference.Owner.Text.ToString(), StringComparison.Ordinal);
        Assert.NotNull(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 }));
    }

    [Fact]
    public void ClassDefDefault_AndNameLists() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA --> B\nclassDef a,default fill:#fff");
        StyleClassDefinition classDef = Assert.Single(All<StyleClassDefinition>(document));
        Assert.True(classDef.IsDefault);
        Assert.Equal(["a", "default"], Names(document, classDef.Names));
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B\nB --> C\nlinkStyle default interpolate basis stroke:#f00,stroke-width:2px", null, "basis")]
    [InlineData("flowchart TD\nA --> B\nB --> C\nlinkStyle 0,1 stroke:#f00,stroke-width:2px", 1, "")]
    public void LinkStyles_SplitTargetsInterpolateAndDeclarations(string source, int? lastIndex, string interpolate) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        LinkStyle link = Assert.Single(All<LinkStyle>(document));
        List<LinkStyleTarget> targets = All<LinkStyleTarget>(document);
        Assert.Equal(lastIndex, targets[^1].Index);
        Assert.Equal(lastIndex is null, targets[^1].IsDefault);
        Assert.Equal(interpolate, link.Interpolate.ToString());
        Assert.Equal(interpolate.Length > 0, link.HasInterpolate);
        Assert.Equal(["stroke", "stroke-width"], All<StyleDeclaration>(document).Select(d => d.Property.ToString()));
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 })!;
        Assert.NotNull(scene);
        Assert.Equal(MermaidDiagram.ArrangeText(source[..source.IndexOf("\nlinkStyle", StringComparison.Ordinal)], new TextLayoutOptions { Width = 120 })!.ToText(), scene.ToText());
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B\nclick A call notify(\"x\", 1) \"Tip\"", ClickAction.Callback, "notify", "\"x\", 1", "Tip", LinkTarget.None)]
    [InlineData("flowchart TD\nA --> B\nclick A \"https://example.com\" _top", ClickAction.Link, "https://example.com", null, null, LinkTarget.Top)]
    [InlineData("stateDiagram-v2\nA --> B\nclick A href \"https://example.com\" \"Go\" _self", ClickAction.Link, "https://example.com", null, "Go", LinkTarget.Self)]
    [InlineData("classDiagram\nclass A\nlink A \"https://example.com\" \"Go\"", ClickAction.Link, "https://example.com", null, "Go", LinkTarget.None)]
    [InlineData("classDiagram\nclass A\ncallback A \"fn\" \"Tip\"", ClickAction.Callback, "fn", null, "Tip", LinkTarget.None)]
    [InlineData("gantt\nclick a href \"https://example.com\"\nA: a, 2020-01-01, 1d", ClickAction.Link, "https://example.com", null, null, LinkTarget.None)]
    [InlineData("gantt\nclick a call fn(\"x\")\nA: a, 2020-01-01, 1d", ClickAction.Callback, "fn", "\"x\"", null, LinkTarget.None)]
    public void Clicks_AreStructured(string source, ClickAction action, string value, string? arguments, string? tooltip, LinkTarget window) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Click click = Assert.Single(All<Click>(document));
        Assert.Equal(action, click.Action);
        Assert.Equal(value, click.Value.ToString());
        Assert.Equal(arguments is not null, click.HasArguments);
        if (arguments is not null)
            Assert.Equal(arguments, Text(document, click.ArgumentsSpan));
        Assert.Equal(tooltip is not null, click.HasTooltip);
        Assert.Equal(tooltip ?? "", click.Tooltip.ToString());
        Assert.Equal(window, click.Window);
    }

    [Fact]
    public void StateClick_IsKeptAndRendersWithAnInfo() {
        const string source = "stateDiagram-v2\nA --> B\nclick A \"https://example.com\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(Assert.Single(All<Click>(document)).TryGetTarget(out SyntaxNode target));
        Assert.Equal(SyntaxKind.StateNode, target.Kind);
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("flowchart TD\nA --> B\nclassDef hot", DiagnosticCode.InvalidStyle, DiagnosticSeverity.Error)]
    [InlineData("stateDiagram-v2\nA --> B\nstyle A", DiagnosticCode.InvalidStyle, DiagnosticSeverity.Warning)]
    [InlineData("flowchart TD\nA --> B\nclassDef hot nope", DiagnosticCode.StylePropertyDropped, DiagnosticSeverity.Warning)]
    [InlineData("flowchart TD\nA --> B\nlinkStyle x stroke:#f00", DiagnosticCode.InvalidLinkStyle, DiagnosticSeverity.Error)]
    [InlineData("stateDiagram-v2\nA --> B\nclick A href", DiagnosticCode.InvalidClick, DiagnosticSeverity.Error)]
    [InlineData("classDiagram\nclass A\nlink A notquoted", DiagnosticCode.InvalidClick, DiagnosticSeverity.Error)]
    [InlineData("gantt\nclick a call fn(\nA: a, 2020-01-01, 1d", DiagnosticCode.InvalidClick, DiagnosticSeverity.Error)]
    public void MalformedStatements_AreReported(string source, DiagnosticCode code, DiagnosticSeverity severity) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code && diagnostic.Severity == severity);
    }

    [Fact]
    public void ReusedContext_ParsesStylesWithoutAllocating() {
        const string source = "flowchart TD\nA:::hot --> B\nB --> C\nclassDef hot fill:#f00,stroke:#000 !important\nclass A,B hot\nstyle C color:#fff\nlinkStyle 0,1 interpolate basis stroke:#f00\nclick A call fn(1) \"Tip\"";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(4, All<StyleDeclaration>(document).Count);
    }
}
