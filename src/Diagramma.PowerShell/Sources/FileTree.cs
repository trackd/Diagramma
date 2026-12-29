using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Files and folders as a tree or a treemap: those that were given, and what is in the folders down to a depth.</summary>
internal sealed class FileTree {
    private sealed class Entry(FileSystemInfo item, int level) {
        internal FileSystemInfo Item { get; } = item;
        internal int Level { get; } = level;
        internal List<Entry> Children { get; } = [];
        internal string Name { get; set; } = item.Name;
        internal bool IsFolder => Item is DirectoryInfo;
        // A link to a folder is shown and never followed, so there is no way round in a circle.
        internal bool IsOpen => IsFolder && Item.LinkTarget is null;
    }

    private static readonly StringComparer s_paths = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    private readonly List<Entry> _top = [];
    private readonly EnumerationOptions _options;
    private readonly CancellationToken _stop;

    /// <summary>How many files and folders were seen and are not in the tree.</summary>
    internal int LeftOut { get; private set; }

    /// <summary>How many links to folders were not followed.</summary>
    internal int Links { get; private set; }

    internal FileTree(IReadOnlyList<FileSystemInfo> items, int depth, int first, bool isHiddenShown, Action<FileSystemInfo, Exception> fail, CancellationToken stop) {
        _stop = stop;
        _options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = isHiddenShown ? 0 : FileAttributes.Hidden | FileAttributes.System };
        var known = new Dictionary<string, Entry>(s_paths);
        var queue = new Queue<Entry>();
        foreach (FileSystemInfo item in items) {
            string path = PathOf(item);
            if (known.ContainsKey(path))
                continue;
            if (known.Count == first) {
                LeftOut++;
                continue;
            }
            var entry = new Entry(item, 0);
            known.Add(path, entry);
            queue.Enqueue(entry);
        }
        foreach ((string path, Entry entry) in known.ToArray()) {
            if (Above(path, known) is { } parent) {
                parent.Entry.Children.Add(entry);
                entry.Name = Relative(parent.Path, path);
            }
            else
                _top.Add(entry);
        }
        NameTop();

        while (depth > 0 && queue.TryDequeue(out Entry? folder)) {
            stop.ThrowIfCancellationRequested();
            if (!folder.IsFolder || folder.Level >= depth)
                continue;
            if (!folder.IsOpen) {
                Links++;
                continue;
            }
            foreach (FileSystemInfo item in Read(folder, fail)) {
                string path = PathOf(item);
                if (known.ContainsKey(path))
                    continue;
                if (known.Count >= first) {
                    LeftOut++;
                    continue;
                }
                var entry = new Entry(item, folder.Level + 1);
                known.Add(path, entry);
                folder.Children.Add(entry);
                queue.Enqueue(entry);
            }
        }
    }

    private FileSystemInfo[] Read(Entry folder, Action<FileSystemInfo, Exception> fail) {
        try {
            return [.. ((DirectoryInfo)folder.Item).EnumerateFileSystemInfos("*", _options).OrderBy(item => item is FileInfo).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException) {
            fail(folder.Item, exception);
            return [];
        }
    }

    private static string PathOf(FileSystemInfo item) => Path.TrimEndingDirectorySeparator(item.FullName);

    private static string Relative(string folder, string path) => Path.GetRelativePath(folder, path).Replace('\\', '/');

    private static (string Path, Entry Entry)? Above(string path, Dictionary<string, Entry> known) {
        for (string? folder = Path.GetDirectoryName(path); folder is not null; folder = Path.GetDirectoryName(folder)) {
            if (known.TryGetValue(Path.TrimEndingDirectorySeparator(folder), out Entry? entry))
                return (folder, entry);
        }
        return null;
    }

    /// <summary>Several at the top, of different folders, are named from the folder that they share.</summary>
    private void NameTop() {
        string? shared = null;
        bool isFirst = true;
        foreach (Entry entry in _top) {
            string? folder = Path.GetDirectoryName(PathOf(entry.Item));
            shared = isFirst ? folder : Shared(shared, folder);
            isFirst = false;
        }
        foreach (Entry entry in _top)
            entry.Name = shared is null ? entry.Item.FullName.Replace('\\', '/') : Relative(shared, PathOf(entry.Item));
    }

    private static string? Shared(string? one, string? other) {
        for (string? folder = one; folder is not null; folder = Path.GetDirectoryName(folder)) {
            for (string? up = other; up is not null; up = Path.GetDirectoryName(up)) {
                if (s_paths.Equals(folder, up))
                    return folder;
            }
        }
        return null;
    }

    internal void Draw(TreeViewBuilder builder) {
        foreach (Entry entry in _top)
            Draw(builder, entry);

        static void Draw(TreeViewBuilder into, Entry entry) {
            if (!entry.IsFolder) {
                into.File(entry.Name);
                return;
            }
            TreeViewBuilder folder = into.InFolder(entry.Name);
            foreach (Entry child in entry.Children)
                Draw(folder, child);
        }
    }

    internal void Draw(TreemapBuilder builder) {
        foreach (Entry entry in _top)
            Draw(builder, entry);

        void Draw(TreemapBuilder into, Entry entry) {
            if (entry.Children.Count == 0) {
                into.Leaf(entry.Name, entry.Item is FileInfo file ? Length(file) : entry.IsOpen ? Total((DirectoryInfo)entry.Item) : 0);
                return;
            }
            TreemapBuilder folder = into.InGroup(entry.Name);
            foreach (Entry child in entry.Children)
                Draw(folder, child);
        }
    }

    private static long Length(FileInfo file) {
        try {
            return file.Length;
        }
        catch (IOException) {
            // It is gone since.
            return 0;
        }
    }

    /// <summary>What is in a folder that is not opened further, so that its box has its size.</summary>
    private long Total(DirectoryInfo folder) {
        long total = 0;
        // The attributes to skip are for what is shown; a size counts everything but links.
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try {
            foreach (FileInfo file in folder.EnumerateFiles("*", options)) {
                _stop.ThrowIfCancellationRequested();
                total += Length(file);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // What could be read counts.
        }
        return total;
    }
}
