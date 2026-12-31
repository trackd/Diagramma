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
    private readonly int? _size;
    private readonly string? _config;
    private readonly Action<string> _warn;

    internal Drawer(object? theme, int? width, int? scale, string? background, object? option, object? security, Action<string> warn, bool leavesOutSource = false,
        int? size = null, string? config = null, bool isForDocuments = false) {
        var options = OptionArgument.Read(option);
        SecurityProfile? profile = security is null ? null : SecurityArgument.Read(security);
        (_width, _size, _config, _warn) = (width, size, config, warn);
        _theme = theme is null ? null : ThemeArgument.Read(theme, warn);
        int? page = background is null ? null : Records.Color(background, "Background");
        // A theme that is asked for wins over one in the diagram.
        _layout = _theme is null ? options.Layout : options.Layout with { Theme = _theme.Theme ?? DiagramTheme.Terminal };
        _layout = _layout with { Width = width ?? size ?? options.Layout.Width, Security = profile ?? options.Layout.Security, Background = page is { } painted ? new(painted) : options.Layout.Background };
        // The line of today would make a picture old every day.
        if (isForDocuments)
            _layout = _layout with { Now = _layout.Now ?? DateTime.UnixEpoch };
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
        _chart = options.Chart with { Width = width ?? size ?? options.Chart.Width, Theme = _theme is null ? options.Chart.Theme ?? DiagramTheme.Default : _theme.Theme };
        if (page is { } chartPage && _chart.Theme is { } chartTheme && chartTheme != DiagramTheme.Terminal)
            _chart = _chart with { Theme = chartTheme with { Background = chartPage } };
        // Mermaid's variables are more than colours: sizes and fonts too, which depend on the type of the diagram. A diagram that sets
        // them has them all, so they are written into the text that is drawn, where the profile lets that text say anything.
        bool mayConfigure = _layout.Security is not { UseSourceConfig: false };
        if (config is not null && !mayConfigure)
            throw new SettingException("ConfigNotAllowed", "-Config changes nothing with this -Security, which takes no settings.");
        if (config is not null || _theme is { Name: not null, Variables.Count: > 0 } && mayConfigure)
            _editor = new();
        if (config is not null && _editor!.Apply("flowchart LR", DiagramEdit.AddConfig(config)).Error is { } error)
            throw new SettingException("InvalidConfig", $"-Config: {Names.Clean(error)}");
    }

    /// <summary>Makes pictures for a terminal that has said how large its characters are; what the user sets stays.</summary>
    internal void Fit(TerminalPicture terminal, int? columns) {
        if (terminal.CellHeight == 0 || _image.Raster is { CellWidth: not 10 } or { CellHeight: not 20 })
            return;
        (int width, int height) = terminal.Cell;
        _image = _image with { Raster = _image.Raster with { CellWidth = width, CellHeight = height, Scale = _hasScale ? _image.Raster.Scale : terminal.Scale } };
        _layout = _layout with { Width = _layout.Width ?? columns * width };
    }

    internal string Text(object drawable, int? width, CellCharset? charset, CancellationToken stop) {
        if (drawable is ComparedDiagram compared) {
            DiagramComparison comparison = Compare(compared);
            string text = comparison.ToText(_width ?? width, charset, _text, stop);
            TellRemoved(comparison);
            return text;
        }
        string source = ((Diagram)drawable).Source;
        return Try(source, Configured(source), text => MermaidDiagram.ToText(text, _width ?? width, charset, _text, stop));
    }

    /// <summary>A string, or for PNG a byte array.</summary>
    internal object Picture(object drawable, DiagramFormat format, CancellationToken stop) => Picture(Scene(drawable, format, stop), format, stop);

    internal PixelScene Scene(object drawable, DiagramFormat format, CancellationToken stop) {
        PixelLayoutOptions layout = _layout with { ForPicture = format != DiagramFormat.Svg };
        switch (drawable) {
            case ChartModel chart:
                return chart.Arrange(_chart).Scene;
            case ComparedDiagram compared:
                // Mermaid's variables are colours of the parts, and in this drawing the marks have the colours.
                DiagramComparison comparison = Compare(compared);
                PixelScene scene = comparison.Arrange(layout: layout, cancellationToken: stop);
                TellRemoved(comparison);
                return scene;
            default:
                return Arrange(((Diagram)drawable).Source, layout, stop);
        }
    }

    internal object Picture(PixelScene scene, DiagramFormat format, CancellationToken stop) {
        ImageOptions image = _image;
        if (_size is { } size && !_hasScale && scene.CanRasterize(out int width, out int height))
            image = image with { Raster = image.Raster with { Scale = Math.Clamp(size / Math.Max(1, Math.Max(width, height)), 1, 8) } };
        return format switch {
            DiagramFormat.Svg => _renderer.RenderSvg(scene, image, stop),
            DiagramFormat.Png => _renderer.RenderPng(scene, image, stop),
            DiagramFormat.Sixel => _renderer.RenderTerminal(scene, image with { Protocol = ImageProtocol.Sixel }, stop),
            DiagramFormat.Kitty => _renderer.RenderTerminal(scene, image with { Protocol = ImageProtocol.Kitty }, stop),
            DiagramFormat.ITerm2 => _renderer.RenderTerminal(scene, image with { Protocol = ImageProtocol.ITerm2 }, stop),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    private DiagramComparison Compare(ComparedDiagram compared) {
        if (_config is null && _layout.Security is null)
            return compared.Comparison;
        // A profile that forbids settings forbids these too.
        SecurityProfile? security = _layout.Security ?? compared.Security;
        string before = compared.Before.Source, after = compared.After.Source;
        return security is { UseSourceConfig: false } ? MermaidDiagram.Compare(before, after, security)
            : MermaidDiagram.Compare(Configured(before) ?? before, Configured(after) ?? after, security);
    }

    private void TellRemoved(DiagramComparison comparison) {
        if (comparison.ShowsRemovedParts)
            return;
        string[] gone = [.. comparison.Changes.Where(static change => change is { Kind: DiagramChangeKind.Removed, Part: not DiagramPartKind.Member }).Select(static change => change.Name)];
        _warn(Names.Clean($"What was removed is not in the picture: {string.Join("; ", gone.Take(10))}{(gone.Length > 10 ? $"; and {gone.Length - 10} more" : "")}"));
    }

    private PixelScene Arrange(string source, PixelLayoutOptions layout, CancellationToken stop) {
        string? configured = Configured(source);
        if (Themed(configured ?? source) is { } themed) {
            try {
                return MermaidDiagram.Arrange(themed, layout with { Theme = null, DefaultTheme = null }, stop);
            }
            catch (MermaidException) {
                // Told of the text as it was given, with its own lines.
            }
        }
        return Try(source, configured, text => MermaidDiagram.Arrange(text, layout, stop));
    }

    /// <summary>The text with <c>-Config</c> in it; null without one.</summary>
    private string? Configured(string source) => _config is not null && _editor!.Apply(source, DiagramEdit.AddConfig(_config)) is { IsApplied: true } result ? result.Source : null;

    /// <summary>Draws the text with the settings. A mistake is told of the text as it was given, with its own lines, where that has it too.</summary>
    private static T Try<T>(string source, string? configured, Func<string, T> draw) {
        if (configured is null)
            return draw(source);
        try {
            return draw(configured);
        }
        catch (MermaidException) {
            _ = draw(source);
            throw;
        }
    }

    /// <summary>The text with the theme in it, in place of one of its own; null where it cannot be written.</summary>
    private string? Themed(string source) {
        if (_editor is null || _theme is not { Name: not null, Variables.Count: > 0 })
            return null;
        if (Set(source, "themeVariables", null) is not { } text || Set(text, "theme", _theme.Name) is not { } themed)
            return null;
        foreach ((string key, string value) in _theme.Variables) {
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
