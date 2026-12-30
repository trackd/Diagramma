using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests;

/// <summary>
/// What Mermaid 13 refuses, for the tests that compare what the two accept: an error, or the warning that the type is drawn here in other large and
/// small letters than Mermaid takes (<see cref="DiagnosticCode.NotInMermaid"/>).
/// </summary>
internal static class Refusal {
    internal static bool IsOne(Diagnostic found) => found.Severity == DiagnosticSeverity.Error
        || found.Code == DiagnosticCode.NotInMermaid && found.Message.StartsWith("This is drawn as '", StringComparison.Ordinal);

    /// <summary>Whether the messages say that Mermaid refuses the source.</summary>
    internal static bool In(MermaidDocument document) => document.HasErrors || document.Diagnostics.ToArray().Any(IsOne);
}
