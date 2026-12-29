using Diagramma.Mermaid.Syntax;

namespace Diagramma.Layout.Pixels;

/// <summary>
/// The checks of a host's budgets inside a layout, and which one the last layout of this thread was past: the engines and the graphs over
/// them only return that they failed.
/// </summary>
internal static class LayoutBudget {
    [ThreadStatic] private static (DiagnosticCode Code, int Most, long Count) t_passed;

    /// <summary>The budget the last layout begun on this thread was past, by the code that reports it, and how many it counted until then, or a value of 0.</summary>
    internal static (DiagnosticCode Code, int Most, long Count) Passed => t_passed;

    /// <summary>Starts a layout: what an earlier one was past is no reason for this one's failure.</summary>
    internal static void Begin() => t_passed = default;

    /// <summary>Whether <paramref name="count"/> is within the budget, <see cref="PixelLayoutOptions.MaxVertices"/> if no other; past it, the layout fails.</summary>
    internal static bool Fits(long count, int most, DiagnosticCode code = DiagnosticCode.TooManyVertices) {
        if (count <= most)
            return true;
        t_passed = (code, most, count);
        return false;
    }
}
