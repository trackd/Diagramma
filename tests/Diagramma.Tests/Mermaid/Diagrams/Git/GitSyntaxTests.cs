using Diagramma.Mermaid;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Git;

public sealed class GitSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static GitDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<GitDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsCommandsInSourceOrder() {
        const string source = "gitGraph TB:\ncommit id: \"Alpha\" tag: \"v1.0\" type: HIGHLIGHT\nbranch \"feature/x\" order: 2\ncommit type: REVERSE\nswitch main\nmerge \"feature/x\" id: \"m\" tag: \"rel\"\nbranch other\ncommit id: \"c\"\ncherry-pick id: \"m\" parent: \"Alpha\" tag: \"picked\"\ncheckout main";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        GitDiagram diagram = Diagram(document);
        Assert.Equal("gitGraph", Text(document, diagram.KeywordSpan));
        Assert.Equal("TB", Text(document, diagram.DirectionSpan));
        Assert.Equal(DiagramDirection.TopToBottom, diagram.Direction);
        Assert.Contains(GitParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.GitCommit, SyntaxKind.GitBranch, SyntaxKind.GitCommit, SyntaxKind.GitCheckout, SyntaxKind.GitMerge, SyntaxKind.GitBranch, SyntaxKind.GitCommit, SyntaxKind.GitCherryPick, SyntaxKind.GitCheckout], Kinds(diagram.Node));
        List<GitCommit> commits = All<GitCommit>(document);
        Assert.Equal(["Alpha", "", "c"], commits.Select(commit => Text(document, commit.IdSpan)));
        Assert.Equal(["v1.0", "", ""], commits.Select(commit => Text(document, commit.TagSpan)));
        Assert.Equal([GitCommitType.Highlight, GitCommitType.Reverse, GitCommitType.Normal], commits.Select(commit => commit.Type));
        List<GitBranch> branches = All<GitBranch>(document);
        Assert.Equal(["feature/x", "other"], branches.Select(branch => branch.Name.ToString()));
        Assert.Equal([true, false], branches.Select(branch => branch.Order.HasValue));
        Assert.Equal(2, branches[0].Order);
        Assert.Equal([true, false], All<GitCheckout>(document).Select(checkout => checkout.IsSwitch));
        GitMerge merge = All<GitMerge>(document).Single();
        Assert.Equal("feature/x", merge.Name.ToString());
        Assert.Equal("m", Text(document, merge.IdSpan));
        GitCherryPick pick = All<GitCherryPick>(document).Single();
        Assert.Equal(["m", "Alpha", "picked"], [Text(document, pick.IdSpan), Text(document, pick.ParentSpan), Text(document, pick.TagSpan)]);
    }

    [Theory]
    [InlineData("gitGraph XX:", DiagnosticCode.UnexpectedToken)]
    [InlineData("gitGraph LR", DiagnosticCode.InvalidDirection)]
    [InlineData("gitGraph\nnonsense", DiagnosticCode.UnexpectedToken)]
    [InlineData("gitGraph\nbranch", DiagnosticCode.InvalidArguments)]
    [InlineData("gitGraph\ncheckout main extra", DiagnosticCode.UnexpectedToken)]
    [InlineData("gitGraph\ncommit id", DiagnosticCode.InvalidAttribute)]
    [InlineData("gitGraph\ncommit foo: bar", DiagnosticCode.InvalidAttribute)]
    [InlineData("gitGraph\ncommit order: 1", DiagnosticCode.InvalidAttribute)]
    [InlineData("gitGraph\ncommit parent: \"a\"", DiagnosticCode.InvalidAttribute)]
    [InlineData("gitGraph\nbranch dev id: \"x\"", DiagnosticCode.InvalidAttribute)]
    [InlineData("gitGraph\ncommit id: 'open", DiagnosticCode.UnterminatedString)]
    [InlineData("gitGraph\ncommit type: OTHER", DiagnosticCode.InvalidValue)]
    [InlineData("gitGraph\nbranch dev order: x", DiagnosticCode.InvalidValue)]
    [InlineData("gitGraph\ncherry-pick tag: \"x\"", DiagnosticCode.InvalidArguments)]
    public void MalformedStatements_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\ncommit id: \"later\"", GitParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", Text(document, All<GitCommit>(document).Last().IdSpan));
        Assert.False(MermaidDiagram.TryArrangeText(source + "\ncommit", out _));
    }

    [Theory]
    [InlineData("gitGraph", 80, "main")]
    [InlineData("gitGraph\ncommit", 15, "       1\n\nmain   ●\n\n1  0-9e3779b")]
    public void Layout_DrawsWithNoCommitAndAtAnyWidth(string source, int width, string cells) {
        // Mermaid 13's text drawing names the branches of a graph with no commit, and does not narrow to the width asked for.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, GitParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(GitLayout.Arrange(document, width, out TextScene? scene));
        Assert.Empty(Codes(document));
        Assert.Equal(cells, scene!.ToText());
    }

    [Theory]
    [InlineData("gitGraph\nbranch main", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("gitGraph\ncommit\nbranch a\nbranch a", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("gitGraph\ncommit\ncheckout missing", DiagnosticCode.InvalidIdentifier)]
    [InlineData("gitGraph\ncommit\nmerge missing", DiagnosticCode.InvalidIdentifier)]
    [InlineData("gitGraph\ncommit\nbranch dev\ncommit\nmerge dev", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\ncommit\nbranch dev\ncheckout main\nmerge dev", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\nbranch dev\ncheckout main\ncommit\nmerge dev", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\nbranch dev\ncommit\ncheckout main\nmerge dev", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\ncommit id: \"A\"\nbranch dev\ncommit\ncheckout main\nmerge dev id: \"A\"", DiagnosticCode.DuplicateIdentifier)]
    [InlineData("gitGraph\ncommit id: \"a\"\nbranch dev\ncherry-pick id: \"missing\"", DiagnosticCode.InvalidIdentifier)]
    [InlineData("gitGraph\ncommit id: \"a\"\nbranch dev\ncommit id: \"b\"\ncherry-pick id: \"b\"", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\ncommit id: \"a\"\ncherry-pick id: \"a\"", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\ncommit id: \"A\"\nbranch dev\ncommit\ncherry-pick id: \"A\" parent: \"Z\"", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\nbranch b\ncheckout main\ncommit id: \"A\"\ncheckout b\ncherry-pick id: \"A\"", DiagnosticCode.InvalidOperation)]
    [InlineData("gitGraph\ncherry-pick", DiagnosticCode.InvalidArguments)]
    public void MermaidsBuilderChecks_AreErrors_AndChangeNothing(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\ncheckout main\ncommit id: \"later\"", GitParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", Text(document, All<GitCommit>(document).Last().IdSpan));
    }

    [Fact]
    public void AMergeCommitNeedsAParent_ToBeCherryPicked() {
        const string body = "gitGraph\ncommit id: \"A\"\nbranch a\ncommit id: \"B\"\ncheckout main\ncommit id: \"C\"\nmerge a id: \"M\"\nbranch b\ncommit\n";
        using var context = new MermaidParserContext();
        Assert.Equal(DiagnosticCode.InvalidOperation, Assert.Single(Codes(context.ParseReused(body + "cherry-pick id: \"M\"", GitParser.Instance))));
        Assert.Equal(DiagnosticCode.InvalidOperation, Assert.Single(Codes(context.ParseReused(body + "cherry-pick id: \"M\" parent: \"A\"", GitParser.Instance))));
        Assert.Empty(Codes(context.ParseReused(body + "cherry-pick id: \"M\" parent: \"B\"", GitParser.Instance)));
        Assert.Empty(Codes(context.ParseReused(body + "cherry-pick id: \"M\" parent: \"C\"", GitParser.Instance)));
    }

    [Fact]
    public void ARepeatedCommitId_ReplacesTheCommit_WithAWarning() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("gitGraph\ncommit id: \"A\"\nbranch dev\ncommit id: \"A\"\ncheckout main\nmerge dev", GitParser.Instance);
        // `A` is now dev's commit, so main's head is a commit of dev: the merge would merge dev into itself.
        Assert.Equal([DiagnosticCode.GitCommitReplaced, DiagnosticCode.InvalidOperation], Codes(document));
    }

    [Theory]
    [InlineData("gitGraph commit", 1)]
    [InlineData("gitGraph:commit", 1)]
    [InlineData("gitGraph TB:\ncommit", 1)]
    [InlineData("gitGraph\nbranch 1.5\ncommit", 1)]
    [InlineData("gitGraph\nbranch commits\ncommit", 1)]
    [InlineData("gitGraph\nbranch \"\"\ncommit", 1)]
    [InlineData("gitGraph\ncommit id: \"a\\\"b\"\ncommit id: 'c'", 2)]
    [InlineData("gitGraph\ncommit \"m\" \"n\" msg: \"o\"", 1)]
    [InlineData("gitGraph\ncommit id: \"\"\ncommit id: \"\"", 2)]
    [InlineData("gitGraph\ncommit id: \"a\" id: \"b\" tag: \"x\" tag: \"y\" type: REVERSE type: HIGHLIGHT", 1)]
    [InlineData("gitGraph\ncommit %% note\n%% line\ncommit", 2)]
    public void StatementsFollowMermaidsTokens(string source, int commits) {
        using MermaidDocument document = Parse(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
        Assert.Equal(commits, All<GitCommit>(document).Count);
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Fact]
    public void TheLastIdWins_AndEveryTagIsKept() {
        using MermaidDocument document = Parse("gitGraph\ncommit id: \"a\" id: \"b\" tag: \"x\" tag: \"y\" type: REVERSE type: HIGHLIGHT");
        GitCommit commit = All<GitCommit>(document).Single();
        Assert.Equal("b", commit.Id.ToString());
        Assert.Equal("x", commit.Tag.ToString());
        Assert.Equal("y", All<GitTag>(document).Single().Text.ToString());
        Assert.Equal(GitCommitType.Highlight, commit.Type);
    }

    [Theory]
    [InlineData("gitGraph RL:\ncommit")]
    [InlineData("gitGraph LR\ncommit")]
    [InlineData("gitGraphx\ncommit")]
    [InlineData("gitGraph\ncommit; commit")]
    [InlineData("gitGraph\ncommit commit")]
    [InlineData("gitGraph\noptions\n{}\nend\ncommit")]
    [InlineData("gitGraph\ncommit type: normal")]
    [InlineData("gitGraph\ncommit msg: m")]
    [InlineData("gitGraph\nmerge main msg: \"m\"")]
    [InlineData("gitGraph\ncommit\nbranch LR")]
    [InlineData("gitGraph\ncommit\nbranch 123")]
    [InlineData("gitGraph\ncommit\nCommit")]
    public void OutsideMermaidsGrammar_IsAnError(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }

    [Fact]
    public void Layout_LimitsBranchesAndCommitsToTheSharedNodeLimit() {
        // The main branch, then a branch and a commit each: the last commit is one past the limit.
        string source = "gitGraph\n" + string.Concat(Enumerable.Range(0, MermaidLimits.MaxNodes / 2).Select(i => $"branch b{i}\ncommit\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, GitParser.Instance);
        Assert.False(GitLayout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("gitGraph LR:\ncommit id: \"root\"\n");
        for (int i = 0; i < 10; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"branch \"feature-{i}\" order: {i + 1}\ncommit id: \"f{i}\" tag: \"v{i}\"\ncommit type: HIGHLIGHT\n");
            builder.Append(CultureInfo.InvariantCulture, $"checkout main\nmerge \"feature-{i}\" id: \"m{i}\" type: REVERSE\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(21, All<GitCommit>(document).Count);
        Assert.Equal(10, All<GitMerge>(document).Count);
    }
}
