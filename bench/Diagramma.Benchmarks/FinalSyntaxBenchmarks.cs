using Diagramma.Mermaid;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>Source → the last seven syntax trees only, on a reused context (no lowering or layout).</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class FinalSyntaxBenchmarks {
    private readonly MermaidParserContext _context = new();
    private string _source = string.Empty;

    [Params("requirementDiagram", "mindmap", "kanban", "architecture-beta", "C4Context", "gitGraph", "block-beta")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _source = Samples.Blocks[Family];
        if (_context.Parse(_source).HasErrors)
            throw new InvalidOperationException($"{Family} has syntax errors");
    }

    [Benchmark]
    public int ParseAst() => _context.Parse(_source).NodeCount;
}
