namespace Diagramma.Tests.Mermaid.Syntax;

[Collection(SerialAllocations.Name)]
public sealed class DiagnosticCheckpointTests {
    [Fact]
    public void Rewind_RetainsEarlierDiagnosticsAndRecomputesErrorState() {
        using var document = new MermaidDocument();
        document.Report(DiagnosticSeverity.Warning, default, DiagnosticCode.ZenUmlUnclosedBlock);
        document.Error(default, DiagnosticCode.UnbalancedBracket);
        document.RewindDiagnostics(1);
        Assert.False(document.HasErrors);
        Assert.Single(document.Diagnostics.ToArray());
        document.Error(default, DiagnosticCode.InvalidIdentifier);
        document.Report(DiagnosticSeverity.Warning, default, DiagnosticCode.ZenUmlUnclosedBlock);
        document.RewindDiagnostics(2);
        Assert.True(document.HasErrors);
        Assert.Equal(DiagnosticCode.InvalidIdentifier, document.Diagnostics[1].Code);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.RewindDiagnostics(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.RewindDiagnostics(3));
        Assert.Equal(2, document.Diagnostics.Length);
        void Replay() {
            document.Error(default, DiagnosticCode.UnbalancedBracket);
            document.RewindDiagnostics(2);
        }
        Assert.Equal(0, Allocations.Measure(Replay, warmup: 256));
    }
}
