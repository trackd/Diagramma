namespace Diagramma.Mermaid;

/// <summary>The symbol of a participant in a ZenUML diagram.</summary>
public enum ZenUmlParticipantKind : byte {
    /// <summary>A box with the name.</summary>
    Participant,
    /// <summary>A person.</summary>
    Actor,
    /// <summary>What others talk to, such as a screen.</summary>
    Boundary,
    /// <summary>What decides or steers.</summary>
    Control,
    /// <summary>A thing with data.</summary>
    Entity,
    /// <summary>A database.</summary>
    Database,
    /// <summary>Several of the same kind.</summary>
    Collections,
    /// <summary>A queue.</summary>
    Queue,
    /// <summary>Who makes the calls that name no caller.</summary>
    Starter,
    /// <summary>A service in the cloud.</summary>
    Cloud,
}
