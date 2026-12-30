using System.Reflection;

namespace Diagramma.Cli;

/// <summary>Finds the command that the arguments name and runs it.</summary>
internal static class Tool {
    /// <summary>Everything is well.</summary>
    internal const int Good = 0;

    /// <summary>A diagram has a mistake, or a check found something.</summary>
    internal const int Mistake = 1;

    /// <summary>Wrong arguments, or a file that cannot be read or written.</summary>
    internal const int Unusable = 2;

    internal static string Version { get; } =
        typeof(Tool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    internal static int Run(string[] args, Shell shell) {
        try {
            string command = args is [var first, ..] ? first : "";
            ReadOnlySpan<string> rest = args.AsSpan(Math.Min(1, args.Length));
            return command switch {
                "compare" => CompareCommand.Run(rest, shell),
                "docs" => DocsCommand.Run(rest, shell),
                "mcp" => McpCommand.Run(rest, shell),
                "projects" => ProjectsCommand.Run(rest, shell),
                _ => DrawCommand.Run(args, shell),
            };
        }
        catch (ToolException exception) {
            shell.Error.WriteLine($"diagramma: error: {exception.Message}");
            return Unusable;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            shell.Error.WriteLine($"diagramma: error: {Names.Clean(exception.Message)}");
            return Unusable;
        }
    }
}
