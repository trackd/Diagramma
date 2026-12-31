namespace Diagramma.Cli.Commands;

/// <summary>Serves AI assistants: <c>diagramma mcp</c>.</summary>
internal static class McpCommand {
    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        Arguments given = Arguments.Read(words, [Option.Help]);
        if (given.Has(Option.Help)) {
            shell.Write(HelpText.Mcp);
            return Tool.Good;
        }
        if (given.Operands.Count > 0)
            throw new ToolException("diagramma mcp takes no file.");
        using var server = new Shared.Mcp.McpServer(shell.Input, shell.Output);
        server.Run();
        return Tool.Good;
    }
}
