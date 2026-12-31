using System.Globalization;
using Diagramma.Mermaid;

namespace Diagramma.Cli.Commands;

/// <summary>Says or draws what changed between two versions of a diagram: <c>diagramma compare old.mmd new.mmd -o changes.svg</c>.</summary>
internal static class CompareCommand {
    private static readonly Option ExitCode = new("exit-code", IsFlag: true);
    private static readonly Option[] s_options = [.. DrawCommand.Drawing.Where(static option => option != DrawCommand.NoSource), ExitCode, Option.Help];

    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        Arguments given = Arguments.Read(words, s_options);
        if (given.Has(Option.Help)) {
            shell.Write(HelpText.Compare);
            return Tool.Good;
        }
        if (given.Operands is not [var older, var newer])
            throw new ToolException("Name two files, the older one first: diagramma compare old.mmd new.mmd");
        if (older == "-" && newer == "-")
            throw new ToolException("Only one of the two can be piped in.");
        SourceText before = Read(older, shell), after = Read(newer, shell) with { Before = before };
        if (!given.Has(DrawCommand.Output) && !given.Has(DrawCommand.OutputFormat))
            return List(before, after, given, shell);
        int code = DrawCommand.Write([after], given, shell);
        if (code != Tool.Good || !given.Has(ExitCode))
            return code;
        using var drawer = new Drawer(DrawCommand.Settings(given), shell.Error);
        return Answer(given, drawer.Compare(after)?.Changes.Count ?? 0);
    }

    /// <summary>As <c>git diff</c>: a change is no mistake, unless the user asks for it to be told.</summary>
    private static int Answer(Arguments given, int changes) => changes > 0 && given.Has(ExitCode) ? Tool.Mistake : Tool.Good;

    private static SourceText Read(string path, Shell shell) =>
        Markdown.IsMarkdown(path) ? throw new ToolException($"'{Names.Clean(path)}' is Markdown. Two files with a diagram each can be compared.")
        : (path == "-" ? SourceFile.ReadDiagram(shell.Input, "stdin") : SourceFile.ReadDiagram(path)) with { IsFromPicture = false };

    /// <summary>One line for each change, with the place to look at: that in the newer file, and of what is gone in the older one.</summary>
    private static int List(SourceText before, SourceText after, Arguments given, Shell shell) {
        using var drawer = new Drawer(DrawCommand.Settings(given), shell.Error);
        if (drawer.Compare(after) is not { } comparison)
            return Tool.Mistake;
        foreach (DiagramChange change in comparison.Changes) {
            SourceText source = change.After is null ? before : after;
            (int line, int column) = source.Place((change.After ?? change.Before)!.Value.Start);
            shell.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Names.Clean(source.Name)}({line},{column}): {change.Kind} {change.Part} {Names.Clean(change.Name)}"));
        }
        if (comparison.Changes.Count == 0)
            shell.WriteLine("No changes.");
        return Answer(given, comparison.Changes.Count);
    }
}
