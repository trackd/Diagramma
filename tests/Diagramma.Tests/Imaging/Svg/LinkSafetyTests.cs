using Diagramma.Mermaid;


namespace Diagramma.Tests.Imaging.Svg;

/// <summary>The links a host is given: checked as Mermaid 13's url.ts does, with format characters made inert.</summary>
public sealed class LinkSafetyTests {
    // A format character (Unicode Cf) in a kept link is percent-encoded, which a browser reads as the same URL, so a host that
    // shows the link cannot be made to reorder it (U+202E shows `https://ok.example/‮gpj.exe` as `…exe.jpg`).
    [Theory]
    [InlineData("https://ok.example/\u202Egpj.exe", "https://ok.example/%E2%80%AEgpj.exe")]
    [InlineData("https://ok.example/a\u2066b\u2069c", "https://ok.example/a%E2%81%A6b%E2%81%A9c")]
    [InlineData("#a\u200Eb\u061C", "#a%E2%80%8Eb%D8%9C")]
    [InlineData("https://ok.example/\U000E0041", "https://ok.example/%F3%A0%81%81")]
    [InlineData("https://ok.example/ünïcode😀", "https://ok.example/ünïcode😀")]
    public void FormatCharacters_ArePercentEncoded(string url, string kept) => Assert.Equal(kept, SvgLinks.Check(url, relativeOnly: false));

    [Fact]
    public void ALinkWithNone_IsKeptAsWritten() {
        const string url = "https://ok.example/path?q=1#frag";
        Assert.Equal(url, SvgLinks.Check(url, relativeOnly: false));
    }

    [Fact]
    public void TheSvgHref_IsEncoded() {
        string svg = new ImageRenderer().RenderSvg(MermaidDiagram.Arrange("flowchart LR\nA\nclick A href \"https://ok.example/\u202Egpj.exe\""));
        Assert.Contains("href=\"https://ok.example/%E2%80%AEgpj.exe\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("\u202E", svg, StringComparison.Ordinal);
    }

    // The public scene keeps a link as written; TryGetSafeUrl gives a host what the SVG export would write.
    [Theory]
    [InlineData("javascript:alert(1)", false, null)]
    [InlineData("jav&#x61;script:alert(1)", false, null)]
    [InlineData("//evil.example", false, null)]
    [InlineData("https://ok.example/a", false, "https://ok.example/a")]
    [InlineData("https://ok.example/a", true, null)]
    [InlineData("#frag", true, "#frag")]
    [InlineData("https://ok.example/\u202Egpj.exe", false, "https://ok.example/%E2%80%AEgpj.exe")]
    public void SceneLink_TryGetSafeUrl_ChecksAsTheSvgDoes(string written, bool relativeOnly, string? safe) {
        var link = new Diagramma.Rendering.SceneLink(written);
        Assert.Equal(safe is not null, link.TryGetSafeUrl(relativeOnly, out string? url));
        Assert.Equal(safe, url);
        Assert.Equal(written, link.Url);
    }

    [Fact]
    public void AScenePartsLink_IsKeptAsWritten_AndRefusedByTheCheck() {
        Diagramma.Rendering.PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA\nclick A href \"javascript:alert(1)\"");
        Diagramma.Rendering.SceneLink link = scene.Parts.Select(static part => part.Link).Single(static link => link is not null)!;
        Assert.Equal("javascript:alert(1)", link.Url);
        Assert.False(link.TryGetSafeUrl(relativeOnly: false, out _));
    }
}
