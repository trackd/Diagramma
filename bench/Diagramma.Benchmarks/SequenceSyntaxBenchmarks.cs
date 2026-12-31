using Diagramma.Mermaid;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>Source → sequence syntax tree only, on a reused context (no layout).</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class SequenceSyntaxBenchmarks {
    private readonly MermaidParserContext _context = new();
    private string _source = string.Empty;

    [Params("sequenceDiagram", "sequence-40", "sequence-400")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _source = Family == "sequence-400" ? Samples.Sequence(400) : Samples.Blocks[Family];
        if (_context.ParseReused(_source).HasErrors)
            throw new InvalidOperationException($"{Family} has syntax errors");
    }

    [Benchmark]
    public int ParseAst() => _context.ParseReused(_source).NodeCount;
}
