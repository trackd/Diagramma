using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Git;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>Commits go to the branch they are called on, in the order of the calls, and what Mermaid would refuse is an error of the call.</summary>
public sealed class GitGraphBuilderTests {
    [Fact]
    public void AfterABranchLambda_TheChainIsOnTheFirstBranchAgain() {
        var graph = MermaidDiagram.GitGraph()
            .Commit("init")
            .Branch("develop", develop => develop.Commit("work", tag: "v0.1").Commit(kind: GitCommitType.Highlight))
            .Merge("develop", "merged", tag: "v1.0")
            .Branch("hotfix", hotfix => hotfix.CherryPick("work").Commit("fix", ["a", "b"], message: "say \"hi\""));
        Assert.Equal("""
            gitGraph
            commit id: "init"
            branch develop
            commit id: "work" tag: "v0.1"
            commit type: HIGHLIGHT
            checkout main
            merge develop id: "merged" tag: "v1.0"
            branch hotfix
            cherry-pick id: "work"
            commit id: "fix" tag: "a" tag: "b" msg: "say #quot;hi#quot;"

            """.ReplaceLineEndings("\n"), graph.ToMermaid());
        Assert.Equal(4, GeneratedDiagram.All<GitCommit>(graph).Count);
    }

    [Fact]
    public void BranchesInVariables_AreCheckedOutWhenTheyChange() {
        var main = MermaidDiagram.GitGraph(DiagramDirection.TopToBottom).Commit("init");
        GitGraphBuilder develop = main.InBranch("develop", order: 2).Commit("work"), feature = develop.InBranch("feature/x 1").Commit("try");
        main.Commit("fix");
        develop.Merge("feature/x 1", kind: GitCommitType.Normal);
        feature.CherryPick("fix", tag: "", parent: "init");
        develop.CherryPick("fix", ["one", "two"]).Merge("main", "sync", ["x", "y"], GitCommitType.Reverse);
        feature.CherryPick("sync", parent: "fix");
        Assert.Same(develop, main.InBranch("develop"));
        Assert.Same(main, feature.InBranch("main"));
        main.Merge("develop");
        Assert.Equal("""
            gitGraph TB:
            commit id: "init"
            branch develop order: 2
            commit id: "work"
            branch "feature/x 1"
            commit id: "try"
            checkout main
            commit id: "fix"
            checkout develop
            merge "feature/x 1" type: NORMAL
            checkout "feature/x 1"
            cherry-pick id: "fix" parent: "init" tag: ""
            checkout develop
            cherry-pick id: "fix" tag: "one" tag: "two"
            merge main id: "sync" tag: "x" tag: "y" type: REVERSE
            checkout "feature/x 1"
            cherry-pick id: "sync" parent: "fix"
            checkout main
            merge develop

            """.ReplaceLineEndings("\n"), main.ToMermaid());
        GeneratedDiagram.Parse(main);
    }

    [Fact]
    public void AnotherFirstBranch_IsASettingOfTheSource() {
        var graph = MermaidDiagram.GitGraph(mainBranch: "trunk").Commit("a").Branch("commit", b => b.Commits("b", "c")).Commit("d");
        Assert.Equal("gitGraph\n%%{init: {\"gitGraph\": {\"mainBranchName\": \"trunk\"}}}%%\ncommit id: \"a\"\nbranch \"commit\"\ncommit id: \"b\"\ncommit id: \"c\"\ncheckout trunk\ncommit id: \"d\"\n", graph.ToMermaid());
        Assert.Contains("trunk", GeneratedDiagram.DrawnText(graph), StringComparison.Ordinal);
        graph.Clear();
        Assert.Contains("trunk", GeneratedDiagram.DrawnText(graph.Commit("a")), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => MermaidDiagram.GitGraph(mainBranch: "a\"b"));
    }

    [Fact]
    public void Commits_TakeAList() {
        (string Id, string? Version)[] log = [("a", null), ("b", "v1")];
        Assert.Equal("gitGraph\ncommit id: \"a\"\ncommit id: \"b\" tag: \"v1\"\n", MermaidDiagram.GitGraph().Commits(log, item => item.Id, item => item.Version).ToMermaid());
    }

    [Fact]
    public void WhatMermaidWouldRefuse_IsAnErrorOfTheCall() {
        var main = MermaidDiagram.GitGraph();
        Assert.Throws<InvalidOperationException>(() => main.Merge("main"));
        GitGraphBuilder develop = main.InBranch("develop");
        Assert.Throws<InvalidOperationException>(() => main.Merge("develop"));
        main.Commit("a");
        Assert.Throws<InvalidOperationException>(() => main.Merge("develop"));
        Assert.Throws<InvalidOperationException>(() => develop.CherryPick("a"));
        GitGraphBuilder fresh = main.InBranch("fresh");
        Assert.Throws<InvalidOperationException>(() => fresh.Merge("main"));
        main.Commit("b");
        Assert.Throws<InvalidOperationException>(() => fresh.Merge("main"));
        fresh.Commit("c").Merge("main", "d");
        Assert.Contains("did you mean 'develop'", Assert.Throws<ArgumentException>(() => main.Merge("devlop")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => main.CherryPick("nothing"));
        Assert.Throws<InvalidOperationException>(() => main.CherryPick("a"));
        Assert.Contains("merge", Assert.Throws<ArgumentException>(() => main.CherryPick("d")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => main.CherryPick("d", parent: "a"));
        Assert.Throws<ArgumentException>(() => main.Commit("a"));
        Assert.Throws<ArgumentException>(() => main.InBranch("develop", order: 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.GitGraph(DiagramDirection.RightToLeft));
        main.CherryPick("d", parent: "b");
        GeneratedDiagram.Parse(main);
        Assert.Throws<InvalidOperationException>(fresh.Clear);
        main.Clear();
        Assert.Throws<InvalidOperationException>(() => fresh.Commit("x"));
        Assert.Equal("gitGraph\ncommit id: \"a\"\n", main.Commit("a").ToMermaid());
    }
}
