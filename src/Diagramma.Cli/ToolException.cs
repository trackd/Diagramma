namespace Diagramma.Cli;

/// <summary>Ends the run with a message: the arguments are wrong, or a file cannot be read or written.</summary>
internal sealed class ToolException : Exception {
    public ToolException() { }

    public ToolException(string message) : base(message) { }

    public ToolException(string message, Exception inner) : base(message, inner) { }
}
