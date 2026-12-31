using Diagramma.Shared.Mcp;

namespace Diagramma.PowerShell;

/// <summary>Serves an AI assistant over stdin and stdout, with the Model Context Protocol.</summary>
[Cmdlet(VerbsLifecycle.Start, "DiagramServer", HelpUri = "https://x64.se/Diagramma/cmdlets/start-diagramserver/")]
[OutputType(typeof(void))]
public sealed class StartDiagramServerCommand : DiagramCommand {
    /// <inheritdoc/>
    protected override void EndProcessing() {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) {
            ThrowTerminatingError(new ErrorRecord(new InvalidOperationException("An AI assistant starts this command and talks to it. Give it the command pwsh with the arguments -NoProfile, -Command and Start-DiagramServer."),
                "NoClient", ErrorCategory.InvalidOperation, null));
        }
        using Stream input = Console.OpenStandardInput(), output = Console.OpenStandardOutput();
        using var server = new McpServer(input, output);
        server.Run();
    }
}
