namespace Diagramma.Mermaid;

/// <summary>What a participant is: from its keyword (<c>participant</c> or <c>actor</c>), or the <c>type</c> in its settings.</summary>
public enum SequenceParticipantKind : byte {

    /// <summary>Participant.</summary>
    Participant,

    /// <summary>Actor.</summary>
    Actor,

    /// <summary>Boundary.</summary>
    Boundary,

    /// <summary>Control.</summary>
    Control,

    /// <summary>Entity.</summary>
    Entity,

    /// <summary>Database.</summary>
    Database,

    /// <summary>Collections.</summary>
    Collections,

    /// <summary>Queue.</summary>
    Queue,

}
