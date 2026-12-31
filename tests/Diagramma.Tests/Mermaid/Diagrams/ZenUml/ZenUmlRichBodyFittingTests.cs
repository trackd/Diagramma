using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlRichBodyFittingTests {
    public static TheoryData<string, string> RolesAndTags() {
        var result = new TheoryData<string, string>();
        foreach (string role in new[] { "message", "frame", "reference", "divider" }) {
            foreach (string tag in new[] { "b", "i", "u", "ins", "s", "sub", "sup" })
                result.Add(role, tag);
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(RolesAndTags))]
    public void RichBodyLabels_KeepMeasuredImplicitHeadersAndReadableRunFonts(string role, string tag) {
        string markup = "<" + tag + ">Probe</" + tag + ">";
        string body = role switch {
            "message" => "A->H: " + markup,
            "frame" => "loop \"" + markup + "\" {A->H: Work}",
            "reference" => "ref(\"" + markup + "\",A,H)",
            _ => "== " + markup + " ==\nA->H: Work",
        };
        string source = "zenuml\nA\nB\nC\nD\nE\nF\nG\nH\n" + body;
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
            float fitted = MathF.Min(1, 300 / size.X);
            Assert.All(drawing.Labels, label => Assert.True(label.FontSize * fitted >= 8));
            Assert.Contains(drawing.Labels, label => label.Value == "Probe");
            PixelScene scene = drawing.Build(size.X, size.Y);
            Assert.Equal(8, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            ScenePart probe = Assert.Single(scene.Parts, part => part.Text.Contains("Probe", StringComparison.Ordinal));
            Assert.Equal(role == "frame" ? "loop [Probe]" : "Probe", probe.Text);
            Assert.Contains(markup, document.Text(probe.SourceSpan!.Value).ToString(), StringComparison.Ordinal);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichBody_StillHonorsExplicitHeaderSpacingAndWidth(bool modern) {
        const string source = "%%{init:{\"zenuml\":{\"actorMargin\":75}}}%%\nzenuml\nA 180\nB\nC\nD\nE\nF\nG\nH\nA->H: <sub>Probe</sub>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }));
        (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "A"));
        (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
        Assert.Equal(180, a.Max.X - a.Min.X, 3);
        Assert.Equal(75, b.Min.X - a.Max.X, 3);
        Assert.Equal("Probe", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }
}
