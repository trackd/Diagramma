using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Allocation;

/// <summary>
/// A parse, a layout or a drawing may not hold two pooled arrays of one type and size: the pool keeps one for each thread, and
/// the rest are shared, so under load the second is allocated anew. It made the 0-byte tests fail now and then, and it costs a
/// busy host.
/// </summary>
[Collection(SerialAllocations.Name)]
public sealed class PooledRentTests {
    [Theory]
    [InlineData("block\n  a<[\"Route\"]>(x, down)\n  b --> a")]
    [InlineData("C4Context\nPerson(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Uses\")")]
    [InlineData("xychart\nx-axis [a, b]\nline [1, 2]")]
    [InlineData("erDiagram\nA ||--o{ B : owns")]
    [InlineData("erDiagram\n%%{wrap}%%\nA ||--o{ B : owns")]
    [InlineData("gantt\nsection S\nTask : a, 2026-01-01, 3d")]
    [InlineData("gitGraph\ncommit id: \"a\"\nbranch x\ncommit id: \"b\"\ncheckout main\nmerge x id: \"c\"")]
    [InlineData("ishikawa-beta\nEffect\n  Cause\n    Detail")]
    [InlineData("journey\nsection S\nTask: 5: Me")]
    [InlineData("kanban\n  todo[To do]\n    one[One]")]
    [InlineData("mindmap\n  root((Root))\n    One\n    Two")]
    [InlineData("quadrantChart\nx-axis Low --> High\nA: [0.2, 0.3]")]
    [InlineData("railroad-beta\na = terminal(\"x\") ;")]
    [InlineData("requirementDiagram\nrequirement r {\nid: 1\ntext: t\n}")]
    [InlineData("sankey-beta\nA,B,6\nB,C,3\nA,C,1")]
    [InlineData("sequenceDiagram\nA->>B: hello\nB-->>A: back")]
    [InlineData("stateDiagram-v2\n[*] --> A\nA --> B")]
    [InlineData("timeline\nsection S\n2020 : Launch : More")]
    [InlineData("treeView-beta\nroot\n%% note\n├── one\n│   └── two\n└── three")]
    [InlineData("usecase-beta\nsystemBoundary Auth\nactor User\nLogin\nend\nUser --> Login")]
    [InlineData("venn-beta\nset A\nset B\nunion A,B")]
    [InlineData("flowchart TD\nsubgraph S\nA[One] --> B[Two]\nend\nB --> C")]
    [InlineData("pie\n\"A\" : 1")]
    [InlineData("flowchart LR\n  a --> b\n  mermaid b[\"B\"] {\n    sequenceDiagram\n      A->>B: hi\n  }\n")]
    [InlineData("flowchart LR\n  mermaid b {\n    flowchart LR\n      mermaid c {\n        stateDiagram-v2\n          x --> y\n      }\n  }\n")]
    [InlineData("stateDiagram-v2\n  [*] --> b\n  mermaid b {\n    flowchart LR\n      a --> c\n  }\n")]
    public void ReusedContext_AllocatesNothingWhenOtherThreadsHoldThePool(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.Equal(0, Allocations.MeasureWithEmptyPool(() => context.ParseReused(source)));
    }

    /// <summary>Layout allocates its scene, so here the empty pool may only add nothing.</summary>
    [Theory]
    [InlineData("agentflow-beta\nflow f\n a --> f\nend")]
    [InlineData("architecture-beta\nservice a\nservice b\na:R -- L:b\na:T -- B:b")]
    [InlineData("block\n  block:g\n    x\n  end\n  a --> g")]
    [InlineData("swimlane LR\nsubgraph Buyer\nchoose[Choose]\npay[Pay]\nend\nsubgraph Store\nreserve[Reserve]\nship[Ship]\nend\nchoose --> reserve\nreserve -->|Ready| pay\npay --> ship")]
    [InlineData("zenuml\n    new A1\n    new A2(with, parameters)\n")]
    [InlineData("usecase-beta\nactor User\njson Payload@{ \"active\": true }\nLogin(\"Sign in\")")]
    [InlineData("requirementDiagram\nrequirement \"a:b,c-d<e>f=g{h}\" {\n}")]
    public void Arrange_AllocatesTheSameWhenOtherThreadsHoldThePool(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        AssertSame(() => OrNull.Arrange(document));
    }

    [Theory]
    [InlineData("gitGraph\ncommit id: \"a\"\nbranch x\ncommit id: \"b\"\ncheckout main\nmerge x id: \"c\"")]
    [InlineData("flowchart TD\nsubgraph S\nA[One] --> B[Two]\nend\nB --> C")]
    [InlineData("block\n  a[\"One\"] b[\"Two\"]\n  a --> b")]
    public void Render_AllocatesTheSameWhenOtherThreadsHoldThePool(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        AssertSame(() => OrNull.ArrangeText(document));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(500)] // rows of the size that the zlib stream rents
    [InlineData(2000)]
    public void EncodePng_AllocatesTheSameWhenOtherThreadsHoldThePool(int width) {
        byte[] pixels = new byte[width * 4 * 4];
        var output = new ArrayBufferWriter<byte>(65536);
        AssertSame(() => {
            output.ResetWrittenCount();
            PngEncoder.EncodeRgba(output, pixels, width, 4);
        });
    }

    private static void AssertSame(Action operation) =>
        Assert.Equal(Allocations.Measure(operation, iterations: 1), Allocations.MeasureWithEmptyPool(operation));

    [Fact]
    public void MeasureWithEmptyPool_SeesASecondRentOfOneSize() {
        Assert.Equal(0, Allocations.MeasureWithEmptyPool(static () => Rent(128, 256)));
        Assert.Equal((128 * sizeof(int)) + 24, Allocations.MeasureWithEmptyPool(static () => Rent(128, 128)));
    }

    private static void Rent(int first, int second) {
        int[] one = ArrayPool<int>.Shared.Rent(first), two = ArrayPool<int>.Shared.Rent(second);
        ArrayPool<int>.Shared.Return(one);
        ArrayPool<int>.Shared.Return(two);
    }
}
