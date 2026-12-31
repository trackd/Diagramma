using System.Buffers;
using Diagramma.Charts;
using Diagramma.Editor;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Guide;

/// <summary>
/// The examples of the XML docs that are on no page of the guide. To change one, change it here and in the doc of its call
/// (<see cref="XmlDocExampleTests"/>).
/// </summary>
public sealed partial class GuideExamples {
    [Fact]
    public void DrawWithYourOwnFont() {
        string[] files = ["Inter-Regular.ttf", "Inter-Bold.ttf", "NotoSansSC-Regular.otf"];
        try {
            foreach (string file in files)
                System.IO.File.WriteAllBytes(file, Text.TestFont.TrueType(Path.GetFileNameWithoutExtension(file)));
            // example: DrawWithYourOwnFont
            var font = new FontFile("Inter-Regular.ttf") {
                Bold = new FontFile("Inter-Bold.ttf"),
                Fallback = new FontFile("NotoSansSC-Regular.otf"),
            };
            byte[] png = MermaidDiagram.ToPng("flowchart LR\nA[Hello] --> B[你好]", layout: new PixelLayoutOptions { FontResolver = font });
            // end
            Assert.Equal("PNG"u8, png.AsSpan(1, 3));
        }
        finally {
            foreach (string file in files)
                System.IO.File.Delete(file);
        }
    }

    [Fact]
    public void DrawWithAnInstalledFont() {
        // example: DrawWithAnInstalledFont
        var layout = new PixelLayoutOptions { FontResolver = FontFile.FromSystem("Segoe UI", "Helvetica Neue", "DejaVu Sans") };
        byte[] png = MermaidDiagram.ToPng("flowchart LR\nCart --> Pay", layout: layout);
        // end
        Assert.Equal("PNG"u8, png.AsSpan(1, 3));
    }

    [Fact]
    public void DrawAFirstDiagram() {
        // example: DrawAFirstDiagram
        string source = "flowchart LR\nCart --> Pay --> Ship";
        File.WriteAllText("order.svg", MermaidDiagram.ToSvg(source));
        Console.WriteLine(MermaidDiagram.ToText(source));
        // end
        Assert.StartsWith("<svg", File.Texts["order.svg"]);
        Assert.Contains("Ship", Console.ToString());
    }

    [Fact]
    public void DrawADarkSvg() {
        // example: DrawADarkSvg
        string svg = MermaidDiagram.ToSvg("sequenceDiagram\nBrowser->>Server: log in", DiagramTheme.Dark, width: 600);
        File.WriteAllText("login.svg", svg);
        // end
        Assert.Contains("log in", File.Texts["login.svg"]);
    }

    [Fact]
    public void WriteAPngIntoABuffer() {
        // example: WriteAPngIntoABuffer
        var output = new ArrayBufferWriter<byte>();
        MermaidDiagram.WritePng("pie\n\"Paid\" : 42\n\"Open\" : 8", output, scale: 2);
        File.WriteAllBytes("orders.png", output.WrittenSpan.ToArray());
        // end
        Assert.Equal("PNG"u8, File.Bytes["orders.png"].AsSpan(1, 3));
    }

    [Fact]
    public void WriteAscii() {
        // example: WriteAscii
        string text = MermaidDiagram.ToText("flowchart LR\nCart --> Pay", width: 60, CellCharset.Ascii);
        Console.WriteLine(text);
        // end
        Assert.True(System.Text.Ascii.IsValid(Console.ToString()));
        Assert.Contains("Cart", Console.ToString());
    }

    [Fact]
    public void DrawIfItCanBeDrawn() {
        // example: DrawIfItCanBeDrawn
        string source = "flowchart LR\nCart --> Pay";
        if (MermaidDiagram.TryArrange(source, out PixelScene? scene))
            File.WriteAllBytes("order.png", new ImageRenderer().RenderPng(scene));
        else
            Console.WriteLine("This text cannot be drawn.");
        // end
        Assert.NotEmpty(File.Bytes["order.png"]);
    }

    [Fact]
    public void DrawADocument() {
        // example: DrawADocument
        using MermaidDocument document = MermaidDocument.Parse("stateDiagram-v2\n[*] --> Open\nOpen --> Paid");
        PixelScene scene = MermaidDiagram.Arrange(document);
        File.WriteAllText("states.svg", new ImageRenderer().RenderSvg(scene));
        // end
        Assert.Contains("Paid", File.Texts["states.svg"]);
    }

    [Fact]
    public void WriteADocumentAsText() {
        // example: WriteADocumentAsText
        using MermaidDocument document = MermaidDocument.Parse("sequenceDiagram\nBrowser->>Server: log in");
        TextScene scene = MermaidDiagram.ArrangeText(document);
        Console.WriteLine($"{scene.Width} columns, {scene.Height} rows");
        Console.WriteLine(scene.ToText());
        // end
        Assert.Contains("log in", Console.ToString());
    }

    [Fact]
    public void TellWhyThereIsNoText() {
        // example: TellWhyThereIsNoText
        using MermaidDocument document = MermaidDocument.Parse("flowchart LR\nCart[Cart --> Pay");
        if (!MermaidDiagram.TryArrangeText(document, out TextScene? scene))
            Console.WriteLine(document.Diagnostics[0].Message);
        // end
        Assert.Null(scene);
        Assert.NotEqual("\n", Console.ToString());
    }

    [Fact]
    public void UseABuilderTwice() {
        // example: UseABuilderTwice
        MermaidBuilder diagram = MermaidDiagram.Flowchart().Title("Order").Path("Cart", "Pay");
        File.WriteAllText("order.mmd", diagram.ToMermaid());
        File.WriteAllText("order.svg", diagram.ToSvg());
        // end
        Assert.Contains("Cart", File.Texts["order.mmd"]);
        Assert.StartsWith("<svg", File.Texts["order.svg"]);
    }

    [Fact]
    public void CommitInTurns() {
        // example: CommitInTurns
        var main = MermaidDiagram.GitGraph().Commit("init");
        var develop = main.InBranch("develop").Commit("work");
        main.Commit("fix");
        develop.Merge("main");
        main.Merge("develop", tag: "v1.0");
        Console.WriteLine(main.ToMermaid());
        // end
        Assert.Contains("v1.0", Console.ToString());
    }

    [Fact]
    public void OfferNames() {
        // example: OfferNames
        foreach (string shape in MermaidNames.GetValues(DiagramType.Flowchart, "shape"))
            Console.WriteLine(shape);
        foreach (MermaidSetting setting in MermaidNames.GetSettings(DiagramType.PieChart))
            Console.WriteLine(setting.Key);
        // end
        Assert.Contains("\npie.", Console.ToString());
    }

    [Fact]
    public void AskForTheType() {
        // example: AskForTheType
        using MermaidDocument document = MermaidDocument.Parse("gantt\nWrite :2026-01-05, 5d");
        Console.WriteLine($"{document.Type}, {(document.HasErrors ? "with errors" : "without errors")}");
        // end
        Assert.Equal("Gantt, without errors\n", Console.ToString());
    }

    [Fact]
    public void ReadManyTexts() {
        // example: ReadManyTexts
        using var context = new MermaidParserContext();
        foreach (string source in (string[])["flowchart LR\nA --> B", "pie\n\"Cats\" : 3"]) {
            MermaidDocument document = context.ParseReused(source);
            Console.WriteLine(document.Type);
        }
        // end
        Assert.Equal("Flowchart\nPieChart\n", Console.ToString());
    }

    [Fact]
    public void ShowAMistakeInItsLine() {
        // example: ShowAMistakeInItsLine
        string source = "flowchart LR\nCart[Cart --> Pay";
        using MermaidDocument document = MermaidDocument.Parse(source);
        foreach (Diagnostic mistake in document.Diagnostics) {
            string where = source.Substring(mistake.Span.Start, mistake.Span.Length);
            Console.WriteLine($"{mistake.Severity} {mistake.Code} at \"{where}\": {mistake.Message}");
        }
        // end
        Assert.StartsWith("Error ", Console.ToString());
    }

    [Fact]
    public void FitTextForAStranger() {
        // example: FitTextForAStranger
        var layout = new TextLayoutOptions { Width = 40, Security = SecurityProfile.Strict };
        Console.WriteLine(MermaidDiagram.ToText("timeline\n2004 : Facebook : Google\n2005 : YouTube", layout: layout));
        // end
        Assert.Contains("YouTube", Console.ToString());
    }

    [Fact]
    public void DrawSeveralWithOneRenderer() {
        // example: DrawSeveralWithOneRenderer
        var renderer = new ImageRenderer();
        foreach (string name in new[] { "Cart", "Order" }) {
            PixelScene scene = MermaidDiagram.Arrange($"flowchart LR\n{name} --> Mail");
            File.WriteAllBytes($"{name}.png", renderer.RenderPng(scene));
        }
        // end
        Assert.Equal(["Cart.png", "Order.png"], File.Bytes.Keys);
    }

    [Fact]
    public void WriteASmallPng() {
        // example: WriteASmallPng
        var options = new ImageOptions { Raster = RasterOptions.At(2), IndexedPng = true };
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nCart --> Pay");
        File.WriteAllBytes("small.png", new ImageRenderer().RenderPng(scene, options));
        // end
        Assert.NotEmpty(File.Bytes["small.png"]);
    }

    [Fact]
    public void ChartAsSvg() {
        // example: ChartAsSvg
        var chart = new ChartModel { Title = "Orders" };
        chart.Add(ChartKind.Bar, null, [31, 42, 55]);
        File.WriteAllText("orders.svg", chart.ToSvg(DiagramTheme.Dark, width: 480, height: 240));
        // end
        Assert.StartsWith("<svg", File.Texts["orders.svg"]);
    }

    [Fact]
    public void ChartAsPng() {
        // example: ChartAsPng
        var chart = new ChartModel { Title = "Time to answer, ms" };
        chart.Add(ChartKind.Histogram, null, [48, 52, 50, 61, 55, 49, 51, 120]);
        File.WriteAllBytes("times.png", chart.ToPng(width: 800));
        // end
        Assert.NotEmpty(File.Bytes["times.png"]);
    }

    [Fact]
    public void ChartInTheTerminal() {
        // example: ChartInTheTerminal
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, "load", [0.2, 0.4, 0.9, 0.5]);
        Console.Write(chart.ToTerminal(protocol: ImageProtocol.ITerm2));
        // end
        Assert.StartsWith("\e]1337;", Console.ToString());
    }

    [Fact]
    public void OfferCorrections() {
        // example: OfferCorrections
        string source = "flowchart LR\nsubgraph Shop\nCart --> Pay";
        using var editor = new DiagramEditor();
        if (editor.GetFixes(source) is [var fix, ..])
            Console.WriteLine(fix.Apply(source));
        // end
        Assert.Contains("end", Console.ToString());
    }

    [Fact]
    public void OfferWords() {
        // example: OfferWords
        string source = "flowchart LR\nsub";
        using var editor = new DiagramEditor();
        foreach (Completion offer in editor.Complete(source, source.Length).Items)
            Console.WriteLine($"{offer.Text}, a {offer.Kind}");
        // end
        Assert.Contains("subgraph", Console.ToString());
    }

    [Fact]
    public void TakeSettingsOver() {
        // example: TakeSettingsOver
        using var editor = new DiagramEditor();
        var settings = new Dictionary<string, string> { ["theme"] = "dark", ["flowchart.curve"] = "linear" };
        EditResult result = editor.MergeSettings("flowchart LR\nCart --> Pay", settings);
        Console.WriteLine(result.Source);
        // end
        Assert.Contains("curve: linear", Console.ToString().Replace("\"", ""));
    }

    [Fact]
    public void RenameInTheText() {
        // example: RenameInTheText
        string source = "flowchart LR\ncart[Cart] --> pay[Pay]";
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(source, DiagramEdit.Rename("pay", "Pay by card"));
        Console.WriteLine(result.IsApplied ? result.Source : result.Error);
        // end
        Assert.Contains("Pay by card", Console.ToString());
    }
}
