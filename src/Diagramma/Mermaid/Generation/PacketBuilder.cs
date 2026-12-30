namespace Diagramma.Mermaid;

/// <summary>Builds a packet diagram: the fields of a message, each as wide as its bits. Start with <see cref="MermaidDiagram.Packet"/>.</summary>
/// <remarks>The fields follow each other in the order of the calls, 32 bits in a row. Their numbers are counted, so only a width is given.</remarks>
/// <example><code>
/// var header = MermaidDiagram.Packet()
///     .Field("Version", 4)
///     .Field("Kind", 4)
///     .Field("Length", 24);
/// Console.WriteLine(header.ToMermaid());
/// </code></example>
public sealed class PacketBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    internal PacketBuilder() : base("packet\n", s_syntax) { }

    /// <summary>Adds a field behind the last one.</summary>
    /// <param name="label">What it holds.</param>
    /// <param name="bits">Its width in bits.</param>
    public PacketBuilder Field(string label, int bits) {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bits);
        SourceText output = Source.Elements;
        output.Write('+');
        output.Write(bits);
        output.Write(": ");
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Packet);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a field for each item.</summary>
    /// <param name="items">The items, in the order of the message.</param>
    /// <param name="label">What an item's field holds.</param>
    /// <param name="bits">Its width in bits.</param>
    public PacketBuilder Fields<T>(IEnumerable<T> items, Func<T, string> label, Func<T, int> bits) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(bits);
        foreach (T item in items)
            Field(label(item), bits(item));
        return this;
    }
}
