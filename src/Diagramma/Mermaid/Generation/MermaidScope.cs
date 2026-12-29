namespace Diagramma.Mermaid;

/// <summary>An open block of a builder: what is added until it is disposed stands in it. Use it with <c>using</c>.</summary>
public readonly struct MermaidScope : IDisposable {
    private readonly MermaidBuilder? _owner;
    private readonly int _depth;
    private readonly byte _kind;

    internal MermaidScope(MermaidBuilder owner, int depth, byte kind = 0) {
        _owner = owner;
        _depth = depth;
        _kind = kind;
    }

    /// <summary>Ends the block.</summary>
    /// <exception cref="InvalidOperationException">A block inside this one is still open, or this one has ended already.</exception>
    public void Dispose() => (_owner ?? throw new InvalidOperationException("This block was never opened.")).CloseScope(_depth, _kind);
}
