namespace Diagramma.Shared.Docs;

/// <summary>A Markdown file whose pictures are kept up to date.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Name">How messages name it: from the folder that the run is in, with <c>/</c>.</param>
/// <param name="Root">The folder that its pictures have to be in.</param>
internal sealed record DocPage(string Path, string Name, string Root) {
    /// <summary>The Markdown files below a folder, in an order that is the same on every system, or the one file.</summary>
    /// <param name="full">The full path of the folder or file, which is there.</param>
    /// <param name="here">The folder that the run is in.</param>
    internal static IEnumerable<DocPage> Of(string full, string here) => Directory.Exists(full)
        ? Below(full).Select(file => Page(file, full, here))
        // A page of the folder that the run is in may show pictures from all of it.
        : [Page(full, IsBelow(here, full) ? here : System.IO.Path.GetDirectoryName(full)!, here)];

    private static DocPage Page(string file, string root, string here) =>
        new(file, Names.Clean(IsBelow(here, file) ? System.IO.Path.GetRelativePath(here, file).Replace('\\', '/') : file), root);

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
        path.StartsWith(System.IO.Path.EndsInDirectorySeparator(folder) ? folder : folder + System.IO.Path.DirectorySeparatorChar, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    /// <summary>The full path of a picture that the page names; null for a place that it must not go to.</summary>
    internal string? Inside(string named) {
        if (named.StartsWith('/') || named.StartsWith('\\') || named.Contains('\0', StringComparison.Ordinal))
            return null;
        string target = System.IO.Path.GetFullPath(named.Replace('\\', '/'), System.IO.Path.GetDirectoryName(Path)!);
        if (!IsBelow(Root, target))
            return null;
        // A link on the way can lead out.
        for (string at = target; at.Length > Root.Length; at = System.IO.Path.GetDirectoryName(at)!) {
            if ((ReferenceEquals(at, target) ? (FileSystemInfo)new FileInfo(at) : new DirectoryInfo(at)).LinkTarget is not null)
                return null;
        }
        return target;
    }
}
