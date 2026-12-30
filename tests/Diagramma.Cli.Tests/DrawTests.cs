using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.Cli.Tests;

public sealed class DrawTests : IDisposable {
    private readonly Folder _folder = new();
    private readonly string _flow;

    public DrawTests() => _flow = _folder.Write("flow.mmd", Folder.Flow);

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("a.svg", "<svg ")]
    [InlineData("a.png", "\uFFFDPNG")]
    [InlineData("a.txt", "┌")]
    public void TheEnding_NamesTheFormat(string name, string start) {
        Result run = Folder.Run(_flow, "-o", _folder[name]);
        Assert.Equal((0, "", _folder[name] + "\n"), (run.Code, run.Error, run.Output));
        Assert.StartsWith(start, _folder.Read(name), StringComparison.Ordinal);
    }

    [Fact]
    public void AnSvg_IsTheLibrarysOwn() {
        Folder.Run(_flow, "-o", _folder["a.svg"]);
        Assert.Equal(MermaidDiagram.ToSvg(Folder.Flow), _folder.Read("a.svg"));
    }

    [Theory]
    [InlineData("a.svg")]
    [InlineData("a.png")]
    public void APictureWithItsSource_IsAnInput(string picture) {
        Assert.Equal(0, Folder.Run(_flow, "-o", _folder[picture]).Code);
        Assert.Equal(Folder.Run(_flow).Output, Folder.Run(_folder[picture]).Output);
        Assert.Equal(0, Folder.Run(_folder[picture], "-o", _folder["back.mmd"]).Code);
        Assert.Equal(Folder.Flow, _folder.Read("back.mmd"));
    }

    [Fact]
    public void APictureWithoutItsSource_IsRefused() {
        Folder.Run(_flow, "-o", _folder["a.svg"], "--no-source");
        Assert.DoesNotContain("<metadata>", _folder.Read("a.svg"), StringComparison.Ordinal);
        Result result = Folder.Run(_folder["a.svg"]);
        Assert.Equal(2, result.Code);
        Assert.Contains("--no-source", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAnOutput_TheTerminalGetsText() {
        Result piped = Folder.Run(_flow), seen = Folder.RunWith(null, true, _flow);
        Assert.Contains("│ Cart │", piped.Output, StringComparison.Ordinal);
        Assert.Equal(0, piped.Code);
        Assert.False(_folder.Has("flow.mmd.svg"));
        // The tests' own terminal may show pictures.
        Assert.Equal(0, seen.Code);
    }

    [Fact]
    public void BehindDashI_TheFileIsNamedAsMmdcDoes() {
        Assert.Equal(0, Folder.Run("-i", _flow).Code);
        Assert.StartsWith("<svg", _folder.Read("flow.mmd.svg"), StringComparison.Ordinal);
        Assert.Equal(0, Folder.Run("-i", _flow, "-e", "png", "-q").Code);
        Assert.True(_folder.Has("flow.mmd.png"));
        Assert.StartsWith("<svg", Folder.Run("-i", _flow, "-o", "-").Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("-e", "txt")]
    public void WhatIsPipedIn_IsRead(params string[] args) => Assert.Contains("Cart", Folder.RunWith(Folder.Flow, false, args).Output, StringComparison.Ordinal);

    [Fact]
    public void WithoutAWord_TheHelpIsShown() {
        Result run = Folder.RunWith(Folder.Flow, false);
        Assert.Equal(2, run.Code);
        Assert.Contains("diagramma flow.mmd -o flow.svg", run.Error, StringComparison.Ordinal);
        Assert.Equal((0, ""), (Folder.Run("--help").Code, Folder.Run("--help").Error));
        Assert.Matches("^[0-9]+[.][0-9]+[.][0-9]+", Folder.Run("--version").Output);
    }

    [Theory]
    [InlineData("--output={0}", "-tdark", "-qs2")]
    [InlineData("-o{0}", "--theme=dark", "--SCALE", "2", "-q")]
    [InlineData("-o", "{0}", "--theme", "dark", "-q", "--scale", "2.0")]
    public void Options_AreWrittenInEveryWayThatMmdcReads(params string[] args) {
        Result run = Folder.Run([_flow, .. args.Select(arg => arg.Replace("{0}", _folder["a.png"], StringComparison.Ordinal))]);
        Assert.Equal((0, "", ""), (run.Code, run.Output, run.Error));
        Folder.Run(_flow, "-o", _folder["b.png"], "-t", "dark", "-s", "2");
        Assert.Equal(File.ReadAllBytes(_folder["b.png"]), File.ReadAllBytes(_folder["a.png"]));
        Assert.Equal(2 * Width("one.png"), Width("b.png"));
    }

    private int Width(string name) {
        if (!_folder.Has(name))
            Folder.Run(_flow, "-o", _folder[name]);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(File.ReadAllBytes(_folder[name]).AsSpan(16));
    }

    [Fact]
    public void Size_EnlargesAPngUpToIt() {
        int one = Width("one.png");
        Folder.Run(_flow, "-o", _folder["big.png"], "--size", $"{one * 3 + 5}");
        Assert.Equal(one * 3, Width("big.png"));
    }

    [Fact]
    public void Background_IsAColourOrNone() {
        Folder.Run(_flow, "-o", _folder["a.svg"], "-b", "rebeccapurple");
        Assert.Contains("height=\"100%\" fill=\"#663399\"", _folder.Read("a.svg"), StringComparison.Ordinal);
        Folder.Run(_flow, "-o", _folder["a.svg"], "-b", "transparent");
        Assert.DoesNotContain("height=\"100%\"", _folder.Read("a.svg"), StringComparison.Ordinal);
    }

    [Fact]
    public void AConfigFile_HoldsWhereTheDiagramSaysNothing() {
        string config = _folder.Write("c.json", """{ "theme": "forest", "zork": 1 }"""), own = _folder.Write("own.mmd", "---\nconfig:\n  theme: neo\n---\n" + Folder.Flow);
        var plain = new PixelLayoutOptions { IncludeSource = false };
        Result run = Folder.Run(_flow, "-c", config, "-e", "svg", "--no-source");
        Assert.Equal(MermaidDiagram.ToSvg("---\nconfig:\n  theme: forest\n---\n" + Folder.Flow, layout: plain), run.Output);
        // What is wrong in the file is said of the file.
        Assert.Equal($"{config}: warning MD351: Unknown config key \"zork\"; ignored.\n", run.Error);
        Assert.Equal(MermaidDiagram.ToSvg(File.ReadAllText(own), layout: plain), Folder.Run(own, "-c", config, "-e", "svg", "--no-source").Output);
        // Places are those of the file, not of the text with the settings in it.
        string bad = _folder.Write("bad.mmd", "flowchart LR\n  A[Cart --> B\n");
        Assert.StartsWith($"{bad}(2,4): error MD102: ", Folder.Run(bad, "-c", config).Error, StringComparison.Ordinal);
        Assert.Equal(2, Folder.Run(_flow, "-c", _folder.Write("bad.json", "[1]")).Code);
        Assert.Equal(2, Folder.Run(_flow, "-c", config, "--security", "stricter").Code);
    }

    [Fact]
    public void AMistake_HasItsPlaceAndWritesNothing() {
        string bad = _folder.Write("bad.mmd", "flowchart LR\r\n  A[Cart --> B\r\n");
        Result run = Folder.Run(bad, "-o", _folder["bad.svg"]);
        Assert.Equal(1, run.Code);
        Assert.StartsWith($"{bad}(2,4): error MD102: ", run.Error, StringComparison.Ordinal);
        Assert.False(_folder.Has("bad.svg"));
    }

    [Theory]
    [InlineData("--cssFile", "a.css")]
    [InlineData("-C", "a.css")]
    [InlineData("--pdf-paper-format", "A4")]
    [InlineData("-f")]
    [InlineData("--iconPacks", "@iconify-json/logos")]
    [InlineData("--iconPacksNamesAndUrls", "a#https://example.org/a.json")]
    [InlineData("-e", "pdf")]
    [InlineData("-o", "a.pdf")]
    [InlineData("-o", "a.gif")]
    [InlineData("-o")]
    [InlineData("-e", "mmd")]
    [InlineData("-s", "1.5")]
    [InlineData("-s", "9")]
    [InlineData("-w", "-3")]
    [InlineData("-b", "nocolour")]
    [InlineData("-t", "nosuch")]
    [InlineData("--nosuch")]
    [InlineData("-a", "x")]
    [InlineData("second.mmd")]
    [InlineData("-o", "nosuchfolder/a.svg")]
    [InlineData("-o", "a.md")]
    public void WhatIsNotThere_IsRefusedWithOneMessage(params string[] args) {
        Result run = Folder.Run([_flow, .. args]);
        Assert.Equal((2, ""), (run.Code, run.Output));
        Assert.StartsWith("diagramma: error: ", run.Error, StringComparison.Ordinal);
        Assert.Equal(1, run.Error.Count(static c => c == '\n'));
    }

    [Fact]
    public void AMistypedName_GetsTheRightOne() {
        Assert.Contains("Did you mean 'dark'?", Folder.Run(_flow, "-t", "drak").Error, StringComparison.Ordinal);
        Assert.Contains("Did you mean --background", Folder.Run(_flow, "--backgroundColour", "red").Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-p", "puppeteer.json")]
    [InlineData("-H", "600")]
    public void WhatChangesNothing_IsAWarning(params string[] args) {
        Result run = Folder.Run([_flow, .. args]);
        Assert.Equal(0, run.Code);
        Assert.StartsWith("diagramma: warning: ", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void FileThatIsNotThere_IsNamed() {
        Assert.Contains("There is no file 'nosuch.mmd'", Folder.Run("nosuch.mmd").Error, StringComparison.Ordinal);
        Assert.Equal(2, Folder.Run(_folder.Root).Code);
    }

    [Fact]
    public void Markdown_GetsAPictureForEachDiagram() {
        string page = _folder.Write("page.md", "# T\r\n\r\n- ```mermaid\r\n  flowchart LR\r\n  accTitle: The \"way\"\r\n  accDescr: From [a] to b\r\n  a --> b\r\n  ```\r\n\r\n```csharp\r\ncode\r\n```\r\n:::mermaid\r\npie\r\n\"a\" : 1\r\n:::\r\nend");
        Result run = Folder.Run("-i", page, "-o", _folder["out.md"], "-a", _folder["my art"]);
        Assert.Equal((0, ""), (run.Code, run.Error));
        Assert.Equal("# T\r\n\r\n- ![From \\[a\\] to b](./my%20art/out-1.svg \"The \\\"way\\\"\")\r\n\r\n```csharp\r\ncode\r\n```\r\n![diagram](./my%20art/out-2.svg)\r\nend", _folder.Read("out.md"));
        Assert.True(_folder.Has("my art/out-1.svg") && _folder.Has("my art/out-2.svg"));
        Assert.Equal(0, Folder.Run("-i", page, "-o", _folder["pic.png"]).Code);
        Assert.True(_folder.Has("pic-1.png") && _folder.Has("pic-2.png") && !_folder.Has("pic.png"));
        Assert.Equal(2, Folder.Run("-i", page, "-o", "-").Code);
        Assert.Contains("a", Folder.Run(page).Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Markdown_WithAMistake_WritesNothing() {
        string page = _folder.Write("page.md", "```mermaid\npie\n\"a\" : 1\n```\n> ```mermaid\n> flowchart LR\n> A[x --> B\n> ```\n");
        Result run = Folder.Run("-i", page, "-o", _folder["out.md"]);
        Assert.Equal(1, run.Code);
        Assert.StartsWith($"{page}(7,4): error MD102", run.Error, StringComparison.Ordinal);
        Assert.Equal(["page.md"], Directory.GetFiles(_folder.Root, "*.*").Select(Path.GetFileName).Where(static name => name != "flow.mmd"));
    }

    [Fact]
    public void Security_IsTheLibrarys() {
        string large = _folder.Write("large.mmd", "flowchart LR\n" + string.Concat(Enumerable.Repeat("%% a long comment that says nothing at all\n", 1500)) + "A --> B\n");
        Assert.Equal(0, Folder.Run(large, "-e", "svg").Code);
        Assert.Equal(1, Folder.Run(large, "-e", "svg", "--security", "Strict").Code);
    }
}
