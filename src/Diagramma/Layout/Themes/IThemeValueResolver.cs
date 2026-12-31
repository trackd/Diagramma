using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Layout;

/// <summary>
/// Finds the values of theme variables that a source writes as CSS, such as <c>var(--accent)</c> or <c>currentColor</c>, before the diagram is laid out.
/// </summary>
/// <remarks>It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.</remarks>
public interface IThemeValueResolver {
    /// <summary>Finds one value.</summary>
    /// <param name="name">The name of the theme variable, or <c>fontFamily</c> for that setting.</param>
    /// <param name="value">The value as the source has it, without the quotes around it.</param>
    /// <param name="span">Where the value stands in the source, with its quotes.</param>
    /// <param name="resolved">The value to use, such as <c>#336699</c>; not null when this returns true.</param>
    /// <returns>True to use <paramref name="resolved"/>; false to use the value in the source.</returns>
    bool TryResolve(string name, string value, SourceSpan span, [NotNullWhen(true)] out string? resolved);
}
