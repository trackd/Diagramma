namespace Diagramma.Shared;

/// <summary>How a terminal shows a picture.</summary>
/// <param name="Protocol">What the picture is written in.</param>
/// <param name="CellWidth">How wide a character is, in pixels; 0 when that is not known.</param>
/// <param name="CellHeight">How high a line is, in pixels; 0 when that is not known.</param>
internal readonly record struct TerminalPicture(ImageProtocol Protocol, int CellWidth = 0, int CellHeight = 0) {
    /// <summary>The cell of <see cref="RasterOptions"/>, for which a picture has its normal size beside text.</summary>
    private const int UsualWidth = 10, UsualHeight = 20;

    /// <summary>How many times larger the pixels are than usual, as on a screen with small ones.</summary>
    internal int Scale => CellHeight == 0 ? 1 : Math.Clamp((int)Math.Round((double)CellHeight / UsualHeight), 1, 4);

    /// <summary>The cell of a picture with the scale 1.</summary>
    internal (int Width, int Height) Cell => CellHeight == 0 ? (UsualWidth, UsualHeight)
        : (Math.Clamp((int)Math.Round((double)CellWidth / Scale), 1, 128), Math.Clamp((int)Math.Round((double)CellHeight / Scale), 1, 256));
}

/// <summary>
/// Which pictures the terminal shows, for the command line and for the PowerShell module. The terminal is asked once in a run; where that cannot be,
/// or where it does not answer in time, the environment says what is known.
/// </summary>
internal static class Terminal {
    /// <summary>How long an answer may take. One on this computer takes a few milliseconds.</summary>
    private const int Patience = 200;

    private static readonly Lock s_lock = new();
    private static TerminalAnswers? s_answers;

    /// <summary>What the terminal shows pictures with; null for text. Only for a program that has the terminal for itself now, or somebody else reads its answers.</summary>
    internal static TerminalPicture? Picture() {
        if (Console.IsOutputRedirected)
            return null;
        TerminalAnswers? answers;
        lock (s_lock) {
            if (s_answers is null && !Console.IsInputRedirected && Question(Environment.GetEnvironmentVariable, OperatingSystem.IsWindows()) is { } question) {
                s_answers = new();
                TerminalConsole.Ask(question, s_answers, Patience);
            }
            else if (s_answers is { IsOwed: true }) {
                TerminalConsole.TakeRest(s_answers);
            }

            answers = s_answers;
        }
        return Choose(answers, Environment.GetEnvironmentVariable);
    }

    /// <summary>Takes an answer that came too late out of the input, where the next program would read it as typed.</summary>
    internal static void TakeLateAnswer() {
        lock (s_lock) {
            if (s_answers is { IsOwed: true } answers)
                TerminalConsole.TakeRest(answers);
        }
    }

    /// <summary>What to ask, all at once; null for a terminal that is better not asked.</summary>
    internal static string? Question(Func<string, string?> environment, bool isWindows) {
        // The question for kitty's pictures, the one for the size of a cell, and the one that every terminal answers: after that nothing more comes.
        const string Kitty = "\e_Gi=31,s=1,v=1,a=q,t=d,f=24;AAAA\e\\", Cell = "\e[16t", Attributes = "\e[c";
        if (IsShared(environment) || Has("CI") || Has("TF_BUILD") || Has("GITHUB_ACTIONS")
            // Over a network an answer can come after the time is up, and would then stand in the shell as if it were typed.
            || Has("SSH_CONNECTION") || Has("SSH_TTY") || Has("SSH_CLIENT")
            // macOS' own terminal writes the question for kitty out, and shows no pictures.
            || environment("TERM_PROGRAM") is "Apple_Terminal"
            // On Windows VS Code says that it shows sixel, also while its setting for pictures is off, as it is at first.
            || (isWindows && environment("TERM_PROGRAM") is "vscode")) {
            return null;
        }

        string? term = environment("TERM");
        return term is "dumb" or "linux" || (!isWindows && string.IsNullOrEmpty(term)) ? null : Kitty + Cell + Attributes;

        bool Has(string name) {
            return !string.IsNullOrEmpty(environment(name));
        }
    }

    /// <summary>The best of what the terminal answered, and without an answer what the environment says.</summary>
    internal static TerminalPicture? Choose(TerminalAnswers? answers, Func<string, string?> environment) {
        if (IsShared(environment))
            return null;
        ImageProtocol? known = Known(environment);
        if (answers is not { IsComplete: true })
            return known is { } protocol ? new(protocol) : null;
        // iTerm2's own pictures have all colours, a sixel picture 256; there is no question for them.
        ImageProtocol? best = answers.ShowsKitty ? ImageProtocol.Kitty : known == ImageProtocol.ITerm2 ? known : answers.ShowsSixel ? ImageProtocol.Sixel : null;
        return best is { } chosen ? new(chosen, answers.CellWidth, answers.CellHeight) : null;
    }

    /// <summary>
    /// Whether tmux or screen stands between. What the environment says is then about the terminal behind it, and an answer is not: a tmux that knows sixel says so
    /// for every terminal, and shows a box with the words "SIXEL IMAGE" in one that does not.
    /// </summary>
    private static bool IsShared(Func<string, string?> environment) =>
        !string.IsNullOrEmpty(environment("TMUX")) || !string.IsNullOrEmpty(environment("STY"))
            || (environment("TERM") is { } term && (term.StartsWith("screen", StringComparison.Ordinal) || term.StartsWith("tmux", StringComparison.Ordinal)));

    private static ImageProtocol? Known(Func<string, string?> environment) {
        string? term = environment("TERM"), program = environment("TERM_PROGRAM");
        if (!string.IsNullOrEmpty(environment("KITTY_WINDOW_ID")) || term is "xterm-kitty" or "xterm-ghostty" || program is "ghostty")
            return ImageProtocol.Kitty;
        return program is "iTerm.app" or "WezTerm" ? ImageProtocol.ITerm2 : null;
    }
}
