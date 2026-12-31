using System.Numerics;
using System.Runtime.CompilerServices;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceScriptNoteTests {
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void Scripts_UseMeasuredSmallerFontsAndIndependentBaselineOffsets(bool modern, bool superscript, bool attributes) {
        string tag = superscript ? "sup" : "sub";
        string suffix = attributes ? " title='a > b'" : "";
        string statement = $"Note over A,B: X<{tag}{suffix}>2</{tag}>Y";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\n" + statement);
        Assert.True(SequencePixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("X2Y", note.Text);
        Assert.Equal(statement, document.Text(note.SourceSpan!.Value).ToString());
        GeometryLabel first = Assert.Single(drawing.Labels, label => label.Value == "X");
        GeometryLabel script = Assert.Single(drawing.Labels, label => label.Value == "2");
        GeometryLabel last = Assert.Single(drawing.Labels, label => label.Value == "Y");
        Assert.Equal(first.FontSize / 1.2f, script.FontSize, 4);
        Assert.Equal(first.Y + (first.FontSize * (superscript ? -0.4f : 0.3f)), script.Y, 4);
        Assert.Equal(first.Y, last.Y);
        Assert.Equal(first.X + first.Width, script.X, 4);
        Assert.Equal(script.X + script.Width, last.X, 4);
        Assert.Equal(new LabelFont { Size = script.FontSize }.Measure("2"), script.Width, 4);
        AssertNoteContainsLabels(scene, drawing.Labels.Where(label => label.Value is "X" or "2" or "Y"));
        System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedScripts_WrapWithoutMergingStylesOrOverlappingAdjacentLines(bool modern) {
        const string statement = "Note over A,B: wrap: H<sub>2</sub>O and x<sup>2</sup> plus more words<br/>x<sup>3</sup> and H<sub>4</sub>O";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\n" + statement);
        Assert.True(SequencePixelLayout.Arrange(document, Options(modern) with { WrapWidth = 100 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("H2O and x2 plus more words x3 and H4O", note.Text);
        Assert.DoesNotContain(drawing.Labels, label => label.Value.Contains('<'));
        GeometryLabel[] scripts = drawing.Labels.Where(label => label.Value is "2" or "3" or "4").ToArray();
        Assert.Equal(4, scripts.Length);
        Assert.All(scripts, label => Assert.InRange(label.FontSize, 1, 15));
        int noteIndex = scene.Parts.ToList().IndexOf(note);
        (Vector2 min, Vector2 max) = scene.PartBounds(noteIndex);
        AssertNoteContainsLabels(scene, drawing.Labels.Where(label => label.Y >= min.Y && label.Y <= max.Y));
        GeometryLabel lower = Assert.Single(scripts, label => label.Value == "4");
        GeometryLabel upper = Assert.Single(scripts, label => label.Value == "3");
        Assert.True(lower.Y > upper.Y);
    }

    [Fact]
    public void NestedScriptsAndEncodedBreaks_KeepLogicalTextInEveryProfile() {
        const string raw = "<sub>A<sup>B</sup>C<br/>D</sub>E #60;sup#62;literal#60;/sup#62;";
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("ABC\nDE <sup>literal</sup>", plain);
        Assert.Equal(2, lines.Count);
        Assert.Equal(new[] { "A", "B", "C" }, lines[0].Runs.Select(run => run.Text));
        Assert.Equal(new[] { PixelTextScript.Subscript, PixelTextScript.Superscript, PixelTextScript.Subscript }, lines[0].Runs.Select(run => run.Script));
        Assert.Equal(new[] { "D", "E <sup>literal</sup>" }, lines[1].Runs.Select(run => run.Text));
        Assert.Equal(new[] { PixelTextScript.Subscript, PixelTextScript.None }, lines[1].Runs.Select(run => run.Script));
        Assert.True(RichLabel.TryRead(raw, false, out List<PixelTextLine>? portable, out string portablePlain));
        Assert.Equal("ABC\nDE <sup>literal</sup>", portablePlain);
        // Mermaid 13 draws <sub> and <sup> in every label, so portable labels place the same scripts.
        Assert.Equal(lines.SelectMany(line => line.Runs.Select(run => (run.Text, run.Script))), portable.SelectMany(line => line.Runs.Select(run => (run.Text, run.Script))));
    }

    [Fact]
    public void ScriptStorage_PreservesTheOrdinaryRunSize() => Assert.Equal(Unsafe.SizeOf<OrdinaryRun>(), Unsafe.SizeOf<PixelTextRun>());

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ScriptFragmentMeasurements_RespectHostFaceWeightAndSoftHyphens(bool monospace, bool bold) {
        var face = new ScriptFace();
        var font = new LabelFont { Size = 24, Face = face };
        var run = new PixelTextRun("AB\u00adCD", LabelDecoration.Italic, monospace, PixelTextScript.Superscript);
        LabelFont expected = monospace ? new LabelFont { Size = 20, Kind = LabelFontKind.Monospace } : font with { Size = 20 };
        Assert.Equal(expected.Measure("ABCD", bold), PixelText.MeasureFragment(run, run.Text, font, bold), 4);
        List<PixelTextLine> lines = [new([run])];
        var text = new PixelText(lines, font, 60, bold, breakLongWords: true);
        Assert.Equal(monospace ? "ABCD" : "AB-CD", string.Concat(text.Lines.ToArray().Select(line => line.Text)));
        Assert.Equal(monospace ? 1 : 2, text.Lines.Count);
        Assert.All(text.Lines.ToArray(), line => Assert.InRange(line.Width, 0, 60.01f));
        var drawing = new PixelSceneBuilder();
        text.Draw(drawing, text.Size / 2, 0, bold ? LabelDecoration.Bold : LabelDecoration.None);
        Assert.All(drawing.Labels, label => {
            Assert.Equal(20, label.FontSize);
            Assert.Equal(monospace ? null : face, label.FontFace);
            Assert.Equal(expected.Measure(label.Value, bold), label.Width, 4);
            Assert.True(label.Decoration.HasFlag(LabelDecoration.Italic));
        });
    }

    [Fact]
    public void ScriptLines_KeepOneLineHeightAndOnlyShiftTheirRuns() {
        // Mermaid 13 core text measuredBox: the lines stay one line height apart; a script run is shifted, not given room.
        List<PixelTextLine> lines = [
            new([new("first", Script: PixelTextScript.Subscript)]),
            new([new("second", Script: PixelTextScript.Superscript)])
        ];
        var text = new PixelText(lines, new LabelFont(), float.PositiveInfinity, false, lineHeight: 16);
        var drawing = new PixelSceneBuilder();
        text.Draw(drawing, text.Size / 2, 0, LabelDecoration.None);
        GeometryLabel first = drawing.Labels[0];
        GeometryLabel second = drawing.Labels[1];
        Assert.Equal(32, text.Size.Y, 0.01f);
        Assert.True(first.Y < second.Y);
        Assert.True(first.Y > 8 && second.Y < 24, "the subscript moves down and the superscript up from their line centres");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scripts_KeepSourceFontStylesAndRetainedScenesAfterContextReuse(bool modern) {
        const string source = "%%{init:{\"sequence\":{\"noteFontSize\":24,\"noteFontWeight\":700}}}%%\nsequenceDiagram\nNote over A: X<i><sup>2</sup></i>Y";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel script = Assert.Single(drawing.Labels, label => label.Value == "2");
        Assert.Equal(20, script.FontSize);
        Assert.True(script.Decoration.HasFlag(LabelDecoration.Bold | LabelDecoration.Italic));
        GeometryLabel normal = Assert.Single(drawing.Labels, label => label.Value == "Y");
        Assert.Equal(24, normal.FontSize);
        Assert.Equal(LabelDecoration.Bold, normal.Decoration);
        PixelScene scene = drawing.Build(size.X, size.Y);
        string before = SvgEncoder.EncodeToString(scene, new RasterOptions());
        context.ParseReused("sequenceDiagram\nOther->>Next: Different");
        Assert.Equal(before, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("X2Y", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note).Text);
    }

    private sealed class ScriptFace : ILabelFontFace {
        public string Family => "Script context";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.9f : 0.8f);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => coverage.Fill(255);
    }

    private readonly record struct OrdinaryRun(string Text, LabelDecoration Decoration, bool Monospace);

    private static void AssertNoteContainsLabels(PixelScene scene, IEnumerable<GeometryLabel> labels) {
        int index = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Note);
        (Vector2 min, Vector2 max) = scene.PartBounds(index);
        foreach (GeometryLabel label in labels) {
            float half = MathF.Max(label.FontSize, label.LineHeight) / 2;
            Assert.InRange(label.Y - half, min.Y - 0.01f, max.Y);
            Assert.InRange(label.Y + half, min.Y, max.Y + 0.01f);
            Assert.InRange(label.X, min.X - 0.01f, max.X);
            Assert.InRange(label.X + label.Width, min.X, max.X + 0.01f);
        }
    }

    private static PixelLayoutOptions Options(bool modern) => new() {
        DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        Width = 300,
        WrapWidth = 160
    };
}
