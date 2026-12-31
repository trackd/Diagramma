using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

public sealed class PortableRichLabelTests {
    [Fact]
    public void LiteralMathFallback_RetainsTextAndReportsItsOriginalLabelOnce() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"$$x^2$$\"] --> B[End]");
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Scene(document, true);
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "$$x^2$$");
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.MathNotRendered, warning.Code);
            Assert.Contains("$$x^2$$", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("state", false)]
    [InlineData("state", true)]
    [InlineData("class", false)]
    [InlineData("class", true)]
    [InlineData("c4", false)]
    [InlineData("c4", true)]
    public void AlwaysOnMarkdown_PreservesMeasuredBoldAndItalicRuns(string family, bool modern) {
        string body = family == "flowchart" ? "flowchart LR\nA[\"**Important** and *italic*\"] --> B[End]"
            : family == "class" ? "classDiagram\nclass A[\"**Important** and *italic*\"]\nA --> B"
            : family == "c4" ? "C4Context\nPerson(a,\"**Important** and *italic*\")"
            : "stateDiagram-v2\nstate \"**Important** and *italic*\" as A\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"markdownAlwaysOn\":true}}%%\n" + body);
        PixelScene scene = Scene(document, modern);
        AssertStyled(scene);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && (family == "c4"
            ? part.Text.StartsWith("Important and italic\n", StringComparison.Ordinal) : part.Text == "Important and italic"));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("**Important**", document.SourceText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitFlowchartMarkdown_WorksWithoutAnAlwaysOnSetting(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA[\"`**Important** and *italic*`\"] -->|\"`**Important** and *italic*`\"| B[End]");
        PixelScene scene = Scene(document, modern);
        AssertStyled(scene);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "Important and italic");
    }

    [Theory]
    [InlineData("class", false)]
    [InlineData("class", true)]
    [InlineData("er", false)]
    [InlineData("er", true)]
    public void ExplicitClassAndEntityMarkdown_PreservesHeaderAndEdgeFormatting(string family, bool modern) {
        string source = family == "class"
            ? "classDiagram\nclass A[\"`**Important** and *italic*`\"]\nA --> B : \"`**Important** and *italic*`\""
            : "erDiagram\nA[\"`**Important** and *italic*`\"] ||--o{ B : \"`**Important** and *italic*`\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        AssertStyled(scene);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "Important and italic");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "Important and italic");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("state", false)]
    [InlineData("state", true)]
    public void ScopedFalse_KeepsPlainMarkersWhileExplicitMarkdownStillWorks(string family, bool modern) {
        string config = "%%{init: {\"markdownAlwaysOn\":true,\"" + family + "\":{\"markdownAlwaysOn\":false}}}%%\n";
        string body = family == "flowchart" ? "flowchart LR\nA[\"**Literal**\"] --> B[\"`**Important** and *italic*`\"]"
            : "stateDiagram-v2\nstate \"**Literal**\" as A\nstate \"`**Important** and *italic*`\" as B\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        PixelScene scene = Scene(document, modern);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text == "**Literal**");
        AssertStyled(scene);
    }

    // The anchors 13.0.0 writes for the same sources (core/src/text/link-label.ts, core/src/svg/writer.ts openLink).
    [Theory]
    [InlineData("requirementDiagram\nrequirement \"[a](https://x.org)\" {\nid: 1\ntext: \"see [docs](https://x.org/d?a=1&b=2) now\"\nrisk: high\n}\n", "a=https://x.org docs=https://x.org/d?a=1&b=2")]
    [InlineData("requirementDiagram\nelement A {\ntype: \"[t](https://x.org)\"\n}\n", "t=https://x.org")]
    [InlineData("stateDiagram-v2\ns1: go [a](https://x.org) now\ns1 --> s2: via [b](https://y.org)\n", "a=https://x.org b=https://y.org")]
    [InlineData("erDiagram\nA[\"[a](https://x.org)\"]\nA ||--o{ B : \"[rel](https://y.org)\"\nA {\n string id \"see [c](https://z.org)\"\n}\n", "a=https://x.org c=https://z.org rel=https://y.org")]
    [InlineData("classDiagram\nclass A\nA --> B : go <a href=/y>rel</a>\n", "rel=/y")]
    [InlineData("flowchart TD\nA[\"`md **b** [m](https://z.org)`\"] -->|\"[as written](https://y.org)\"| B[\"`[r](/rel) [h](#h) [p](mailto:a@b.c)`\"]\n", "m=https://z.org r=/rel h=#h p=mailto:a@b.c")]
    [InlineData("flowchart TD\nsubgraph S[\"`[g](https://x.org)`\"]\nA\nend\n", "g=https://x.org")]
    [InlineData("flowchart TD\nA[\"<a>none</a> <a href='/q&quot;r'>w</a>\"]\n", "w=/q\"r")]
    [InlineData("sequenceDiagram\nA->>B: \"`[t](https://x.org)`\"\n", "t=https://x.org")]
    [InlineData("sequenceDiagram\nA->>B: <a href='https://x.org'>t</a>\n", "")]
    [InlineData("block-beta\nn[\"see <a href='https://x.org/a'>a</a>\"]\nblock:g[\"<a href='https://x.org/g'>g</a>\"]\nb\nend\nn-- \"<a href='https://x.org/e'>e</a>\" -->b\n", "a=https://x.org/a g=https://x.org/g e=https://x.org/e")]
    [InlineData("block-beta\nn[\"`go [m](https://x.org/m)`\"]\n", "m=https://x.org/m")]
    [InlineData("cynefin-beta\ntitle <a href='https://x.org/t'>t</a>\ncomplex\n\"I <a href='https://x.org/i'>i</a>\"\nclear\n\"c\"\ncomplex --> clear : \"<a href='https://x.org/e'>e</a>\"\n", "e=https://x.org/e i=https://x.org/i t=https://x.org/t")]
    [InlineData("ishikawa-beta\n Head <a href='https://x.org/h'>h</a>\n  Cause <a href='https://x.org/c'>c</a>\n   Sub <a href='https://x.org/s'>s</a>\n", "h=https://x.org/h c=https://x.org/c s=https://x.org/s")]
    [InlineData("quadrantChart\ntitle <a href='https://x.org/t'>t</a>\nx-axis \"X <a href='https://x.org/x'>x</a>\" --> \"R\"\ny-axis \"Y <a href='https://x.org/y'>y</a>\"\nquadrant-1 \"<a href='https://x.org/q'>q</a>\"\n\"<a href='https://x.org/p'>p</a>\": [0.3, 0.6]\n", "q=https://x.org/q x=https://x.org/x y=https://x.org/y p=https://x.org/p t=https://x.org/t")]
    [InlineData("treeView-beta\n\"root <a href='https://x.org/r'>r</a>\"\n  \"<a href='https://x.org/k'>k</a>\"\n", "r=https://x.org/r k=https://x.org/k")]
    [InlineData("venn-beta\ntitle <a href='https://x.org/t'>t</a>\nset A[\"A <a href='https://x.org/a'>a</a>\"]\nset B\nunion A,B[\"<a href='https://x.org/u'>u</a>\"]\n  text x[\"N <a href='https://x.org/n'>n</a>\"]\n", "a=https://x.org/a u=https://x.org/u n=https://x.org/n t=https://x.org/t")]
    [InlineData("wardley-beta\ntitle <a href='https://x.org/t'>t</a>\nanchor \"U <a href='https://x.org/u'>u</a>\" [0.9, 0.5]\ncomponent \"C <a href='https://x.org/c'>c</a>\" [0.5, 0.5]\nnote \"<a href='https://x.org/n'>n</a>\" [0.2, 0.2]\n", "u=https://x.org/u c=https://x.org/c n=https://x.org/n t=https://x.org/t")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\nvenn-beta\nset A[\"[a](https://x.org/a)\"]\n", "a=https://x.org/a")]
    [InlineData("venn-beta\nset A[\"[a](https://x.org/a)\"]\n", "")]
    public void Mermaid13_LabelLinks_AreAnchorsUnderlined(string source, string expected) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(expected, string.Join(' ', Anchors(scene).Select(link => link.Value + "=" + (string?)link.Attribute("href"))));
        foreach (XElement link in Anchors(scene)) {
            Assert.Equal("_blank", (string?)link.Attribute("target"));
            Assert.Equal("noopener noreferrer", (string?)link.Attribute("rel"));
            Assert.Equal("underline", (string?)Assert.Single(link.Elements()).Attribute("text-decoration"));
        }
        // A host that turns interactions off gets the text without its anchors.
        Assert.DoesNotContain("href=", SvgEncoder.EncodeToString(scene, new RasterOptions(), new SvgOptions { Links = LinkPolicy.None }), StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_LabelLink_KeepsItsTitleAndTarget() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "flowchart TD\nA[\"`[m](https://z.org 'a & b')`\"] --> B[\"<a href='https://q.org' target='_top'>h</a> <a href='/r' target='frame'>i</a>\"]\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] links = Anchors(scene);
        Assert.Equal("a & b", links[0].Elements().First().Value);
        Assert.Equal(["_blank", "_top", "_blank"], links.Select(link => (string?)link.Attribute("target")));
        Assert.Null(links[1].Attribute("rel"));
    }

    // diagram-quadrant and diagram-wardley draw a label's tags as the shared label reader does, turned labels too.
    [Theory]
    [InlineData("quadrantChart\ny-axis \"a <b>b</b>\"\n", "b")]
    [InlineData("treeView-beta\n\"a <b>b</b>\"\n", "b")]
    [InlineData("wardley-beta\ncomponent \"a <b>b</b>\" [0.5, 0.5]\n", "b")]
    public void Mermaid13_ChartLabels_KeepTheirTags(string source, string bold) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] texts = [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text")];
        XElement plain = Assert.Single(texts, text => text.Value.TrimEnd() == "a"), strong = Assert.Single(texts, text => text.Value == bold);
        Assert.Null(plain.Attribute("font-weight"));
        Assert.Equal("bold", (string?)strong.Attribute("font-weight"));
        Assert.Equal(plain.Attribute("transform") is null, strong.Attribute("transform") is null);
        // The runs follow each other along the line, upward when it is turned.
        (float x, float y) = (Number(strong, "x") - Number(plain, "x"), Number(strong, "y") - Number(plain, "y"));
        Assert.True(plain.Attribute("transform") is null ? x > 0 && y == 0 : x == 0 && y < 0, $"{x}, {y}");

        static float Number(XElement text, string name) {
            return float.Parse((string)text.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [Fact]
    public void Mermaid13_AnUnknownLinkTarget_IsDroppedWithAWarning() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("venn-beta\nset A[\"<a href='/r' target='frame'>i</a>\"]\nset B[\"<a href='/s' target='_top'>j</a> <a target='x'>k</a>\"]\n");
        XElement[] links = Anchors(Scene(document, true));
        Assert.Equal(["_blank", "_top"], links.Select(link => (string?)link.Attribute("target")));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("LINK_TARGET_DROPPED", warning.MermaidCode);
        Assert.Equal("Link target \"frame\" was dropped: use _self, _blank, _parent or _top.", warning.Message);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("jav&#97;script:alert(1)")]
    [InlineData("data:text/html,x")]
    [InlineData("//evil.example")]
    [InlineData("file:///etc/passwd")]
    public void Mermaid13_ARefusedLabelLink_DrawsItsTextAndWarnsOnce(string url) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA[\"`go [a](" + url + ") now`\"]\n");
        PixelScene scene = Scene(document, true);
        scene = Scene(document, true);
        Assert.Empty(Anchors(scene));
        Assert.DoesNotContain("underline", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("URL_REFUSED", warning.MermaidCode);
        Assert.StartsWith("The link \"", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_ALabelLinkInsideALinkedNode_IsPlainText() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA[\"`go [a](https://x.org) now`\"] --> B[\"`[b](https://y.org)`\"]\nclick A \"https://n.org\"\n");
        PixelScene scene = Scene(document, true);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain("https://x.org", svg, StringComparison.Ordinal);
        Assert.Equal("NESTED_LINK", Assert.Single(document.Diagnostics.ToArray()).MermaidCode);
        // The node regions lie over the labels, so B's link is written once at its text and once over the regions.
        Assert.Equal(2, svg.Split("href=\"https://y.org\"").Length - 1);
        Assert.True(svg.LastIndexOf("https://y.org", StringComparison.Ordinal) > svg.LastIndexOf("data-part", StringComparison.Ordinal));
    }

    [Fact]
    public void Mermaid13_LabelLinks_ObeyTheSecurityProfileAndTheRelativeOnlyWriter() {
        const string source = "flowchart TD\nA[\"`[a](https://x.org) [r](/rel)`\"]\n";
        static PixelScene Arranged(LinkPolicy links) {
            return Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Security = SecurityProfile.Standard with { Links = links, KeepUncheckedLinks = false } }));
        }

        Assert.Equal(["a", "r"], Anchors(Arranged(SecurityProfile.Standard.Links)).Select(link => link.Value));
        Assert.Equal(["r"], Anchors(Arranged(LinkPolicy.RelativeOnly)).Select(link => link.Value));
        Assert.Empty(Anchors(Arranged(LinkPolicy.None)));
        string svg = SvgEncoder.EncodeToString(Arranged(SecurityProfile.Standard.Links), new RasterOptions(), new SvgOptions { Links = LinkPolicy.RelativeOnly });
        Assert.DoesNotContain("https://x.org", svg, StringComparison.Ordinal);
        Assert.Contains("href=\"/rel\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_LabelLink_IsUnderlinedInPng_AndPlainInText() {
        byte[] linked = Raster("[ab](https://x.org)"), marked = Raster("<u>ab</u>"), plain = Raster("ab");
        Assert.Equal(marked, linked);
        Assert.NotEqual(plain, linked);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA[\"`go [a](https://x.org) now`\"] --> B[\"`[b](https://y.org)`\"]\n");
        PixelScene cells = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells }));
        Assert.Contains("go a now", cells.Cells!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("ASCII_DROPPED", warning.MermaidCode);
        Assert.Equal("Text output has no links (<a>): shown as plain text.", warning.Message);

        static byte[] Raster(string label) {
            return new ImageRenderer().RenderPng(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "flowchart TD\nA[\"`" + label + "`\"]\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })));
        }
    }

    private static XElement[] Anchors(PixelScene scene) => [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()))
        .Descendants().Where(element => element.Name.LocalName == "a" && element.Attribute("data-part") is null)];

    private static void AssertStyled(PixelScene scene) {
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement[] text = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        Assert.Contains(text, element => element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
        Assert.Contains(text, element => element.Value == "italic" && (string?)element.Attribute("font-style") == "italic");
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
