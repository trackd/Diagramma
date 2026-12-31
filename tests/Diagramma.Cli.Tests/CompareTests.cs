using Diagramma.Mermaid;

namespace Diagramma.Cli.Tests;

public sealed class CompareTests : IDisposable {
    private const string After = "flowchart LR\nA[Cart] --> B[Paid by card]\nB --> C[Sent]\n";
    private readonly Folder _folder = new();
    private readonly string _old, _new;

    public CompareTests() {
        (_old, _new) = (_folder.Write("old.mmd", Folder.Flow + "A --> D[Lost]\n"), _folder.Write("new.mmd", After));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void WithoutAnOutput_TheChangesAreListedWithTheirPlaces() {
        Result run = Folder.Run("compare", _old, _new);
        Assert.Equal((0, ""), (run.Code, run.Error));
        Assert.Equal($"{_new}(2,13): Changed Element Paid by card\n{_old}(3,7): Removed Element Lost\n{_old}(3,1): Removed Link Cart --> Lost\n"
            + $"{_new}(3,7): Added Element Sent\n{_new}(3,1): Added Link Paid by card --> Sent\n", run.Output);
        Assert.Equal("No changes.\n", Folder.Run("compare", _new, _new).Output);
    }

    [Fact]
    public void ExitCode_SaysWhetherSomethingChanged() {
        Assert.Equal((1, 0), (Folder.Run("compare", _old, _new, "--exit-code").Code, Folder.Run("compare", _new, _new, "--exit-code").Code));
        Assert.Equal((1, 0), (Folder.Run("compare", _old, _new, "-e", "txt", "--exit-code").Code, Folder.Run("compare", _new, _new, "-e", "txt", "--exit-code").Code));
    }

    [Fact]
    public void AFile_GetsTheDrawing() {
        Result run = Folder.Run("compare", _old, _new, "-o", _folder["a.svg"]);
        Assert.Equal((0, "", _folder["a.svg"] + "\n"), (run.Code, run.Error, run.Output));
        Assert.Equal(MermaidDiagram.Compare(File.ReadAllText(_old), After).ToSvg(), _folder.Read("a.svg"));
        Assert.Equal(0, Folder.Run("compare", _old, _new, "-o", _folder["a.png"], "-t", "dark").Code);
        Assert.True(_folder.Has("a.png"));
        Assert.Contains("\u2212 Lost", Folder.Run("compare", _old, _new, "-e", "txt").Output, StringComparison.Ordinal);
    }

    [Fact]
    public void OneCanBePipedInOrBeAPicture() {
        Assert.Equal(0, Folder.Run(_old, "-o", _folder["old.svg"]).Code);
        string expected = Folder.Run("compare", _old, _new, "-e", "txt").Output;
        Assert.Equal(expected, Folder.Run("compare", _folder["old.svg"], _new, "-e", "txt").Output);
        Assert.Equal(expected, Folder.RunWith(File.ReadAllText(_old), false, "compare", "-", _new, "-e", "txt").Output);
    }

    [Fact]
    public void WhatIsNotDrawn_IsSaid() {
        string before = _folder.Write("a.mmd", "pie\n\"Dogs\" : 3\n\"Fish\" : 1\n"), after = _folder.Write("b.mmd", "pie\n\"Dogs\" : 3\n");
        Result run = Folder.Run("compare", before, after, "-o", _folder["a.svg"]);
        Assert.Equal((0, $"{after}: warning: What was removed is not in the picture: Fish\n"), (run.Code, run.Error));
        Assert.Equal("", Folder.Run("compare", after, before, "-o", _folder["a.svg"]).Error);
    }

    [Fact]
    public void AMistake_NamesItsFile() {
        string bad = _folder.Write("bad.mmd", "flowchart LR\nA --> [\n");
        foreach ((string before, string after) in new[] { (bad, _new), (_old, bad) }) {
            Result run = Folder.Run("compare", before, after, "-o", _folder["a.svg"]);
            Assert.Equal(1, run.Code);
            Assert.StartsWith(bad + "(2,", run.Error, StringComparison.Ordinal);
            Assert.False(_folder.Has("a.svg"));
        }
    }

    [Fact]
    public void Settings_AreForBoth() {
        string config = _folder.Write("c.json", "{ \"theme\": \"forest\" }");
        Result run = Folder.Run("compare", _old, _new, "-c", config, "-o", "-", "-e", "svg");
        Assert.Equal(0, run.Code);
        Assert.NotEqual(Folder.Run("compare", _old, _new, "-o", "-", "-e", "svg").Output, run.Output);
    }

    [Fact]
    public void WrongArguments_AreSaid() {
        string other = _folder.Write("pie.mmd", "pie\n\"a\" : 1\n");
        Assert.Equal(2, Folder.Run("compare", _old).Code);
        Assert.Equal(2, Folder.Run("compare", "-", "-").Code);
        Assert.Equal(2, Folder.Run("compare", _old, _folder.Write("a.md", "text")).Code);
        Assert.Equal(2, Folder.Run("compare", _old, _new, "--no-source").Code);
        Assert.Contains("another type", Folder.Run("compare", _old, other).Error, StringComparison.Ordinal);
        Assert.StartsWith("Says or draws", Folder.Run("compare", "--help").Output, StringComparison.Ordinal);
    }
}
