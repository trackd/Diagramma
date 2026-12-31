using Diagramma.Mermaid;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>Source → flowchart syntax tree only, on a reused context (no layout).</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class FlowchartSyntaxBenchmarks {
    private readonly MermaidParserContext _context = new();
    private string _source = string.Empty;

    [Params("flowchart", "flowchart-50", "flowchart-200")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() => _source = Samples.Blocks[Family];

    [Benchmark]
    public int ParseAst() => _context.ParseReused(_source).NodeCount;
}
