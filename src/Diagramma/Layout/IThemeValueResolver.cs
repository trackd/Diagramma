using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Layout;

/// <summary>
/// Resolves source theme values against a host's CSS context before layout.
/// The host may resolve values such as <c>var(--accent)</c> or <c>currentColor</c>
/// to concrete values understood by Diagramma.
/// </summary>
public interface IThemeValueResolver {
    /// <summary>
    /// Tries to resolve an effective source value. Return false to leave it unchanged.
    /// The span identifies the original value, including quotes when present.
    /// Implementations must return a non-null value when returning true.
    /// </summary>
    /// <param name="name">The theme variable name, or <c>fontFamily</c> for the top-level setting.</param>
    /// <param name="value">The parsed source value, without enclosing scalar quotes; list values retain their syntax.</param>
    /// <param name="span">The value's range in the original Mermaid source.</param>
    /// <param name="resolved">The resolved value when successful, or null.</param>
    /// <returns>True when the host resolved the value; false to use the original.</returns>
    bool TryResolve(string name, string value, SourceSpan span, [NotNullWhen(true)] out string? resolved);
}
