namespace Diagramma.Tests.Guide;

/// <summary>The C# of docs/guide/options.md. Its pictures are drawn by <see cref="GuidePictures"/>.</summary>
public sealed partial class GuideExamples {
    [Fact]
    public void OptionInCSharp() {
        // example: OptionInCSharp
        string source = "flowchart LR\nOrder --> Ship";
        File.WriteAllText("order.svg", MermaidDiagram.ToSvg(source, layout: new() { NodeSpacing = 20, WrapWidth = 70 }));
        // end
        OnPage("options.md");

        // What the diagram sets itself wins.
        const string Own = "---\nconfig:\n  flowchart: { nodeSpacing: 80, rankSpacing: 90, wrappingWidth: 60 }\n---\nflowchart TB\nA[Pack the parcel] --> B & C";
        var plain = new PixelLayoutOptions { IncludeSource = false };
        Assert.Equal(MermaidDiagram.ToSvg(Own, layout: plain), MermaidDiagram.ToSvg(Own, layout: plain with { NodeSpacing = 20, RankSpacing = 30, WrapWidth = 300 }));
    }

    [Fact]
    public void OptionsOfText() {
        // example: OptionsOfText
        TextScene scene = MermaidDiagram.ArrangeText("""
            flowchart LR
            Cart --> Paid{Paid?}
            Paid -->|yes| Ship
            Paid -->|no| Remind
            """);
        Console.WriteLine(scene.ToText(CellCharset.Unicode));
        Console.WriteLine(scene.ToText(CellCharset.Ascii));
        // end
        OnPage("options.md");
    }

    [Fact]
    public void OptionsLimit() {
        // example: OptionsLimit
        try {
            MermaidDiagram.ToSvg("flowchart LR\nA --> B --> C --> D", layout: new() { MaxNodes = 3 });
        }
        catch (MermaidException error) {
            Console.WriteLine($"{error.Code}: {error.ShortMessage}");
        }
        // end
        OnPage("options.md");
    }
}
