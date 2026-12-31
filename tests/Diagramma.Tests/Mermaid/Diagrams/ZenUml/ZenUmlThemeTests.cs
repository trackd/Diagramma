using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed partial class ZenUmlThemeTests {
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(12)]
    public void ActorRadius_HonorsSourceCornersIncludingSquareReset(int radius) {
        string source = "%%{init:{\"themeVariables\":{\"zenumlActorRadius\":" + radius + "}}}%%\nzenuml\nApi";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        var root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        // The first outline is the frame around the drawing, with Mermaid 13's 4 px corners.
        XElement[] borders = root.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("stroke") is not null).Skip(1).ToArray();
        Assert.NotEmpty(borders);
        Assert.All(borders, element => Assert.Equal(radius, (float?)element.Attribute("rx") ?? 0));
    }

    [Fact]
    public void GlyphBand_ReservesMeasuredIconRoomAndKeepsTheSameParticipant() {
        static PixelScene Draw(int band) {
            return Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init:{\"themeVariables\":{\"zenumlGlyphBand\":" + band + "}}}%%\nzenuml\n@Actor Client"));
        }

        PixelScene classic = Draw(0);
        PixelScene banded = Draw(80);
        (Vector2 classicMin, Vector2 classicMax) = classic.PartBounds(0);
        (Vector2 bandMin, Vector2 bandMax) = banded.PartBounds(0);
        Assert.True(bandMax.Y - bandMin.Y > classicMax.Y - classicMin.Y);
        Assert.Equal((classic.Parts[0].Kind, classic.Parts[0].Id, classic.Parts[0].Text),
            (banded.Parts[0].Kind, banded.Parts[0].Id, banded.Parts[0].Text));
        Assert.Contains("<rect", FlatSvg.EncodeToString(banded, new RasterOptions()), StringComparison.Ordinal);
        // The band stands left of the name: 80 + 4 px high, and 80 + 4 px wider than a header of the name alone; 0 is the 24 px icon.
        Assert.Equal((84, 40), (bandMax.Y - bandMin.Y, classicMax.Y - classicMin.Y));
        Assert.True(bandMax.X - bandMin.X > classicMax.X - classicMin.X + 40);
    }

    // The positions are 13.0.0's own, rendered in Node.
    [Theory]
    [InlineData("zenuml\ntitle Order\n@Actor Bob\n@Boundary B\nBob->B: x", 62.5f, true)]
    [InlineData("zenuml\n@Control C\n@Entity E\nC->E: x", 8.5f, true)]
    [InlineData("zenuml\n@Database D\n@Cloud N\nD->N: x", 8.5f, true)]
    [InlineData("zenuml\nA\n<<svc>> B\nA->B: x", 8.5f, false)]
    [InlineData("zenuml\nA.x()", 8.5f, true)]
    public void Headers_AreMermaid13sBoxesWithTheIconLeftOfTheName(string source, float top, bool icon) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        XElement[] boxes = [.. root.Descendants().Where(static e => e.Name.LocalName == "rect" && (string?)e.Attribute("rx") == "3.5" && e.Attribute("stroke") is not null)];
        Assert.Equal(2, boxes.Length);
        Assert.All(boxes, box => Assert.Equal((79, 39, top), (Number(box, "width"), Number(box, "height"), Number(box, "y"))));
        Assert.Equal(100, Number(boxes[1], "x") - Number(boxes[0], "x"), 2);
        XElement[] circles = [.. root.Descendants().Where(static e => e.Name.LocalName is "ellipse" or "circle")];
        Assert.Equal(icon, circles.Length > 0);
        float left = Number(boxes[0], "x");
        XElement? name = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "text" && (string?)e.Attribute("font-weight") == "bold" && Number(e, "x") > left && Number(e, "x") < left + 79);
        if (icon && name is not null)
            Assert.InRange(Number(circles[0], "cx"), left, Number(name, "x") - 8);
    }

    [Fact]
    public void ThemeGeometry_UsesCurrentHostContextAndSourceOptOut() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'themeVariables':{'zenumlActorRadius':'var(--radius)','zenumlGlyphBand':'var(--band)'}}}%%\nzenuml\nApi");
        foreach (int value in new[] { 0, 40 }) {
            var options = new LayoutSettings {
                ResolvedThemeVariables = new Dictionary<string, string> {
                    ["zenumlActorRadius"] = value.ToString(CultureInfo.InvariantCulture),
                    ["zenumlGlyphBand"] = value.ToString(CultureInfo.InvariantCulture),
                }
            };
            (float? Radius, float? GlyphBand, float? StrokeWidth) geometry = ZenUmlConfiguration.ZenUmlThemeGeometry(document, options);
            Assert.Equal(value, geometry.Radius);
            Assert.Equal(value, geometry.GlyphBand);
        }
        (float? Radius, float? GlyphBand, float? StrokeWidth) ignored = ZenUmlConfiguration.ZenUmlThemeGeometry(document, new PixelLayoutOptions { Theme = DiagramTheme.Default });
        Assert.Null(ignored.Radius);
        Assert.Null(ignored.GlyphBand);
        Assert.Empty(document.Diagnostics.ToArray());
    }
    private const string Body = "zenuml\ntitle Read operation\n@Starter Client\ngroup Services {\nApi\nStore\n}\n// Request note\nvalue = Api.read(){if(ready){Store.load()}else{return empty}}\n== Stage ==\nref(\"Read\",Api,Store)";

    [Theory]
    [InlineData("#red", "#ff0000", false)]
    [InlineData("#LightBlue", "#add8e6", false)]
    [InlineData("#abcde", "#abcde", false)]
    [InlineData("#F00", "#ff0000", true)]
    [InlineData("#add8e6", "#add8e6", true)]
    public void ParticipantColor_KeepsItsRawSpanAndDrawsOnlyHexColors(string authored, string paint, bool drawn) {
        string source = "zenuml\nApi " + authored + "\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(drawn ? 0 : 1, warnings.Length);
        Assert.All(warnings, warning => {
            Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.NotRendered), (warning.Severity, warning.Code));
            Assert.Equal(authored, document.Text(warning.Span).ToString());
        });
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                Assert.Equal(authored, document.Text(participant.ColorSpan).ToString());
        }

        Assert.Equal(drawn, FlatSvg.EncodeToString(scene, new RasterOptions()).Contains(paint, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExplicitBlack_ReplacesPreviousMessagePaint() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'themeVariables':{'zenumlMessageColor':'#ff0000'}}}%%\n%%{init:{'themeVariables':{'zenumlMessageColor':'#000000'}}}%%\nzenuml\nClient->Api: Read");
        Assert.Equal(TextColor.Black, ZenUmlConfiguration.ZenUmlPaint(document, new PixelLayoutOptions())[ZenUmlThemeColors.Role.Message]);
    }

    [Fact]
    public void InvalidParticipantColor_ReportsOriginalValueOnceAcrossRepeatedRenders() {
        const string source = "zenuml\nApi #qqqqqq\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal("#qqqqqq", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
    }

    [Theory]
    [InlineData("zenuml\ntitle Read operation")]
    [InlineData("zenuml\ntitle Read operation\nApi.read()")]
    public void BodyTitle_IsVisibleWithAndWithoutParticipants(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out _));
        Assert.Contains(drawing.Labels, label => label.Value == "Read operation");
    }

    [Theory]
    [InlineData("zenumlSequenceColor", "#123456", null)]
    [InlineData("zenumlMessageTextColor", null, "#123456")]
    public void SequenceColor_PaintsTheNumbersOfMessagesAndNotTheirText(string variable, string? number, string? text) {
        const string source = "zenuml\nClient->Api.read() {\nif(ready) {\nStore.load()\n}\n}";
        static string? Fill(PixelScene scene, Func<string, bool> value) {
            return (string?)XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!
            .Descendants().First(element => element.Name.LocalName == "text" && value(element.Value)).Attribute("fill");
        }

        foreach (DiagramTheme theme in (DiagramTheme[])[DiagramTheme.Classic, DiagramTheme.Default, DiagramTheme.Dark]) {
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelScene plain = MermaidDiagram.Arrange(source, options), drawn = MermaidDiagram.Arrange("%%{init:{'themeVariables':{'" + variable + "':'#123456'}}}%%\n" + source, options);
            // Without the variable a number has the color of the text beside it.
            Assert.Equal(Fill(plain, static value => value == "read()"), Fill(plain, static value => value == "1"));
            Assert.Equal(number ?? Fill(plain, static value => value == "1"), Fill(drawn, static value => value == "1"));
            Assert.Equal(text ?? Fill(plain, static value => value == "read()"), Fill(drawn, static value => value == "read()"));
            // The number in a frame's heading belongs to the frame.
            Assert.Equal(Fill(plain, static value => value == "1.1"), Fill(drawn, static value => value == "1.1"));
        }
    }

    private static XElement[] Labels(string source, out PixelScene scene, DiagramTheme? theme = null, float? width = null) {
        scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Default, Width = width });
        return [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Descendants().Where(static element => element.Name.LocalName == "text")];
    }

    private const string Guards = "zenuml\nClient->Api.read() {\nif(ready) {\nStore.a()\n} else if(\"the store has not been asked for anything yet\") {\nwhile(open) {\nStore.b()\n}\n} else {\nStore.c()\n}\ntry {\nStore.d()\n} catch(Error) {\nStore.e()\n}\n}";

    [Theory]
    [InlineData(null)]
    [InlineData(320f)]
    [InlineData(160f)]
    public void GuardKeywords_TakeTheSequenceColorAndMoveNothing(float? width) {
        foreach (DiagramTheme theme in (DiagramTheme[])[DiagramTheme.Classic, DiagramTheme.Default, DiagramTheme.Dark]) {
            XElement[] plain = Labels(Guards, out PixelScene before, theme, width), drawn = Labels("%%{init:{'themeVariables':{'zenumlSequenceColor':'#123456'}}}%%\n" + Guards, out PixelScene after, theme, width);
            Assert.Equal(before.GetSize(), after.GetSize());
            Assert.Equal(before.Parts.Select(static part => part.Text), after.Parts.Select(static part => part.Text));
            Assert.Equal(string.Concat(plain.Select(static label => label.Value)).Replace(" ", ""), string.Concat(drawn.Select(static label => label.Value)).Replace(" ", ""));
            string colored = string.Concat(drawn.Where(static label => (string?)label.Attribute("fill") == "#123456" && !char.IsAsciiDigit(label.Value.Trim()[0]) && label.Value.Trim()[0] != '.').Select(static label => label.Value.Replace(" ", "")));
            Assert.Equal("IFELSEIFWHILEELSE", colored); // every keyword, in capitals as Mermaid 13 draws them
        }
    }

    [Fact]
    public void NumberBadges_StandBehindNumbersOnly() {
        static int Badges(string source, out PixelScene scene) {
            Labels(source, out scene);
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Descendants().Count(static element => (string?)element.Attribute("fill") == "#123456" && element.Name.LocalName != "text");
        }
        const string color = "'themeVariables':{'zenumlSequenceColor':'#123456'}";
        string source = Guards + "\nref(\"Other\", Api)";
        // 1, 1.1, 1.1.1, 1.1.2 (the loop), 1.1.2.1, 1.1.3, 1.2 (the try), 1.2.1, 1.2.2 and 2 (the reference).
        Assert.Equal(10, Badges("%%{init:{" + color + "}}%%\n" + source, out _));
        // A creation's number is bare.
        Assert.Equal(1, Badges("%%{init:{" + color + "}}%%\nzenuml\nnew Store()\nApi.read()", out _));
        Assert.Equal(0, Badges("%%{init:{'zenuml':{'showSequenceNumbers':false}," + color + "}}%%\n" + source, out _));
    }

    public static TheoryData<string> PaintRoles() {
        var result = new TheoryData<string>();
        for (ZenUmlThemeColors.Role role = ZenUmlThemeColors.Role.ActorFill; role <= ZenUmlThemeColors.Role.Sequence; role++)
            result.Add(ZenUmlThemeColors.Name(role));
        return result;
    }

    [Theory]
    [MemberData(nameof(PaintRoles))]
    public void AuthoredPaintRole_IsVisibleInSvgWithSourceOwnedParts(string role) {
        // Only the unnamed caller's figure has the starter's colour.
        string source = "%%{init:{'themeVariables':{'" + role + "':'#123456'}}}%%\n" + (role == "zenumlStarterColor" ? "zenuml\nApi.read()" : Body);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.False(document.HasErrors);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg, StringComparison.OrdinalIgnoreCase);
        Assert.All(scene.Parts, part => Assert.InRange(part.SourceSpan!.Value.End, 0, source.Length));
    }

    [Fact]
    public void SourcePaintOptOut_RetainsHostColorsAndConfigurationGeometry() {
        const string source = "%%{init:{'themeVariables':{'zenumlMessageColor':'#123456'},'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Contains(drawing.Labels, label => label.Value == "1");
        string svg = FlatSvg.EncodeToString(drawing.Build(size.X, size.Y), new RasterOptions());
        Assert.DoesNotContain("#123456", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("rgba(1,2,3,0.5)")]
    public void UnsupportedPaint_WarnsAtItsOriginalValueAndKeepsRendering(string value) {
        string source = "%%{init:{'themeVariables':{'zenumlMessageColor':'" + value + "'}}}%%\nzenuml\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(value, document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ResolvedPaintContext_IsReadPerRenderRatherThanStoredInSourceCache() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'themeVariables':{'zenumlMessageColor':'var(--signal)'}}}%%\nzenuml\nClient->Api: Read");
        foreach (string value in new[] { "#123456", "#abcdef" }) {
            var options = new LayoutSettings { ResolvedThemeVariables = new Dictionary<string, string> { ["zenumlMessageColor"] = value } };
            ZenUmlThemeColors colors = ZenUmlConfiguration.ZenUmlPaint(document, options);
            Assert.Equal(TextColor.Parse(value), colors[ZenUmlThemeColors.Role.Message]);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("base", ThemeRole.Lifeline, 0xd9cfbc)]
    [InlineData("base", ThemeRole.FrameBorder, 0xd9cfbc)]
    [InlineData("base", ThemeRole.DividerBorder, 0xd2d4d9)]
    [InlineData("neo-dark", ThemeRole.FrameBorder, 0xcccccc)]
    [InlineData("neo-dark", ThemeRole.ActivationBorder, 0x2e3030)]
    [InlineData("dark", ThemeRole.FrameBorder, 0xbdbccc)]
    [InlineData("default", ThemeRole.Lifeline, 0x6a6fdc)]
    public void NamedThemes_OutlineAsMermaid13(string name, ThemeRole role, int color) {
        string svg = Svg($"%%{{init:{{'theme':'{name}'}}}}%%\nzenuml\nA.x()\n== later ==");
        string stroke = $"stroke=\"#{color:x6}\"";
        string shape = role switch {
            ThemeRole.Lifeline => "stroke-dasharray=\"5 5\"",
            ThemeRole.FrameBorder => "rx=\"4\"",
            ThemeRole.ActivationBorder => "width=\"14\"",
            _ => "<line",
        };
        Assert.Contains(svg.Split('\n'), line => line.Contains(shape, StringComparison.Ordinal) && line.Contains(stroke, StringComparison.Ordinal));
    }

    private static string Svg(string source) {
        using var context = new MermaidParserContext();
        return FlatSvg.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
    }

    public enum ThemeRole { Lifeline, FrameBorder, DividerBorder, ActivationBorder }

    /// <summary>Mermaid 13.0.0 keeps the icon of a typed participant named as the starter, and drops a queue's shape (layout/columns.ts visualParticipant).</summary>
    [Theory]
    [InlineData("@Actor Client\n@Starter(Client)", true)]
    [InlineData("@Database Client\n@Starter Client", true)]
    [InlineData("@Starter Client", false)]
    [InlineData("@Queue Client\n@Starter Client", false)]
    public void Starter_KeepsTheIconOfItsType(string head, bool icon) {
        static string Head(string source) {
            return Svg($"zenuml\n{source}\nApi.read()");
        }

        Assert.Equal(!icon, Head(head) == Head("Client\n@Starter(Client)"));
    }

    /// <summary>A queue's header is a tube with a whole ellipse at its right end, 10 px or a sixth of its width deep (render/icons/participants.ts drawQueue).</summary>
    [Fact]
    public void Queue_ShowsItsOpenEnd() {
        string svg = Svg("zenuml\n@Queue Bus\nA->Bus: send");
        Assert.Contains("<path d=\"M91,8 A10,20 0 0 1 91,48 L31,48 A10,20 0 0 1 31,8 Z\"", svg);
        Assert.Contains("<path d=\"M91,48 A10,20 0 1 1 91,8\" fill=\"none\"", svg);
    }

    /// <summary>Mermaid 13 takes the settings from every directive in the source, also one inside a text, which stays as it is written.</summary>
    [Theory]
    [InlineData("A->B: he#llo", "dark")]
    [InlineData("A->B: \"he#llo\"", "dark")]
    [InlineData("A->B: x #", "dark")]
    [InlineData("A->B.go(a #, b)", "dark")]
    [InlineData("// note #\nA->B: x", "dark")]
    [InlineData("A->B: he#llo\n%%{init: {\"theme\":\"forest\"}}%%\nB->A: y", "forest")]
    [InlineData("%%{init: {\"theme\":\"forest\"}}%%\nA->B: he#llo", "dark")]
    public void DirectiveInsideAText_SetsTheTheme(string body, string theme) {
        string source = "zenuml\n" + body.Replace("#", "%%{init: {\"theme\":\"dark\"}}%%", StringComparison.Ordinal);
        string same = "---\nconfig:\n  theme: " + theme + "\n---\n" + source.Replace("theme", "thema", StringComparison.Ordinal);
        Assert.Equal(Colours(same), Colours(source));

        static string Colours(string source) {
            return string.Join(' ', HexColours().Matches(MermaidDiagram.ToSvg(source)).Select(match => match.Value));
        }
    }

    /// <summary>Mermaid 13 applies a directive whose settings are whole, also where its own end is missing.</summary>
    [Theory]
    [InlineData("flowchart LR\nA --> B")]
    [InlineData("sequenceDiagram\nA->>B: hi")]
    [InlineData("zenuml\nA->B: hi")]
    public void DirectiveWithoutItsEnd_SetsTheTheme_WhenItsSettingsAreWhole(string source) {
        string dark = MermaidDiagram.ToSvg("---\nconfig:\n  theme: dark\n---\n" + source);
        string plain = MermaidDiagram.ToSvg(source);
        Assert.NotEqual(Colours(plain), Colours(dark));
        Assert.Equal(Colours(dark), Colours(MermaidDiagram.ToSvg(source + "\n%%{init: {\"theme\":\"dark\"}")));
        Assert.Equal(Colours(plain), Colours(MermaidDiagram.ToSvg(source + "\n%%{init: {\"theme\":\"dark\"")));
    }

    private static string Colours(string svg) => string.Join(' ', HexColours().Matches(svg).Select(match => match.Value).Distinct().Order());

    [System.Text.RegularExpressions.GeneratedRegex("#[0-9a-f]{6}\\b")]
    private static partial System.Text.RegularExpressions.Regex HexColours();
}
