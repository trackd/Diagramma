using System.Buffers;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A git graph as C#: a branch is a lambda, which ends where the source checks out a branch around it.</summary>
internal sealed partial class CSharpGit(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly List<string> _open = [];
    private readonly HashSet<string> _commits = new(StringComparer.Ordinal);
    private readonly Stack<string> _orders = new();
    private string _main = "main";

    protected override string Factory {
        get {
            string direction = Model.Diagram.As<GitDiagram>().Direction is var way and not DiagramDirection.LeftToRight ? Of(way) : "";
            return $"{CSharpNames.GitGraph}({direction}{(_main == "main" ? "" : (direction.Length > 0 ? ", " : "") + Named(CSharpNames.MainBranch, Text(_main)))})";
        }
    }

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override bool Take(ConfigValue setting) {
        if (setting is not { Key: "gitGraph", Children: { } inner })
            return false;
        int found = inner.FindIndex(entry => entry.Key == "mainBranchName");
        if (found >= 0 && IsPlainName(inner[found].Text)) {
            _main = inner[found].Text;
            inner.RemoveAt(found);
        }
        return inner.Count == 0;
    }

    protected override void Write() {
        _open.Add(_main);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            string source = Model.Document.Source;
            switch (node.Kind) {
                case SyntaxKind.GitCommit: {
                    GitCommit commit = node.As<GitCommit>();
                    string id = Value(commit.IdSpan);
                    if (id.Length > 0 && !_commits.Add(id)) {
                        Code.Lost($"The id of a second commit {id}, of which Mermaid draws only the last one.");
                        id = "";
                    }
                    string tags = Tags(node, commit.TagSpan, !commit.TagSpan.IsEmpty);
                    Code.Call(CSharpNames.Commit, id.Length > 0 ? Text(id) : tags.StartsWith('[') ? "null" : null, tags,
                        commit.Type == GitCommitType.Normal ? null : Named(CSharpNames.KindArgument, Of(commit.Type)),
                        commit.MessageSpan.IsEmpty ? null : Named(CSharpNames.MessageArgument, Text(Value(commit.MessageSpan))));
                    break;
                }
                case SyntaxKind.GitBranch: {
                    GitBranch branch = node.As<GitBranch>();
                    Open(Name(branch.NameSpan), branch.Order);
                    break;
                }
                case SyntaxKind.GitCheckout: {
                    string name = Name(node.As<GitCheckout>().NameSpan);
                    int at = _open.LastIndexOf(name);
                    while (_open.Count > Math.Max(1, at + 1))
                        Close();
                    if (at < 0)
                        Open(name, null);
                    break;
                }
                case SyntaxKind.GitMerge: {
                    GitMerge merge = node.As<GitMerge>();
                    string id = Value(merge.IdSpan), tags = Tags(node, merge.TagSpan, !merge.TagSpan.IsEmpty);
                    _commits.Add(id);
                    Code.Call(CSharpNames.Merge, Text(Name(merge.NameSpan)), id.Length > 0 ? Text(id) : tags.StartsWith('[') ? "null" : null, tags,
                        merge.HasType ? Named(CSharpNames.KindArgument, Of(merge.Type)) : null);
                    break;
                }
                case SyntaxKind.GitCherryPick: {
                    GitCherryPick pick = node.As<GitCherryPick>();
                    Code.Call(CSharpNames.CherryPick, Text(Value(pick.IdSpan)), Tags(node, pick.TagSpan, pick.HasTag), pick.ParentSpan.IsEmpty ? null : Named(CSharpNames.ParentArgument, Text(Value(pick.ParentSpan))));
                    break;
                }
                default:
                    TryShared(node);
                    break;
            }

            string Tags(SyntaxNode statement, SourceSpan first, bool hasFirst) {
                var tags = new List<string>();
                if (hasFirst)
                    tags.Add(Text(Value(first)));
                foreach (GitTag tag in statement.Children<GitTag>())
                    tags.Add(Text(Value(tag.TextSpan)));
                return tags.Count switch {
                    0 => "",
                    1 => Named(CSharpNames.TagArgument, tags[0])!,
                    _ => $"[{string.Join(", ", tags)}]",
                };
            }

            string Name(SourceSpan span) {
                return span.Start > 0 && source[span.Start - 1] is '"' or '\'' ? Value(span) : span.Of(source).ToString();
            }
        }
        while (_open.Count > 1)
            Close();
    }

    private void Open(string name, int? order) {
        _open.Add(name);
        _orders.Push(order is { } place ? Named(CSharpNames.OrderArgument, CSharpText.Number(place))! : "");
        Code.Open(CSharpNames.Branch, "branch", Text(name));
    }

    private void Close() {
        _open.RemoveAt(_open.Count - 1);
        Code.Close(_orders.Pop());
    }

    /// <summary>A text in quotes, where only entity codes and backslashes are read: a tag stays, and a line break is a blank.</summary>
    private string Value(SourceSpan span) => Escaped(span.Of(Model.Document.Source), readsTags: false);

    // ^[A-Za-z_]([-./A-Za-z0-9_]*[-A-Za-z0-9_])?$
    private static bool IsPlainName(ReadOnlySpan<char> name) =>
        name is [not ('.' or '/' or '-' or (>= '0' and <= '9')), .., not ('.' or '/')] or [(>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or '_'] && !name.ContainsAnyExcept(s_nameCharacters);

    private static readonly SearchValues<char> s_nameCharacters = SearchValues.Create("-./0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");
}
