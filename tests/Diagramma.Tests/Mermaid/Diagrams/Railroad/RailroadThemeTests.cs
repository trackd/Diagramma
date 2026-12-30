using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Railroad;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Railroad;

/// <summary>
/// Railroad colours as Mermaid 13.0.0 draws them (diagram-railroad theme/table.ts, read from its SVG in Edge): a terminal in
/// clusterBkg, a nonterminal in mainBkg, a special in tertiaryColor with a dashed tertiaryBorderColor border, and each
/// <c>railroad*</c> theme variable over its role. <c>compactMode</c> and <c>showMarkers</c> are in Mermaid's schema and defaults
/// only: no renderer reads them, so neither changes the drawing.
/// </summary>
public sealed class RailroadThemeTests {
    private const string Source = "railroad-ebnf\nrule = 'a', name, ? special ? ;";

    private static PixelCommand[] Stations(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.True(RailroadLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        return [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
    }

    [Fact]
    public void Mermaid13_DrawsASpecialInTertiaryColor() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        Assert.True(RailroadLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] stations = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        Assert.Equal([0xffffde, 0xf0f1fe, 0xffffff], stations.Select(station => station.Ink.Rgb));
        // Its border is dashed, in tertiaryBorderColor (#ffffff mixed 15% toward black), and its text the nonterminal's.
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolyline && command.Ink.Rgb == 0xd9d9d9);
        Assert.Equal(DiagramTheme.Default.NodeText, Assert.Single(scene.Labels, label => label.Value == "? special ?").Color);
    }

    [Theory]
    [InlineData("default", 0xffffde, 0xececff, 0xf9ffec)]
    [InlineData("forest", 0xcdffb2, 0xcde498, 0xe1efc0)]
    [InlineData("neutral", 0xfcfcfc, 0xeeeeee, 0xeeeeee)]
    public void ClassicThemes_DrawTerminalNonterminalAndSpecialAsMermaid13(string name, int terminal, int nonterminal, int special) {
        DiagramTheme theme = name switch { "forest" => DiagramTheme.Forest, "neutral" => DiagramTheme.Neutral, _ => DiagramTheme.Classic };
        Assert.Equal([terminal, nonterminal, special], Stations(Source, theme).Select(station => station.Ink.Rgb));
    }

    /// <summary>
    /// A terminal is outlined in secondaryBorderColor and labelled in secondaryTextColor, a nonterminal labelled in
    /// primaryTextColor: Mermaid 13.0.0 in Edge draws #eeeebc and #000021 in classic, #b4e599 and #32004d in forest,
    /// #2f2f2f and #e0dfdf in classic-dark, and in base #f4ddff mixed 15% toward black (#cfbcd9) and #333333.
    /// </summary>
    [Theory]
    [InlineData("classic", 0xeeeebc, 0x000021, 0x131300)]
    [InlineData("forest", 0xb4e599, 0x32004d, 0x321b67)]
    [InlineData("neutral", 0xe3e3e3, 0x030303, 0x111111)]
    [InlineData("classic-dark", 0x2f2f2f, 0xe0dfdf, 0xe0dfdf)]
    [InlineData("base", 0xcfbcd9, 0x333333, 0x333333)]
    public void ClassicThemes_OutlineAndLabelATerminalInTheSecondaryColours(string name, int stroke, int terminalText, int nonterminalText) {
        DiagramTheme theme = DiagramTheme.FromMermaid(name)!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        Assert.True(RailroadLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(stroke, scene.Commands.First(command => command.Kind == PixelCommandKind.StrokeRectangle).Ink.Rgb);
        Assert.Equal(terminalText, Assert.Single(scene.Labels, label => label.Value == "a").Color);
        Assert.Equal(nonterminalText, Assert.Single(scene.Labels, label => label.Value == "name").Color);
    }

    [Fact]
    public void SecondaryVariables_ReachATerminal() {
        DiagramTheme theme = DiagramTheme.FromMermaid("classic", new Dictionary<string, string> { ["secondaryBorderColor"] = "#123456", ["secondaryTextColor"] = "#654321" })!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        Assert.True(RailroadLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(0x123456, scene.Commands.First(command => command.Kind == PixelCommandKind.StrokeRectangle).Ink.Rgb);
        Assert.Equal(0x654321, Assert.Single(scene.Labels, label => label.Value == "a").Color);
    }

    /// <summary>
    /// The <c>railroad</c> config's colour keys beat the <c>railroad*</c> theme variables (diagram-railroad config.ts
    /// <c>RAILROAD_COLOUR_KEYS</c>, render/paint.ts): Mermaid 13.0.0 draws a config terminalFill of #ff0000 over a
    /// railroadTerminalFill of #00ff00.
    /// </summary>
    [Theory]
    [InlineData("terminalFill", "FillRectangle", 0)]
    [InlineData("nonTerminalFill", "FillRectangle", 1)]
    [InlineData("specialFill", "FillRectangle", 2)]
    [InlineData("terminalStroke", "StrokeRectangle", 0)]
    [InlineData("nonTerminalStroke", "StrokeRectangle", 1)]
    [InlineData("specialStroke", "StrokePolyline", -1)]
    [InlineData("lineColor", "StrokeBezier", -1)]
    [InlineData("markerFill", "FillEllipse", 0)]
    public void ConfigColourKeys_BeatTheThemeVariables(string key, string drawn, int index) {
        PixelCommandKind kind = Enum.Parse<PixelCommandKind>(drawn);
        string variable = "railroad" + char.ToUpperInvariant(key[0]) + key[1..];
        string source = "---\nconfig:\n  railroad:\n    " + key + ": '#ff0000'\n  themeVariables:\n    " + variable + ": '#00ff00'\n---\n" + Source;
        PixelSceneBuilder scene = Arrange(source);
        int[] inks = [.. scene.Commands.Where(command => command.Kind == kind).Select(command => command.Ink.Rgb)];
        if (index >= 0)
            Assert.Equal(0xff0000, inks[index]);
        else
            Assert.Contains(0xff0000, inks);
        Assert.DoesNotContain(0x00ff00, inks);
    }

    [Theory]
    [InlineData("terminalTextColor", "a")]
    [InlineData("nonTerminalTextColor", "name")]
    [InlineData("nonTerminalTextColor", "? special ?")]
    [InlineData("ruleNameColor", "rule =")]
    public void ConfigTextKeys_ReachTheirLabels(string key, string label) {
        string source = "---\nconfig:\n  railroad:\n    " + key + ": '#123456'\n---\n" + Source;
        Assert.Equal(0x123456, Assert.Single(Arrange(source).Labels, item => item.Value == label).Color);
    }

    [Fact]
    public void ConfigColourKey_ThatIsNoColour_IsWarnedAndDrawnWithTheThemes() {
        string source = "---\nconfig:\n  railroad:\n    terminalFill: nope\n---\n" + Source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(RailroadLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(0xffffde, scene.Commands.First(command => command.Kind == PixelCommandKind.FillRectangle).Ink.Rgb);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("railroadTerminalFill", 0)]
    [InlineData("railroadNonTerminalFill", 1)]
    [InlineData("railroadSpecialFill", 2)]
    public void FillVariables_ReachTheirStation(string variable, int index) {
        string source = "---\nconfig:\n  themeVariables:\n    " + variable + ": '#123456'\n---\n" + Source;
        PixelSceneBuilder scene = Arrange(source);
        int[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).Select(command => command.Ink.Rgb)];
        Assert.Equal(0x123456, fills[index]);
        Assert.Equal(1, fills.Count(fill => fill == 0x123456));
    }

    [Theory]
    [InlineData("railroadTerminalStroke")]
    [InlineData("railroadNonTerminalStroke")]
    [InlineData("railroadSpecialStroke")]
    [InlineData("railroadLineColor")]
    [InlineData("railroadMarkerFill")]
    public void StrokeLineAndMarkerVariables_ReachTheDrawing(string variable) {
        string source = "---\nconfig:\n  themeVariables:\n    " + variable + ": '#123456'\n---\n" + Source;
        PixelSceneBuilder scene = Arrange(source);
        PixelCommandKind kind = variable switch {
            "railroadMarkerFill" => PixelCommandKind.FillEllipse,
            "railroadLineColor" => PixelCommandKind.StrokeBezier,
            "railroadSpecialStroke" => PixelCommandKind.StrokePolyline,
            _ => PixelCommandKind.StrokeRectangle,
        };
        Assert.Contains(scene.Commands, command => command.Kind == kind && command.Ink.Rgb == 0x123456);
        // The dots keep lineColor when only the track colour is set, as Mermaid 13's markerFill falls back to lineColor.
        if (variable == "railroadLineColor")
            Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.FillEllipse && command.Ink.Rgb == 0x123456);
    }

    [Theory]
    [InlineData("railroadTerminalTextColor", "a")]
    [InlineData("railroadNonTerminalTextColor", "name")]
    [InlineData("railroadNonTerminalTextColor", "? special ?")]
    [InlineData("railroadRuleNameColor", "rule =")]
    public void TextVariables_ReachTheirLabels(string variable, string label) {
        string source = "---\nconfig:\n  themeVariables:\n    " + variable + ": '#123456'\n---\n" + Source;
        Assert.Equal(0x123456, Assert.Single(Arrange(source).Labels, item => item.Value == label).Color);
    }

    [Theory]
    [InlineData("compactMode: true")]
    [InlineData("showMarkers: false")]
    public void CompactModeAndShowMarkers_ChangeNothing(string setting) {
        string configured = "---\nconfig:\n  railroad:\n    " + setting + "\n---\n" + Source;
        string plain = "---\nconfig:\n  railroad:\n    padding: 10\n---\n" + Source;
        PixelSceneBuilder first = Arrange(plain), second = Arrange(configured);
        Assert.Equal(first.Commands.Select(command => (command.Kind, command.A, command.B, command.Ink.Rgb)), second.Commands.Select(command => (command.Kind, command.A, command.B, command.Ink.Rgb)));
        Assert.Equal(first.Labels.Select(label => (label.Value, label.Left, label.Y)), second.Labels.Select(label => (label.Value, label.Left, label.Y)));
    }

    /// <summary>The railroad scene of <paramref name="source"/>, with its configuration over the Mermaid 13 theme.</summary>
    private static PixelSceneBuilder Arrange(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(RailroadLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        return scene;
    }
}
