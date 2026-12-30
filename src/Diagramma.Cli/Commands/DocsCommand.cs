using Diagramma.Cli.Docs;

namespace Diagramma.Cli.Commands;

/// <summary>Keeps the pictures of Markdown files up to date: <c>diagramma docs README.md docs/</c>.</summary>
internal static class DocsCommand {
    private static readonly Option CheckOnly = new("check", IsFlag: true), Force = new("force", IsFlag: true);

    private static readonly Option[] s_options = [
        CheckOnly, Force, DrawCommand.Theme, DrawCommand.Background, DrawCommand.Config, DrawCommand.Width, DrawCommand.Scale, Option.Security, Option.Quiet, Option.Help,
    ];

    /// <summary>A Markdown file and the folder that its pictures have to be in.</summary>
    private sealed record Page(string Path, string Name, string Root);

    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        Arguments given = Arguments.Read(words, s_options);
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
        List<Page> pages = Pages(given.Operands);
        using var run = new Update(settings, shell, given.Has(CheckOnly), given.Has(Force));
        foreach (Page page in pages)
            run.Draw(page);
        return run.Finish(pages.Count);
    }

    /// <summary>The files, each once, in an order that is the same on every system.</summary>
    private static List<Page> Pages(List<string> operands) {
        var pages = new List<Page>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        string here = Path.GetFullPath(".");
        foreach (string operand in operands) {
            string full = Path.GetFullPath(operand);
            if (Directory.Exists(full)) {
                foreach (string file in Below(full))
                    Add(file, full);
            }
            else if (!File.Exists(full))
                throw new ToolException($"There is no file or folder '{Names.Clean(operand)}'.");
            else if (!Markdown.IsMarkdown(full))
                throw new ToolException($"'{Names.Clean(operand)}' is no Markdown file.");
            // A page of the folder that the command runs in may show pictures from all of it.
            else
                Add(full, IsBelow(here, full) ? here : Path.GetDirectoryName(full)!);
        }
        return pages;

        void Add(string file, string root) {
            if (known.Add(file))
                pages.Add(new(file, Names.Clean(IsBelow(here, file) ? Path.GetRelativePath(here, file).Replace('\\', '/') : file), root));
        }
    }

    private static IEnumerable<string> Below(string root) {
        var folders = new Stack<string>([root]);
        while (folders.TryPop(out string? folder)) {
            foreach (string file in Directory.EnumerateFiles(folder).Where(Markdown.IsMarkdown).Order(StringComparer.Ordinal))
                yield return file;
            foreach (DirectoryInfo below in new DirectoryInfo(folder).EnumerateDirectories().OrderByDescending(static below => below.Name, StringComparer.Ordinal)) {
                // A link can lead back up, or out.
                if (below.Name is not ("bin" or "obj" or "node_modules") && !below.Name.StartsWith('.') && below.LinkTarget is null)
                    folders.Push(below.FullName);
            }
        }
    }

    private static bool IsBelow(string folder, string path) =>
        path.StartsWith(Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    /// <summary>One run over all pages.</summary>
    private sealed class Update : IDisposable {
        private readonly Shell _shell;
        private readonly bool _isCheck, _isForced;
        private readonly Drawer _drawer;
        private readonly Dictionary<string, (byte[] Picture, string Page)> _drawn = new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        private readonly List<(Page Page, DocImage Image, string Path)> _lost = [];
        private int _diagrams, _written;
        private bool _failed;

        internal Update(DrawSettings settings, Shell shell, bool isCheck, bool isForced) {
            (_shell, _isCheck, _isForced) = (shell, isCheck, isForced);
            _drawer = new(settings, found => {
                _failed |= found.IsError;
                shell.Error.WriteLine(found.ToString());
            });
        }

        internal void Draw(Page page) {
            foreach (DocDiagram diagram in DocPictures.Find(SourceFile.Read(page.Path))) {
                _diagrams++;
                string? target = null;
                bool isPng = false;
                if (diagram.Image is { } image) {
                    target = Target(page, image);
                    isPng = Path.GetExtension(image.Target).Equals(".png", StringComparison.OrdinalIgnoreCase);
                }
                else if (diagram.Lost is { } lost && Inside(page, lost.Target) is { } old)
                    _lost.Add((page, lost, old));
                // Git may change the ends of the lines, and the picture holds the text: it is the same picture on every machine.
                string source = diagram.Block.Source.Replace("\r\n", "\n", StringComparison.Ordinal);
                if (_drawer.Draw(new(page.Name, source, diagram.Block), isPng ? Format.Png : Format.Svg) is not { } drawing) {
                    _failed = true;
                    continue;
                }
                if (target is not null)
                    Keep(page, diagram.Image!, target, DocMark.Add(drawing.Bytes, isPng), isPng);
            }
        }

        private void Keep(Page page, DocImage image, string target, byte[] picture, bool isPng) {
            if (!_drawn.TryAdd(target, (picture, page.Name))) {
                if (!_drawn[target].Picture.AsSpan().SequenceEqual(picture))
                    Fail(page, image, $"The picture '{image.Target}' shows another diagram already, in {_drawn[target].Page}.");
                return;
            }
            byte[]? old = File.Exists(target) ? File.ReadAllBytes(target) : null;
            if (old is not null && DocMark.AreSame(old, picture, isPng))
                return;
            if (old is not null && !_isForced && !DocMark.IsIn(old, isPng)) {
                Fail(page, image, $"The picture '{image.Target}' was not made by diagramma docs. --force replaces it.");
                return;
            }
            if (_isCheck) {
                Fail(page, image, old is null ? $"The picture '{image.Target}' is missing. diagramma docs draws it." : $"The picture '{image.Target}' is older than its diagram. diagramma docs draws it again.");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, picture);
            _written++;
            _shell.Say(target);
        }

        /// <summary>Tells of the pictures that lost their diagrams, and ends the run.</summary>
        internal int Finish(int pages) {
            foreach ((Page page, DocImage image, string path) in _lost) {
                // Only a picture that was made here, and that no other page's diagram draws: then somebody wrote something between the two.
                if (_drawn.ContainsKey(path) || !File.Exists(path) || !DocMark.IsIn(File.ReadAllBytes(path), Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)))
                    continue;
                string text = $"The picture '{image.Target}' is no longer drawn: something stands between it and the diagram below it.";
                if (_isCheck)
                    Fail(page, image, text);
                else
                    Say(page, image, text, isError: false);
            }
            if (!_failed)
                _shell.Say($"{Count(pages, "file")}, {Count(_diagrams, "diagram")}, {(_isCheck ? "all up to date" : $"{Count(_written, "picture")} written")}.");
            return _failed ? Tool.Mistake : Tool.Good;

            static string Count(int number, string what) => $"{number} {what}{(number == 1 ? "" : "s")}";
        }

        /// <summary>Where a picture goes; null after a message about a place that it must not go to.</summary>
        private string? Target(Page page, DocImage image) {
            string? target = Inside(page, image.Target);
            if (target is null)
                Fail(page, image, $"The picture '{image.Target}' must be named from the Markdown file and be in '{page.Root}'.");
            return target;
        }

        private static string? Inside(Page page, string named) {
            if (named.StartsWith('/') || named.StartsWith('\\') || named.Contains('\0', StringComparison.Ordinal))
                return null;
            string target = Path.GetFullPath(named.Replace('\\', '/'), Path.GetDirectoryName(page.Path)!);
            if (!IsBelow(page.Root, target))
                return null;
            // A link on the way can lead out.
            for (string at = target; at.Length > page.Root.Length; at = Path.GetDirectoryName(at)!) {
                if ((ReferenceEquals(at, target) ? (FileSystemInfo)new FileInfo(at) : new DirectoryInfo(at)).LinkTarget is not null)
                    return null;
            }
            return target;
        }

        private void Fail(Page page, DocImage image, string text) {
            _failed = true;
            Say(page, image, text, isError: true);
        }

        private void Say(Page page, DocImage image, string text, bool isError) =>
            _shell.Error.WriteLine(new Finding(page.Name, image.Line + 1, image.Column, isError, null, Names.Clean(text)).ToString());

        public void Dispose() => _drawer.Dispose();
    }
}
