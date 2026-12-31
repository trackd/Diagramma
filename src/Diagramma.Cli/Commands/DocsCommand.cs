using Diagramma.Shared.Docs;

namespace Diagramma.Cli.Commands;

/// <summary>Keeps the pictures of Markdown files up to date: <c>diagramma docs README.md docs/</c>.</summary>
internal static class DocsCommand {
    private static readonly Option CheckOnly = new("check", IsFlag: true), Force = new("force", IsFlag: true);

    private static readonly Option[] s_options = [
        CheckOnly, Force, DrawCommand.Theme, DrawCommand.Background, DrawCommand.Config, DrawCommand.Width, DrawCommand.Scale, Option.Security, Option.Quiet, Option.Help,
    ];

    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        var given = Arguments.Read(words, s_options);
        if (given.Has(Option.Help)) {
            shell.Write(HelpText.Docs);
            return Tool.Good;
        }
        if (given.Operands.Count == 0)
            throw new ToolException("Name the Markdown files or folders, for example: diagramma docs README.md docs");
        shell.IsQuiet = given.Has(Option.Quiet);
        DrawSettings settings = DrawCommand.Settings(given);
        // The line of today would make a picture old every day.
        settings = settings with { Layout = settings.Layout with { Now = DateTime.UnixEpoch } };
        List<DocPage> pages = Pages(given.Operands);
        bool isCheck = given.Has(CheckOnly), failed = false;
        int written = 0;
        using var drawer = new Drawer(settings, found => {
            failed |= found.IsError;
            shell.Error.WriteLine(found.ToString());
        });
        var update = new DocUpdate(isCheck, given.Has(Force), Draw, Say);
        foreach (DocPage page in pages)
            update.Draw(page, SourceFile.Read(page.Path));
        update.Finish();
        if (!failed)
            shell.Say($"{Count(pages.Count, "file")}, {Count(update.Diagrams, "diagram")}, {(isCheck ? "all up to date" : $"{Count(written, "picture")} written")}.");
        return failed ? Tool.Mistake : Tool.Good;

        byte[]? Draw(DocPage page, MarkdownBlock block, string source, bool isPng) {
            Drawing? drawing = drawer.Draw(new(page.Name, source, block), isPng ? Format.Png : Format.Svg);
            failed |= drawing is null;
            return drawing?.Bytes;
        }

        void Say(DocNote note) {
            if (note.State == DocState.Written) {
                written++;
                shell.Say(note.Target!);
                return;
            }
            bool isError = isCheck || note.State != DocState.Detached;
            failed |= isError;
            string picture = $"The picture '{note.Image.Target}'", text = note.State switch {
                DocState.Missing => $"{picture} is missing. diagramma docs draws it.",
                DocState.Outdated => $"{picture} is older than its diagram. diagramma docs draws it again.",
                DocState.Foreign => $"{picture} was not made by diagramma docs. {Force} replaces it.",
                DocState.Taken => $"{picture} shows another diagram already, in {note.Other}.",
                DocState.Outside => $"{picture} must be named from the Markdown file and be in '{note.Page.Root}'.",
                _ => $"{picture} is no longer drawn: something stands between it and the diagram below it.",
            };
            shell.Error.WriteLine(new Finding(note.Page.Name, note.Image.Line + 1, note.Image.Column, isError, null, Names.Clean(text)).ToString());
        }

        static string Count(int number, string what) {
            return $"{number} {what}{(number == 1 ? "" : "s")}";
        }
    }

    /// <summary>The files, each once.</summary>
    private static List<DocPage> Pages(List<string> operands) {
        var pages = new List<DocPage>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        string here = Path.GetFullPath(".");
        foreach (string operand in operands) {
            string full = Path.GetFullPath(operand);
            if (!Directory.Exists(full)) {
                if (!File.Exists(full))
                    throw new ToolException($"There is no file or folder '{Names.Clean(operand)}'.");
                if (!Markdown.IsMarkdown(full))
                    throw new ToolException($"'{Names.Clean(operand)}' is no Markdown file.");
            }
            pages.AddRange(DocPage.Of(full, here).Where(page => known.Add(page.Path)));
        }
        return pages;
    }
}
