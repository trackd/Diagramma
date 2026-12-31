namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Input that once took time quadratic in its length. The sizes make a linear parser need well under a tenth of the deadline, and a
/// quadratic one several times as long.
/// </summary>
public sealed class SequenceHostileInputTests {
    private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(8);

    /// <summary>A line whose statements end before the line does must not be scanned to its end for each of them.</summary>
    [Theory]
    [InlineData(")", 700_000)]
    [InlineData("/", 700_000)]
    [InlineData("accDescr{x}", 200_000)]
    public Task StatementsOnOneLine(string statement, int count) => Parses("sequenceDiagram\n" + Repeat(count, _ => statement));

    [Fact]
    public Task EndsOnOneLine() => Parses("sequenceDiagram\n" + Repeat(350_000, _ => "loop\n") + Repeat(350_000, _ => "end "));

    /// <summary>Activations of a participant that no statement adds must not be counted from the start each time.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ActivationsOfAnUnknownParticipant(bool distinct) =>
        Parses("sequenceDiagram\n" + Repeat(40_000, i => distinct ? $"activate X{i}\ndeactivate X{i}\n" : "activate X\ndeactivate X\n"));

    /// <summary>One id with a directive inside must not make every other lookup compare all ids.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task IdsWithDirectives(bool everyId) =>
        Parses("sequenceDiagram\nA%%{a}%%B->>C: x\n" + Repeat(40_000, i => everyId ? $"P%%{{a}}%%{i}->>C: x\n" : $"P{i}->>C: x\n"));

    private static string Repeat(int count, Func<int, string> part) => string.Concat(Enumerable.Range(0, count).Select(part));

    /// <summary>The parser runs on a thread of its own, so one that is too slow fails the test and does not hold up the run.</summary>
    private static async Task Parses(string source) {
        Task parse = Task.Factory.StartNew(() => {
            using MermaidDocument document = SceneParser.Parse(source);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        await parse.WaitAsync(s_deadline);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceRecoveryAllocationTests {
    [Theory]
    [InlineData("activate Q\nactivate Q\ndeactivate Q\ndeactivate Q\ndeactivate Q\nA->>B: x")]
    [InlineData("alt a\nbox B\nparticipant X\nelse\nA->>B: x\nend")]
    [InlineData("participant A@{\ntype: actor\nfoo\n}\nparticipant B@{ type: [ }\nA->>B: x %% c")]
    [InlineData("autonumber 1 \n2\nA->>B: x\ndeactivate A\n) / ) end")]
    public void WarmedRecovery_DoesNotAllocate(string body) {
        string source = "sequenceDiagram\n" + body;
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source), warmup: 256));
    }
}
