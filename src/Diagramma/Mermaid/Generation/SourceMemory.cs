namespace Diagramma.Mermaid.Generation;

/// <summary>
/// The memory a diagram is built in. Each thread keeps one for the next builder, so that building, writing and forgetting a diagram
/// leaves little to the garbage collector.
/// </summary>
internal sealed class SourceMemory {
    private const int MaxKeptText = 65536, MaxKeptNames = 4096;
    [ThreadStatic] private static SourceMemory? t_spare;

    /// <summary>The header line and the elements.</summary>
    internal SourceText Elements { get; } = new();

    /// <summary>The edges, relations or messages.</summary>
    internal SourceText Steps { get; } = new();

    /// <summary>Styles and raw source.</summary>
    internal SourceText Tail { get; } = new();

    internal NameTable Names { get; } = new();

    /// <summary>Which of the elements stand in which container.</summary>
    internal SourceContainers Containers { get; }

    private SourceMemory() {
        Containers = new(Elements);
    }

    /// <summary>Empty memory that nobody else has.</summary>
    internal static SourceMemory Take() {
        SourceMemory? spare = t_spare;
        t_spare = null; // a builder that is made while this one is in use gets its own
        return spare ?? new SourceMemory();
    }

    /// <summary>Keeps the memory for the next builder of this thread. The caller must be its only user.</summary>
    internal static void GiveBack(SourceMemory memory) {
        if (Math.Max(memory.Elements.Capacity, Math.Max(memory.Steps.Capacity, memory.Tail.Capacity)) > MaxKeptText || Math.Max(memory.Names.Capacity, memory.Containers.Capacity) > MaxKeptNames)
            return;
        memory.Clear();
        t_spare = memory;
    }

    internal void Clear() {
        Elements.Clear();
        Steps.Clear();
        Tail.Clear();
        Names.Clear();
        Containers.Clear();
    }
}
