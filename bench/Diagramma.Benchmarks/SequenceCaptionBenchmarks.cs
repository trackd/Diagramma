using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Benchmarks;

/// <summary>Measures arranging previously parsed modern frames and branches with multiline captions.</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class SequenceCaptionBenchmarks {
    private MermaidParserContext _context = null!;
    private MermaidDocument _document = null!;
    private PixelLayoutOptions _options = null!;

    [Params(1, 3, 20)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup() {
        string caption = string.Join("<br/>", Enumerable.Repeat("Review request", Lines));
        string source = "sequenceDiagram\nparticipant A\nparticipant B\nloop " + caption
            + "\nalt " + caption + "\nA->>B: Read\nelse " + caption + "\nB-->>A: Result\nend\nend";
        _context = new MermaidParserContext();
        _document = _context.Parse(source);
        _options = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 600 };
        if (_document.HasErrors)
            throw new InvalidOperationException("The caption benchmark source must parse.");
    }

    [Benchmark]
    public object? Arrange() => MermaidDiagram.Arrange(_document, _options);

    [GlobalCleanup]
    public void Cleanup() => _context.Dispose();
}
