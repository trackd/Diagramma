using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Projects;

/// <summary>A package that a project asks for.</summary>
/// <param name="Name">Its id.</param>
/// <param name="Version">As it is written, in the project or in <c>Directory.Packages.props</c>; null when neither says it plainly.</param>
internal sealed record PackageNeed(string Name, string? Version);

/// <summary>What could not be read or followed.</summary>
/// <param name="File">The file that says it.</param>
/// <param name="Line">Its line there, from 1; 0 for the whole file.</param>
/// <param name="Text">What is wrong, for people.</param>
internal sealed record ProjectProblem(string File, int Line, string Text);

/// <summary>A project file.</summary>
/// <param name="Path">Its full path.</param>
/// <param name="Name">Its file name without the ending.</param>
/// <param name="Folder">The solution folder it stands in, such as <c>/src/</c>, or for a folder of projects the folder they are in; empty for none.</param>
/// <param name="IsListed">False for one that only another project names.</param>
internal sealed record ProjectFile(string Path, string Name, string Folder, bool IsListed) {
    /// <summary>The full paths of the projects it refers to.</summary>
    internal List<string> References { get; } = [];

    /// <summary>References that only MSBuild could follow, as they are written.</summary>
    internal List<string> Unresolved { get; } = [];

    internal List<PackageNeed> Packages { get; } = [];
}

/// <summary>
/// The projects of a solution or a folder and what they refer to, read from their files as they are: nothing is built or restored, and
/// conditions, properties and imported files are not looked at.
/// </summary>
internal sealed class ProjectGraph {
    internal ProjectGraph(string root, IReadOnlyList<ProjectFile> projects, IReadOnlyList<ProjectProblem> problems) => (Root, Projects, Problems) = (root, projects, problems);

    /// <summary>The folder that the solution is in, or the folder that was read.</summary>
    internal string Root { get; }

    /// <summary>In the order of the solution; the projects that only others name follow.</summary>
    internal IReadOnlyList<ProjectFile> Projects { get; }

    internal IReadOnlyList<ProjectProblem> Problems { get; }

    /// <summary>Reads a solution (<c>.slnx</c>, <c>.sln</c>), one project, or all projects below a folder.</summary>
    /// <exception cref="IOException">There is no such file, or it is no solution or project.</exception>
    internal static ProjectGraph Read(string path, CancellationToken cancellationToken = default) => new ProjectReader(cancellationToken).Read(path);

    /// <summary>A flowchart with a box for each project, an arrow to each that it refers to, and a group for each folder.</summary>
    internal FlowchartBuilder ToFlowchart(bool packages = false, DiagramDirection direction = DiagramDirection.TopToBottom) {
        // Two projects of one name are told apart by their paths.
        var twice = Projects.GroupBy(static project => project.Name, StringComparer.OrdinalIgnoreCase).Where(static group => group.Skip(1).Any()).Select(static group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = Projects.ToDictionary(static project => project.Path, project => twice.Contains(project.Name) ? Relative(project.Path) : project.Name, ProjectReader.Paths);
        FlowchartBuilder chart = MermaidDiagram.Flowchart(direction);
        AddFolder(chart, "");
        var outside = new List<string>();
        foreach (ProjectFile project in Projects.Where(static project => !project.IsListed)) {
            chart.Node(names[project.Path], names[project.Path]);
            outside.Add(names[project.Path]);
        }
        foreach (ProjectFile project in Projects) {
            foreach (string reference in project.References)
                chart.Edge(names[project.Path], names[reference]);
            foreach (string written in project.Unresolved) {
                string name = "unresolved " + written;
                chart.Node(name, written).Edge(names[project.Path], name, arrow: FlowchartArrow.Dotted);
                if (!outside.Contains(name))
                    outside.Add(name);
            }
        }
        if (packages) {
            var drawn = new HashSet<string>(StringComparer.Ordinal);
            foreach (ProjectFile project in Projects) {
                foreach (PackageNeed package in project.Packages) {
                    string label = package.Version is { } version ? $"{package.Name} {version}" : package.Name;
                    if (drawn.Add(label))
                        chart.Node("package " + label, label, FlowchartNodeShape.Stadium);
                    chart.Edge(names[project.Path], "package " + label);
                }
            }
        }
        if (outside.Count > 0)
            chart.Style(new() { Dashed = true }, [.. outside]);
        return chart;

        void AddFolder(FlowchartBuilder into, string folder) {
            foreach (ProjectFile project in Projects) {
                if (project.IsListed && project.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase))
                    into.Node(names[project.Path], names[project.Path]);
            }
            foreach (string below in Below(folder))
                into.Subgraph("folder " + below, below.TrimEnd('/').Split('/')[^1], group => AddFolder(group, below));
        }

        // The folders right in one, with a project in them or below them.
        IEnumerable<string> Below(string folder) => Projects.Where(static project => project.IsListed && project.Folder.Length > 0).Select(static project => project.Folder)
            .Where(known => known.Length > Math.Max(1, folder.Length) && known.StartsWith(folder.Length == 0 ? "/" : folder, StringComparison.OrdinalIgnoreCase))
            .Select(known => known[..(known.IndexOf('/', Math.Max(1, folder.Length)) + 1)]).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A path from <see cref="Root"/>, with <c>/</c> on every system.</summary>
    internal string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');
}
