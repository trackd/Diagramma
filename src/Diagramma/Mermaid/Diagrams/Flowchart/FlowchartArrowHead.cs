namespace Diagramma.Mermaid;

/// <summary>What is at an end of a link, here and in block, use case and architecture diagrams: none (<c>---</c>), an arrow (<c>--&gt;</c>), a circle (<c>--o</c>) or a cross (<c>--x</c>).</summary>
public enum FlowchartArrowHead : byte {

    /// <summary>None.</summary>
    None,

    /// <summary>Arrow.</summary>
    Arrow,

    /// <summary>Circle.</summary>
    Circle,

    /// <summary>Cross.</summary>
    Cross,

}
