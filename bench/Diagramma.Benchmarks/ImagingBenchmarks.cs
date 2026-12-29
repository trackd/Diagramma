using Diagramma.Layout;
using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Diagramma.Sixel;
using Diagramma.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>
/// Cell versus high-resolution rasterizing, and each encoder on an already rasterized image, at 10×20 pixel cells.
/// Every target and writer is reused, so the allocation column is the steady state.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class ImagingBenchmarks {
    private const int CellWidth = 10;
    private const int CellHeight = 20;
    private static readonly RasterOptions HighResolution = new() { CellWidth = CellWidth, CellHeight = CellHeight };
    private static readonly RasterOptions Overlay = HighResolution with { Labels = RasterLabels.Overlay, Background = 0x1e1e1e };
    private TextScene _scene = null!;
    private readonly Raster _cells = new();
    private readonly RgbaRaster _rgba = new();
    private readonly RgbaRaster _drawn = new();
    private readonly ColorQuantizer _quantizer = new();
    private readonly ArrayBufferWriter<char> _text = new(1 << 20);
    private readonly ArrayBufferWriter<byte> _bytes = new(1 << 20);

    [Params("flowchart", "pie", "xychart", "flowchart-200")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _scene = MermaidDiagram.ArrangeText(Samples.Blocks[Family]) ?? throw new InvalidOperationException($"{Family} did not parse");
        _scene.Rasterize(CellWidth, CellHeight, _cells);
        _scene.Rasterize(_drawn, HighResolution);
    }

    [Benchmark(Baseline = true)]
    public int RasterizeCells() {
        _scene.Rasterize(CellWidth, CellHeight, _cells);
        return _cells.Width;
    }

    [Benchmark]
    public int RasterizeHighResolution() {
        _scene.Rasterize(_rgba, HighResolution);
        return _rgba.Width;
    }

    /// <summary>The same geometry walk into an SVG document (labels reserved, transparent background), reused buffer.</summary>
    [Benchmark]
    public int Svg() {
        _bytes.ResetWrittenCount();
        SvgEncoder.Encode(_bytes, _scene, HighResolution);
        return _bytes.WrittenCount;
    }

    /// <summary>SVG with labels as text over an opaque background and no clears.</summary>
    [Benchmark]
    public int SvgOverlay() {
        _bytes.ResetWrittenCount();
        SvgEncoder.Encode(_bytes, _scene, Overlay);
        return _bytes.WrittenCount;
    }

    /// <summary>The existing cell path: indexed raster to sixel.</summary>
    [Benchmark]
    public int SixelCells() {
        _text.ResetWrittenCount();
        SixelRenderer.WriteSixel(_text, _cells);
        return _text.WrittenCount;
    }

    /// <summary>Quantize the RGBA image, then sixel.</summary>
    [Benchmark]
    public int SixelHighResolution() {
        _text.ResetWrittenCount();
        SixelRenderer.WriteSixel(_text, _drawn, _quantizer, 0x1e1e1e);
        return _text.WrittenCount;
    }

    [Benchmark]
    public int Kitty() {
        _text.ResetWrittenCount();
        KittyEncoder.Write(_text, _drawn);
        return _text.WrittenCount;
    }

    [Benchmark]
    public int KittyCompressed() {
        _text.ResetWrittenCount();
        KittyEncoder.Write(_text, _drawn, new KittyOptions { Compress = true });
        return _text.WrittenCount;
    }

    [Benchmark]
    public int PngStored() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn, new PngOptions { Compression = PngCompression.Stored });
        return _bytes.WrittenCount;
    }

    [Benchmark]
    public int PngFastest() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn, new PngOptions { Compression = PngCompression.Fastest });
        return _bytes.WrittenCount;
    }

    [Benchmark]
    public int PngOptimal() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn);
        return _bytes.WrittenCount;
    }

    [Benchmark]
    public int PngFastestUnfiltered() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn, new PngOptions { Compression = PngCompression.Fastest, Filter = PngFilter.Unfiltered });
        return _bytes.WrittenCount;
    }

    [Benchmark]
    public int PngOptimalUnfiltered() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn, new PngOptions { Filter = PngFilter.Unfiltered });
        return _bytes.WrittenCount;
    }

    /// <summary>Encoded PNG sizes per family, compression and filter, for <c>--sizes</c>.</summary>
    public static void PrintSizes() {
        var raster = new RgbaRaster();
        var bytes = new ArrayBufferWriter<byte>();
        foreach (string family in (string[])["flowchart", "pie", "xychart", "flowchart-200"]) {
            TextScene scene = MermaidDiagram.ArrangeText(Samples.Blocks[family])!;
            scene.Rasterize(raster, HighResolution);
            Console.Write($"{family} {raster.Width}x{raster.Height}:");
            foreach (PngCompression compression in Enum.GetValues<PngCompression>()) {
                foreach (PngFilter filter in Enum.GetValues<PngFilter>()) {
                    bytes.ResetWrittenCount();
                    PngEncoder.Encode(bytes, raster, new PngOptions { Compression = compression, Filter = filter });
                    Console.Write($" {compression}/{filter}={bytes.WrittenCount}");
                }
            }
            bytes.ResetWrittenCount();
            SvgEncoder.Encode(bytes, scene, HighResolution);
            Console.Write($" Svg={bytes.WrittenCount}");
            bytes.ResetWrittenCount();
            SvgEncoder.Encode(bytes, scene, Overlay);
            Console.Write($" SvgOverlay={bytes.WrittenCount}");
            Console.WriteLine();
        }
    }

    /// <summary>Cell raster as color type 3.</summary>
    [Benchmark]
    public int PngIndexedCells() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _cells);
        return _bytes.WrittenCount;
    }

    /// <summary>PNG (optimal) wrapped in OSC 1337.</summary>
    [Benchmark]
    public int ITerm2() {
        _bytes.ResetWrittenCount();
        PngEncoder.Encode(_bytes, _drawn);
        _text.ResetWrittenCount();
        ITerm2Encoder.Write(_text, _bytes.WrittenSpan);
        return _text.WrittenCount;
    }
}
