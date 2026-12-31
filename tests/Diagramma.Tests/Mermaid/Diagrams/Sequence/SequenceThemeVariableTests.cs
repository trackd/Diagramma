using Diagramma.Mermaid;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Sequence's theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-sequence theme/table.ts, render/paint.ts,
/// render.ts): each authored colour inks its role in every family; a <c>rect</c> with no colour, or one Mermaid refuses, is
/// filled in rectBkgColor; in the indigo family a palette slot paints participants and activations over authored colours, and a
/// lifeline takes signalColor.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class SequenceThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "sequenceDiagram\n  autonumber\n  participant A\n  actor B\n  loop every minute\n    A->>+B: hello\n"
        + "    B-->>-A: hi\n  end\n  rect\n    A->>B: inside rect\n  end\n";
    private const string Authored = "---\nconfig:\n  themeVariables:\n    actorTextColor: '#aa0000'\n    actorLineColor: '#00aa00'\n"
        + "    signalColor: '#0000aa'\n    signalTextColor: '#aa00aa'\n    labelBoxBkgColor: '#ffff00'\n    labelBoxBorderColor: '#ff8800'\n"
        + "    labelTextColor: '#008888'\n    loopTextColor: '#884400'\n    activationBkgColor: '#88ff88'\n    activationBorderColor: '#ff0088'\n"
        + "    sequenceNumberColor: '#ff0000'\n    rectBkgColor: '#ccccff'\n---\n";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredColours_InkTheirRolesInEveryFamily(bool classic) {
        XElement svg = Draw(Authored + Body, classic ? DiagramTheme.Classic : DiagramTheme.Default);
        Assert.Equal("#aa0000", Fill(svg, "A"));
        Assert.Equal("#aa00aa", Fill(svg, "hello"));
        Assert.Equal("#008888", Fill(svg, "loop"));
        Assert.Equal("#884400", Fill(svg, "[every minute]"));
        Assert.Equal("#ff0000", Fill(svg, "1"));
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#00aa00");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#0000aa");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ff8800");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ffff00");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ccccff");
        // The indigo family's palette slot paints the activation over activationBkgColor (render.ts drawActivations).
        Assert.Equal(classic, svg.Descendants().Any(static e => (string?)e.Attribute("fill") == "#88ff88"));
    }

    public static TheoryData<string, string> RectFills => new() {
        { "classic", "#f9ffec" }, { "forest", "#e1efc0" }, { "neutral", "#eeeeee" }, { "classic-dark", "#201f1f" },
        { "mermaid13", "#f5f5f5" }, { "mermaid13-dark", "#201f1f" },
    };

    [Theory]
    [MemberData(nameof(RectFills))]
    public void ColourlessAndRefusedRects_FillInRectBkgColor(string theme, string fill) {
        DiagramTheme drawn = theme switch {
            "classic" => DiagramTheme.Classic, "forest" => DiagramTheme.Forest, "neutral" => DiagramTheme.Neutral,
            "classic-dark" => DiagramTheme.ClassicDark, "mermaid13" => DiagramTheme.Default, _ => DiagramTheme.Dark,
        };
        XElement svg = Draw("sequenceDiagram\n  A->>B: hi\n  rect\n    A->>B: plain\n  end\n  rect notacolour\n    A->>B: refused\n  end\n", drawn);
        XElement none = Draw("sequenceDiagram\n  A->>B: hi\n  A->>B: plain\n  A->>B: refused\n", drawn);
        Assert.Equal(2, Count(svg, fill) - Count(none, fill));
    }

    [Fact]
    public void ClassicRect_KeepsItsPinnedFillUnderAnAuthoredTertiaryColor() {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    tertiaryColor: '#ffcc99'\n---\nsequenceDiagram\n  rect\n    A->>B: plain\n  end\n", DiagramTheme.Classic);
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#f9ffec");
    }

    [Fact]
    public void IndigoFamily_KeepsSlotsAndDrawsLifelinesInTheSignalColour() {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    actorBkg: '#ffeeee'\n    actorBorder: '#880000'\n---\n"
            + "sequenceDiagram\n  participant A\n  participant B\n  A->>B: hello\n", DiagramTheme.Default);
        Assert.DoesNotContain(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ffeeee");
        Assert.DoesNotContain(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#880000");
        XElement classic = Draw("---\nconfig:\n  themeVariables:\n    actorBkg: '#ffeeee'\n    actorBorder: '#880000'\n---\n"
            + "sequenceDiagram\n  participant A\n  participant B\n  A->>B: hello\n", DiagramTheme.Classic);
        Assert.Contains(classic.Descendants(), static e => (string?)e.Attribute("fill") == "#ffeeee");
        Assert.Contains(classic.Descendants(), static e => (string?)e.Attribute("stroke") == "#880000");
    }

    /// <summary>
    /// actorRadius rounds a participant, labelBoxExtraHeight lengthens a fragment's tab, messageEndGap stops a message short and
    /// actorFooterPadding adds to the height (layout/metrics.ts), as 13.0.0 draws them in Edge in classic and default.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredLengths_ShapeTheirParts(bool classic) {
        const string body = "sequenceDiagram\n  participant A\n  participant B\n  loop every minute\n    A->>B: hello\n  end\n";
        DiagramTheme theme = classic ? DiagramTheme.Classic : DiagramTheme.Default;
        string lengths = "---\nconfig:\n  themeVariables:\n    actorRadius: 20\n    messageEndGap: 12\n    labelBoxExtraHeight: 30\n    actorFooterPadding: 80\n---\n";
        PixelScene plain = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = theme }));
        PixelScene authored = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(lengths + body, new PixelLayoutOptions { DefaultTheme = theme }));
        int grown = authored.GetSize().Height - plain.GetSize().Height;
        // actorFooterPadding replaces the family's own: 0 in classic, 30 in the redux family; the taller tab sits in the frame.
        Assert.InRange(grown, (classic ? 80 : 50) - 2, (classic ? 80 : 50) + 2);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(authored, new RasterOptions())).Root!;
        Assert.Contains(svg.Descendants(Svg + "rect"), static e => (string?)e.Attribute("rx") == "20");
        // The layout takes the derived theme's slots, as themeVariables set them.
        DiagramTheme lengthened = theme with { SequenceMessageEndGap = 12, SequenceLabelBoxExtraHeight = 30 };
        Assert.Equal(12, End(theme) - End(lengthened), 1);
        Assert.True(Arrange(lengthened).Frames[0].TagHeight >= 50, "the tab takes labelBoxHeight 20 and labelBoxExtraHeight 30");

        float End(DiagramTheme drawn) {
            SequencePixelLayout chart = Arrange(drawn);
            return chart.Ends(chart.Items.First(i => i.Kind == SequencePixelLayout.ItemKind.Message)).To.X;
        }
        SequencePixelLayout Arrange(DiagramTheme drawn) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(body);
            Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = drawn }, null, out _, out _, out SequencePixelLayout chart));
            return chart;
        }
    }

    /// <summary>An unreadable colour or length is dropped: the drawing is the family's own, as with the variable unset.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnreadableValues_KeepTheFamilyDrawing(bool classic) {
        DiagramTheme theme = classic ? DiagramTheme.Classic : DiagramTheme.Default;
        string plain = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body, new PixelLayoutOptions { DefaultTheme = theme })), new RasterOptions());
        string bad = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  themeVariables:\n"
            + "    signalColor: 'notacolour'\n    rectBkgColor: 'nope'\n    labelBoxBkgColor: '#12'\n    actorRadius: 'round'\n"
            + "    messageEndGap: -4\n    actorFooterPadding: 'tall'\n---\n" + Body, new PixelLayoutOptions { DefaultTheme = theme })), new RasterOptions());
        Assert.Equal(plain, bad);
    }

    private static int Count(XElement svg, string fill) => svg.Descendants().Count(e => (string?)e.Attribute("fill") == fill);

    private static string? Fill(XElement svg, string value) => (string?)svg.Descendants(Svg + "text").First(e => e.Value == value).Attribute("fill");

    private static XElement Draw(string source, DiagramTheme theme) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme })), new RasterOptions())).Root!;
}
