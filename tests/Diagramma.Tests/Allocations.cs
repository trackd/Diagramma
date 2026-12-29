using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Diagramma.Tests;

/// <summary>Allocation measurement that is stable across tiered JIT and on-stack replacement.</summary>
internal static class Allocations {
    internal const int Batches = 4;

    /// <summary>
    /// Runs <paramref name="operation"/> enough times for the JIT to settle, then returns the bytes
    /// the current thread allocated over a further batch of calls. A single warm-up call is not
    /// enough: tier-up and OSR can still allocate on the next call and make a 0-byte test flaky.
    /// The result is the lowest of up to <see cref="Batches"/> batches: what the operation allocates shows in each
    /// of them, and what a test running beside it causes does not. An allocation rarer than once in
    /// <paramref name="iterations"/> calls can be missed.
    /// <para>
    /// A batch that a full collection ran through does not count while there are batches it did not: when memory is nearly
    /// full, <see cref="ArrayPool{T}.Shared"/> drops this thread's arrays at a full collection (from the finalizer thread),
    /// and the next call creates them again. Under load (a full test run beside other work) one in each batch made the
    /// pooled swimlane arrangement 88 bytes more (an <c>int[16]</c>). After a full collection since the last batch began, the trims it
    /// started finish and one call outside the batches rents again what they dropped; without one, the calls are as before.
    /// With a full collection in every batch (memory nearly full for the whole run) it goes on for up to sixteen times
    /// <see cref="Batches"/> before it settles for a batch one ran through.
    /// </para>
    /// </summary>
    public static long Measure(Action operation, int warmup = 32, int iterations = 32) {
        ArgumentNullException.ThrowIfNull(operation);
        int seen = GC.CollectionCount(2);
        for (int i = 0; i < warmup; i++)
            operation();
        long lowest = long.MaxValue, lowestAny = long.MaxValue;
        int clean = 0;
        for (int batch = 0; batch < Batches * 16 && clean < Batches && lowest > 0; batch++) {
            int collections = GC.CollectionCount(2);
            // Until a re-rent runs with no full collection through it: one that lands in the re-rent trims again.
            for (int settle = 0; collections != seen && settle < 8; settle++) {
                seen = collections;
                GC.WaitForPendingFinalizers();
                operation();
                collections = GC.CollectionCount(2);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(operation, iterations);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            lowestAny = Math.Min(lowestAny, allocated);
            // A collection during the batch can still be trimming: the next batch rents again first.
            seen = collections;
            if (GC.CollectionCount(2) != collections)
                continue;
            clean++;
            lowest = Math.Min(lowest, allocated);
        }
        return clean > 0 ? lowest : lowestAny;
    }

    /// <summary>
    /// The bytes one call of <paramref name="operation"/> allocates while the shared part of <see cref="ArrayPool{T}.Shared"/>
    /// is empty, as other threads can leave it. Each thread keeps one array of a type and size for itself, so only code that holds
    /// two of them at once allocates here. Run it alone: it takes the arrays from every thread.
    /// </summary>
    public static long MeasureWithEmptyPool(Action operation) {
        ArgumentNullException.ThrowIfNull(operation);
        for (int i = 0; i < 32; i++)
            operation();
        long lowest = long.MaxValue;
        for (int batch = 0; batch < Batches && lowest > 0; batch++) {
            // Fills this thread's own arrays again: a full collection can have trimmed them.
            operation();
            var held = new List<Action>();
            // On another thread, so that this one keeps its own arrays.
            var taker = new Thread(() => {
                Take<char>(held);
                Take<int>(held);
                Take<bool>(held);
                Take<SourceSpan>(held);
                Take<(int, int)>(held);
                Take<byte>(held);
                Take<float>(held);
                Take<(float, float)>(held);
                Take<Vector2>(held);
                Take<GraphConnection>(held);
            });
            taker.Start();
            taker.Join();
            long before = GC.GetAllocatedBytesForCurrentThread();
            operation();
            lowest = Math.Min(lowest, GC.GetAllocatedBytesForCurrentThread() - before);
            foreach (Action giveBack in held)
                giveBack();
        }
        return lowest;
    }

    /// <summary>
    /// Rents arrays of each size up to 64 KiB until the pool has to create one. Larger ones would be allocated on the large object heap,
    /// whose collections trim the pool, this thread's arrays included.
    /// </summary>
    private static void Take<T>(List<Action> held) {
        for (int size = 16; size * Unsafe.SizeOf<T>() <= 65536; size *= 2) {
            bool created;
            do {
                long before = GC.GetAllocatedBytesForCurrentThread();
                T[] array = ArrayPool<T>.Shared.Rent(size);
                created = GC.GetAllocatedBytesForCurrentThread() > before;
                held.Add(() => ArrayPool<T>.Shared.Return(array));
            } while (!created);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Action operation, int iterations) {
        for (int i = 0; i < iterations; i++)
            operation();
    }
}

/// <summary>
/// Runs its test classes after every parallel class, alone. For allocation tests that are sensitive to what other
/// threads do.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SerialAllocations {
    public const string Name = "Serial allocations";
}

/// <summary>
/// CPU-heavy image rendering tests, run alone after the parallel classes. Run in parallel, they delay tier-up for
/// other classes' single-warm-up allocation tests, which then see JIT allocations and fail intermittently.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SerialImaging {
    public const string Name = "Serial imaging";
}
