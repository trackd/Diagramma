using Diagramma.Layout;
using System.Buffers;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Diagramma.Sixel;
using Diagramma.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class MermaidBenchmarks {
    private string _source = string.Empty;
    private TextScene _scene = null!;
    private Raster _raster = null!;
    private readonly Raster _target = new();
    private readonly ArrayBufferWriter<char> _writer = new(1 << 16);

    [ParamsSource(nameof(Families))]
    public string Family { get; set; } = string.Empty;

    public static IEnumerable<string> Families() => Samples.Names;

    [GlobalSetup]
    public void Setup() {
        _source = Samples.Blocks[Family];
        _scene = MermaidDiagram.ArrangeText(_source) ?? throw new InvalidOperationException($"{Family} did not parse");
        _raster = _scene.Rasterize(4, 8);
        SixelRenderer.WriteSixel(_writer, _raster);
    }

    [Benchmark]
    public TextScene Parse() => MermaidDiagram.ArrangeText(_source);

    [Benchmark]
    public object Rasterize() => _scene.Rasterize(4, 8);

    /// <summary>Console redraw path: rasterize into a reused target.</summary>
    [Benchmark]
    public object RasterizeInto() {
        _scene.Rasterize(4, 8, _target);
        return _target;
    }

    [Benchmark]
    public int Sixel() {
        _writer.ResetWrittenCount();
        SixelRenderer.WriteSixel(_writer, _raster);
        return _writer.WrittenCount;
    }
}
