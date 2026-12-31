namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>Class forms Mermaid 13's class lexer and parser (diagram-class rules.ts, base.ts) read differently from a line reader.</summary>
public sealed class ClassLexerLeftoverTests {
    /// <summary>A backticked part may end a dotted name: <c>N.`x y`</c> is the class <c>N.x y</c> (base.ts <c>className</c>).</summary>
    [Theory]
    [InlineData("class N.`x y`", "N.x y")]
    [InlineData("class N . `x`", "N.x")]
    [InlineData("class A B.`x y`", "AB.x y")]
    [InlineData("N.`x` --> N.x", "N.x")]
    public void DottedNamesMayEndInABacktickPart(string statement, string label) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + statement);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(scene.Parts, part => part.Text == label);
    }

    [Fact]
    public void ABacktickPartNamesTheSameClassAsTheWholeNameInBackticks() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nN.`x` --> B\nclass `N.x`\nclass N.`x`");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, All<ClassNode>(document).Count);
    }

    [Theory]
    [InlineData("`x`.B")]
    [InlineData("N.``")]
    [InlineData("N.`x`.B")]
    [InlineData(".`x`")]
    [InlineData("class X\nstyle N.bar fill:#f00")]
    [InlineData("class X\nstyle A-b fill:#f00")]
    [InlineData("class X\nstyle A,X fill:#f00")]
    [InlineData("class X\nstyle `X` fill:#f00")]
    public void IsRejected(string body) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused("classDiagram\n" + body).HasErrors);
    }

    [Theory]
    [InlineData("class A_b\nstyle A_b fill:#f00")]
    [InlineData("%%{}%%\nclass A")]
    [InlineData("  %%{ }%%  \nclass A")]
    [InlineData("%%{}%% A --> B\nclass A")]
    [InlineData("A --> B %% c")]
    [InlineData("A --> B %% c\n%% d\n%%{init: {}}%%\n")]
    [InlineData("A --> B %% c\n  \nC --> D")]
    [InlineData("A --> B : x %% c\nC --> D")]
    [InlineData("A : +int x %% c\nB --> C")]
    [InlineData("class A\nA %% c\nB")]
    [InlineData("class A { %% c\n}")]
    [InlineData("class A {\n  %% whole line\n}")]
    [InlineData("direction LR %% c\nA --> B")]
    [InlineData("style A fill:#f00 %% c\nA --> B")]
    public void IsAccepted(string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.False(document.HasErrors, string.Join(", ", document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)));
    }

    /// <summary>
    /// Mermaid's <c>%%</c> comment takes the line breaks after it, so the statement runs into the next one; after
    /// <c>class Name</c> its lexer reads no comment; a nameless <c>%%{}%%</c> in a class body stops the member rule.
    /// </summary>
    [Theory]
    [InlineData("A --> B %% c\nC --> D")]
    [InlineData("A --> B %% c\n\n%% d\nC --> D")]
    [InlineData("A --> B %% c\r\n\r\nC --> D")]
    [InlineData("A --> B %% c\nnote \"x\"")]
    [InlineData("A --> B %% c\nstyle A fill:#f00")]
    [InlineData("click A href \"x\" %% c\nB")]
    [InlineData("note \"x\" %% c\nB")]
    [InlineData("class A %% c")]
    [InlineData("class A[label] %% c")]
    [InlineData("class A:::foo %% c\nB")]
    [InlineData("namespace N {\nclass A %% c\n}")]
    [InlineData("class A {\n%%{}%%\n}")]
    public void ACommentThatMermaidReadsDifferentlyIsAnError(string body) {
        using var context = new MermaidParserContext();
        Assert.Contains(context.ParseReused("classDiagram\n" + body).Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
    }

    [Fact]
    public void LabelsAndMembersKeepTheirPercentSigns() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA --> B : x %% c\nclass C {\n+int y %% d\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal("+int y %% d", Assert.Single(All<ClassMember>(document)).Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(scene.Parts, static part => part.Text == "x %% c");
    }

    /// <summary>A directive opened on the header line may close on a later one; what follows its <c>}%%</c> is on the header line.</summary>
    [Theory]
    [InlineData("classDiagram %%{init:\n{}}%%\nclass A", false)]
    [InlineData("classDiagram %%{wrap}%% %%{init:\n{}}%%   \nclass A", false)]
    [InlineData("classDiagram %%{init:\n{}}%% class A", true)]
    public void AHeaderDirectiveMayCloseOnALaterLine(string source, bool error) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(error, document.HasErrors);
        if (!error)
            Assert.Single(All<ClassNode>(document));
    }

    /// <summary>An <c>init</c> directive opened on the header line and closed on a later one takes effect, as in Mermaid 13.</summary>
    [Theory]
    [InlineData("classDiagram %%{init: {\"theme\": \"dark\"}}%%\nclass A")]
    [InlineData("classDiagram\n%%{init: {\n\"theme\": \"dark\"}}%%\nclass A")]
    [InlineData("classDiagram %%{init: {\n\"theme\": \"dark\"}}%%\nclass A")]
    [InlineData("classDiagram %%{init:\n{\"theme\": \"dark\"}}%%\nclass A")]
    [InlineData("classDiagram-v2 %%{init: {\n\"theme\": \"dark\"}}%%\nclass A")]
    [InlineData("classDiagram %%{init: {\"theme\":\n\"dark\"}}%%\nclass A")]
    public void AHeaderInitSpanningLines_TakesEffect(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Single(All<ClassNode>(document));
        Assert.Equal(DiagramTheme.ClassicDark.Background, MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme!.Background);
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T value in document.Descendants<T>())
            result.Add(value);
        return result;
    }
}
