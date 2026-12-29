using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>
/// Flowchart parsing and layout by stage, then drawing a retained pixel scene into reused outputs.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class PixelLayoutBenchmarks {
    private readonly MermaidParserContext _context = new();
    private readonly ImageRenderer _renderer = new();
    private readonly ArrayBufferWriter<byte> _bytes = new(1 << 22);
    private MermaidDocument _document = null!;
    private PixelScene _scene = null!;
    private string _source = string.Empty;

    [Params("flowchart", "flowchart-50", "flowchart-200")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _source = Samples.Blocks[Family];
        _document = _context.Parse(_source);
        _scene = MermaidDiagram.Arrange(_document) ?? throw new InvalidOperationException(Family);
    }

    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();

    [Benchmark(Baseline = true)]
    public TextScene? CellLayout() => MermaidDiagram.ArrangeText(_document);

    /// <summary>Source to syntax tree only, using the parser context reused by the host.</summary>
    [Benchmark]
    public int ParseAst() => _context.Parse(_source).NodeCount;

    [Benchmark]
    public PixelScene? PixelLayout() => MermaidDiagram.Arrange(_document);

    /// <summary>One-shot source to arranged scene, including parsing and pixel layout.</summary>
    [Benchmark]
    public PixelScene? ParseAndArrange() => MermaidDiagram.Arrange(_source);

    [Benchmark]
    public int SvgRetainedScene() {
        _bytes.ResetWrittenCount();
        _renderer.WriteSvg(_scene, _bytes);
        return _bytes.WrittenCount;
    }

    [Benchmark]
    public int PngStored() => Png(new ImageOptions { Compression = PngCompression.Stored });

    [Benchmark]
    public int PngFastest() => Png(new ImageOptions { Compression = PngCompression.Fastest });

    private int Png(in ImageOptions options) {
        _bytes.ResetWrittenCount();
        _renderer.WritePng(_scene, _bytes, options);
        return _bytes.WrittenCount;
    }
}
