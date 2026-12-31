using Diagramma.Mermaid;

namespace Diagramma.Cli.Tests;

public sealed class DocsTests : IDisposable {
    private const string Block = "```mermaid\nflowchart LR\nA --> B\n```\n";
    private readonly Folder _folder = new();

    public void Dispose() => _folder.Dispose();

    private Result Docs(params string[] args) => Folder.Run(["docs", _folder.Root, .. args]);

    [Theory]
    [InlineData("![Flow](images/flow.svg)\n" + Block)]
    [InlineData("![Flow](images/flow.svg)\n\n<details><summary>Source</summary>\n\n" + Block + "\n</details>\n")]
    [InlineData("![Flow](<images/flow.svg> \"A title\")\n<details open>\n<summary>Source</summary>\n\n" + Block)]
    [InlineData("[![Fl\\]ow](./images/flow.svg)](https://example.org/)\n" + Block)]
    [InlineData("- ![Flow](images/flow.svg)\n\n  ```mermaid\n  flowchart LR\n  A --> B\n  ```\n")]
    [InlineData("> ![Flow](images/flow.svg)\n>\n> ```mermaid\n> flowchart LR\n> A --> B\n> ```\n")]
    public void TheImageRightAbove_IsDrawn(string page) {
        _folder.Write("page.md", page);
        Result check = Docs("--check");
        Assert.Equal(1, check.Code);
        Assert.Contains("is missing", check.Error, StringComparison.Ordinal);
        Assert.False(_folder.Has("images/flow.svg"));

        Result run = Docs();
        Assert.Equal((0, ""), (run.Code, run.Error));
        Assert.EndsWith("1 file, 1 diagram, 1 picture written.\n", run.Output, StringComparison.Ordinal);
        Assert.StartsWith("<svg", _folder.Read("images/flow.svg"), StringComparison.Ordinal);
        Assert.Equal(page, _folder.Read("page.md"));
        check = Docs("--check");
        Assert.Equal((0, "", "1 file, 1 diagram, all up to date.\n"), (check.Code, check.Error, check.Output));
        Assert.EndsWith("0 pictures written.\n", Docs().Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("![a](a.svg)\ntext\n" + Block)]
    [InlineData("![a](https://example.org/a.svg)\n" + Block)]
    [InlineData("![a](a.jpg)\n" + Block)]
    [InlineData("see ![a](a.svg)\n" + Block)]
    [InlineData("![a](a.svg)\n```text\nx\n```\n" + Block)]
    [InlineData("```text\n![a](a.svg)\n```\n" + Block)]
    [InlineData(Block + "![a](a.svg)\n")]
    public void AnyOtherImage_IsLeftAlone(string page) {
        _folder.Write("page.md", page);
        Assert.Equal((0, ""), (Docs().Code, Docs().Error));
        Assert.Equal(["page.md"], Directory.GetFiles(_folder.Root).Select(Path.GetFileName));
    }

    [Fact]
    public void AChangedDiagram_MakesItsPictureOld() {
        _folder.Write("a/page.md", "![a](flow.png)\n" + Block);
        Assert.Equal(0, Docs().Code);
        _folder.Write("a/page.md", "![a](flow.png)\n" + Block.Replace("B", "C", StringComparison.Ordinal));
        Result check = Docs("--check");
        Assert.Equal(1, check.Code);
        Assert.EndsWith("page.md(1,1): error: The picture 'flow.png' is older than its diagram. diagramma docs draws it again.\n", check.Error, StringComparison.Ordinal);
        Assert.Equal(0, Docs().Code);
        Assert.Equal(0, Docs("--check").Code);
    }

    [Fact]
    public void GitsLineEnds_AreNoChange() {
        _folder.Write("page.md", "![a](a.svg)\n" + Block);
        Docs();
        _folder.Write("a.svg", _folder.Read("a.svg").Replace("\n", "\r\n", StringComparison.Ordinal));
        Assert.Equal(0, Docs("--check").Code);
        _folder.Write("a.svg", _folder.Read("a.svg").Replace("<svg", "<svg ", StringComparison.Ordinal));
        Assert.Equal(1, Docs("--check").Code);
    }

    [Theory]
    [InlineData("a.svg")]
    [InlineData("a.png")]
    public void ThePicture_HoldsItsText_SoAChangedCommentMakesItOld(string name) {
        string page = $"![a]({name})\n" + Block;
        _folder.Write("page.md", page.Replace("\n", "\r\n", StringComparison.Ordinal));
        Docs();
        Assert.True(MermaidDiagram.TryReadSource(File.ReadAllBytes(_folder[name]), out string? source));
        Assert.DoesNotContain('\r', source);
        _folder.Write("page.md", page);
        Assert.Equal(0, Docs("--check").Code);
        _folder.Write("page.md", page.Replace("\n```\n", "\n%% new\n```\n", StringComparison.Ordinal));
        Assert.Equal(1, Docs("--check").Code);
        Docs();
        Assert.Equal(0, Docs("--check").Code);
    }

    [Theory]
    [InlineData("a.svg")]
    [InlineData("a.png")]
    public void SomebodyElsesPicture_IsNotReplaced(string name) {
        _folder.Write("page.md", $"![a]({name})\n" + Block);
        _folder.Write(name, "drawn by hand");
        Result run = Docs();
        Assert.Equal(1, run.Code);
        Assert.Contains("--force", run.Error, StringComparison.Ordinal);
        Assert.Equal("drawn by hand", _folder.Read(name));
        Assert.Equal(0, Docs("--force").Code);
        Assert.Equal(0, Docs("--check").Code);
    }

    [Theory]
    [InlineData("../out.svg")]
    [InlineData("a/../../out.svg")]
    [InlineData("%2e%2e/out.svg")]
    [InlineData("/out.svg")]
    [InlineData("..%5cout.svg")]
    public void NothingIsWrittenOutsideTheFolder(string target) {
        string docs = Path.GetDirectoryName(_folder.Write("docs/page.md", $"![a]({target})\n" + Block))!;
        Result run = Folder.Run("docs", docs);
        Assert.Equal(1, run.Code);
        Assert.Contains("must be named from the Markdown file", run.Error, StringComparison.Ordinal);
        Assert.Equal(["page.md"], Directory.GetFiles(_folder.Root, "*", SearchOption.AllDirectories).Select(Path.GetFileName));
    }

    [Fact]
    public void ALink_IsNoWayOut() {
        Directory.CreateDirectory(_folder["outside"]);
        string docs = Path.GetDirectoryName(_folder.Write("docs/page.md", "![a](images/a.svg)\n" + Block))!;
        try {
            Directory.CreateSymbolicLink(_folder["docs/images"], _folder["outside"]);
        }
        catch (IOException) {
            return; // Windows allows links only to some
        }
        Assert.Equal(1, Folder.Run("docs", docs).Code);
        Assert.Empty(Directory.GetFiles(_folder["outside"]));
    }

    [Fact]
    public void AMistake_IsSaidWithItsPlace() {
        _folder.Write("page.md", "text\n\n```mermaid\nflowchart LR\nA[x --> B\n```\n");
        Result run = Docs("--check");
        Assert.Equal(1, run.Code);
        Assert.Contains("page.md(5,2): error DGM102: ", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void OnePictureForTwoDiagrams_IsAMistake() {
        _folder.Write("a.md", "![a](a.svg)\n" + Block);
        _folder.Write("b.md", "![a](a.svg)\n" + Block);
        Assert.Equal(0, Docs().Code);
        _folder.Write("b.md", "![a](a.svg)\n" + Block.Replace("B", "C", StringComparison.Ordinal));
        Assert.Contains("shows another diagram already", Docs().Error, StringComparison.Ordinal);
    }

    [Fact]
    public void APictureThatLostItsDiagram_IsSaid() {
        _folder.Write("page.md", "![a](a.svg)\n" + Block);
        Docs();
        _folder.Write("page.md", "![a](a.svg)\n\nNew text.\n\n" + Block);
        Result run = Docs(), check = Docs("--check");
        Assert.Equal((0, 1), (run.Code, check.Code));
        Assert.Contains("(1,1): warning: The picture 'a.svg' is no longer drawn", run.Error, StringComparison.Ordinal);
        Assert.Contains("(1,1): error: The picture 'a.svg' is no longer drawn", check.Error, StringComparison.Ordinal);
        // Another page draws it, so this one only shows it.
        _folder.Write("other.md", "![a](a.svg)\n" + Block);
        Assert.Equal((0, ""), (Docs("--check").Code, Docs("--check").Error));
    }

    [Fact]
    public void APicture_IsTheSameOnEveryDay() {
        _folder.Write("page.md", $"![a](a.svg)\n```mermaid\ngantt\ndateFormat YYYY-MM-DD\nBuild :{DateTime.Now.AddDays(-5):yyyy-MM-dd}, 10d\n```\n");
        Assert.Equal(0, Docs().Code);
        string today = Folder.RunWith(_folder.Read("page.md").Split("mermaid\n")[1].Split("```")[0], false, "-", "-e", "svg").Output;
        Assert.NotEqual(today, _folder.Read("a.svg").Replace("<!-- diagramma docs -->\n", "", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSameOptions_AreNeededForACheck() {
        _folder.Write("page.md", "![a](a.svg)\n" + Block);
        Assert.Equal(0, Docs("-t", "dark").Code);
        Assert.Equal(0, Docs("-t", "dark", "--check").Code);
        Assert.Equal(1, Docs("--check").Code);
    }

    [Fact]
    public void WrongArguments_AreRefused() {
        Assert.Equal(2, Folder.Run("docs").Code);
        Assert.Equal(2, Folder.Run("docs", _folder["nosuch"]).Code);
        Assert.Equal(2, Folder.Run("docs", _folder.Write("a.txt", "")).Code);
        Assert.Equal(2, Docs("-o", "x").Code);
    }
}
