namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// What a parser keeps in the document across resets. <see cref="SideTable{T}"/> is type-specific row data (an edge's endpoints, a gantt task's dates…). A document creates a table for <c>T</c> the first time
/// a parser asks for it and keeps it across resets, so new diagram types add side tables without touching the document.
/// A builder with several buffers of its own derives from this class: see <see cref="MermaidDocument.Scratch{T}"/>.
/// </summary>
internal abstract class SideTable {
    internal abstract void Clear();
    internal abstract void Release();
}

internal sealed class SideTable<T> : SideTable where T : struct {
    internal PooledBuffer<T> Items;

    private bool _filled;

    /// <summary>
    /// Whether a table that caches what a draw read of the configuration is whole: set last, under the document's lock, so that other
    /// threads read the rows without one.
    /// </summary>
    internal bool Filled {
        get => Volatile.Read(ref _filled);
        set => Volatile.Write(ref _filled, value);
    }

    internal override void Clear() {
        _filled = false;
        Items.Clear();
    }

    internal override void Release() {
        _filled = false;
        Items.Release();
    }
}

/// <summary>Process-wide slot number for each side-table row type.</summary>
internal static class SideTableSlot {
    private static int s_next = -1;
    internal static int Next() => Interlocked.Increment(ref s_next);
}

internal static class SideTableSlot<T> {
    internal static readonly int Index = SideTableSlot.Next();
}
