using Diagramma.Mermaid.Diagrams.Sequence;

namespace Diagramma.Mermaid;

/// <summary>How a message of a sequence diagram looks. The default is a solid line with a filled arrowhead.</summary>
public readonly record struct SequenceArrow {
    private readonly byte _head; // stored so that the default value is the filled one

    /// <summary>The line.</summary>
    public SequenceLineStyle Line { get; init; }

    /// <summary>The arrowhead.</summary>
    public SequenceArrowHead Head {
        get => (SequenceArrowHead)(_head ^ (byte)SequenceArrowHead.Filled);
        init => _head = (byte)((byte)value ^ (byte)SequenceArrowHead.Filled);
    }

    /// <summary>Whether both ends have the arrowhead, which must then be the filled one.</summary>
    public bool TwoWay { get; init; }

    /// <summary>Whether the arrowhead stands at the sender, which only half arrowheads can.</summary>
    public bool AtSender { get; init; }

    /// <summary>Whether a circle on the sender's lifeline marks where the line starts.</summary>
    public bool CircleAtSender { get; init; }

    /// <summary>Whether a circle on the receiver's lifeline marks where the line ends.</summary>
    public bool CircleAtReceiver { get; init; }
}
