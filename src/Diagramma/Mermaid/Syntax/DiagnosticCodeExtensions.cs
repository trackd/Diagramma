namespace Diagramma.Mermaid.Syntax;

/// <summary>Mermaid 13's names for <see cref="DiagnosticCode"/> values.</summary>
public static partial class DiagnosticCodeExtensions {
    /// <summary>
    /// Whether the code reports a breached size limit: source length, nodes, edges, nesting depth, drawing size, or one of
    /// Diagramma's own caps on labels, identifiers, styles, arguments and embedded diagrams, or a security profile's length, deadline or types. A failure on one has the Mermaid
    /// error code <c>LIMIT</c>.
    /// </summary>
    public static bool IsLimit(this DiagnosticCode code) => code is DiagnosticCode.LabelTooLong
        or DiagnosticCode.ZenUmlNestingLimit or DiagnosticCode.ZenUmlParticipantLimit or DiagnosticCode.TooManyEmbeddedDiagrams
        or DiagnosticCode.TooManyEdges or DiagnosticCode.SubgraphTooDeep
        or DiagnosticCode.SourceTooLarge or DiagnosticCode.TooManyNodes or DiagnosticCode.TooManyVertices or DiagnosticCode.TooManyStatements
        or DiagnosticCode.NestingTooDeep or DiagnosticCode.MetadataTooLong or DiagnosticCode.IdentifierTooLong
        or DiagnosticCode.TextTooLong or DiagnosticCode.TooManyArguments or DiagnosticCode.StyleLimitExceeded
        or DiagnosticCode.DrawingTooLarge or DiagnosticCode.SourceOverSecurityLimit or DiagnosticCode.DeadlineExceeded
        or DiagnosticCode.DiagramTypeNotAllowed;

    /// <summary>
    /// The <c>code</c> of the <c>MermaidError</c> Mermaid 13 throws when this is the first error, as
    /// <see cref="MermaidException.Code"/> gives it: <c>LIMIT</c> for a breached limit, <c>UNSUPPORTED_DIAGRAM</c> when no
    /// diagram type is recognized, <c>SEMANTIC</c> for an error about meaning rather than syntax (an unknown shape or direction,
    /// a duplicate embedded id, a grid layout that cannot place or route), <c>UNSUPPORTED_FORMAT</c> for another renderer
    /// limit (a 3xx code: Diagramma cannot draw it in the output asked for), and <c>SYNTAX</c> otherwise.
    /// </summary>
    public static string ToMermaidErrorCode(this DiagnosticCode code) {
        if (code.IsLimit())
            return "LIMIT";
        return code switch {
            DiagnosticCode.ExpectedHeader => "UNSUPPORTED_DIAGRAM",
            DiagnosticCode.UnknownShape or DiagnosticCode.InvalidDirection or DiagnosticCode.DuplicateEmbeddedDiagram
                or DiagnosticCode.GridInvalidCoordinate or DiagnosticCode.GridCellAlignmentConflict
                or DiagnosticCode.GridRouteNotFound => "SEMANTIC",
            _ when (int)code >= 300 && code.ToMermaidCode() is null => "UNSUPPORTED_FORMAT",
            _ => "SYNTAX",
        };
    }
}
