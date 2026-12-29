using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid;

/// <summary>Short sources whose drawings are so large that a float does not hold their positions: each ends, drawn or refused; blocks, which double in width as they nest, are refused with their size.</summary>
public sealed class HugeDrawingTests {
    private static string Lines(int count, Func<int, string> line) => string.Concat(Enumerable.Range(0, count).Select(line));

    /// <summary>Every block in a level is as wide as the widest, so a block beside the next level doubles the width at each.</summary>
    private static string Blocks(int levels, string link) => "block-beta\n" + Lines(levels, static i => $"block\na{i}\n") + Lines(levels, static _ => "end\n")
        + Lines(20, i => $"a{i * 7 % levels} {link} a{((i * 3) + 1) % levels}\n");

    /// <summary>Runs on a thread of its own, so that a layout that never ends fails the test and not the run.</summary>
    private static T InTime<T>(Func<T> body) {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() => {
            try {
                result = body();
            }
            catch (Exception thrown) {
                error = thrown;
            }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "It does not end.");
        Assert.Null(error);
        return result;
    }

    [Theory]
    [InlineData(32, "-->")]
    [InlineData(32, "-- \"tag\" -->")]
    [InlineData(100, "-->")]
    [InlineData(100, "-- \"tag\" -->")]
    [InlineData(200, "-->")]
    public void BlocksTooWideForTheirPositions_AreRefusedWithTheirSize(int levels, string link) {
        foreach (string kind in (string[])["svg", "png"]) {
            Diagnostic error = InTime(() => {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(Blocks(levels, link));
                if (MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxDepth = 1_000 }) is { } scene)
                    _ = kind == "svg" ? new ImageRenderer().RenderSvg(scene).Length : new ImageRenderer().RenderPng(scene).Length;
                return document.Diagnostics.ToArray().Single(static found => found.Severity == DiagnosticSeverity.Error);
            });
            Assert.Equal(DiagnosticCode.LayoutFailed, error.Code);
            Assert.Contains("pixel", error.Message);
        }
    }

    /// <summary>The text's widths double at each level too: past the largest int they came back small, and the layout never ended.</summary>
    [Theory]
    [InlineData(28)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(64)]
    [InlineData(200)]
    public void BlocksTooWideForText_AreRefused(int levels) {
        foreach (string link in (string[])["-->", "-- \"tag\" -->"]) {
            Assert.True(InTime(() => {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(Blocks(levels, link));
                return MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }) is null
                    && document.Diagnostics.ToArray().Any(static found => found.Severity == DiagnosticSeverity.Error);
            }));
        }
    }

    [Fact]
    public void BlocksAtTheEdgeOfThat_AreDrawn() {
        Assert.True(InTime(static () => {
            using var context = new MermaidParserContext();
            return MermaidDiagram.Arrange(context.Parse(Blocks(17, "-- \"tag\" -->"))) is { } scene && new ImageRenderer().RenderSvg(scene).Length > 0;
        }));
    }

    /// <summary>Distances a source sets itself: whether it is drawn is the type's matter, but it ends.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  flowchart:\n    nodeSpacing: 1000000000\n    rankSpacing: 100000000000\n---\nflowchart TD\na-->b\na-->c\nb-->d\nc-->d\na-->d")]
    [InlineData("---\nconfig:\n  flowchart:\n    nodeSpacing: 1000000000\n  layout: compass\n---\nflowchart TD\na-->b\na-->c\nb-->d\nc-->d\na-->d")]
    [InlineData("---\nconfig:\n  class:\n    nodeSpacing: 1000000000\n    rankSpacing: 100000000000\n---\nclassDiagram\nA \"1\" --> \"many\" B\nA \"1\" --> \"many\" C\nB \"1\" --> \"2\" D\nC \"1\" --> \"2\" D")]
    [InlineData("---\nconfig:\n  er:\n    nodeSpacing: 1000000000\n    rankSpacing: 100000000000\n---\nerDiagram\nA ||--|{ B : x\nA ||--|{ C : y\nB ||--|{ D : z\nC ||--|{ D : z")]
    [InlineData("---\nconfig:\n  block:\n    padding: 100000000000\n---\nblock-beta\ncolumns 2\na b c d\na-->d\nb-->c\na--\"t\"-->c\na-->a")]
    [InlineData("---\nconfig:\n  architecture:\n    iconSize: 100000000000\n---\narchitecture-beta\nservice a(server)[A]\nservice b(server)[B]\nservice c(server)[C]\na:R --> L:b\na:B --> T:c\nb:B --> R:c")]
    public void DistancesPastEveryPosition_End(string source) {
        Assert.True(InTime(() => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            PixelScene? scene = MermaidDiagram.Arrange(document);
            return scene is not null ? new ImageRenderer().RenderSvg(scene).Length > 0 : document.Diagnostics.ToArray().Any(static found => found.Severity == DiagnosticSeverity.Error);
        }));
    }

    /// <summary>The columns that fit a width past int's range were none, which put each column of a board under the one before.</summary>
    [Theory]
    [InlineData(int.MaxValue - 1)]
    [InlineData(int.MaxValue)]
    public void KanbanOnTheWidestText_IsDrawnAsOnAWideOne(int width) {
        const string Source = "kanban\n  a[Todo]\n    b[One]\n  c[Done]\n    d[Two]\n";
        Assert.Equal(Size(2000), Size(width));

        static (int, int)? Size(int width) => InTime(() => {
            using var context = new MermaidParserContext();
            return MermaidDiagram.ArrangeText(context.Parse(Source), new TextLayoutOptions { Width = width }) is { } scene ? (scene.Width, scene.Height) : ((int, int)?)null;
        });
    }
}
