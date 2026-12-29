#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/GitGraph.cs [file]   a git graph: a release branch, and a log of commits from many branches
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Git;

// As `git log` might tell it, the oldest first.
(string Branch, string Commit, string? Tag)[] log = [
    ("main", "start", null), ("search", "index", null), ("main", "fix typo", null), ("search", "ranking", null), ("main", "faster start", "v1.1"),
];

var main = MermaidDiagram.GitGraph();
foreach (var (branch, commit, tag) in log)
    main.InBranch(branch).Commit(commit, tag); // the branch starts where main is, or goes on

main.Merge("search", "add search", tag: "v2.0")
    .Branch("release-1.1", release => release
        .Commit("fix crash", tag: "v1.1.1", kind: GitCommitType.Highlight))
    .CherryPick("fix crash") // on main again: a lambda ends the branch
    .Commit("next");

File.WriteAllText(args.Length > 0 ? args[0] : "gitgraph.svg", main.ToSvg());
Console.WriteLine(main.ToMermaid());
