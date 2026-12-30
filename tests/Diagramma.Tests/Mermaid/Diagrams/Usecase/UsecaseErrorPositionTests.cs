using static Diagramma.Tests.Mermaid.Diagnostics.MarkedErrorPosition;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

/// <summary>
/// The first error of a rejected use case diagram sits where Mermaid 13 reports it (core preprocess directives.ts, usecase
/// parser). <c>^</c> marks the expected start and is removed from the source.
/// </summary>
public sealed class UsecaseErrorPositionTests {
    // An unclosed directive is cut to the word after its name and the blanks behind it: Mermaid fails at what follows.
    [Theory]
    [InlineData("usecase-beta\nB %%{ not a ^directive\nactor A")]
    [InlineData("usecase-beta\nB %%{ not\nactor ^A")]
    [InlineData("usecase-beta\nB %%{ a b ^c d\nactor A")]
    public void UnclosedDirective_IsCutBeforeTheError(string marked) => AssertFirstError(marked, DiagnosticCode.InvalidLink);
}
