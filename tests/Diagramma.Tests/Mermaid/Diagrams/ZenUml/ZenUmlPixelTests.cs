using System.Numerics;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialImaging.Name)]
public sealed class ZenUmlPixelTests {
    [Theory]
    [InlineData(false, "loop Read the original request {A->C: Read}")]
    [InlineData(true, "loop Read the original request {A->C: Read}")]
    [InlineData(false, "if(ready){A->C: Read}else if(Read the original request){A->C: Retry}")]
    [InlineData(true, "if(ready){A->C: Read}else if(Read the original request){A->C: Retry}")]
    public void FrameHeadings_ClearCrossingLifelinesWithoutErasingTheFollowingBorder(bool modern, string frame) {
        string source = "zenuml\nA\nMiddle\nC\n" + frame + "\nA->C: After";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        DiagramTheme theme = modern ? DiagramTheme.Default : DiagramTheme.Classic;
        var options = new PixelLayoutOptions { DefaultTheme = theme, Font = new LabelFont { Face = new ContentFont { Transparent = true } } };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel heading = Assert.Single(drawing.Labels, label => label.Value.Contains("original request", StringComparison.Ordinal));
        PixelScene scene = drawing.Build(size.X, size.Y, theme: theme);
        int middle = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Middle");
        (Vector2 min, Vector2 max) = scene.PartBounds(middle);
        int x = (int)MathF.Floor((min.X + max.X) / 2);
        Assert.True(heading.Left < x && heading.Left + heading.Width > x + 3);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay });
        for (int y = (int)MathF.Ceiling(heading.Y - (heading.FontSize / 2) + 1); y < heading.Y + (heading.FontSize / 2) - 1; y++) {
            ReadOnlySpan<byte> onLine = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            ReadOnlySpan<byte> besideLine = raster.Pixels.Span.Slice(((y * raster.Width) + x + 3) * 4, 4);
            Assert.True(onLine.SequenceEqual(besideLine), $"A lifeline crossed the frame heading at {x},{y}.");
        }
        int group = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Group);
        int after = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Edge && scene.Parts[index].Text == "After");
        (Vector2 _, Vector2 frameEnd) = scene.PartBounds(group);
        (Vector2 captionStart, Vector2 _) = scene.PartBounds(after);
        Assert.True(captionStart.Y - frameEnd.Y >= 6, "A following caption needs room for its background without clearing the frame border.");
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(true, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 600)]
    public void LongNoteAtImplicitCaller_UsesReadableLinesAndFitsItsCanvas(bool modern, int width) {
        const string note = "The request carries the original source location and must stay readable next to the interaction it describes.";
        const string source = "zenuml\n// " + note + "\nif(ready){Api.read()}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            Width = width,
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        int part = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Note);
        Assert.Equal(note, scene.Parts[part].Text);
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        // Mermaid 13 sets a comment on one line however long, and the drawing widens to hold it (diagram-zenuml/src/layout/measure.ts:97-104).
        Assert.True(max.X - min.X > 600);
        Assert.Equal(20, max.Y - min.Y, 0.01f);
        (int Width, int Height) size = scene.GetSize();
        Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= size.Width && max.Y <= size.Height);
        Assert.Equal("// " + note, source.AsSpan(scene.Parts[part].SourceSpan!.Value.Start, scene.Parts[part].SourceSpan!.Value.Length).ToString());
    }

    [Theory]
    [InlineData(64, 300)]
    [InlineData(200, 120)]
    public void Comment_IsNotWrappedByTheTextOrHostBudgets(int wrapWidth, int hostWidth) {
        const string source = "zenuml\n// The request carries the original source location and must stay readable.\nClient->Api: Read";
        (Vector2 Min, Vector2 Max) Note(PixelLayoutOptions options) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
            return scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Note));
        }
        (Vector2 min, Vector2 max) = Note(new PixelLayoutOptions { WrapWidth = wrapWidth, Width = hostWidth });
        (Vector2 freeMin, Vector2 freeMax) = Note(new PixelLayoutOptions());
        Assert.Equal(freeMax.X - freeMin.X, max.X - min.X, 0.01f);
        Assert.Equal(20, max.Y - min.Y, 0.01f);
    }

    public static TheoryData<string, int> InvalidDisplayText() {
        var result = new TheoryData<string, int>();
        foreach (string source in new[] {
            "zenuml\n\"{0}\"->Api: Read", "zenuml\nApi as \"{0}\"\nApi.read()", "zenuml\nApi.\"{0}\"()",
            "zenuml\nApi.read(\"{0}\")", "zenuml\nif(\"{0}\"){Api.read()}", "zenuml\nApi->Store: {0}",
            "zenuml\n// {0}\nApi.read()", "zenuml\ngroup \"{0}\" {{\nApi\n}}", "zenuml\ntitle {0}",
        }) {
            foreach (int codepoint in new[] { 0, 0xd800, 0xdc00, 0xfffe })
                result.Add(source, codepoint);
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(InvalidDisplayText))]
    public void InvalidXmlDisplayText_ReportsItsOriginalRangeInsteadOfEmittingInvalidSvg(string template, int codepoint) {
        string invalid = new((char)codepoint, 1);
        string source = template.Replace("{0}", invalid, StringComparison.Ordinal).Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidLabelText, diagnostic.Code);
        Assert.Contains(invalid, document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("zenuml\nif(ready){Api.read()}")]
    [InlineData("zenuml\nApi.read(){if(ready){Api.one(){Api.two(){Api.three(){Api.four(){Api.five(){Api.six(){Api.seven()}}}}}}}}")]
    [InlineData("zenuml\n@Starter Client\nApi.read(){if(ready){Api.one()\nref(\"Read protocol\",Client,Store)}}")]
    [InlineData("zenuml\n@Starter Client\nApi.read(){if(ready){Api.one()\n// An important note about the referenced interaction\nref(\"Read protocol\",Client,Store)}}")]
    [InlineData("zenuml\n@Starter Client\nApi.read(){if(ready){Api.one()\n== Read phase ==\nStore.load()}}")]
    [InlineData("zenuml\nif(ready){section \"Read\" {ref(\"Read flow\")}}")]
    public void Frames_ContainTheirSourceOwnedMessagesReferencesAndNotes(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        int frame = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Group && scene.Parts[index].Text == "alt [if ready]");
        SourceSpan owner = scene.Parts[frame].SourceSpan!.Value;
        (Vector2 min, Vector2 max) = scene.PartBounds(frame);
        (int Width, int Height) imageSize = scene.GetSize();
        Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= imageSize.Width && max.Y <= imageSize.Height);
        foreach (int child in Enumerable.Range(0, scene.Parts.Count)) {
            if (child == frame || scene.Parts[child].Kind == ScenePartKind.Node || scene.Parts[child].SourceSpan is not { } span || span.Start < owner.Start || span.End > owner.End)
                continue;
            (Vector2 childMin, Vector2 childMax) = scene.PartBounds(child);
            Assert.True(childMin.X >= min.X && childMax.X <= max.X && childMin.Y >= min.Y && childMax.Y <= max.Y,
                $"Frame {min}..{max} did not contain {scene.Parts[child].Text} at {childMin}..{childMax}.");
        }
    }

    [Fact]
    public void Divider_RemainsCenteredAcrossParticipantsWhenSelfCallsWidenTheCanvas() {
        const string source = "zenuml\n@Starter Client\nApi.read(){Api.veryLongSelfInvocationThatMustWrapAcrossSeveralLines()\n== Phase ==\n}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        int client = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Client");
        int api = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Api");
        int divider = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Group && scene.Parts[index].Text == "Phase");
        (Vector2 left, Vector2 _) = scene.PartBounds(client);
        (Vector2 _, Vector2 right) = scene.PartBounds(api);
        (Vector2 start, Vector2 end) = scene.PartBounds(divider);
        Assert.Equal((left.X + right.X) / 2, (start.X + end.X) / 2, 2);
    }

    [Theory]
    [InlineData("zenuml\nA\nMiddle\nC\nA->C: Read", "Read")]
    [InlineData("zenuml\nA\nMiddle\nC\nA->A: Read all the words of this", "Read all the words of this")]
    [InlineData("zenuml\nA\nMiddle\nC\nA.call() {\nr = readAllTheWords()\n}", "r = readAllTheWords()")]
    [InlineData("zenuml\nA\nMiddle\nC\n// all the words of this comment\nA->C: Read", "all the words of this comment")]
    public void CrossingLifeline_IsClearedBehindTheWords(string source, string words) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic, Font = new LabelFont { Face = new ContentFont { Transparent = true } } };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == words);
        PixelScene scene = drawing.Build(size.X, size.Y, theme: DiagramTheme.Classic);
        int middle = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Middle");
        (Vector2 min, Vector2 max) = scene.PartBounds(middle);
        int x = (int)MathF.Floor((min.X + max.X) / 2);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Overlay, Background = 0xffffff });
        for (int y = (int)MathF.Ceiling(label.Y - (label.LineHeight / 2) + 1); y < label.Y + (label.LineHeight / 2) - 3; y++) { // the text's box ends on the message line
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            int expected = DiagramTheme.Classic.Background.Rgb;
            Assert.True(color[0] == ((expected >> 16) & 255) && color[1] == ((expected >> 8) & 255) && color[2] == (expected & 255),
                $"Lifeline remained behind message at {x},{y}: {color[0]},{color[1]},{color[2]} expected {expected:X6}.");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    [InlineData(256)]
    public void ParticipantCaptions_RemainVisibleAtSupportedFontExtremes(int fontSize) {
        const string source = "zenuml\n@Service <<business>> Api\nApi.run()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Font = new LabelFont { Size = fontSize } }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        string captions = string.Concat(drawing.Labels.Select(label => label.Value));
        Assert.Contains("«business»", captions, StringComparison.Ordinal);
        Assert.Contains("@Service", captions, StringComparison.Ordinal);
        Assert.All(drawing.Labels, label => {
            Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X + 0.1f);
            Assert.True(label.Y >= 0 && label.Y <= size.Y);
        });
    }

    [Fact]
    public void Mirroring_LeavesTheImplicitCallerAtTheTopOnly() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init:{'zenuml':{'mirrorActors':true}}}%%\nzenuml\nApi.read()"));
        int implicitCaller = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Group);
        (Vector2 _, Vector2 bottom) = scene.PartBounds(implicitCaller);
        Assert.True(bottom.Y < scene.GetSize().Height / 2f);
    }

    [Fact]
    public void ParticipantFreeComment_DoesNotInventAnInteractionSubject() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n// Important reference\nref(\"Read\")"));
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(-1, note.From);
    }

    [Theory]
    [InlineData("result = Api.read()", "result")]
    [InlineData("Record result = Api.read(id)", "result:Record")]
    [InlineData("entry = new Entry(id)", "entry")]
    public void Assignment_EmitsSourceOwnedReplyFromCalleeToCaller(string call, string result) {
        string source = "zenuml\n" + call;
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        ScenePart[] messages = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Equal(result, messages[1].Text);
        Assert.Equal(messages[0].From, messages[1].To);
        Assert.Equal(messages[0].To, messages[1].From);
        Assert.Equal(messages[0].SourceSpan, messages[1].SourceSpan);
        Assert.DoesNotContain("=", messages[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void QuotedAssignmentReply_UsesDecodedTextAndTheOriginalCallSource() {
        const string source = "zenuml\n\"read\\nresult\" = Api.read()";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        ScenePart[] messages = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(new[] { "read()", "read\nresult" }, messages.Select(part => part.Text));
        Assert.Equal(messages[0].SourceSpan, messages[1].SourceSpan);
        XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void EmptyAssignmentTarget_DoesNotInventAnEmptyReply() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n\"\" = Api.read()"));
        Assert.Equal("read()", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }

    [Fact]
    public void DirectReturn_KeepsTheAssignmentReply() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\nresult = Api.read() { return found }"));
        ScenePart[] messages = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        // Mermaid 13 draws both.
        Assert.Equal(["read()", "found", "result"], messages.Select(part => part.Text));
    }

    [Fact]
    public void BranchReturn_PreservesTheFollowingAssignmentReplyAndItsCaller() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\nresult = Api.read() { if(missing){return empty} }"));
        ScenePart[] messages = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(new[] { "read()", "empty", "result" }, messages.Select(part => part.Text));
        Assert.Equal(messages[0].From, messages[^1].To);
    }

    private sealed class ContentFont : ILabelFontFace, ILabelFontResolver {
        internal bool Transparent;
        internal readonly List<string> Drawn = [];
        internal readonly List<GeometryLabel> Ink = [];
        public string Family => "Zen content test";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) => this;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size / 2;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) {
            Ink.Add(label);
            return new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        }
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            Drawn.Add(label.Value);
            if (Transparent) {
                coverage.Clear();
                return;
            }
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), left, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), top, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CpuRaster_ReceivesParticipantMessageFrameAndCommentText(bool modern) {
        const string source = "zenuml\n@Actor Client\n// Important request\nClient->Api: Read\nif(allowed){Api->Store: Load}";
        var face = new ContentFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = (modern ? DiagramTheme.Default : DiagramTheme.Classic) with { Text = 0x223344, ActorText = 0x223344, NoteText = 0x223344 },
            FontResolver = face,
        }));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        string received = string.Join(' ', face.Drawn);
        foreach (string expected in new[] { "Client", "Api", "Store", "Read", "Load", "Important request", "ALT", "IF", "allowed" })
            Assert.Contains(expected, received, StringComparison.Ordinal);
        Assert.True(raster.Pixels.Span.IndexOfAnyExcept(raster.Pixels.Span[0]) >= 0);
        foreach (GeometryLabel label in face.Ink.Where(label => label.Value.Length > 0)) {
            int x = (int)MathF.Floor(label.Left + (label.Width / 2)), y = (int)MathF.Floor(label.Y);
            Assert.InRange(x, 0, raster.Width - 1);
            Assert.InRange(y, 0, raster.Height - 1);
            ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            Assert.True(color[0] == 0x22 && color[1] == 0x33 && color[2] == 0x44 && color[3] == 255,
                $"{label.Value} ink {label.Color:X6} at {x},{y}: {color[0]:X2}{color[1]:X2}{color[2]:X2}{color[3]:X2}");
        }
    }

    [Fact]
    public void DollarIdentifiers_RemainAuthoredInEndpointsAndHeaderHits() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n$Client->$Api: Read"));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("$Client", scene.Parts[edge.From].Id);
        Assert.Equal("$Api", scene.Parts[edge.To].Id);
        (Vector2 min, Vector2 max) = scene.PartBounds(edge.To);
        Assert.Equal(edge.To, scene.HitTest((min + max) / 2, 0));
    }

    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void LongGroupCaption_ReservesMeasuredHeightBeforeParticipantHeaders(int width) {
        string source = "zenuml\ngroup \"" + string.Concat(Enumerable.Repeat("Meaningful boundary caption ", 12)) + "\" {\nApi\nStore\n}\nApi->Store: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Width = width }, null, out PixelSceneBuilder? drawing, out _));
        float headerTop = drawing.Labels.Where(label => label.Value is "Api" or "Store").Min(label => label.Y - (label.FontSize / 2));
        GeometryLabel[] caption = drawing.Labels.Where(label => label.Value.Contains("caption", StringComparison.Ordinal) || label.Value.Contains("boundary", StringComparison.Ordinal)).ToArray();
        Assert.True(caption.Length > 1);
        Assert.All(caption, label => Assert.True(label.Y + (label.FontSize / 2) < headerTop));
    }

    [Fact]
    public void Configuration_ChangesSpacingMirroringAndNumbersWithoutChangingIdentity() {
        const string body = "zenuml\nClient->Api: Read\nApi->Store: Load";
        const string source = "%%{init: {'zenuml':{'actorMargin':100,'mirrorActors':true,'showSequenceNumbers':true,'useMaxWidth':false}}}%%\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.False(document.HasErrors);
        Assert.Contains(drawing.Labels, label => label.Value == "1");
        Assert.Contains(drawing.Labels, label => label.Value == "2");
        Assert.Equal(2, drawing.Labels.Count(label => label.Value == "Client"));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(new[] { "Read", "Load" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        Assert.True(size.X > natural.GetSize().Width);
        Assert.True(size.Y > natural.GetSize().Height);
        string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)), new RasterOptions());
        Assert.DoesNotContain("max-width:", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("'wide'")]
    public void InvalidActorMargin_WarnsAtOriginalValueAndUsesReadableDefault(string value) {
        string source = "%%{init: {'zenuml':{'actorMargin':" + value + "}}}%%\nzenuml\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains(value.Trim('\''), document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void OutOfRangeAuthoredWidth_WarnsAtItsOriginalValueAndUsesAReadableDefault() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nApi 3000000000\nClient->Api: Read");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.False(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ZenUmlInvalidWidth, diagnostic.Code);
        Assert.Equal("3000000000", document.Text(diagnostic.Span).ToString());
        int api = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "Api");
        (Vector2 min, Vector2 max) = scene.PartBounds(api);
        Assert.InRange(max.X - min.X, 40, 200);
    }

    [Fact]
    // Mermaid 13 writes every participant label, a figure's caption included, in the actor text paint (render/symbols.ts).
    public void FigureCaptions_UseTheActorTextPaint() {
        const string source = "zenuml\n@Actor Client\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        DiagramTheme theme = DiagramTheme.Classic with { Background = 0xffffff, Text = 0x112233, ActorFill = 0x112233, ActorText = 0xffffff };
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(0xffffff, Assert.Single(drawing.Labels, label => label.Value == "Client").Color);
        Assert.Equal(0xffffff, Assert.Single(drawing.Labels, label => label.Value == "Api").Color);
    }

    [Fact]
    public void EffectiveAliasHeader_PointsToTheDeclarationThatProvidedItsText() {
        const string source = "zenuml\nClient->Api: Read\n@Database Api as \"Store API\"";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        ScenePart part = Assert.Single(scene.Parts, part => part.Id == "Api");
        Assert.Equal("Store API", part.Text);
        Assert.Equal("@Database Api as \"Store API\"", source.AsSpan(part.SourceSpan!.Value.Start, part.SourceSpan.Value.Length).ToString());
    }

    [Theory]
    [InlineData("zenuml\n// Note\nClient->Api: Read", "Client", false)]
    [InlineData("zenuml\n// Note\nApi.read()", "External caller", false)]
    [InlineData("zenuml\nA.x(){\n// Note\nB.y()}", "A", true)]
    [InlineData("zenuml\nA.x(){\n// Note\nreturn y}", "A", true)]
    [InlineData("zenuml\nA.x(){\n// Note\nnew B()}", "A", true)]
    [InlineData("zenuml\nB\nA\nA.x(){\n// Note\nnew B()}", "B", true)] // a creation to the left; the sender A is active
    [InlineData("zenuml\nA\nB\n// Note\nref(\"Read\",B,A)", "B", false)]
    [InlineData("zenuml\nA\nB\n// Note\nif(ready){A->B: Read}", "A", false)]
    [InlineData("zenuml\nA\nB\n// Note\n== Phase ==", "A", false)]
    public void Comment_AnchorsToItsNativeInteractionSubject(string source, string subject, bool occurrence) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        int target = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind != ScenePartKind.Edge && (scene.Parts[index].Id == subject || scene.Parts[index].Text == subject));
        int note = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Kind == ScenePartKind.Note);
        Assert.Equal(target, scene.Parts[note].From);
        (Vector2 targetMin, Vector2 targetMax) = scene.PartBounds(target);
        (Vector2 noteMin, Vector2 noteMax) = scene.PartBounds(note);
        // Mermaid 13 starts a comment a pixel right of the lifeline, or of the sender's occurrence (diagram-zenuml/src/layout/core-comment.ts:20).
        // A fragment's comment stands at its frame's left edge.
        int frame = source.Contains("if(", StringComparison.Ordinal) ? Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text.StartsWith("alt", StringComparison.Ordinal)) : -1;
        float left = frame >= 0 ? scene.PartBounds(frame).Min.X : (targetMin.X + targetMax.X) / 2;
        Assert.Equal(left + (occurrence ? 8 : 1), noteMin.X, 0.6f);
    }

    [Fact]
    public void Comments_AreVisibleNotesWithOriginalOwnership() {
        const string source = "zenuml\n// Important request\nClient->Api: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("Important request", note.Text);
        Assert.Equal("// Important request", document.Text(note.SourceSpan!.Value).ToString());
        Assert.Contains(drawing.Labels, label => label.Value.Contains("Important", StringComparison.Ordinal));
    }
    public static TheoryData<string, bool, int> CleanCases() {
        var result = new TheoryData<string, bool, int>();
        JsonArray corpus = ZenUmlConformanceTests.Corpus();
        foreach (JsonNode? entry in corpus) {
            if (ZenUmlConformanceTests.HasExpectedErrors(entry!))
                continue;
            foreach (bool modern in new[] { false, true }) {
                foreach (int width in new[] { 300, 600, 1200 })
                    result.Add(entry!["id"]!.GetValue<string>(), modern, width);
            }
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(CleanCases))]
    public void NativeCleanCases_RenderFiniteSvgWithSourceOwnedParts(string id, bool modern, int width) {
        JsonArray corpus = ZenUmlConformanceTests.Corpus();
        string source = corpus.Single(entry => entry!["id"]!.GetValue<string>() == id)!["source"]!.GetValue<string>();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        JsonNode before = ZenUmlConformanceTests.Model(document);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            Width = width,
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        Assert.False(document.HasErrors);
        Assert.True(JsonNode.DeepEquals(before, ZenUmlConformanceTests.Model(document)));
        (int Width, int Height) size = scene.GetSize();
        Assert.InRange(size.Width, 1, 20000);
        Assert.InRange(size.Height, 1, 20000);
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal("svg", root.Name.LocalName);
        foreach (ScenePart part in scene.Parts) {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.InRange(span.Start, 0, source.Length);
            Assert.InRange(span.End, span.Start, source.Length);
        }
        foreach (ScenePart? part in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            Assert.InRange(part.From, 0, scene.Parts.Count - 1);
            Assert.InRange(part.To, 0, scene.Parts.Count - 1);
            Assert.True(part.Directed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallsAndReturn_KeepLogicalEndpointsAndHeaderHitsAfterContextReuse(bool modern) {
        const string source = "zenuml\nApi.run() {\nStore.read()\nreturn result\n}";
        PixelScene scene;
        using (var context = new MermaidParserContext()) {
            scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source, ZenUmlParser.Instance), new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
            context.ParseReused("pie\n\"Other\":1");
        }
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(3, edges.Length);
        Assert.Equal(new[] { ">Api", "Api>Store", "Api>" }, edges.Select(edge => scene.Parts[edge.From].Id + ">" + scene.Parts[edge.To].Id));
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind != ScenePartKind.Node)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
        }
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Pixels.Length > 0);
        Assert.True(raster.Width > 0 && raster.Height > 0);
    }

    [Theory]
    [InlineData(1, 10, 10, DiagnosticCode.TooManyNodes)]
    [InlineData(10, 1, 10, DiagnosticCode.TooManyEdges)]
    [InlineData(10, 10, 1, DiagnosticCode.NestingTooDeep)]
    public void HostBudgets_ReportTheOriginalOffendingSource(int nodes, int edges, int depth, DiagnosticCode expected) {
        const string source = "zenuml\nApi.run() {\nStore.read() {\nreturn value\n}\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = nodes, MaxEdges = edges, MaxDepth = depth }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == expected && diagnostic.Span.Length > 0 && diagnostic.Span.End <= source.Length);
    }

    /// <summary>At a narrow host's width a number of several parts reaches the side of the frame round its message, and the side stops short of it.</summary>
    [Fact]
    public void FrameSide_IsClearedBehindANumber() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nA\nB\nC\nD\nE\nF\nA.a() {\nB.b() {\nif(x) {\nB->C: go\n}\n}\n}");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic, Width = 300 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel number = Assert.Single(drawing.Labels, label => label.Value == "1.1.1.1");
        PixelScene scene = drawing.Build(size.X, size.Y, theme: DiagramTheme.Classic);
        float side = Assert.Single(Enumerable.Range(0, scene.Parts.Count).Where(index => scene.Parts[index].Kind == ScenePartKind.Group).Select(index => scene.PartBounds(index).Min.X), x => x > number.X && x < number.X + number.Width);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.FillRectangle && MathF.Abs(command.A.X - side) < 0.1f && command.B.X - command.A.X is > 0.9f and < 1.1f && command.A.Y < number.Y && command.B.Y > number.Y);
    }
}
