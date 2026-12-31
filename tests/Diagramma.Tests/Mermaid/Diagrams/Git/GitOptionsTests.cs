using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
namespace Diagramma.Tests.Mermaid.Diagrams.Git;

/// <summary>Mermaid 13's derived commit ids and the <c>gitGraph</c> switches <c>showBranches</c>, <c>showCommitLabel</c> and <c>parallelCommits</c>.</summary>
public sealed class GitOptionsTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static XElement Render(string source) =>
        XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;

    private static string[] Texts(XElement root) => [.. root.Descendants(Svg + "text").Select(static text => text.Value)];

    [Theory]
    [InlineData(0, "0-9e3779b")]
    [InlineData(1, "1-3c6ef36")]
    [InlineData(2, "2-daa66d1")]
    public void DerivedId_MatchesMermaidsSequenceHash(int sequence, string expected) =>
        Assert.Equal(expected, GitLayout.DerivedId(sequence, [], []));

    [Fact]
    public void DerivedId_SkipsAnIdInUseOrWritten() {
        string taken = GitLayout.DerivedId(0, [], []);
        string next = GitLayout.DerivedId(0, new() { [taken] = 0 }, []);
        Assert.NotEqual(taken, next);
        Assert.StartsWith("0-", next, StringComparison.Ordinal);
        Assert.Equal(next, GitLayout.DerivedId(0, [], [taken]));
    }

    [Fact]
    public void CommitsWithoutAnId_AreLabelledByTheirDerivedIdNotTheirMessage() {
        string[] texts = Texts(Render("gitGraph\ncommit\ncommit msg: \"hello\"\ncommit id: \"x\""));
        Assert.Contains("0-9e3779b", texts);
        Assert.Contains("1-3c6ef36", texts);
        Assert.Contains("x", texts);
        Assert.DoesNotContain("hello", texts);
        Assert.DoesNotContain("c0", texts);
    }

    [Fact]
    public void DerivedIds_AreDrawnButAreNotThePartIds() {
        PixelScene scene = MermaidDiagram.Arrange("gitGraph\ncommit\ncommit id: \"x\"");
        string[] ids = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Id)];
        Assert.Equal(["", "x"], ids);
        Assert.Contains(scene.Parts, static part => part.Text == "0-9e3779b");
    }

    [Fact]
    public void DerivedId_AvoidsAnIdWrittenLaterInTheText() {
        string[] texts = Texts(Render("gitGraph\ncommit\ncommit id: \"0-9e3779b\""));
        Assert.Single(texts, static text => text == "0-9e3779b");
        Assert.Contains(texts, static text => text.StartsWith("0-", StringComparison.Ordinal) && text != "0-9e3779b");
    }

    [Fact]
    public void ShowBranchesFalse_DrawsNoBranchLabels() {
        const string body = "gitGraph\ncommit id: \"a\"\nbranch develop\ncommit id: \"b\"";
        Assert.Contains("develop", Texts(Render(body)));
        string[] hidden = Texts(Render("---\nconfig:\n  gitGraph:\n    showBranches: false\n---\n" + body));
        Assert.DoesNotContain("develop", hidden);
        Assert.DoesNotContain("main", hidden);
        Assert.Contains("b", hidden);
        // The branches still belong to the graph, as in Mermaid's model.
        PixelScene scene = MermaidDiagram.Arrange("---\nconfig:\n  gitGraph:\n    showBranches: false\n---\n" + body);
        Assert.Equal(["main", "develop"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Id));
    }

    [Fact]
    public void ShowCommitLabelFalse_DrawsNoIds() {
        string[] texts = Texts(Render("%%{init: {\"gitGraph\": {\"showCommitLabel\": false}}}%%\ngitGraph\ncommit id: \"a\" tag: \"v1\""));
        Assert.DoesNotContain("a", texts);
        Assert.Contains("v1", texts);
    }

    [Fact]
    public void ParallelCommits_PutsIndependentCommitsInOneColumn() {
        const string body = "gitGraph\ncommit id: \"a\"\nbranch develop\ncommit id: \"b\"\ncheckout main\ncommit id: \"c\"";
        static float X(XElement root, string id) {
            return (float)root.Descendants(Svg + "circle").ElementAt(Array.IndexOf(["a", "b", "c"], id)).Attribute("cx")!;
        }

        XElement serial = Render(body);
        XElement parallel = Render("---\nconfig:\n  gitGraph:\n    parallelCommits: true\n---\n" + body);
        Assert.True(X(serial, "c") > X(serial, "b"));
        // b and c both follow a: one step after it, side by side on their own lanes.
        Assert.Equal(X(parallel, "b"), X(parallel, "c"), 0.01f);
        Assert.True(X(parallel, "b") > X(parallel, "a"));
        Assert.True(parallel.Attribute("width") is { } width && serial.Attribute("width") is { } wide && (float)width < (float)wide);
    }

    // Mermaid 13 e2e git #97 and #115: a quoted branch name with a line break is drawn on two lines in a taller box, and a
    // message (which is not drawn) may hold markup and breaks.
    [Fact]
    public void MultiLineBranchName_StacksItsLines() {
        const string source = "gitGraph LR:\n  commit id: \"1\"\n  branch \"Feature A\n  (ongoing)\"\n  commit id: \"2\"\n  checkout main\n  commit id: \"4\"";
        foreach (DiagramTheme theme in new[] { DiagramTheme.Default, DiagramTheme.Classic }) {
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme });
            XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
            string[] texts = Texts(root);
            Assert.Contains("Feature A", texts);
            Assert.Contains("(ongoing)", texts);
            int main = Index(scene, static part => part.Id == "main"), feature = Index(scene, static part => part.Id.StartsWith("Feature A", StringComparison.Ordinal));
            float Height(int part) {
                return scene.PartBounds(part).Max.Y - scene.PartBounds(part).Min.Y;
            }

            Assert.True(Height(feature) > Height(main) * 1.4f);
        }
    }

    [Fact]
    public void MainBranchOrder_PlacesTheMainBranchAmongTheOthers() {
        // Mermaid 13 diagram-gitgraph parser/build.ts: the main branch takes `gitGraph.mainBranchOrder`.
        const string body = "gitGraph\n commit\n branch dev order: 1\n commit";
        PixelScene first = MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(first.PartBounds(Index(first, static part => part.Id == "main")).Min.Y < first.PartBounds(Index(first, static part => part.Id == "dev")).Min.Y);
        PixelScene moved = MermaidDiagram.Arrange("%%{init:{\"gitGraph\":{\"mainBranchOrder\":2}}}%%\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(moved.PartBounds(Index(moved, static part => part.Id == "dev")).Min.Y < moved.PartBounds(Index(moved, static part => part.Id == "main")).Min.Y);
    }

    [Fact]
    public void RotateCommitLabel_TurnsLabelsAndKeepsTheFixedCommitPitch() {
        // Mermaid 13 diagram-gitgraph layout/labels.ts and metrics.ts: labels turn -45 degrees unless `rotateCommitLabel` is
        // false, and commits step a fixed 50 px whatever their labels.
        const string body = "gitGraph\n commit id: \"a-rather-long-commit-identifier-1\"\n commit id: \"a-rather-long-commit-identifier-2\"\n commit id: \"a-rather-long-commit-identifier-3\"";
        XElement turned = Render(body), level = Render("%%{init:{\"gitGraph\":{\"rotateCommitLabel\":false}}}%%\n" + body);
        Assert.Contains(turned.Descendants(Svg + "text"), text => ((string?)text.Attribute("transform"))?.Contains("rotate(-45", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(level.Descendants(Svg + "text"), text => ((string?)text.Attribute("transform"))?.Contains("rotate", StringComparison.Ordinal) == true);
        Assert.Contains("a-rather-long-commit-identifier-2", Texts(level));
        Assert.True((float)turned.Attribute("width")! < (float)level.Attribute("width")!);
        PixelScene scene = MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        float[] commits = scene.Parts.Where(static part => part.Kind == ScenePartKind.Node && part.Id.StartsWith("a-rather", StringComparison.Ordinal)).Select(part => scene.PartBounds(scene.Parts.ToList().IndexOf(part)).Max.X).ToArray();
        Assert.Equal(3, commits.Length);
        Assert.Equal(50, commits[1] - commits[0], 0.5f);
    }

    /// <summary>
    /// TB/BT: <c>gitBranchLabelOffsetY</c> stands the branch label further from the commits and <c>gitBranchLabelShiftX</c> moves its
    /// box left (diagram-gitgraph layout/labels.ts lanesOf); both 0 in the classic family.
    /// </summary>
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void BranchLabelOffsetAndShift_MoveTheVerticalLabel(string direction) {
        string body = "gitGraph " + direction + ":\ncommit id: \"a\"\ncommit id: \"b\"";
        (float Gap, float Center) Measure(string variables) {
            PixelScene scene = MermaidDiagram.Arrange((variables.Length > 0 ? "%%{init:{\"themeVariables\":{" + variables + "}}}%%\n" : "") + body,
                new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            (Vector2 Min, Vector2 Max) label = scene.PartBounds(Index(scene, static part => part.Kind == ScenePartKind.Group && part.Id == "main"));
            (Vector2 Min, Vector2 Max) commit = scene.PartBounds(Index(scene, part => part.Kind == ScenePartKind.Node && part.Id == (direction == "TB" ? "a" : "b")));
            // The part's bounds take its lane line too: TB keeps the label at the top and moves the commits down, BT moves the
            // label (below the line's end) down.
            float gap = direction == "TB" ? commit.Min.Y : label.Max.Y - commit.Max.Y;
            return (gap, ((label.Min.X + label.Max.X) / 2) - ((commit.Min.X + commit.Max.X) / 2));
        }
        // The default family is redux (22 and 11); 0 is classic's.
        (float Gap, float Center) plain = Measure("\"gitBranchLabelOffsetY\":0,\"gitBranchLabelShiftX\":0");
        (float Gap, float Center) redux = Measure("");
        Assert.Equal(plain.Gap + 22, redux.Gap, 0.5f);
        Assert.Equal(plain.Center - 11, redux.Center, 0.5f);
        (float Gap, float Center) moved = Measure("\"gitBranchLabelOffsetY\":30,\"gitBranchLabelShiftX\":10");
        Assert.Equal(plain.Gap + 30, moved.Gap, 0.5f);
        Assert.Equal(plain.Center - 10, moved.Center, 0.5f);
    }

    private static int Index(PixelScene scene, Func<ScenePart, bool> match) {
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (match(scene.Parts[i]))
                return i;
        }

        return -1;
    }

    [Fact]
    public void MarkupInAMessage_IsAccepted() =>
        Assert.NotNull(MermaidDiagram.Arrange("gitGraph\ncommit msg:\"a = b < c > d <br> e\"\nbranch x\ncommit tag:\"a=b\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));

    /// <summary>Langium's string converter reads a written <c>\n</c> in a quoted branch name as a line break (shared
    /// parser/common-values.ts <c>unquote</c>), and the name is drawn on its lines (diagram-gitgraph layout/place.ts <c>nameLines</c>).</summary>
    [Fact]
    public void WrittenLineBreakInABranchName_BreaksTheLabel() {
        string[] texts = Texts(Render("gitGraph\ncommit\nbranch \"one\\ntwo\"\ncheckout \"one\\ntwo\"\ncommit"));
        Assert.Contains("one", texts);
        Assert.Contains("two", texts);
        Assert.DoesNotContain("one two", texts);
    }
}
