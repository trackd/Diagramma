using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaMarkdownConfigurationTests {
    [Theory]
    [InlineData("\"markdownAlwaysOn\":true", true)]
    [InlineData("\"markdownAlwaysOn\":false", false)]
    [InlineData("\"markdownAlwaysOn\":\"false\"", false)]
    [InlineData("\"markdownAlwaysOn\":0", false)]
    [InlineData("\"markdownAlwaysOn\":false,\"c4\":{\"markdownAlwaysOn\":true}", true)]
    [InlineData("\"markdownAlwaysOn\":true,\"c4\":{\"markdownAlwaysOn\":false}", false)]
    [InlineData("\"markdownAlwaysOn\":false,\"c4beta\":{\"markdownAlwaysOn\":true}", true)]
    [InlineData("\"markdownAlwaysOn\":true,\"c4beta\":{\"markdownAlwaysOn\":false}", false)]
    [InlineData("\"c4\":{\"markdownAlwaysOn\":true},\"c4beta\":{\"markdownAlwaysOn\":false}", false)]
    [InlineData("\"c4\":{\"markdownAlwaysOn\":false},\"c4beta\":{\"markdownAlwaysOn\":true}", true)]
    [InlineData("\"markdownAlwaysOn\":true,\"c4beta\":{\"markdownAlwaysOn\":\"false\"}", true)]
    public void EffectiveMarkdown_UsesBetaThenMacroThenRootBooleansWithoutChangingSyntax(string settings, bool markdown) {
        string source = "%%{init:{" + settings + "}}%%\nc4-beta\nlegend off\nperson user \"*User*\"\nsoftwareSystem app \"App\" \"**Description**\"\nuser --> app : \"**Uses**\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text == (markdown ? "User\n[Person]" : "*User*\n[Person]"));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == (markdown ? "Uses" : "**Uses**"));
        if (markdown)
            Assert.Contains(drawing.Labels, label => label.Value == "User" && (label.Decoration & LabelDecoration.Italic) != 0);
        foreach (C4BetaElement element in document.Descendants<C4BetaElement>())
            Assert.Equal(TextForm.Quoted, element.NameForm);
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Fact]
    public void ScopedFields_WinAfterAllSourcesMergeAndNullPreservesTheEarlierFlag() {
        const string source = "---\nconfig:\n  c4beta:\n    markdownAlwaysOn: true\n---\n%%{init:{\"markdownAlwaysOn\":false,\"c4beta\":{\"markdownAlwaysOn\":null}}}%%\nc4-beta\nlegend off\nperson user \"*User*\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("User\n[Person]", Assert.Single(scene.Parts).Text);
        document = context.ParseReused("c4-beta\nlegend off\nperson user \"*User*\"");
        scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("*User*\n[Person]", Assert.Single(scene.Parts).Text);
    }

    [Fact]
    public void ExplicitMarkdown_RemainsActiveWhenEveryConfiguredFlagIsFalse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"markdownAlwaysOn\":false,\"c4\":{\"markdownAlwaysOn\":false},\"c4beta\":{\"markdownAlwaysOn\":false}}}%%\nc4-beta\nlegend off\nperson user \"`*User*`\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("User\n[Person]", Assert.Single(scene.Parts).Text);
    }

    [Fact]
    public void AuthoredTitle_MeasuresAndPaintsMarkdownWithoutChangingItsRawText() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"markdownAlwaysOn\":true}}%%\nc4-beta\nlegend off\ntitle *Heading*\nperson user \"User\"");
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Contains(drawing.Labels, label => label.Value == "Heading" && (label.Decoration & LabelDecoration.Italic) != 0);
        foreach (Title title in document.Descendants<Title>())
            Assert.Equal("*Heading*", title.Text.ToString());
        Assert.All(drawing.Labels, label => Assert.InRange(label.Y, 0, size.Y));
    }

    [Theory]
    [InlineData("\"c4\":{\"useMaxWidth\":false}", false)]
    [InlineData("\"c4\":{\"useMaxWidth\":false},\"c4beta\":{\"useMaxWidth\":true}", true)]
    [InlineData("\"c4\":{\"useMaxWidth\":true},\"c4beta\":{\"useMaxWidth\":false}", false)]
    public void SharedSvgSizing_UsesBetaBeforeTheMacroFallback(string settings, bool responsive) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{" + settings + "}}%%\nc4-beta\nlegend off\nperson user \"User\"");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(responsive, scene.UseMaxWidth);
    }
}
