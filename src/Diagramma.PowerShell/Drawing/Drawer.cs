using Diagramma.Charts;
using Diagramma.Editor;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.PowerShell.Drawing;

/// <summary>Draws diagrams and charts, all with the same settings.</summary>
internal sealed class Drawer : IDisposable {
    private readonly ImageRenderer _renderer = new();
    private PixelLayoutOptions _layout;
    private ImageOptions _image;
    private readonly TextLayoutOptions _text;
    private readonly ChartOptions _chart;
    private readonly ThemeArgument? _theme;
    private readonly DiagramEditor? _editor;
    private readonly int? _width;
    private readonly bool _hasScale;

    internal Drawer(object? theme, int? width, int? scale, string? background, object? option, object? security, Action<string> warn, bool leavesOutSource = false) {
        var options = OptionArgument.Read(option);
        SecurityProfile? profile = security is null ? null : SecurityArgument.Read(security);
        _width = width;
        _theme = theme is null ? null : ThemeArgument.Read(theme, warn);
        int? page = background is null ? null : Records.Color(background, "Background");
        // A theme that is asked for wins over one in the diagram.
        _layout = _theme is null ? options.Layout : options.Layout with { Theme = _theme.Theme ?? DiagramTheme.Terminal };
        _layout = _layout with { Width = width ?? options.Layout.Width, Security = profile ?? options.Layout.Security, Background = page is { } painted ? new(painted) : options.Layout.Background };
        if (leavesOutSource)
            _layout = _layout with { IncludeSource = false };
        RasterOptions raster = options.Image.Raster;
        if (scale is { } times)
            raster = raster with { Scale = times };
        _hasScale = scale is not null || raster.Scale != 1;
        if (page is { } color)
            raster = raster with { Background = color };
        _image = options.Image with { Raster = raster, Security = profile ?? options.Image.Security ?? options.Layout.Security };
        _text = options.Text with { Width = width ?? options.Text.Width, Security = profile ?? options.Text.Security };
        _chart = options.Chart with { Width = width ?? options.Chart.Width, Theme = _theme is null ? options.Chart.Theme ?? DiagramTheme.Default : _theme.Theme };
        if (page is { } chartPage && _chart.Theme is { } chartTheme && chartTheme != DiagramTheme.Terminal)
            _chart = _chart with { Theme = chartTheme with { Background = chartPage } };
        // Mermaid's variables are more than colours: sizes and fonts too, which depend on the type of the diagram. A diagram that sets
        // them has them all, so they are written into the text that is drawn, where the profile lets that text say anything.
        if (_theme is { Name: not null, Variables.Count: > 0 } && _layout.Security is not { UseSourceConfig: false })
            _editor = new();
    }

    /// <summary>Makes pictures for a terminal that has said how large its characters are; what the user sets stays.</summary>
    internal void Fit(TerminalPicture terminal, int? columns) {
        if (terminal.CellHeight == 0 || _image.Raster is { CellWidth: not 10 } or { CellHeight: not 20 })
            return;
        (int width, int height) = terminal.Cell;
        _image = _image with { Raster = _image.Raster with { CellWidth = width, CellHeight = height, Scale = _hasScale ? _image.Raster.Scale : terminal.Scale } };
        _layout = _layout with { Width = _layout.Width ?? columns * width };
    }

    internal string Text(Diagram diagram, int? width, CellCharset? charset, CancellationToken stop) =>
        MermaidDiagram.ToText(diagram.Source, _width ?? width, charset, _text, stop);

    /// <summary>A string, or for PNG a byte array.</summary>
    internal object Picture(object drawable, DiagramFormat format, CancellationToken stop) {
        PixelScene scene = drawable is ChartModel chart ? chart.Arrange(_chart).Scene
            : Arrange(((Diagram)drawable).Source, _layout with { ForPicture = format != DiagramFormat.Svg }, stop);
        return format switch {
            DiagramFormat.Svg => _renderer.RenderSvg(scene, _image, stop),
            DiagramFormat.Png => _renderer.RenderPng(scene, _image, stop),
            DiagramFormat.Sixel => _renderer.RenderTerminal(scene, _image with { Protocol = ImageProtocol.Sixel }, stop),
            DiagramFormat.Kitty => _renderer.RenderTerminal(scene, _image with { Protocol = ImageProtocol.Kitty }, stop),
            DiagramFormat.ITerm2 => _renderer.RenderTerminal(scene, _image with { Protocol = ImageProtocol.ITerm2 }, stop),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    private PixelScene Arrange(string source, PixelLayoutOptions layout, CancellationToken stop) {
        if (Themed(source) is { } themed) {
            try {
                return MermaidDiagram.Arrange(themed, layout with { Theme = null, DefaultTheme = null }, stop);
            }
            catch (MermaidException) {
                // Told of the text as it was given, with its own lines.
            }
        }
        return MermaidDiagram.Arrange(source, layout, stop);
    }

    /// <summary>The text with the theme in it, in place of one of its own; null where it cannot be written.</summary>
    private string? Themed(string source) {
        if (_editor is null)
            return null;
        if (Set(source, "themeVariables", null) is not { } text || Set(text, "theme", _theme!.Name) is not { } themed)
            return null;
        foreach ((string key, string value) in _theme.Variables!) {
            if (key.Contains('.', StringComparison.Ordinal) || Set(themed, "themeVariables." + key, value) is not { } next)
                return null;
            themed = next;
        }
        return themed;

        string? Set(string text, string key, string? value) => _editor.Apply(text, DiagramEdit.SetConfig(key, value)) is { IsApplied: true } result ? result.Source : null;
    }

    public void Dispose() => _editor?.Dispose();

    /// <summary>What is wrong with a diagram, as the drawing says it: errors, limits and warnings.</summary>
    internal (string Source, Diagnostic[] Found) Check(Diagram diagram, CancellationToken stop) {
        string source = diagram.Source;
        if (_layout.Security is { MaxSourceLength: > 0 } security && source.Length > security.MaxSourceLength) {
            // Not even read.
            try {
                _ = MermaidDiagram.Arrange(source, _layout, stop);
            }
            catch (MermaidException refused) {
                return (source, refused.Diagnostics.ToArray());
            }
        }
        // A document of its own: what the drawing finds is added to it.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        bool isDrawn = MermaidDiagram.TryArrange(document, out _, _layout, stop);
        Diagnostic[] found = document.Diagnostics.ToArray();
        // Refused without an error of its own: the exception says so.
        if (!isDrawn && !Array.Exists(found, static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            _ = MermaidDiagram.Arrange(document, _layout, stop);
        return (source, found);
    }
}
