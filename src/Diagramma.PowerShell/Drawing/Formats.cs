using System.Collections;
using System.Management.Automation.Language;

namespace Diagramma.PowerShell;

/// <summary>What Convert-Diagram makes of a diagram.</summary>
public enum DiagramFormat {
    /// <summary>An SVG document, a string.</summary>
    Svg,
    /// <summary>A PNG picture, a byte array.</summary>
    Png,
    /// <summary>A drawing of characters, a string.</summary>
    Text,
    /// <summary>A picture for terminals with sixel, a string.</summary>
    Sixel,
    /// <summary>A picture for terminals with the kitty protocol, a string.</summary>
    Kitty,
    /// <summary>A picture for terminals with iTerm2's protocol, a string.</summary>
    ITerm2,
    /// <summary>The Mermaid text, a string.</summary>
    Mermaid,
    /// <summary>A C# program that builds the diagram, a string.</summary>
    CSharp,
}

/// <summary>How Show-Diagram draws in the terminal.</summary>
public enum DiagramTerminalFormat {
    /// <summary>A picture where the environment names a terminal that shows one, else characters.</summary>
    Auto,
    /// <summary>Characters.</summary>
    Text,
    /// <summary>A sixel picture.</summary>
    Sixel,
    /// <summary>A picture in the kitty protocol.</summary>
    Kitty,
    /// <summary>A picture in iTerm2's protocol.</summary>
    ITerm2,
}

/// <summary>What Export-Diagram writes.</summary>
public enum DiagramFileFormat {
    /// <summary>An SVG document (<c>.svg</c>).</summary>
    Svg,
    /// <summary>A PNG picture (<c>.png</c>).</summary>
    Png,
    /// <summary>A drawing of characters (<c>.txt</c>).</summary>
    Text,
    /// <summary>The Mermaid text (<c>.mmd</c>).</summary>
    Mermaid,
    /// <summary>A C# program that builds the diagram (<c>.cs</c>).</summary>
    CSharp,
}

/// <summary>Completes the names that a parameter knows.</summary>
public abstract class NameCompleter : IArgumentCompleter {
    private protected NameCompleter() { }

    private protected abstract IEnumerable<string> Names { get; }

    /// <inheritdoc/>
    public IEnumerable<CompletionResult> CompleteArgument(string commandName, string parameterName, string wordToComplete, CommandAst commandAst, IDictionary fakeBoundParameters) {
        string start = wordToComplete.Trim('\'', '"');
        foreach (string name in Names) {
            if (name.StartsWith(start, StringComparison.OrdinalIgnoreCase))
                yield return new CompletionResult(name);
        }
    }
}

/// <summary>Completes <c>-Theme</c>.</summary>
public sealed class ThemeCompleter : NameCompleter {
    private protected override IEnumerable<string> Names => ThemeArgument.KnownNames;
}

/// <summary>Completes <c>-Security</c>.</summary>
public sealed class SecurityCompleter : NameCompleter {
    private protected override IEnumerable<string> Names => SecurityArgument.KnownNames;
}
