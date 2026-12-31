namespace Diagramma.Mermaid;

/// <summary>The delimiters around a <see cref="BlockNode"/>'s label.</summary>
public enum BlockShape : byte {
    /// <summary><c>[label]</c>.</summary>
    Rectangle,
    /// <summary><c>(label)</c>.</summary>
    Rounded,
    /// <summary><c>{label}</c>.</summary>
    Diamond,
    /// <summary><c>{{label}}</c>.</summary>
    Hexagon,
    /// <summary><c>[/label/]</c>.</summary>
    LeanRight,
    /// <summary><c>[\label\]</c>.</summary>
    LeanLeft,
    /// <summary><c>[/label\]</c>.</summary>
    Trapezoid,
    /// <summary><c>[\label/]</c>.</summary>
    TrapezoidAlternate,
    /// <summary><c>[[label]]</c>.</summary>
    Subroutine,
    /// <summary><c>[(label)]</c>.</summary>
    Cylinder,
    /// <summary><c>(((label)))</c>.</summary>
    DoubleCircle,
    /// <summary><c>((label))</c>.</summary>
    Circle,
    /// <summary><c>([label])</c>.</summary>
    Stadium,
    /// <summary><c>&gt;label]</c>.</summary>
    Asymmetric,
}
