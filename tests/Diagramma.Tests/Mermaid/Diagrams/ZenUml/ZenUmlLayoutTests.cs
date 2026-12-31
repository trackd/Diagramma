using System.Diagnostics;
using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>
/// Positions of ZenUML in SVG and PNG against drawings of Mermaid 13.0.0 (diagram-zenuml/src/layout, default theme, no host width).
/// Without a title ours is 54 px lower, as Mermaid 13 keeps an empty strip there; 34 px with groups.
/// </summary>
public sealed class ZenUmlLayoutTests {
    private const string Order = "zenuml\ntitle Order\nClient->Api.create(order) {\n  if(valid) {\n    id = Store.save(order)\n    new Mail(id)\n    while(more) {\n      check()\n    }\n  } else {\n    return error\n  }\n}\n== Done ==\nApi->Client: ok";

    private static PixelScene Draw(string source, float? width = null) =>
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });

    private static GeometryLabel[] Labels(string source, float? width = null) {
        using var context = new MermaidParserContext();
        Assert.True(ZenUmlPixelLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, null, out PixelSceneBuilder? drawing, out _));
        return [.. drawing.Labels];
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, Func<ScenePart, bool> part) =>
        scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).First(index => part(scene.Parts[index])));

    [Theory]
    [InlineData("title Demo\nAlice->John: Hello John, how are you?\nJohn->Alice: Great!\nAlice->John: See you later!", 316, 243)]
    [InlineData("title Reply\nA->B: x\nif(is_sick){A->B: y}", 242, 308)]
    [InlineData("A->B: x", 222, 179 - 54)]
    [InlineData("new Entry(id)", 225, 225 - 54)]
    [InlineData("section(Read){A->B: x}\nframe(Read2){A->B: x}\nsection{A->B: x}", 242, 450 - 54)]
    [InlineData("group First {A}\nB\ngroup Second {A\nC}\nA->B: Read\nB->C: Load", 322, 211 - 34)]
    public void Size_IsMermaids(string body, int width, int height) {
        (int Width, int Height) size = Draw("zenuml\n" + body).GetSize();
        Assert.Equal((width, height), (size.Width, size.Height));
    }

    [Theory]
    [InlineData("Client", 31 + 10, 62, 31 + 90, 102)]
    [InlineData("Api", 31 + 122, 62, 31 + 202, 102)]
    [InlineData("Store", 31 + 224, 62, 31 + 304, 102)]
    [InlineData("Mail", 31 + 324, 274, 31 + 404, 314)] // where its creation is
    public void Participants_StandWhereMermaidDrawsThem(string id, float left, float top, float right, float bottom) {
        (Vector2 min, Vector2 max) = Bounds(Draw(Order), part => part.Id == id);
        Assert.Equal((left, top, right, bottom), (min.X, min.Y, max.X, max.Y));
    }

    [Theory]
    [InlineData("alt", 92, 138, 424, 598)]
    [InlineData("loop", 102, 352, 234, 502)] // a frame in a frame stands 10 px inside
    public void Frames_StandWhereMermaidDrawsThem(string kind, float left, float top, float right, float bottom) {
        (Vector2 min, Vector2 max) = Bounds(Draw(Order), part => part.Text.StartsWith(kind, StringComparison.Ordinal));
        Assert.Equal(31 + left, min.X, 0.6f);
        Assert.Equal(top, min.Y, 0.6f);
        Assert.Equal(31 + right, max.X, 1f);
        Assert.Equal(bottom, max.Y, 0.6f);
    }

    [Fact]
    public void Texts_StandWhereMermaidDrawsThem() {
        // The middle of each text at its left edge, from the baselines of Mermaid 13.0.0's drawing.
        GeometryLabel[] labels = Labels(Order);
        foreach ((string? text, float middle, float baseline) in ((string, float, float)[])[
            ("create(order)", 99.5f, 119), ("save(order)", 210, 221), ("id", 218, 254), ("error", 106.5f, 585), ("ok", 110, 701), ("Done", 207, 656.8f)]) {
            GeometryLabel label = labels.Single(label => label.Value == text);
            Assert.Equal(31 + middle, label.Left + (label.Width / 2), 1f);
            Assert.Equal(baseline, label.Y + (label.FontSize * 0.34f), 1.2f);
        }
        foreach ((string? text, float left, float size) in ((string, float, float)[])[("ALT", 149.7f, 9.8f), ("LOOP", 169.7f, 9.8f), ("IF", 97, 8.4f), ("valid", 108.5f, 14), ("WHILE", 107, 8.4f), ("more", 137.6f, 14), ("ELSE", 97, 8.4f), ("check()", 175, 15)]) {
            GeometryLabel label = labels.Single(label => label.Value == text);
            Assert.Equal(31 + left, label.Left, 1f);
            Assert.Equal(size, label.FontSize, 0.01f);
        }
    }

    [Theory]
    [InlineData("1", 43)]
    [InlineData("1.1.1", 162)]
    [InlineData("1.1.1.1", 163)]
    [InlineData("1.1.2", 166)] // a creation has no box behind its number
    [InlineData("1.1.4", 43)]
    [InlineData("3", 43)]
    public void Numbers_EndLeftOfTheSender(string number, float right) {
        GeometryLabel label = Labels(Order).Single(label => label.Value == number);
        Assert.Equal(31 + right, label.Left + label.Width, 0.6f);
    }

    [Fact]
    public void Comment_StaysInsideTheFrameItStandsIn() {
        PixelScene scene = Draw("zenuml\nif(ready){\n// a comment that runs on much further than the two participants of the frame do\nA->B: x}");
        (Vector2 _, Vector2 frame) = Bounds(scene, static part => part.Text.StartsWith("alt", StringComparison.Ordinal));
        (Vector2 _, Vector2 note) = Bounds(scene, static part => part.Kind == ScenePartKind.Note);
        Assert.True(note.X <= frame.X);
        Assert.True(frame.X <= scene.GetSize().Width);
    }

    /// <summary>Sizes measured in Mermaid 13.0.0: braces that hold nothing take no room, and 46 px stand below a result.</summary>
    [Theory]
    [InlineData("A.find() {\n}", 222, 181)]
    [InlineData("A.find()", 222, 201)]
    [InlineData("A.find() {}\nA.y()", 222, 235)]
    [InlineData("r = A.find() {\n}\nA.y()", 222, 247)]
    [InlineData("r = A.find() {\nB.y()\n}", 322, 267)]
    public void Mermaid13_Sizes(string statements, float width, float height) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ntitle Web\n" + statements);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out Vector2 size));
        Assert.Equal(width, size.X, 1.5f);
        Assert.Equal(height, size.Y, 1.5f);
    }

    [Fact]
    public void Columns_AreAsNearAsTheirConstraintsAllow() {
        ZenUmlColumnSpacing.Constraint[] constraints = [new(0, 1, 100), new(1, 2, 100), new(2, 3, 100), new(0, 2, 260), new(1, 3, 150)];
        float[] at = new float[4];
        ZenUmlColumnSpacing.Solve(4, constraints, at, static (places, index, x) => places[index] = x);
        Assert.Equal(360, at[3] - at[0], 0.01f);
        Assert.Equal(130, at[1] - at[0], 1f); // the 60 px to spare are shared evenly
        Assert.Equal(130, at[2] - at[1], 1f);
    }

    [Fact]
    public void Columns_OfManyOverlappingConstraintsStaySolvedInTime() {
        const int count = 1500;
        var constraints = new ZenUmlColumnSpacing.Constraint[count * 3];
        int next = 0;
        for (int i = 0; i < count; i++) {
            for (int k = 1; k <= 3; k++) {
                int from = i * 7 * k % count, to = ((i * 13) + (k * 101)) % count;
                constraints[next++] = new(Math.Min(from, to), Math.Max(from, to) + (from == to ? 1 : 0), 20 + (i * 31 % 900));
            }
        }

        constraints = [.. constraints.Where(static constraint => constraint.To < count)];
        ZenUmlColumnSpacing.Constraint[] wanted = constraints.ToArray();
        float[] at = new float[count];
        long start = Stopwatch.GetTimestamp();
        ZenUmlColumnSpacing.Solve(count, constraints, at, static (places, index, x) => places[index] = x);
        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(20));
        Assert.All(wanted, constraint => Assert.True(at[constraint.To] - at[constraint.From] >= constraint.Distance - 0.5f));
    }
}
