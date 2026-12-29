using Diagramma.Imaging;

namespace Diagramma.Shared;

/// <summary>What the environment says about the terminal. Nothing is asked of the terminal itself.</summary>
internal static class Terminal {
    /// <summary>The protocol that the terminal shows pictures with, or null for one that is not known.</summary>
    internal static ImageProtocol? Pictures() {
        string? term = Environment.GetEnvironmentVariable("TERM"), program = Environment.GetEnvironmentVariable("TERM_PROGRAM");
        // tmux and screen keep pictures to themselves.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TMUX")) || term?.StartsWith("screen", StringComparison.Ordinal) == true)
            return null;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("KITTY_WINDOW_ID")) || term is "xterm-kitty" or "xterm-ghostty" || program is "ghostty")
            return ImageProtocol.Kitty;
        return program is "iTerm.app" or "WezTerm" ? ImageProtocol.ITerm2 : null;
    }
}
