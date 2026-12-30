namespace Diagramma.Tests.Allocation;

/// <summary>The setting the 0-byte tests depend on: without it they fail on a machine whose memory is nearly full.</summary>
public sealed class PoolTrimmingTests {
    [Fact]
    public void MemoryPressure_StartsLate() {
        GCMemoryInfo info = GC.GetGCMemoryInfo(GCKind.Any);
        if (info.TotalAvailableMemoryBytes == 0) {
            GC.Collect();
            info = GC.GetGCMemoryInfo(GCKind.Any);
        }
        Assert.True(info.HighMemoryLoadThresholdBytes > info.TotalAvailableMemoryBytes * 0.95, $"{info.HighMemoryLoadThresholdBytes} of {info.TotalAvailableMemoryBytes}");
    }
}

/// <summary>What <see cref="Allocations.Measure"/> reports when the pool drops this thread's arrays during a batch.</summary>
[Collection(SerialAllocations.Name)]
public sealed class PoolTrimmingMeasureTests {
    /// <summary>
    /// A full collection on a machine whose memory is nearly full has <see cref="System.Buffers.ArrayPool{T}.Shared"/> drop the
    /// arrays each thread keeps, and the next rent creates one again: 88 bytes for an <c>int[16]</c>. Done here by hand once in
    /// each of the first batches, as a loaded full run did to the swimlane arrangement test; the operation itself allocates
    /// nothing.
    /// </summary>
    [Fact]
    public void Measure_SkipsBatchesThePoolWasTrimmedIn() {
        int calls = 0;
        long allocated = Allocations.Measure(() => {
            if (++calls is 40 or 72 or 104 or 136) {
                GC.Collect(2, GCCollectionMode.Forced, true, true);
                _ = System.Buffers.ArrayPool<int>.Shared.Rent(16);
            }
            int[] rented = System.Buffers.ArrayPool<int>.Shared.Rent(16);
            System.Buffers.ArrayPool<int>.Shared.Return(rented);
        });
        Assert.Equal(0, allocated);
    }
}
