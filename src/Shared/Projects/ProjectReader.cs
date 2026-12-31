using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Diagramma.Projects;

/// <summary>Reads solutions and projects as text and XML.</summary>
internal sealed partial class ProjectReader(CancellationToken cancellationToken) {
    internal static readonly StringComparer Paths = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    private const int MaxProjects = 10_000, MaxLength = 32 * 1024 * 1024;
    // Visual Studio's type of a solution folder.
    private const string FolderType = "2150E333-8FDC-42A3-9474-1A3956D46DE8";

    private readonly List<ProjectProblem> _problems = [];
    private readonly Dictionary<string, Dictionary<string, string>> _versions = new(Paths);

    [GeneratedRegex(@"^\s*Project\(""\{(?<type>[^}""]*)\}""\)\s*=\s*""(?<name>[^""]*)""\s*,\s*""(?<path>[^""]*)""\s*,\s*""\{(?<id>[^}""]*)\}""", RegexOptions.CultureInvariant)]
    private static partial Regex SolutionProject { get; }

    [GeneratedRegex(@"^\s*\{(?<child>[^}]*)\}\s*=\s*\{(?<parent>[^}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Nesting { get; }

    internal ProjectGraph Read(string path) {
        path = Path.GetFullPath(path);
        if (Directory.Exists(path)) {
            string[] solutions = [.. Directory.EnumerateFiles(path).Where(static file => IsSolution(file)).Order(StringComparer.Ordinal)];
            if (solutions.Length > 1)
                throw new IOException($"There are several solutions here. Name one of them: {string.Join(", ", solutions.Select(Path.GetFileName))}.");
            if (solutions is not [var only])
                return Graph(path, Search(path));
            path = only;
        }
        if (!File.Exists(path))
            throw new FileNotFoundException($"There is no solution, project or folder '{path}'.");
        string root = Path.GetDirectoryName(path)!;
        List<ProjectFile> listed = Path.GetExtension(path).ToUpperInvariant() switch {
            ".SLNX" => ReadSlnx(path, root),
            ".SLN" => ReadSln(path, root),
            var ending when ending.EndsWith("PROJ", StringComparison.Ordinal) => [Listed(path, "")],
            _ => throw new IOException($"'{path}' is no solution (.slnx, .sln) and no project."),
        };
        return Graph(root, listed);
    }

    private static bool IsSolution(string file) => Path.GetExtension(file).ToUpperInvariant() is ".SLNX" or ".SLN";

    private static ProjectFile Listed(string path, string folder, bool isListed = true) => new(path, Path.GetFileNameWithoutExtension(path), folder, isListed);

    /// <summary>Reads the projects, and those that they lead to.</summary>
    private ProjectGraph Graph(string root, List<ProjectFile> listed) {
        var projects = new List<ProjectFile>();
        var known = new HashSet<string>(Paths);
        foreach (ProjectFile project in listed) {
            if (known.Add(project.Path))
                projects.Add(project);
        }
        if (projects.Count == 0)
            throw new IOException($"There are no projects in '{root}'.");
        for (int i = 0; i < projects.Count; i++) {
            cancellationToken.ThrowIfCancellationRequested();
            ReadProject(projects[i]);
            foreach (string reference in projects[i].References) {
                if (known.Add(reference))
                    projects.Add(Listed(reference, "", isListed: false));
            }
            if (projects.Count > MaxProjects)
                throw new IOException($"There are more than {MaxProjects} projects.");
        }
        return new(root, projects, _problems);
    }

    /// <summary>All projects below a folder, each in the group of the folder above its own.</summary>
    private List<ProjectFile> Search(string root) {
        var found = new List<ProjectFile>();
        var folders = new Stack<string>([root]);
        while (folders.TryPop(out string? folder)) {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (string file in Directory.EnumerateFiles(folder, "*.*proj").Order(StringComparer.Ordinal)) {
                string? above = Path.GetDirectoryName(folder);
                string group = Paths.Equals(folder, root) || above is null || Paths.Equals(above, root) ? "" : $"/{Path.GetRelativePath(root, above).Replace('\\', '/')}/";
                found.Add(Listed(file, group));
            }
            if (found.Count > MaxProjects)
                throw new IOException($"There are more than {MaxProjects} projects.");
            foreach (DirectoryInfo below in new DirectoryInfo(folder).EnumerateDirectories().OrderByDescending(static below => below.Name, StringComparer.Ordinal)) {
                // A link can lead back up.
                if (below.Name is not ("bin" or "obj" or "node_modules" or "packages") && !below.Name.StartsWith('.') && below.LinkTarget is null)
                    folders.Push(below.FullName);
            }
        }
        return found;
    }

    private List<ProjectFile> ReadSlnx(string path, string root) {
        var projects = new List<ProjectFile>();
        XElement solution = Load(path).Root!;
        foreach (XElement project in solution.Descendants().Where(static element => element.Name.LocalName == "Project")) {
            string folder = project.Parent is { Name.LocalName: "Folder" } parent ? (string?)parent.Attribute("Name") ?? "" : "";
            if ((string?)project.Attribute("Path") is { Length: > 0 } file)
                Add(projects, path, Line(project), root, file, folder.Length == 0 ? "" : $"/{folder.Trim('/')}/");
        }
        return projects;
    }

    private List<ProjectFile> ReadSln(string path, string root) {
        var found = new List<(string Id, string File, int Line)>();
        Dictionary<string, string> folders = new(StringComparer.OrdinalIgnoreCase), parents = new(StringComparer.OrdinalIgnoreCase);
        using Stream stream = Open(path);
        using var reader = new StreamReader(stream);
        bool isNesting = false;
        for (int line = 1; reader.ReadLine() is { } text; line++) {
            if (SolutionProject.Match(text) is { Success: true } project) {
                string id = project.Groups["id"].Value;
                if (project.Groups["type"].Value.Equals(FolderType, StringComparison.OrdinalIgnoreCase))
                    folders[id] = project.Groups["name"].Value.Replace('/', '_');
                else
                    found.Add((id, project.Groups["path"].Value, line));
            }
            else if (text.Contains("GlobalSection(NestedProjects)", StringComparison.Ordinal)) {
                isNesting = true;
            }
            else if (text.Contains("EndGlobalSection", StringComparison.Ordinal)) {
                isNesting = false;
            }
            else if (isNesting && Nesting.Match(text) is { Success: true } nesting) {
                parents[nesting.Groups["child"].Value] = nesting.Groups["parent"].Value;
            }
        }
        var projects = new List<ProjectFile>();
        foreach ((string id, string file, int line) in found) {
            string folder = "";
            // A folder that is in itself ends the way up.
            var passed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (string at = id; parents.TryGetValue(at, out string? parent) && folders.TryGetValue(parent, out string? name) && passed.Add(parent); at = parent)
                folder = $"/{name}{(folder.Length == 0 ? "/" : folder)}";
            Add(projects, path, line, root, file, folder);
        }
        return projects;
    }

    private void Add(List<ProjectFile> projects, string from, int line, string root, string file, string folder) {
        if (Resolve(root, file) is not { } full)
            _problems.Add(new(from, line, $"The project '{file}' cannot be followed."));
        else if (!File.Exists(full))
            _problems.Add(new(from, line, $"The project '{file}' is not there."));
        // A web site is a folder.
        else
            projects.Add(Listed(full, folder));
    }

    private void ReadProject(ProjectFile project) {
        XDocument document;
        try {
            document = Load(project.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException) {
            _problems.Add(new(project.Path, exception is XmlException xml ? xml.LineNumber : 0, $"The project cannot be read: {exception.Message}"));
            return;
        }
        string folder = Path.GetDirectoryName(project.Path)!;
        foreach (XElement item in document.Descendants()) {
            string kind = item.Name.LocalName;
            if (kind is not ("ProjectReference" or "PackageReference") || (string?)item.Attribute("Include") is not { } include)
                continue;
            foreach (string written in include.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
                if (kind == "PackageReference") {
                    var package = new PackageNeed(written, Version(item, written, folder));
                    if (!project.Packages.Contains(package))
                        project.Packages.Add(package);
                    continue;
                }
                string? full = Resolve(folder, written);
                if (full is not null && File.Exists(full)) {
                    if (!project.References.Contains(full, Paths))
                        project.References.Add(full);
                    continue;
                }
                if (!project.Unresolved.Contains(written))
                    project.Unresolved.Add(written);
                _problems.Add(new(project.Path, Line(item), full is null ? $"The reference '{written}' cannot be followed without MSBuild." : $"The reference '{written}' leads to no file."));
            }
        }
    }

    /// <summary>The full path of what a file names, or null for what only MSBuild knows. The network is never asked.</summary>
    private static string? Resolve(string folder, string written) {
        foreach (string here in (ReadOnlySpan<string>)["$(MSBuildThisFileDirectory)", "$(MSBuildProjectDirectory)"]) {
            if (written.StartsWith(here, StringComparison.OrdinalIgnoreCase))
                written = written[here.Length..].TrimStart('/', '\\');
        }
        written = written.Replace('\\', '/');
        if (written.StartsWith("//", StringComparison.Ordinal) || written.AsSpan().ContainsAny("$@%*?") || written.Contains("://", StringComparison.Ordinal))
            return null;
        try {
            return Path.GetFullPath(written, folder);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) {
            return null;
        }
    }

    private string? Version(XElement item, string package, string folder) {
        string? version = Value(item, "VersionOverride") ?? Value(item, "Version") ?? Central(folder).GetValueOrDefault(package);
        return version is null || version.Contains("$(", StringComparison.Ordinal) ? null : version;
    }

    private static string? Value(XElement item, string name) =>
        ((string?)item.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == name) ?? item.Elements().FirstOrDefault(element => element.Name.LocalName == name)?.Value)?.Trim() is { Length: > 0 } value
            ? value : null;

    /// <summary>The versions of the nearest <c>Directory.Packages.props</c> above a folder.</summary>
    private Dictionary<string, string> Central(string folder) {
        if (_versions.TryGetValue(folder, out Dictionary<string, string>? known))
            return known;
        string file = Path.Combine(folder, "Directory.Packages.props");
        if (!File.Exists(file))
            return _versions[folder] = Path.GetDirectoryName(folder) is { } above ? Central(above) : [];
        var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try {
            foreach (XElement item in Load(file).Descendants().Where(static item => item.Name.LocalName == "PackageVersion")) {
                if ((string?)item.Attribute("Include") is { } name && Value(item, "Version") is { } version)
                    versions[name.Trim()] = version;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException) {
            _problems.Add(new(file, exception is XmlException xml ? xml.LineNumber : 0, $"The versions cannot be read: {exception.Message}"));
        }
        return _versions[folder] = versions;
    }

    private static FileStream Open(string path) {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length <= MaxLength)
            return stream;
        stream.Dispose();
        throw new IOException($"'{path}' is larger than {MaxLength / 1024 / 1024} MB.");
    }

    private static XDocument Load(string path) {
        using Stream stream = Open(path);
        using var reader = XmlReader.Create(stream, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreProcessingInstructions = true });
        return XDocument.Load(reader, LoadOptions.SetLineInfo);
    }

    private static int Line(XElement element) => ((IXmlLineInfo)element).LineNumber;
}
