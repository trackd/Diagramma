namespace Diagramma.Tests.Allocation;

/// <summary>
/// That <see cref="Allocations.Measure"/> still reports what an operation allocates itself. Alone: a full collection from
/// another class adds batches and calls.
/// </summary>
[Collection(SerialAllocations.Name)]
public sealed class AllocationsTests {
    private static object? s_kept;

    [Fact]
    public void AllocationInEveryCall_IsReported() =>
        Assert.True(Allocations.Measure(static () => s_kept = new byte[1]) >= 32 * 24);

    [Fact]
    public void AllocationOnceABatch_IsReported() {
        int calls = 0;
        Assert.True(Allocations.Measure(() => {
            if (++calls % 32 == 0)
                s_kept = new byte[1];
        }) >= 24);
    }

    [Fact]
    public void AllocationInOneBatch_IsNotTheOperations() {
        int calls = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            if (++calls == 33)
                s_kept = new byte[1];
        }));
        Assert.Equal(64 + 32, calls);
    }

    [Fact]
    public void NoAllocation_TakesOneBatch() {
        int calls = 0;
        Assert.Equal(0, Allocations.Measure(() => calls++));
        Assert.Equal(32 + 32, calls);
    }
}
