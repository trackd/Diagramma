// The .NET engines under test, each behind ENGINE_<NAME> so a single-engine build (Probe, Wasm) references only that
// package and Native AOT / browser-wasm results are per engine. Every engine takes the same source string and returns
// its default usable output: an SVG string, except CanvasNet.Mermaid, which only rasterises (Surface), so its rows are
// raster work and say so. Its SVG comes from a second package of the same family, DemaConsulting.CanvasNet.Viewer, which
// is an engine of its own here (canvasnet-svg, in Compare only). An engine with a PNG path also overrides RenderPng (source to PNG file bytes, at the engine's
// default scale): Diagramma, ChartForgeX.Mermaid and CanvasNet.Mermaid. Mermaider and Meziantou.Framework.Mermaid have
// no raster output.
using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Benchmarks;

public enum OutputKind { Svg, Raster }

public sealed record RenderOutput(string? Svg, long Pixels, string? ReportedType, string[] Warnings);

/// <summary>A PNG file and its pixel size, read from its header.</summary>
public sealed record PngOutput(byte[] Png, int Width, int Height) {
    public static PngOutput Of(byte[] png) {
        if (png.Length < 24 || png[0] != 0x89 || png[1] != (byte)'P' || png[12] != (byte)'I')
            throw new EngineException("output is not a PNG file", false);
        return new PngOutput(png, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }
}

public sealed class EngineException(string message, bool unsupported, string? reportedType = null) : Exception(message) {
    public bool Unsupported { get; } = unsupported;
    public string? ReportedType { get; } = reportedType;
}

public abstract class Engine {
    public abstract string Name { get; }
    public abstract string Package { get; }
    public virtual OutputKind Output => OutputKind.Svg;
    public abstract RenderOutput Render(string source);
    /// <summary>The SVG that correctness.mjs reads: the same drawing, with the engine's own marks on its shapes and links where those are an option.</summary>
    public virtual string? RenderMarked(string source) => Render(source).Svg;
    /// <summary>Whether <see cref="RenderPng"/> is implemented.</summary>
    public virtual bool HasPng => false;
    /// <summary>Source to PNG file bytes, at the engine's defaults.</summary>
    public virtual PngOutput RenderPng(string source) => throw new EngineException(Name + " has no PNG output", true);

    public static IReadOnlyList<Engine> All { get; } = Create();

    private static List<Engine> Create() {
        var list = new List<Engine>();
#if ENGINE_DIAGRAMMA
        list.Add(new DiagrammaEngine());
#endif
#if ENGINE_MERMAIDER
        list.Add(new MermaiderEngine());
#endif
#if ENGINE_CHARTFORGEX
        list.Add(new ChartForgeXEngine());
#endif
#if ENGINE_MEZIANTOU
        list.Add(new MeziantouEngine());
#endif
#if ENGINE_CANVASNET
        list.Add(new CanvasNetEngine());
#endif
#if ENGINE_CANVASNETVIEWER
        list.Add(new CanvasNetViewerEngine());
#endif
        return list;
    }

    public static Engine Get(string name) => All.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"engine '{name}' is not in this build ({string.Join(", ", All.Select(e => e.Name))})");

    internal static bool LooksUnsupported(string message) =>
        message.Contains("unsupported", StringComparison.OrdinalIgnoreCase) || message.Contains("not supported", StringComparison.OrdinalIgnoreCase)
        || message.Contains("unknown diagram", StringComparison.OrdinalIgnoreCase) || message.Contains("unrecognized diagram", StringComparison.OrdinalIgnoreCase)
        || message.Contains("unrecognised diagram", StringComparison.OrdinalIgnoreCase) || message.Contains("no diagram type", StringComparison.OrdinalIgnoreCase)
        || message.Contains("not implemented", StringComparison.OrdinalIgnoreCase) || message.Contains("invalid mermaid header", StringComparison.OrdinalIgnoreCase) || message.Contains("unknown mermaid diagram", StringComparison.OrdinalIgnoreCase)
        || message.Contains("mermaid-unknown", StringComparison.OrdinalIgnoreCase) || message.Contains("No diagram type was found", StringComparison.OrdinalIgnoreCase) || message.Contains("unknown diagram type", StringComparison.OrdinalIgnoreCase);
}

#if ENGINE_DIAGRAMMA
public sealed class DiagrammaEngine : Engine {
    // A reused parser context, as an integrator rendering many diagrams would hold one; it reparses every call.
    private readonly Diagramma.Mermaid.MermaidParserContext _context = new();
    private readonly Diagramma.Imaging.ImageRenderer _renderer = new();
    private static readonly Diagramma.Layout.PixelLayoutOptions Options = new() {
        Theme = Diagramma.Layout.DiagramTheme.Mermaid13, AvailableWidth = 800, Now = new DateTime(2026, 1, 7), IncludeSource = false, // as no other engine writes it
    };
    public override string Name => "diagramma";
    public override string Package => "Diagramma (project reference)";
    public override RenderOutput Render(string source) {
        using var document = _context.Parse(source);
        if (document.HasErrors) throw Fail(document);
        var scene = Diagramma.Mermaid.MermaidDiagram.Arrange(document, Options);
        if (scene is null || document.HasErrors) throw Fail(document);
        return new RenderOutput(_renderer.RenderSvg(scene), 0, null, []);
    }
    public override string? RenderMarked(string source) => _renderer.RenderSvg(Arrange(source, Options with { DataAst = true }));
    public override bool HasPng => true;
    public override PngOutput RenderPng(string source) => EncodePng(Arrange(source));
    /// <summary>Source to the arranged scene: parse and layout, shared by the SVG and the PNG.</summary>
    public Diagramma.Rendering.PixelScene Arrange(string source, Diagramma.Layout.PixelLayoutOptions? options = null) {
        using var document = _context.Parse(source);
        if (document.HasErrors) throw Fail(document);
        var scene = Diagramma.Mermaid.MermaidDiagram.Arrange(document, options ?? Options);
        if (scene is null || document.HasErrors) throw Fail(document);
        return scene;
    }
    /// <summary>Scene to PNG: rasterise at scale 1 with baked labels, then encode with the default compression.</summary>
    public PngOutput EncodePng(Diagramma.Rendering.PixelScene scene) {
        var options = new Diagramma.Imaging.ImageOptions();
        byte[] png = _renderer.RenderPng(scene, options);
        (int width, int height) = scene.GetSize(options.Raster);
        return new PngOutput(png, width, height);
    }
    /// <summary>Scene to RGBA pixels only, so the encoder's share of <see cref="EncodePng"/> can be read off.</summary>
    public long Rasterize(Diagramma.Rendering.PixelScene scene) {
        scene.Rasterize(_raster);
        return (long)_raster.Width * _raster.Height;
    }
    private readonly Diagramma.Rendering.RgbaRaster _raster = new();
    private static EngineException Fail(Diagramma.Mermaid.Syntax.MermaidDocument document) {
        var text = string.Join("; ", document.Diagnostics.ToArray().Where(d => d.Severity == Diagramma.Mermaid.Syntax.DiagnosticSeverity.Error).Select(d => d.ToString()));
        if (text.Length == 0) text = "arrange returned no scene";
        return new EngineException(text, text.Contains("MD001", StringComparison.Ordinal) || LooksUnsupported(text));
    }
}
#endif

#if ENGINE_MERMAIDER
public sealed class MermaiderEngine : Engine {
    public override string Name => "mermaider";
    public override string Package => "Mermaider";
    public override RenderOutput Render(string source) {
        try { return new RenderOutput(global::Mermaider.MermaidRenderer.RenderSvg(source), 0, null, []); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message)); }
    }
}
#endif

#if ENGINE_CHARTFORGEX
public sealed class ChartForgeXEngine : Engine {
    private readonly ChartForgeX.Mermaid.MermaidParser _parser = new();
    public override string Name => "chartforgex";
    public override string Package => "ChartForgeX.Mermaid";
    public override RenderOutput Render(string source) {
        var parsed = _parser.Parse(source);
        if (parsed.HasErrors || parsed.Document is null) {
            var text = string.Join("; ", parsed.Diagnostics.Select(d => d.Code + ": " + d.Message));
            throw new EngineException(text, LooksUnsupported(text));
        }
        var warnings = parsed.Diagnostics.Select(d => d.Code + ": " + d.Message).ToArray();
        return new RenderOutput(ChartForgeX.Mermaid.MermaidRenderer.ToSvg(parsed.Document), 0, parsed.Document.GetType().Name, warnings);
    }
    public override bool HasPng => true;
    public override PngOutput RenderPng(string source) {
        var parsed = _parser.Parse(source);
        if (parsed.HasErrors || parsed.Document is null) {
            var text = string.Join("; ", parsed.Diagnostics.Select(d => d.Code + ": " + d.Message));
            throw new EngineException(text, LooksUnsupported(text));
        }
        try { return PngOutput.Of(ChartForgeX.Mermaid.MermaidRenderer.ToPng(parsed.Document)); }
        catch (Exception ex) when (ex is not OutOfMemoryException and not EngineException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message)); }
    }
}
#endif

#if ENGINE_MEZIANTOU
public sealed class MeziantouEngine : Engine {
    private static readonly Meziantou.Framework.VectorGraphics.SvgRenderOptions SvgOptions = new();
    public override string Name => "meziantou";
    public override string Package => "Meziantou.Framework.Mermaid";
    public override RenderOutput Render(string source) {
        if (!Meziantou.Framework.Mermaid.MermaidDocument.TryParse(source, Meziantou.Framework.Mermaid.MermaidParseOptions.Default, out var document, out var error) || document is null) {
            var text = error.ToString() ?? "parse failed";
            throw new EngineException(text, LooksUnsupported(text));
        }
        string svg = document.Content switch {
            Meziantou.Framework.Diagrams.Diagram d => d.ToSvg(SvgOptions),
            Meziantou.Framework.Mermaid.MermaidChart c => c.ToSvg(SvgOptions),
            Meziantou.Framework.Charts.Plot p => p.ToSvg(SvgOptions),
            var other => throw new EngineException("no SVG path for " + other?.GetType().Name, true, document.DiagramType),
        };
        return new RenderOutput(svg, 0, document.DiagramType, document.Warnings.Select(w => w.ToString() ?? "").ToArray());
    }
}
#endif

#if ENGINE_CANVASNET
public sealed class CanvasNetEngine : Engine {
    public override string Name => "canvasnet";
    public override string Package => "DemaConsulting.CanvasNet.Mermaid";
    public override OutputKind Output => OutputKind.Raster;
    public override RenderOutput Render(string source) {
        DemaConsulting.CanvasNet.Mermaid.MermaidDocument document;
        try { document = DemaConsulting.CanvasNet.Mermaid.MermaidDocument.Parse(source, new DemaConsulting.CanvasNet.Mermaid.MermaidOpenOptions()); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message)); }
        if (!document.IsSupported) throw new EngineException("IsSupported is false for " + document.DiagramType, true, document.DiagramType);
        try {
            var surface = document.Render(new DemaConsulting.CanvasNet.Mermaid.MermaidRenderOptions(), CancellationToken.None);
            long pixels = (long)surface.Width * surface.Height;
            (surface as IDisposable)?.Dispose();
            return new RenderOutput(null, pixels, document.DiagramType, []);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not EngineException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message), document.DiagramType); }
    }
    public override bool HasPng => true;
    public override PngOutput RenderPng(string source) {
        try {
            var document = DemaConsulting.CanvasNet.Mermaid.MermaidDocument.Parse(source, new DemaConsulting.CanvasNet.Mermaid.MermaidOpenOptions());
            if (!document.IsSupported) throw new EngineException("IsSupported is false for " + document.DiagramType, true, document.DiagramType);
            var surface = document.Render(new DemaConsulting.CanvasNet.Mermaid.MermaidRenderOptions(), CancellationToken.None);
            using var stream = new MemoryStream();
            DemaConsulting.CanvasNet.Codecs.PngCodec.Save(surface, stream, DemaConsulting.CanvasNet.Codecs.PngColorType.Rgba);
            (surface as IDisposable)?.Dispose();
            return PngOutput.Of(stream.ToArray());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not EngineException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message)); }
    }
}
#endif

#if ENGINE_CANVASNETVIEWER
/// <summary>CanvasNet's public way to an SVG: the Viewer package over the same Mermaid package. The Mermaid package's own SVG method is internal.</summary>
public sealed class CanvasNetViewerEngine : Engine {
    public override string Name => "canvasnet-svg";
    public override string Package => "DemaConsulting.CanvasNet.Viewer";
    public override RenderOutput Render(string source) {
        try {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(source));
            using var picture = DemaConsulting.CanvasNet.Viewer.CanvasNetViewer.RenderPicture(stream, DemaConsulting.FileScope.ContentLocation.Parse("diagram.mmd"), new DemaConsulting.CanvasNet.Viewer.ViewerRenderOptions());
            // A type it does not draw comes back as an empty picture with this diagnostic.
            foreach (var diagnostic in picture.Diagnostics)
                if (diagnostic.Code == "mermaid-diagram-unsupported") throw new EngineException(diagnostic.Message, true);
            return new RenderOutput(picture.Svg ?? throw new EngineException("no SVG", false), 0, null, picture.Diagnostics.Select(d => d.Code + ": " + d.Message).ToArray());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not EngineException) { throw new EngineException(ex.GetType().Name + ": " + ex.Message, LooksUnsupported(ex.Message)); }
    }
}
#endif
