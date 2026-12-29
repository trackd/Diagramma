using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>
/// ZenUML's colour variables, as Mermaid 13.0.0 draws them in Edge (diagram-zenuml theme/table.ts, render/paint.ts): each takes
/// its role in the classic and the default theme, and unset each follows the theme's rule over the shared variables.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ZenUmlThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";
    private const string Body = "zenuml\ntitle Order flow\n@Starter Client\ngroup Services {\nAlice\nStore\n}\n// Alice greets Bob\n"
        + "Alice->Bob.hello(name) {\nif(ready) {\nBob->Store.save()\n}\n}\n== phase two ==\nBob->Alice: thanks";

    /// <summary>
    /// Unset, each role resolves as Mermaid 13.0.0's root style does in each theme (read from its SVG in Edge): participants and
    /// fragment tabs in actorBkg and actorBorder, lifelines in actorBorder, the label colour the classic family inlines,
    /// activations #f4f4f4 and #666666 in the classic family and secondaryColor in default and dark, dividers in clusterBkg and
    /// clusterBorder, and the frame and fragments in forest's and dark's own frame border.
    /// </summary>
    [Theory]
    // theme: frame bkg, frame border, actor bkg, actor border, actor text, lifeline, starter, message, activation bkg and border,
    // sequence, fragment bkg, border and text, divider bkg, border and text, comment
    [InlineData("classic", "#ffffff #9370db #ececff #9370db #000000 #9370db #333333 #333333 #f4f4f4 #666666 #333333 #ececff #9370db #000000 #ffffde #aaaa33 #000000 #333333")]
    [InlineData("default", "#ffffff #6a6fdc #f0f1fe #6a6fdc #1f2240 #6a6fdc #1f2240 #1f2240 #cccccc #b3b3b3 #1f2240 #f0f1fe #6a6fdc #1f2240 #f9f9fb #bdbccc #1f2240 #1f2240")]
    [InlineData("classic-dark", "#333333 #cccccc #1f2020 #cccccc #d3d3d3 #cccccc #d3d3d3 #d3d3d3 #474949 #cccccc #d3d3d3 #1f2020 #cccccc #d3d3d3 #474949 #666666 #d3d3d3 #d3d3d3")]
    [InlineData("dark", "#13141f #bdbccc #23254a #8a8ff5 #e8e9f7 #8a8ff5 #e8e9f7 #e8e9f7 #474949 #3e4040 #e8e9f7 #23254a #bdbccc #e8e9f7 #1e1a2e #bdbccc #e8e9f7 #e8e9f7")]
    [InlineData("forest", "#ffffff #326932 #cde498 #a6cf47 #000000 #a6cf47 #000000 #333333 #f4f4f4 #666666 #333333 #cde498 #326932 #000000 #cdffb2 #6eaa49 #000000 #333333")]
    [InlineData("neutral", "#ffffff #d4d4d4 #eeeeee #d4d4d4 #333333 #d4d4d4 #666666 #333333 #f4f4f4 #666666 #333333 #eeeeee #d4d4d4 #333333 #fcfcfc #707070 #333333 #333333")]
    public void Unset_FollowsEachThemesRule(string theme, string expected) {
        ZenUmlThemeRoles roles = ZenUmlThemeRoles.Resolve(Theme(theme));
        int?[] actual = [roles.FrameFill, roles.FrameBorder, roles.ActorFill, roles.ActorBorder, roles.ActorText, roles.Lifeline, roles.Starter,
            roles.Message, roles.ActivationFill, roles.ActivationBorder, roles.Sequence, roles.FragmentFill, roles.FragmentBorder,
            roles.FragmentText, roles.DividerFill, roles.DividerBorder, roles.DividerText, roles.Comment];
        Assert.Equal(expected, string.Join(' ', actual.Select(static color => "#" + color!.Value.ToString("x6", CultureInfo.InvariantCulture))));
    }

    /// <summary>Each variable's role, in the classic and the default theme.</summary>
    [Theory]
    [InlineData("zenumlFrameBkg", true)]
    [InlineData("zenumlFrameBkg", false)]
    [InlineData("zenumlFrameBorder", true)]
    [InlineData("zenumlFrameBorder", false)]
    [InlineData("zenumlActorBkg", true)]
    [InlineData("zenumlActorBkg", false)]
    [InlineData("zenumlActorBorder", true)]
    [InlineData("zenumlActorBorder", false)]
    [InlineData("zenumlActorTextColor", true)]
    [InlineData("zenumlActorTextColor", false)]
    [InlineData("zenumlLifelineColor", true)]
    [InlineData("zenumlLifelineColor", false)]
    [InlineData("zenumlStarterColor", true)]
    [InlineData("zenumlStarterColor", false)]
    [InlineData("zenumlMessageColor", true)]
    [InlineData("zenumlMessageColor", false)]
    [InlineData("zenumlMessageTextColor", true)]
    [InlineData("zenumlMessageTextColor", false)]
    [InlineData("zenumlActivationBkg", true)]
    [InlineData("zenumlActivationBkg", false)]
    [InlineData("zenumlActivationBorder", true)]
    [InlineData("zenumlActivationBorder", false)]
    [InlineData("zenumlSequenceColor", true)]
    [InlineData("zenumlSequenceColor", false)]
    [InlineData("zenumlFragmentBkg", true)]
    [InlineData("zenumlFragmentBkg", false)]
    [InlineData("zenumlFragmentBorder", true)]
    [InlineData("zenumlFragmentBorder", false)]
    [InlineData("zenumlFragmentTextColor", true)]
    [InlineData("zenumlFragmentTextColor", false)]
    [InlineData("zenumlDividerBkg", true)]
    [InlineData("zenumlDividerBkg", false)]
    [InlineData("zenumlDividerBorder", true)]
    [InlineData("zenumlDividerBorder", false)]
    [InlineData("zenumlDividerTextColor", true)]
    [InlineData("zenumlDividerTextColor", false)]
    [InlineData("zenumlCommentColor", true)]
    [InlineData("zenumlCommentColor", false)]
    public void Variables_TakeTheirMermaid13Roles(string variable, bool classic) {
        XElement svg = Draw("%%{init: {\"themeVariables\": {\"" + variable + "\": \"" + Ink + "\"}}}%%\n" + Body, classic);
        XElement[] texts = [.. svg.Descendants(Svg + "text")];
        string? Text(string value) => (string?)texts.First(text => text.Value.Trim() == value).Attribute("fill");
        string[] fills = [.. svg.Descendants().Where(static e => (string?)e.Attribute("fill") == Ink && e.Name.LocalName != "text").Select(static e => e.Name.LocalName)];
        string[] strokes = [.. svg.Descendants().Where(static e => (string?)e.Attribute("stroke") == Ink).Select(static e => e.Name.LocalName)];
        string[] inked = [.. texts.Where(static e => (string?)e.Attribute("fill") == Ink).Select(static e => e.Value.Trim())];
        switch (variable) {
            case "zenumlFrameBkg": // the frame, and the backings of message labels and the divider's caption
                Assert.Equal("rect", fills[0]);
                Assert.Empty(strokes);
                Assert.Empty(inked);
                break;
            case "zenumlFrameBorder": // the frame, its title tab and the group
                Assert.Equal(["rect", "polyline", "rect"], strokes);
                Assert.Empty(fills);
                break;
            case "zenumlActorBkg": // the boxes, never the fragment's tab
                Assert.True(fills.Length >= 3, string.Join(' ', fills));
                Assert.Equal(fills.Length, Draw("%%{init: {\"themeVariables\": {\"actorBkg\": \"" + Ink + "\"}}}%%\n" + Body, classic)
                    .Descendants().Count(static e => (string?)e.Attribute("fill") == Ink && e.Name.LocalName != "text") - 1);
                Assert.Empty(strokes);
                break;
            case "zenumlActorBorder": // the boxes, never the lifelines
                Assert.True(strokes.Length >= 3, string.Join(' ', strokes));
                Assert.DoesNotContain("line", strokes);
                break;
            case "zenumlActorTextColor": // names, the group's caption and the title
                foreach (string name in (string[])["Alice", "Bob", "Store", "Client", "Services", "Order flow"])
                    Assert.Equal(Ink, Text(name));
                Assert.NotEqual(Ink, Text("thanks"));
                Assert.NotEqual(Ink, Text("phase two")); // the divider keeps the theme's label colour
                Assert.Contains(inked, static text => text.Contains("ALT", StringComparison.Ordinal)); // a fragment follows it
                break;
            case "zenumlLifelineColor":
                Assert.Equal(["line", "line", "line", "line"], strokes);
                Assert.Empty(fills);
                break;
            case "zenumlStarterColor":
                Assert.Empty(fills.Concat(strokes).Concat(inked)); // a named starter is a box like any other
                Assert.Contains("circle", Draw("%%{init: {\"themeVariables\": {\"" + variable + "\": \"" + Ink + "\"}}}%%\nzenuml\nBob.go()", classic)
                    .Descendants().Where(static e => (string?)e.Attribute("stroke") == Ink).Select(static e => e.Name.LocalName));
                break;
            case "zenumlMessageColor": // lines and heads
                Assert.Contains("line", strokes);
                Assert.NotEmpty(fills.Concat(strokes).Where(static kind => kind != "line"));
                Assert.Empty(inked);
                break;
            case "zenumlMessageTextColor":
                Assert.Equal(Ink, Text("thanks"));
                Assert.Equal(Ink, Text("save()"));
                Assert.Empty(fills.Concat(strokes));
                break;
            case "zenumlActivationBkg":
                Assert.Equal(["rect", "rect"], fills);
                Assert.Empty(strokes);
                break;
            case "zenumlActivationBorder":
                Assert.Equal(["rect", "rect"], strokes);
                Assert.Empty(fills);
                break;
            case "zenumlSequenceColor": // the numbers, never a label
                Assert.Equal(Ink, Text("3"));
                Assert.NotEqual(Ink, Text("thanks"));
                break;
            case "zenumlFragmentBkg": // the heading tab, with its cut corner
                Assert.Equal(["polygon"], fills);
                Assert.Empty(strokes);
                break;
            case "zenumlFragmentBorder": // the frame, and the edge of its tab
                Assert.Equal(["rect", "polyline"], strokes);
                Assert.Empty(fills);
                break;
            case "zenumlFragmentTextColor":
                Assert.Contains(inked, static text => text.Contains("ALT", StringComparison.Ordinal));
                Assert.NotEqual(Ink, Text("Alice"));
                break;
            case "zenumlDividerBkg":
                Assert.Equal(["rect"], fills);
                Assert.Empty(strokes);
                break;
            case "zenumlDividerBorder": // its line left and right of the box
                Assert.Equal(["line", "line", "rect"], strokes);
                Assert.Empty(fills);
                break;
            case "zenumlDividerTextColor":
                Assert.Equal(["phase two"], inked);
                break;
            case "zenumlCommentColor":
                Assert.Equal(["Alice greets Bob"], inked);
                Assert.Empty(fills.Concat(strokes));
                break;
        }
    }

    /// <summary>A shared variable reaches the roles that follow it, and the ZenUML variable wins over it.</summary>
    [Fact]
    public void ZenUmlVariable_WinsOverTheSharedOne() {
        string[] Fills(string variables) => [.. Draw("%%{init: {\"themeVariables\": {" + variables + "}}}%%\nzenuml\nAlice->Bob: hi", true)
            .Descendants(Svg + "rect").Select(static e => (string?)e.Attribute("fill")).OfType<string>().Distinct()];
        Assert.Contains("#ff0000", Fills("\"actorBkg\": \"#ff0000\""));
        foreach (string both in (string[])["\"actorBkg\": \"#ff0000\", \"zenumlActorBkg\": \"" + Ink + "\"", "\"zenumlActorBkg\": \"" + Ink + "\", \"actorBkg\": \"#ff0000\""]) {
            Assert.Contains(Ink, Fills(both));
            Assert.DoesNotContain("#ff0000", Fills(both));
        }
    }

    private static DiagramTheme Theme(string name) => name switch {
        "classic" => DiagramTheme.Classic,
        "default" => DiagramTheme.Mermaid13,
        "classic-dark" => DiagramTheme.ClassicDark,
        "dark" => DiagramTheme.Mermaid13Dark,
        "forest" => DiagramTheme.Forest,
        _ => DiagramTheme.Neutral,
    };

    private static XElement Draw(string source, bool classic) => XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = classic ? DiagramTheme.Classic : DiagramTheme.Mermaid13 })), new RasterOptions())).Root!;
}
