namespace Diagramma.Mermaid;

/// <summary>What a C4 diagram is about.</summary>
public enum C4DiagramKind : byte {
    /// <summary>The people and systems around one system.</summary>
    Context,
    /// <summary>The applications and stores of a system.</summary>
    Container,
    /// <summary>The parts of a container.</summary>
    Component,
    /// <summary>How parts work together step by step: its relations are numbered.</summary>
    Dynamic,
    /// <summary>What runs on which machine.</summary>
    Deployment,
}
