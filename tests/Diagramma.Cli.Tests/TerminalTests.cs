using System.Text;
using Diagramma.Shared;

namespace Diagramma.Cli.Tests;

/// <summary>Which pictures a terminal shows: what it is asked, how its answers are read, and what is chosen.</summary>
public sealed class TerminalTests {
    private const string KittyFine = "\e_Gi=31;OK\e\\", Cell = "\e[6;34;17t", Sixel = "\e[?62;4;22c", Plain = "\e[?1;2c";

    /// <summary>Reads as the console part does, up to the last answer, and returns what the user typed.</summary>
    private static string Typed(TerminalAnswers answers, string input) {
        var typed = new StringBuilder();
        var held = new StringBuilder();
        foreach (char next in input) {
            if (answers.IsComplete) {
                typed.Append(next);
                continue;
            }
            TerminalInput kind = answers.Read(next);
            if (kind is TerminalInput.Typed or TerminalInput.TypedBefore)
                typed.Append(held);
            if (kind != TerminalInput.Held)
                held.Clear();
            if (kind == TerminalInput.Typed)
                typed.Append(next);
            else if (kind != TerminalInput.Answer)
                held.Append(next);
        }
        if (!answers.IsComplete && answers.EndsTyped())
            typed.Append(held);
        return typed.ToString();
    }

    private static Func<string, string?> Environment(string variables) {
        var known = variables.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static pair => pair.Split('=')).ToDictionary(static pair => pair[0], static pair => pair[1]);
        return name => known.GetValueOrDefault(name);
    }

    [Theory]
    [InlineData(KittyFine + Cell + Sixel, true, true, 17, 34)]
    [InlineData(KittyFine + Plain, true, false, 0, 0)]
    [InlineData(Cell + Sixel, false, true, 17, 34)]
    [InlineData("\e[?61;4;6;7;14;21;22;23;24;28;32;42c", false, true, 0, 0)] // Windows Terminal
    [InlineData("\e[?65;4;6;18;22c", false, true, 0, 0)] // WezTerm
    [InlineData("\e[?64;1;2;22;4c", false, true, 0, 0)]
    [InlineData(Plain, false, false, 0, 0)]
    [InlineData("\e[?6c", false, false, 0, 0)]
    [InlineData("\e[?4c", false, false, 0, 0)] // a VT132, which is no terminal with sixel
    [InlineData("\e[?62;14;42;44c", false, false, 0, 0)]
    [InlineData("\e_Gi=31;ENOTSUPPORTED:no pictures\e\\" + Plain, false, false, 0, 0)]
    [InlineData("\e_Gi=3;OK\e\\" + Plain, false, false, 0, 0)]
    [InlineData("\e_Gi=31;OKAY\e\\" + Plain, false, false, 0, 0)]
    [InlineData("\e_Gi=31;OK\a" + Plain, true, false, 0, 0)]
    [InlineData("\e[6;0;17t" + Plain, false, false, 0, 0)]
    [InlineData("\e[6;99999999999999;17t" + Plain, false, false, 0, 0)]
    [InlineData("\e[?1;4$y" + Plain, false, false, 0, 0)] // another report with a 4
    public void AnAnswer_IsRead(string input, bool kitty, bool sixel, int width, int height) {
        var answers = new TerminalAnswers();
        Assert.Equal("", Typed(answers, input));
        Assert.True(answers.IsComplete);
        Assert.Equal((kitty, sixel, width, height), (answers.ShowsKitty, answers.ShowsSixel, answers.CellWidth, answers.CellHeight));
    }

    [Theory]
    [InlineData("ls -l\r")]
    [InlineData("\e")]
    [InlineData("\e\e")]
    [InlineData("\e[A\e[1;5C\e[6~\e[3~\eOP\ex\e_\e[15~")]
    [InlineData("\e[62;1;1t")]
    [InlineData("\e[6;1;1;1t")]
    [InlineData("\e[6;111111111111111111111111111111;1t")]
    [InlineData("\e[<0;10;10M")]
    [InlineData("\e[200~pasted\e[201~")]
    [InlineData("åäö 漢字 🙂")]
    public void WhatIsTyped_GoesBack(string keys) {
        var alone = new TerminalAnswers();
        Assert.Equal(keys, Typed(alone, keys));
        Assert.False(alone.IsComplete);
        // Before, between and after the answers.
        var among = new TerminalAnswers();
        Assert.Equal(keys + keys + "x", Typed(among, keys + KittyFine + keys + Cell + Sixel + "x"));
        Assert.Equal((true, true, true, 17), (among.IsComplete, among.ShowsKitty, among.ShowsSixel, among.CellWidth));
    }

    [Fact]
    public void AnAnswerInAnyTwoParts_IsRead() {
        const string All = KittyFine + Cell + Sixel;
        for (int cut = 0; cut <= All.Length; cut++) {
            var answers = new TerminalAnswers { IsOwed = true };
            // An Escape alone at the end of the time goes back into the input, from where the second reading has it.
            string back = Typed(answers, All[..cut]);
            Assert.Equal(cut > 0 && cut < All.Length && All[cut - 1] == '\e' && All[cut] != '\\' ? "\e" : "", back);
            Assert.Equal(cut < All.Length, answers.IsOwed);
            Assert.Equal("", Typed(answers, back + All[cut..]));
            Assert.Equal((true, false, true, true, 17, 34), (answers.IsComplete, answers.IsOwed, answers.ShowsKitty, answers.ShowsSixel, answers.CellWidth, answers.CellHeight));
        }
    }

    [Fact]
    public void AVeryLongAnswer_IsTakenWhole() {
        var answers = new TerminalAnswers();
        Assert.Equal("", Typed(answers, "\e_Gi=31;" + new string('x', 1_000_000) + "\e\\\e[?" + string.Concat(Enumerable.Repeat("1;", 1_000_000)) + "4c"));
        Assert.Equal((true, false, true), (answers.IsComplete, answers.ShowsKitty, answers.ShowsSixel));
    }

    [Fact]
    public void AnyInput_IsReadToItsEnd() {
        const string Letters = "\e\e\e[[??66;;44ctG_\\\a\rx1AO~ é";
        var random = new Random(13);
        char[] input = new char[60];
        for (int run = 0; run < 20_000; run++) {
            for (int i = 0; i < input.Length; i++)
                input[i] = Letters[random.Next(Letters.Length)];
            string text = new(input), typed = Typed(new(), text);
            // What goes back was there, in its order.
            int at = 0;
            foreach (char key in typed)
                Assert.True((at = text.IndexOf(key, at) + 1) > 0, text.Replace("\e", "ESC", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("TERM=xterm-256color", false, true)]
    [InlineData("TERM=xterm-kitty KITTY_WINDOW_ID=1", false, true)]
    [InlineData("", true, true)]
    [InlineData("WT_SESSION=1", true, true)]
    [InlineData("", false, false)]
    [InlineData("TERM=xterm-256color TERM_PROGRAM=vscode", false, true)]
    [InlineData("TERM_PROGRAM=vscode", true, false)]
    [InlineData("TERM=dumb", false, false)]
    [InlineData("TERM=dumb", true, false)]
    [InlineData("TERM=linux", false, false)]
    [InlineData("TERM=xterm-256color TERM_PROGRAM=Apple_Terminal", false, false)]
    [InlineData("TERM=xterm-256color CI=true", false, false)]
    [InlineData("TF_BUILD=True", true, false)]
    [InlineData("TERM=xterm GITHUB_ACTIONS=true", false, false)]
    [InlineData("TERM=xterm-256color SSH_CONNECTION=1", false, false)]
    [InlineData("TERM=xterm-kitty SSH_TTY=/dev/pts/1", false, false)]
    [InlineData("TERM=tmux-256color TMUX=/tmp/tmux-1000/default,1,0", false, false)]
    [InlineData("TERM=screen.xterm-256color STY=1.pts", false, false)]
    public void ATerminal_IsAskedOnlyWhereAnAnswerIsSure(string variables, bool isWindows, bool isAsked) {
        string? question = Terminal.Question(Environment(variables), isWindows);
        Assert.Equal(isAsked, question is not null);
        // The one that every terminal answers comes last: nothing follows its answer.
        Assert.True(question is null || question.EndsWith("\e[c", StringComparison.Ordinal));
    }

    [Theory]
    // Without an answer the environment says it.
    [InlineData("TERM=xterm-kitty", null, ImageProtocol.Kitty)]
    [InlineData("KITTY_WINDOW_ID=1", "", ImageProtocol.Kitty)]
    [InlineData("TERM_PROGRAM=ghostty", "\e[?6", ImageProtocol.Kitty)]
    [InlineData("TERM_PROGRAM=iTerm.app", null, ImageProtocol.ITerm2)]
    [InlineData("TERM_PROGRAM=WezTerm", null, ImageProtocol.ITerm2)]
    [InlineData("TERM=xterm-256color", null, null)]
    [InlineData("WT_SESSION=1", null, null)]
    // With one the terminal does.
    [InlineData("WT_SESSION=1", Cell + Sixel, ImageProtocol.Sixel)]
    [InlineData("TERM=xterm-256color", KittyFine + Sixel, ImageProtocol.Kitty)]
    [InlineData("TERM_PROGRAM=WezTerm", KittyFine + Sixel, ImageProtocol.Kitty)]
    [InlineData("TERM_PROGRAM=iTerm.app", Sixel, ImageProtocol.ITerm2)]
    [InlineData("TERM_PROGRAM=iTerm.app", Plain, ImageProtocol.ITerm2)]
    // Another terminal that was started from kitty has its variable too.
    [InlineData("TERM=xterm-256color KITTY_WINDOW_ID=1", Plain, null)]
    [InlineData("TERM=xterm-256color KITTY_WINDOW_ID=1", Sixel, ImageProtocol.Sixel)]
    [InlineData("TERM=xterm-256color", Plain, null)]
    // tmux and screen.
    [InlineData("TERM=tmux-256color KITTY_WINDOW_ID=1", null, null)]
    [InlineData("TERM=xterm-kitty TMUX=/tmp/1", null, null)]
    [InlineData("TERM=screen TERM_PROGRAM=WezTerm", null, null)]
    [InlineData("TERM=tmux-256color TMUX=/tmp/1", Sixel, null)]
    public void ThePicture_IsTheBestThatTheTerminalShows(string variables, string? answer, ImageProtocol? expected) {
        TerminalAnswers? answers = null;
        if (answer is not null)
            _ = Typed(answers = new(), answer);
        Assert.Equal(expected, Terminal.Choose(answers, Environment(variables))?.Protocol);
    }

    [Theory]
    [InlineData(0, 0, 1, 10, 20)]
    [InlineData(10, 20, 1, 10, 20)]
    [InlineData(8, 16, 1, 8, 16)]
    [InlineData(20, 40, 2, 10, 20)]
    [InlineData(17, 35, 2, 8, 18)]
    [InlineData(3, 5, 1, 3, 5)]
    [InlineData(1000, 1000, 4, 128, 250)]
    public void ACell_SaysHowLargeAPictureIs(int width, int height, int scale, int cellWidth, int cellHeight) {
        var picture = new TerminalPicture(ImageProtocol.Sixel, width, height);
        Assert.Equal((scale, (cellWidth, cellHeight)), (picture.Scale, picture.Cell));
        _ = new ImageRenderer().RenderTerminal(Mermaid.MermaidDiagram.Arrange("flowchart LR\nA --> B"),
            new() { Raster = new() { Scale = picture.Scale, CellWidth = picture.Cell.Width, CellHeight = picture.Cell.Height } });
    }

    [Fact]
    public void WithoutAConsole_ThereIsNoPicture() => Assert.True(!Console.IsOutputRedirected || Terminal.Picture() is null);

    [Fact]
    public void TheTerminalsPicture_IsDrawn_UnlessSomethingElseIsAskedFor() {
        int asked = 0;
        Assert.StartsWith("\eP", Draw(new(ImageProtocol.Sixel, 10, 20), "-"), StringComparison.Ordinal);
        Assert.StartsWith("\e_G", Draw(new(ImageProtocol.Kitty), "-"), StringComparison.Ordinal);
        Assert.StartsWith("\e]1337;", Draw(new(ImageProtocol.ITerm2), "-"), StringComparison.Ordinal);
        Assert.Equal(3, asked);
        Assert.Contains("│ Cart │", Draw(null, "-"), StringComparison.Ordinal);
        Assert.Equal(4, asked);
        Assert.Contains("│ Cart │", Draw(new(ImageProtocol.Sixel), "-", "-e", "txt"), StringComparison.Ordinal);
        Assert.StartsWith("\e_G", Draw(new(ImageProtocol.Sixel), "-", "-e", "kitty"), StringComparison.Ordinal);
        Assert.StartsWith("<svg", Draw(new(ImageProtocol.Sixel), "-", "-e", "svg"), StringComparison.Ordinal);
        Assert.Equal(4, asked);

        string Draw(TerminalPicture? shown, params string[] args) {
            return Run(Folder.Flow, shown, () => asked++, args);
        }
    }

    [Fact]
    public void ThePicture_FitsTheWindowAndItsPixels() {
        string wide = "flowchart LR\n" + string.Join('\n', Enumerable.Range(1, 9).Select(static i => $"Station{i}[A station with a name {i}] --> Station{i + 1}[A station with a name {i + 1}]"));
        (int free, _) = Size(Run(wide, new(ImageProtocol.Sixel), null, "-"));
        (int fitted, _) = Size(Run(wide, new(ImageProtocol.Sixel, 10, 20), null, "-"));
        Assert.True(free > 600 && fitted <= 600, $"{free} {fitted}");
        // Small pixels: twice as many of them. A scale that is asked for stays.
        (int width, int height) = Size(Run(Folder.Flow, new(ImageProtocol.Sixel, 10, 20), null, "-"));
        Larger(2, Size(Run(Folder.Flow, new(ImageProtocol.Sixel, 20, 40), null, "-")));
        Larger(3, Size(Run(Folder.Flow, new(ImageProtocol.Sixel, 20, 40), null, "-", "-s", "3")));

        // Each size is rounded up to a whole pixel.
        void Larger(int times, (int Width, int Height) size) {
            Assert.InRange(size.Width, (times * (width - 1)) + 1, times * width);
            Assert.InRange(size.Height, (times * (height - 1)) + 1, times * height);
        }

        // "1;1;width;height at the start of a sixel picture.
        static (int, int) Size(string picture) {
            string[] numbers = picture[(picture.IndexOf('"') + 1)..picture.IndexOf('#')].Split(';');
            return (int.Parse(numbers[2], System.Globalization.CultureInfo.InvariantCulture), int.Parse(numbers[3], System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private static string Run(string source, TerminalPicture? shown, Action? ask, params string[] args) {
        using MemoryStream input = new(Encoding.UTF8.GetBytes(source)), output = new();
        using var error = new StringWriter();
        int code = Tool.Run(args, new Shell(input, output, error) {
            IsTerminal = true,
            HasInput = true,
            Columns = 60,
            Pictures = () => {
                ask?.Invoke();
                return shown;
            },
        });
        Assert.Equal((0, ""), (code, error.ToString()));
        return Encoding.UTF8.GetString(output.ToArray());
    }
}
