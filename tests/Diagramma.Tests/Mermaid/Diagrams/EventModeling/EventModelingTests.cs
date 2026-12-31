using System.Numerics;
using System.Text;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialImaging.Name)]
public sealed class EventModelingTests {
    private sealed class DataWrappingFont : ILabelFontFace, ILabelFontResolver {
        public string Family => "Data wrapping test";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) =>
            fallbackKind == LabelFontKind.Monospace ? this : null;
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            float width = 0;
            foreach (Rune rune in text.EnumerateRunes()) {
                int c = rune.Value;
                width += c is 0xad or 0x200b ? 0 : c is (>= 0x2e80 and <= 0x9fff) or (>= 0xf900 and <= 0xfaff) or (>= 0xff00 and <= 0xff60) ? 2 : 1;
            }
            return width;
        }
        public LabelInkBounds GetInkBounds(in GeometryLabel label) => new(default, default);
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) { }
    }

    private sealed class ThemeResolver : IThemeValueResolver {
        internal readonly Dictionary<string, string> Values = new(StringComparer.Ordinal);
        internal readonly List<(string Name, string Value, SourceSpan Span)> Calls = [];

        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Calls.Add((name, value, span));
            bool found = Values.TryGetValue(value, out string? result);
            resolved = result ?? string.Empty;
            return found;
        }
    }

    private sealed class TestFont : ILabelFontFace, ILabelFontResolver {
        internal int ResolveCalls, RenderCalls, BoldMeasures, PlainMeasures;
        internal bool InvalidAdvance, InvalidBounds, ResolveMonospace, ResolveDefault;
        public string Family => "Host Test Sans";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            ResolveCalls++;
            return family == "Host Test Sans" || (ResolveMonospace && family == "monospace" && fallbackKind == LabelFontKind.Monospace)
                || (ResolveDefault && family == LabelFont.SansFamily && fallbackKind == LabelFontKind.Sans) ? this : null;
        }
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            if (InvalidAdvance)
                return float.NaN;
            if ((decoration & LabelDecoration.Bold) != 0)
                BoldMeasures++;
            else
                PlainMeasures++;
            float width = text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.8f : 0.5f);
            for (int i = 1; i < text.Length; i++) {
                if (text[i - 1] == 'A' && text[i] == 'V')
                    width -= size * 0.4f;
            }
            return width;
        }
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            InvalidBounds ? new(new(float.NaN), Vector2.Zero) :
                new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RenderCalls++;
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), 0, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), 0, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }

    [Fact]
    public void Frames_ParseAcrossLinesAndOnTheSameLine() {
        const string source = "eventmodeling tf 01 ui Shop.Browse timeframe 02 command Shop.Order ->> 01\nrf 03 evt Saved\nentity Shop.Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        List<EventModelingFrame> frames = All<EventModelingFrame>(document);
        Assert.Equal(3, frames.Count);
        Assert.Equal(EventModelingKind.Command, frames[1].Kind);
        Assert.Equal("Shop.Order", frames[1].Name.ToString());
        Assert.Equal("01", Assert.Single(All<EventModelingSource>(document)).Id.ToString());
        Assert.True(frames[2].IsReset);
        Assert.Equal("Shop.Order", Assert.Single(All<EventModelingEntity>(document)).Name.ToString());
    }

    [Fact]
    public void Recovery_SourceIdConsumesAtMostThreeDigitsWithoutDiscardingTheFrame() {
        const string source = "eventmodeling tf 1 evt A ->> 1234 tf 2 cmd B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        List<EventModelingFrame> frames = All<EventModelingFrame>(document);
        Assert.Equal(["1", "2"], frames.Select(frame => frame.Id.ToString()));
        EventModelingSource reference = Assert.Single((EventModelingSource[])[.. frames[0].Sources]);
        Assert.Equal("123", reference.Id.ToString());
        Assert.Equal("123", source.Substring(reference.IdSpan.Start, reference.IdSpan.Length));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal("4", document.Text(error.Span).ToString());
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EventModelingUnknownSource);
        Assert.Equal("123", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void Recovery_FourDigitFrameIdStillRejectsTheFrame() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1234 evt A tf 2 cmd B");
        Assert.True(document.HasErrors);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
    }

    [Theory]
    [InlineData("{ tf 1 evt Hidden {x}")]
    [InlineData("\" tf 1 evt Hidden \"")]
    [InlineData("' tf 1 evt Hidden '")]
    [InlineData("{\ntf 1 evt Hidden\n}")]
    public void Recovery_UnexpectedDataTokenDoesNotRecoverFramesInsideIt(string token) {
        string source = $"eventmodeling {token}\ntf 2 evt Visible";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        EventModelingFrame frame = Assert.Single(All<EventModelingFrame>(document));
        Assert.Equal("2", frame.GetIdText());
        Assert.Equal("tf 2 evt Visible", document.Text(frame.Node.Span).ToString());
    }

    [Theory]
    [InlineData("eventmodelingX\ntf 01 evt A", "01")]
    [InlineData("eventmodelingX\ntf 01 evt A\ntf 02 cmd evt\ntf 03 evt B", "01,03")]
    public void Recovery_InvalidHeaderPreservesFollowingFrames(string source, string ids) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ExpectedHeader);
        Assert.Equal(ids.Split(','), All<EventModelingFrame>(document).Select(frame => frame.GetIdText()));
        Assert.Single(All<EventModelingDiagram>(document));
    }

    [Theory]
    [InlineData("eventmodeling tf")]
    [InlineData("eventmodeling note")]
    [InlineData("eventmodeling gwt")]
    [InlineData("eventmodeling tf 1 evt Order ->>   ")]
    [InlineData("eventmodeling tf 1 evt Order ->> %%{wrap}%%")]
    public void MissingFrameIdAtEnd_ReportsExpectedTokenAtOriginalEnd(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.Length, 0), error.Span);
        Assert.Equal("Expected a frame id such as `01`, got the end of the text.", error.Message);
    }

    [Theory]
    [InlineData("eventmodeling tf 1", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got the end of the text.")]
    [InlineData("eventmodeling tf 1 evt", "Expected a name, got the end of the text.")]
    [InlineData("eventmodeling tf 1 evt A.", "Expected a name, got the end of the text; a name goes after each `.`.")]
    [InlineData("eventmodeling entity X.", "Expected a name, got the end of the text; a name goes after each `.`.")]
    [InlineData("eventmodeling entity", "Expected a name, got the end of the text.")]
    [InlineData("eventmodeling data", "Expected a name, got the end of the text.")]
    [InlineData("eventmodeling data D", "Expected a data block: `{`, its lines, then `}` on a line of its own, got the end of the text.")]
    [InlineData("eventmodeling note 1", "Expected a data block: `{`, its lines, then `}` on a line of its own, got the end of the text.")]
    [InlineData("eventmodeling data D `", "Expected a data type such as `json`, got the end of the text.")]
    [InlineData("eventmodeling data D `json", "Expected `` ` ``, got the end of the text.")]
    [InlineData("eventmodeling tf 1 evt A `json`", "Expected inline data such as `{ … }` or `\"…\"`, got the end of the text.")]
    [InlineData("eventmodeling tf 1 evt A [[", "Expected a name, got the end of the text.")]
    [InlineData("eventmodeling tf 1 evt A [[D", "Expected `]]`, got the end of the text.")]
    [InlineData("eventmodeling gwt 1", "Expected `given`, got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt", "Expected a name, got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt A", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), `when` or `then`, got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt A when", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt A when ui B", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`) or `then`, got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt A then", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got the end of the text.")]
    [InlineData("eventmodeling gwt 1 given evt A then ui", "Expected a name, got the end of the text.")]
    public void IncompleteConstructAtEnd_ReportsReferenceExpectedToken(string source, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.Length, 0), error.Span);
        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData("eventmodeling tf 1 invalid")]
    [InlineData("eventmodeling tf 1 evt data")]
    [InlineData("eventmodeling data D `invalid")]
    [InlineData("eventmodeling data D `json x")]
    [InlineData("eventmodeling gwt 1 given evt data")]
    public void InvalidFinalToken_IsNotReportedAsEndOfText(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic =>
            diagnostic.Code == DiagnosticCode.UnexpectedToken && !diagnostic.Message.Contains("got the end of the text", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("eventmodeling tf abc", "abc", "Expected a frame id such as `01`, got `abc`.")]
    [InlineData("eventmodeling tf 1 bad", "bad", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got `bad`.")]
    [InlineData("eventmodeling tf 1 5555", "555", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got `555`; a frame id has one to three digits.")]
    [InlineData("eventmodeling tf 1 evt 25", "25", "Expected a name, got `25`; a name starts with a letter or `_`.")]
    [InlineData("eventmodeling tf 1 evt data", "data", "Expected a name, got `data`; `data` is a keyword and cannot be a name.")]
    [InlineData("eventmodeling tf 1 evt Abc.data", "data", "Expected a name, got `data`; a name goes after each `.`.")]
    [InlineData("eventmodeling data 12", "12", "Expected a name, got `12`; a name starts with a letter or `_`.")]
    [InlineData("eventmodeling data D `ui", "ui", "Expected a data type such as `json`, got `ui`.")]
    [InlineData("eventmodeling gwt 1 none", "none", "Expected `given`, got `none`.")]
    [InlineData("eventmodeling gwt 1 given xxx", "xxx", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got `xxx`.")]
    [InlineData("eventmodeling gwt 1 given evt A then ui 5", "5", "Expected a name, got `5`; a name starts with a letter or `_`.")]
    [InlineData("eventmodeling gwt 1 given evt A 12", "12", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), `when` or `then`, got `12`; a frame id has one to three digits.")]
    [InlineData("eventmodeling gwt 1 given evt A when ui B 12", "12", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`) or `then`, got `12`; a frame id has one to three digits.")]
    [InlineData("eventmodeling tf 1 evt Order [[12", "12", "Expected a name, got `12`; a name starts with a letter or `_`.")]
    [InlineData("eventmodeling data D `json 12", "12", "Expected `` ` ``, got `12`.")]
    [InlineData("eventmodeling tf ab%%{wrap}%%cd", "ab%%{wrap}%%cd", "Expected a frame id such as `01`, got `abcd`.")]
    [InlineData("eventmodeling tf 1 evt da%%{wrap}%%ta", "da%%{wrap}%%ta", "Expected a name, got `data`; `data` is a keyword and cannot be a name.")]
    [InlineData("eventmodeling tf abcdefghijklmnopqrstuvwxyz", "abcdefghijklmnopqrstuvwxyz", "Expected a frame id such as `01`, got `abcdefghijklmnopqrstuvwx…`.")]
    public void UnexpectedWordOrNumber_ReportsReferenceExpectedToken(string source, string token, string message) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.IndexOf(token, StringComparison.Ordinal), token.Length), error.Span);
        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData("eventmodeling tf 1 bad tf 2 evt B", "bad")]
    [InlineData("eventmodeling tf 1 evt data tf 2 evt B", "data")]
    [InlineData("eventmodeling gwt 1 given xxx tf 2 evt B", "xxx")]
    public void UnexpectedWord_StillRecoversFollowingFrame(string source, string token) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.IndexOf(token, StringComparison.Ordinal), token.Length), error.Span);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).GetIdText());
    }

    [Theory]
    [InlineData("eventmodeling tf 1 evt A \"oops", "\"", 1)]
    [InlineData("eventmodeling tf 1 evt A '???oops", "'???", 1)]
    [InlineData("eventmodeling tf 1 evt A {???oops", "{???", 1)]
    [InlineData("eventmodeling tf 1 evt A {??%%{wrap}%%??next", "{??%%{wrap}%%??", 1)]
    [InlineData("eventmodeling tf 1 evt A \"???->> 1", "\"???", 1)]
    [InlineData("eventmodeling tf 1 evt A {???/* comment */tf 2 evt Next", "{???", 1)]
    [InlineData("eventmodeling data D {\ncontent\ntf 2 evt Next", "{", 1)]
    [InlineData("eventmodeling\r\n\r tf 1 evt A {", "{", 3)]
    [InlineData("eventmodeling\u2028tf 1 evt A {", "{", 1)]
    [InlineData("eventmodeling\n%%{init:{\n\"theme\":\"default\"\n}}%%\ntf 1 evt A {", "{", 5)]
    public void UnclosedData_ReportsReferenceErrorAndOriginalLine(string source, string token, int line) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        bool block = token[0] == '{';
        DiagnosticCode code = block ? DiagnosticCode.UnclosedBlock : DiagnosticCode.UnterminatedString;
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == code);
        Assert.Equal(new SourceSpan(source.LastIndexOf(token, StringComparison.Ordinal), token.Length), error.Span);
        string expected = block
            ? $"Unclosed data: the `{{` at line {line} is not closed. Inline data ends with `}}` on its line; a data block starts a new line after `{{` and ends with `}}` on a line of its own."
            : $"Unclosed quote: the `{token[0]}` at line {line} has no closing `{token[0]}` on its line. Inline data in quotes ends on the line it starts.";
        Assert.Equal(expected, error.Message);
    }

    [Fact]
    public void ClosedInlineData_DoesNotReportUnclosedData() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt A \"\"");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic =>
            diagnostic.Code is DiagnosticCode.UnterminatedString or DiagnosticCode.UnclosedBlock);
    }

    [Fact]
    public void UnclosedData_RecoversFollowingFrame() {
        const string source = "eventmodeling data D {\ncontent\ntf 2 evt Next";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnclosedBlock);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).GetIdText());
        Assert.Empty(All<EventModelingDataBlock>(document));
    }

    [Theory]
    [InlineData("eventmodeling tf 9 evt C ->> 8 gwt 1 given evt X then data\n' \ntf 99 evt Tail")]
    [InlineData("eventmodeling gwt 1 given tf\n{\ntf 99 evt Tail")]
    [InlineData("eventmodeling tf 2 cmd X [[abc\ndata\n{ // comment\ntf 99 evt Tail")]
    public void Recovery_SkipsUnviableUnexpectedStatementBeforeUnclosedData(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic =>
            diagnostic.Code is DiagnosticCode.UnterminatedString or DiagnosticCode.UnclosedBlock);
        Assert.Contains(All<EventModelingFrame>(document), frame => frame.GetIdText() == "99");
    }

    [Theory]
    [InlineData("eventmodeling @", "@", "@")]
    [InlineData("eventmodeling tf @", "@", "@")]
    [InlineData("eventmodeling tf 1 evt A @@@next", "@@@", "@@@")]
    [InlineData("eventmodeling tf 1 evt A -oops", "-", "-")]
    [InlineData("eventmodeling tf 1 evt A [[X]", "]", "]")]
    [InlineData("eventmodeling tf 1 evt A @%%{wrap}%%!?next", "@%%{wrap}%%!?", "@!?")]
    [InlineData("eventmodeling tf 1 evt A !!!!!!!!!!!!!!!!!!!!!!!!!!!!!!", "!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!", "!!!!!!!!!!!!!!!!!!!!!!!!…")]
    [InlineData("eventmodeling tf 1 evt A é", "é", "é")]
    public void UnexpectedCharacters_ReportsReferenceToken(string source, string token, string displayed) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.LastIndexOf(token, StringComparison.Ordinal), token.Length), error.Span);
        Assert.Equal($"Unexpected character `{displayed}`; names are ASCII letters, digits and `_`, and start with a letter or `_`.", error.Message);
    }

    [Theory]
    [InlineData("eventmodeling note 9 {bad}", "{bad}", "Expected a data block: `{`, its lines, then `}` on a line of its own, got `{bad}`; a block starts a new line after `{`, and its `}` stands on a line of its own.")]
    [InlineData("eventmodeling tf 1 evt A `json {x}", "{x}", "Expected `` ` ``, got `{x}`.")]
    [InlineData("eventmodeling data [[", "[[", "Expected a name, got `[[`.")]
    [InlineData("eventmodeling tf 1 evt A [[X ->>", "->>", "Expected `]]`, got `->>`.")]
    [InlineData("eventmodeling 4", "4", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `4`.")]
    [InlineData("eventmodeling foo", "foo", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `foo`.")]
    [InlineData("eventmodeling TF", "TF", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `TF`; keywords are written in lower case.")]
    [InlineData("eventmodeling [[", "[[", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `[[`; a frame takes its parts in this order: `->>` sources, then `[[data]]`, then inline data.")]
    [InlineData("eventmodeling ->>", "->>", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `->>`; a frame takes its parts in this order: `->>` sources, then `[[data]]`, then inline data.")]
    [InlineData("eventmodeling `", "`", "Expected a statement such as `tf 01 evt Name` or the end of the text, got ```; a data type goes right before its data, as in `` `json` { … } ``.")]
    [InlineData("eventmodeling {}", "{}", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `{}`; a frame takes its parts in this order: `->>` sources, then `[[data]]`, then inline data.")]
    [InlineData("eventmodeling tf 1 evt A [[D \"x\"", "\"x\"", "Expected `]]`, got `\"x\"`.")]
    [InlineData("eventmodeling gwt 1 given evt A.foo", ".", "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), `when` or `then`, got `.`; a `gwt` step names an entity without a `.`.")]
    [InlineData("eventmodeling {\r\n hi\r\n}\r\n", "{\r\n hi\r\n}\r\n", "Expected a statement such as `tf 01 evt Name` or the end of the text, got `{…`; inline data after a frame stays on one line; write a multi-line block as `data Name { … }` and refer to it with `[[Name]]`.")]
    public void UnexpectedRecognizedToken_ReportsReferenceDiagnostic(string source, string token, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(new SourceSpan(source.LastIndexOf(token, StringComparison.Ordinal), token.Length), error.Span);
        Assert.Equal(expected, error.Message);
    }

    [Theory]
    [InlineData('\ufeff', true)]
    [InlineData('\u0085', false)]
    public void TokenWhitespace_FollowsReferenceJavaScriptRules(char separator, bool valid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf{separator}1 evt Order");
        Assert.Equal(!valid, document.HasErrors);
        Assert.Equal(valid ? 1 : 0, All<EventModelingFrame>(document).Count);
    }

    [Theory]
    [InlineData("\ufeffhello\ufeff", "hello")]
    [InlineData("\u0085hello\u0085", "\u0085hello\u0085")]
    public void DataWhitespace_FollowsReferenceJavaScriptRules(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{raw}}}");
        Assert.False(document.HasErrors);
        Assert.Equal(expected, Assert.Single(All<EventModelingData>(document)).GetValueText());
    }

    [Theory]
    [InlineData("\ufeffhello\ufeff", "hello")]
    [InlineData("\u0085hello\u0085", "\u0085hello\u0085")]
    public void MetadataWhitespace_FollowsReferenceJavaScriptRules(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order accTitle: {raw}");
        Assert.False(document.HasErrors, string.Join(", ", document.Diagnostics.ToArray().Select(d => d.Code.ToString())));
        Assert.Equal(expected, Assert.Single(All<AccessibleTitle>(document)).NormalizedText.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(expected, scene.AuthoredTitle);
        Assert.Equal("hello", scene.AccessibleTitle);
    }

    [Theory]
    [InlineData("accTitle", "\r")]
    [InlineData("accTitle", "\r\n")]
    [InlineData("accTitle", "\n")]
    [InlineData("accDescr", "\r")]
    [InlineData("accDescr", "\r\n")]
    [InlineData("accDescr", "\n")]
    public void Metadata_AccessibilityStatementsEndAtEachReferenceLineBreak(string kind, string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A {kind}: Hello{newline}tf 2 cmd B");
        Assert.False(document.HasErrors);
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal("Hello", kind == "accTitle" ? scene.AccessibleTitle : scene.AccessibleDescription);
    }

    [Theory]
    [InlineData("accTitle", "\n")]
    [InlineData("accDescr", "\r\n")]
    public void Metadata_SingleLineAccessibilityStopsAtComment(string kind, string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling {kind}: Hello%% comment\u2028ignored{newline}tf 1 evt A");
        Assert.False(document.HasErrors);
        Assert.Single(All<EventModelingFrame>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal("Hello", kind == "accTitle" ? scene.AccessibleTitle : scene.AccessibleDescription);
        string raw = kind == "accTitle"
            ? Assert.Single(All<AccessibleTitle>(document)).Text.ToString()
            : Assert.Single(All<AccessibleDescription>(document)).Text.ToString();
        Assert.Equal("Hello", raw);
    }

    [Fact]
    public void Metadata_DescriptionBlockPreservesCommentMarkers() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling accDescr {before %% comment after} tf 1 evt A");
        Assert.False(document.HasErrors);
        Assert.Equal("before %% comment after", Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).AccessibleDescription);
    }

    [Fact]
    public void Metadata_DirectiveBeforeCommentKeepsOriginalTextSpan() {
        const string source = "eventmodeling accTitle: before %%{wrap}%% after %% comment\ntf 1 evt A";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("before %%{wrap}%% after", title.Text.ToString());
        Assert.Equal("before after", title.NormalizedText.ToString());
        Assert.Equal("before after", Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).AccessibleTitle);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\ufeff")]
    public void Metadata_DescriptionBlockAcceptsReferenceWhitespaceBeforeBrace(string whitespace) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A accDescr{whitespace}{{ hello }} tf 2 cmd B");
        Assert.False(document.HasErrors);
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
        Assert.Equal("hello", Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).AccessibleDescription);
    }

    [Theory]
    [InlineData("alpha\u2028  beta", "alpha\u2028beta")]
    [InlineData("alpha \u2028 \u2029 beta", "alpha\u2028beta")]
    [InlineData("alpha\n \n beta", "alpha\nbeta")]
    [InlineData("alpha\t beta", "alpha beta")]
    public void Metadata_DescriptionBlockNormalizesReferenceLineSeparators(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A accDescr {{{raw}}}");
        Assert.False(document.HasErrors);
        Assert.Equal(expected, Assert.Single(All<AccessibleDescription>(document)).NormalizedText.ToString());
        Assert.Equal(expected, Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).AccessibleDescription);
    }

    [Theory]
    [InlineData("\u0085", true)]
    [InlineData("\u001c", false)]
    public void Metadata_DescriptionBlockPreservesOrRejectsControls(string control, bool validXml) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A accDescr {{alpha{control}\nbeta}}");
        Assert.Equal($"alpha{control}\nbeta", Assert.Single(All<AccessibleDescription>(document)).NormalizedText.ToString());
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        if (validXml) {
            Assert.Equal($"alpha{control}\nbeta", Assert.IsType<PixelScene>(scene).AuthoredDescription);
        }
        else {
            Assert.Null(scene);
            Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
        }
    }

    [Theory]
    [InlineData('\u00a0')]
    [InlineData('\ufeff')]
    [InlineData('\u0085')]
    public void DirectiveWhitespace_OnlyAcceptsJsonWhitespace(char separator) {
        string raw = $"x%%{{{separator}wrap}}%%y";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{raw}}}");
        Assert.False(document.HasErrors);
        Assert.Equal(raw, Assert.Single(All<EventModelingData>(document)).GetValueText());
    }

    [Fact]
    public void DataRendering_PreservesNonJavaScriptWhitespace() {
        const string data = "\u0085hello\u0085";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{data}}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), label => label.Value == data);
    }

    [Theory]
    [InlineData(0x000b)]
    [InlineData(0xfffe)]
    [InlineData(0xd800)]
    public void DataRendering_WarnsWhenSvgMustReplaceInvalidXmlCharacters(int code) {
        string invalid = ((char)code).ToString();
        string source = $"eventmodeling tf 1 evt Order {{a{invalid}b}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal($"a{invalid}b", document.Text(warning.Span).ToString());
        Assert.Contains("replaced in SVG", warning.Message);
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()))
            .Descendants(svg + "text"), text => text.Value == "a\ufffdb");
    }

    [Fact]
    public void DataRendering_WarnsOnceForReferencedInvalidXmlData() {
        const string source = "eventmodeling tf 1 evt A [[D]] tf 2 evt B [[D]]\ndata D {\na\u000bb\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Contains("a\u000bb", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void DataRendering_ReportsDistinctSourcesForEqualInvalidData() {
        const string source = "eventmodeling tf 1 evt A {a\u000bb}\ntf 2 evt B {a\u000bb}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic[] warnings = document.Diagnostics.ToArray().Where(d => d.Code == DiagnosticCode.NotRendered).ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.NotEqual(warnings[0].Span.Start, warnings[1].Span.Start);
        Assert.All(warnings, warning => Assert.Equal("a\u000bb", document.Text(warning.Span).ToString()));
    }

    [Fact]
    public void DataRendering_ReusesMeasuredTextWithoutDroppingLabels() {
        const string prefix = "eventmodeling data D {\n  shared text\n}\ntf 1 evt A [[D]]";
        var singleFont = new TestFont { ResolveMonospace = true };
        var sharedFont = new TestFont { ResolveMonospace = true };
        using var singleContext = new MermaidParserContext();
        using var sharedContext = new MermaidParserContext();
        MermaidDocument single = singleContext.ParseReused(prefix);
        MermaidDocument shared = sharedContext.ParseReused(prefix + "\ntf 2 evt B [[D]]\ntf 3 evt C {different}");
        Assert.False(shared.HasErrors);
        Assert.IsType<PixelScene>(OrNull.Arrange(single, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = singleFont }));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(shared, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = sharedFont }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(2, root.Descendants(svg + "text").Count(text => text.Value == "shared text"));
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "different");
        Assert.True(sharedFont.PlainMeasures > singleFont.PlainMeasures);

        var repeatedFont = new TestFont { ResolveMonospace = true };
        using var repeatedContext = new MermaidParserContext();
        MermaidDocument repeated = repeatedContext.ParseReused(prefix + "\ntf 2 evt B [[D]]");
        Assert.IsType<PixelScene>(OrNull.Arrange(repeated, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = repeatedFont }));
        Assert.Equal(singleFont.PlainMeasures, repeatedFont.PlainMeasures);
    }

    [Theory]
    [InlineData("eventmodeling ---\na: hi---stuff\n---\ntf 1 evt Order", "1")]
    [InlineData("eventmodeling tf ---\na: hi---stuff\n---\n1 evt Order", "1")]
    [InlineData("eventmodeling ---\n---\ntf 1 evt Hidden\n---\ntf 2 evt Shown", "2")]
    public void BodyYaml_SkipsOnlyTheCompleteReferenceToken(string source, string frameId) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(frameId, Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
    }

    [Fact]
    public void BodyYaml_HandlesSuccessiveBlocks() {
        const string source = "eventmodeling ---\na: 1\n---\ntf 1 ui Start ---\nb: 2\n---\ntf 2 evt Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(["1", "2"], All<EventModelingFrame>(document).Select(frame => frame.Id.ToString()));
    }

    [Theory]
    [InlineData("ui", EventModelingKind.Ui)]
    [InlineData("pcr", EventModelingKind.Processor)]
    [InlineData("processor", EventModelingKind.Processor)]
    [InlineData("cmd", EventModelingKind.Command)]
    [InlineData("command", EventModelingKind.Command)]
    [InlineData("rmo", EventModelingKind.ReadModel)]
    [InlineData("readmodel", EventModelingKind.ReadModel)]
    [InlineData("evt", EventModelingKind.Event)]
    [InlineData("event", EventModelingKind.Event)]
    public void FrameKind_AcceptsAliases(string kind, EventModelingKind expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 {kind} Name");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(expected, Assert.Single(All<EventModelingFrame>(document)).Kind);
    }

    [Fact]
    public void QualifiedNames_AllowWhitespaceAroundDots() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt Order . Saved");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal("Saved", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
    }

    [Theory]
    [InlineData("Saved", "Saved")]
    [InlineData("Order.Saved", "Saved")]
    [InlineData("Shop.Order.Saved", "Shop.Order.Saved")]
    public void FrameNames_RenderReferenceNamespaceLabels(string name, string expected) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"eventmodeling tf 1 evt {name}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
    }

    [Theory]
    [InlineData("Order . ---\na: hi---stuff\n---\n Saved")]
    [InlineData("Order ---\na: x\n---\n . Saved")]
    public void QualifiedNames_IgnoreEmbeddedYamlWhenRendering(string name) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt {name}");
        Assert.False(document.HasErrors);
        EventModelingFrame frame = Assert.Single(All<EventModelingFrame>(document));
        Assert.Equal(name, frame.Name.ToString());
        Assert.Equal("Order.Saved", frame.GetNameText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal("Saved", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Stream: Order");
    }

    [Fact]
    public void EntityName_ExposesSourceAndNormalizedName() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling entity Order /* note */ . Saved");
        Assert.False(document.HasErrors);
        EventModelingEntity entity = Assert.Single(All<EventModelingEntity>(document));
        Assert.Equal("Order /* note */ . Saved", entity.Name.ToString());
        Assert.Equal("Order.Saved", entity.GetNameText());
    }

    [Fact]
    public void NormalizedName_OrdinaryNamesAllocateOnlyTheRetainedResult() {
        const string name = "Order.Saved";
        long expected = Allocations.Measure(() => name.AsSpan().ToString());
        long actual = Allocations.Measure(() => EventModelingParser.NormalizeName(name.AsSpan()));
        Assert.Equal(expected, actual);
        Assert.Equal(0, Allocations.Measure(() => EventModelingParser.IsPlainName(name.AsSpan())));
    }

    [Theory]
    [InlineData("Order /* comment */ . Saved")]
    [InlineData("Order . ---\na: hi\n---\n Saved")]
    public void NormalizedName_TriviaAllocatesOnlyTheRetainedResult(string name) {
        Assert.Equal("Order.Saved", EventModelingParser.NormalizeName(name.AsSpan()));
        long expected = Allocations.Measure(() => "Order.Saved".AsSpan().ToString());
        long actual = Allocations.Measure(() => EventModelingParser.NormalizeName(name.AsSpan()));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void NormalizedName_LongTriviaUsesPooledBuffer() {
        string name = "Order /*" + new string(' ', 300) + "*/ . Saved";
        Assert.Equal("Order.Saved", EventModelingParser.NormalizeName(name.AsSpan()));
        long expected = Allocations.Measure(() => "Order.Saved".AsSpan().ToString());
        long actual = Allocations.Measure(() => EventModelingParser.NormalizeName(name.AsSpan()));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void NamespaceLanes_NormalizedAndPlainNamesShareLane() {
        const string source = "eventmodeling tf 1 evt Order.Saved tf 2 evt Order /* comment */ . Sent";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        int first = scene.Parts.ToList().FindIndex(part => part.Id == "1");
        int second = scene.Parts.ToList().FindIndex(part => part.Id == "2");
        Assert.True(first >= 0);
        Assert.True(second >= 0);
        Assert.Equal(scene.PartBounds(first).Min.Y, scene.PartBounds(second).Min.Y);
        Assert.Equal("Sent", scene.Parts[second].Text);
    }

    [Theory]
    [InlineData("eventmodeling tf 1234 evt A")]
    [InlineData("eventmodeling tf 01 evt")]
    [InlineData("eventmodeling tf 01 evt A [[Data]")]
    [InlineData("eventmodeling data Data { x }")]
    [InlineData("eventmodeling gwt 01 given evt A then")]
    public void InvalidOrUnsupportedInput_ReportsError(string source) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
    }

    [Theory]
    [InlineData("tf 1 evt Broken ->> tf 2 cmd Good")]
    [InlineData("gwt 1 given evt A then tf 2 cmd Good")]
    [InlineData("data D `invalid` {\n  content\n}\ntf 2 cmd Good")]
    public void InvalidStatement_RecoversAtNextStatementWithoutKeepingPartialNodes(string statements) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling " + statements);
        Assert.True(document.HasErrors);
        EventModelingFrame recovered = Assert.Single(All<EventModelingFrame>(document));
        Assert.Equal("2", recovered.Id.ToString());
        Assert.Empty(All<EventModelingScenario>(document));
        Assert.Empty(All<EventModelingDataBlock>(document));
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("tf 1 evt Broken ->>")]
    public void Recovery_IgnoresStatementsInsideBodyYaml(string broken) {
        string source = $"eventmodeling {broken} ---\ntf 9 evt Phantom\n---\ntf 2 cmd Good";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("'")]
    [InlineData("{")]
    public void Recovery_IgnoresStatementsInsideGreedyInlineData(string opening) {
        string closing = opening == "{" ? "}" : opening;
        string source = $"eventmodeling bad {opening}a{closing} tf 9 evt Phantom {opening}b{closing} tf 2 cmd Good";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Recovery_IgnoresStatementsInsideMultilineData() {
        const string source = "eventmodeling bad {\ncontent } tf 9 evt Phantom\n}\ntf 2 cmd Good";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"unfinished")]
    [InlineData("'unfinished")]
    [InlineData("{unfinished")]
    [InlineData("{\ncontent\n}")]
    [InlineData("/* unfinished")]
    public void Recovery_KeepsCompleteFrameBeforeMalformedTrailingToken(string trailing) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt First {trailing}\ntf 9 evt Recovered");
        Assert.True(document.HasErrors);
        Assert.Equal(new[] { "1", "9" }, All<EventModelingFrame>(document).Select(frame => frame.Id.ToString()));
    }

    [Theory]
    [InlineData("tf 1 /*\nevt Broken")]
    [InlineData("tf 1 evt Broken `json` \"unfinished")]
    [InlineData("invalid /* unfinished")]
    public void Recovery_ContinuesAfterUnterminatedTokensInInvalidStatements(string invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling {invalid}\ntf 9 evt Recovered");
        Assert.True(document.HasErrors);
        Assert.Equal("9", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
    }

    [Fact]
    public void Recovery_ContinuesPastRepeatedUnterminatedComments() {
        using var context = new MermaidParserContext();
        string comments = string.Concat(Enumerable.Repeat("/*\n", 2000));
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt First\n{comments}tf 9 evt Recovered");
        Assert.True(document.HasErrors);
        Assert.Equal(new[] { "1", "9" }, All<EventModelingFrame>(document).Select(frame => frame.Id.ToString()));
    }

    [Theory]
    [InlineData("data tf 2 cmd Good", 1)]
    [InlineData("entity ui tf 2 cmd Good", 1)]
    [InlineData("note gwt tf 2 cmd Good", 2)]
    [InlineData("data /* comment */ tf 2 cmd Good", 1)]
    [InlineData("data Name tf 2 cmd Good", 2)]
    public void Recovery_ResumesAtViableFailingStatement(string tail, int errors) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt {tail}");
        Assert.Equal("2", Assert.Single(All<EventModelingFrame>(document)).Id.ToString());
        Assert.Equal(errors, document.Diagnostics.ToArray().Count(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void InvalidFrame_DoesNotReserveItsIdentifier() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt Broken ->> tf 1 cmd Good");
        Assert.True(document.HasErrors);
        Assert.Equal("Good", Assert.Single(All<EventModelingFrame>(document)).Name.ToString());
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.DuplicateIdentifier);
    }

    [Fact]
    public void InvalidFrameReferences_AreSuppressedWhileOtherMissingIdsAreReported() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt Broken ->> tf 2 cmd Good ->> 1 ->> 3");
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.EventModelingUnknownSource);
        Assert.Equal("3", document.Text(warning.Span).ToString());
        Assert.Equal("Frame 2 names the source frame 3, which no frame has, so no relation is drawn from it.", warning.Message);
        Assert.Empty(warning.Related.ToArray());
    }

    [Fact]
    public void DataNotesAndScenarios_ArePreservedInSyntaxTree() {
        const string source = "eventmodeling tf 1 evt Order [[Payload]] `json` {\"x\":1}\n" +
            "data Payload `text` {\n  content\n}\nnote 1 {\n  note\n}\n" +
            "gwt 1 given evt Order when cmd Change then evt Saved";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        EventModelingFrame frame = Assert.Single(All<EventModelingFrame>(document));
        Assert.True(frame.HasDataReference);
        Assert.Equal("Payload", frame.DataReference.ToString());
        EventModelingData[] data = [.. All<EventModelingData>(document)];
        Assert.Equal(3, data.Length);
        Assert.Equal("json", data[0].Type.ToString());
        Assert.Equal("\"x\":1", data[0].Text.ToString());
        Assert.Equal("text", data[1].Type.ToString());
        Assert.Equal("content", data[1].GetValueText());
        Assert.Equal("Payload", Assert.Single(All<EventModelingDataBlock>(document)).Name.ToString());
        Assert.Equal("1", Assert.Single(All<EventModelingNote>(document)).Frame.ToString());
        EventModelingStep[] steps = [.. All<EventModelingStep>(document)];
        Assert.Equal([EventModelingPhase.Given, EventModelingPhase.When, EventModelingPhase.Then], steps.Select(step => step.Phase));
        Assert.Equal(["Order", "Change", "Saved"], steps.Select(step => step.Name.ToString()));
        Assert.Equal(["evt", "cmd", "evt"], steps.Select(step => step.KindKeyword.ToString()));
    }

    [Theory]
    [InlineData("json")]
    [InlineData("jsobj")]
    [InlineData("figma")]
    [InlineData("salt")]
    [InlineData("html")]
    [InlineData("text")]
    [InlineData("uri")]
    [InlineData("md")]
    public void DataType_AcceptsAllReferenceTypes(string type) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order `{type}` 'payload'");
        Assert.False(document.HasErrors);
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal(type, data.Type.ToString());
        Assert.Equal("payload", data.GetValueText());
    }

    [Fact]
    public void Scenario_WithoutWhenPreservesMultipleSteps() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling gwt 1 given ui Browse cmd Place then evt Saved evt Sent");
        Assert.False(document.HasErrors);
        Assert.Equal([EventModelingPhase.Given, EventModelingPhase.Given, EventModelingPhase.Then, EventModelingPhase.Then],
            All<EventModelingStep>(document).Select(step => step.Phase));
    }

    [Theory]
    [InlineData("  tf 2 evt Next")]
    [InlineData(" /* comment */\n tf 2 evt Next")]
    [InlineData("\n%% comment\n")]
    public void Scenario_SpanEndsAtLastStepBeforeTrailingTrivia(string suffix) {
        const string scenarioText = "gwt 1 given evt Start then evt Done";
        string source = "eventmodeling " + scenarioText + suffix;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingScenario scenario = Assert.Single(All<EventModelingScenario>(document));
        Assert.Equal(scenarioText, document.Text(scenario.Node.Span).ToString());
    }

    [Theory]
    [InlineData("evt")]
    [InlineData("event")]
    public void Scenario_KindKeywordPreservesWrittenAlias(string keyword) {
        string source = $"eventmodeling gwt 1 given {keyword} Start then evt Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        EventModelingStep step = All<EventModelingStep>(document)[0];
        Assert.Equal(EventModelingKind.Event, step.Kind);
        Assert.Equal(keyword, step.KindKeyword.ToString());
        Assert.Equal(keyword, step.GetKindKeywordText());
        Assert.Equal(keyword, document.Text(step.KindKeywordSpan).ToString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Data_ExpandsTabsAndDedentsWithoutDiscardingInteriorLines(string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling data D {" + newline + "\tfirst" + newline + "\t  second" + newline + newline + "\tthird" + newline + "}");
        Assert.False(document.HasErrors);
        Assert.Equal("first\n  second\n\nthird", Assert.Single(All<EventModelingData>(document)).GetValueText());
    }

    [Fact]
    public void Data_ValueCachesNormalizedText() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling data D {\r\n\tfirst #35;\r\n\t  second\r\n}");
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        string value = data.GetValueText();
        Assert.Equal("first #\n  second", value);
        Assert.Same(value, data.GetValueText());
        Assert.Equal(0, Allocations.Measure(() => _ = data.GetValueText()));
    }

    [Fact]
    public void NamedEntities_DecodeWithoutTemporaryStrings() {
        const string names = "amp lt gt quot apos nbsp shy copy reg trade deg plusmn times divide middot bull hellip " +
            "ndash mdash lsquo rsquo ldquo rdquo laquo raquo sect para euro pound yen cent larr rarr uarr darr " +
            "harr rArr lArr hArr ne le ge infin hearts";
        using var context = new MermaidParserContext();
        foreach (string name in names.Split(' ')) {
            string input = $"a#{name};b";
            string expected = $"a{System.Net.WebUtility.HtmlDecode($"&{name};")}b";
            Assert.Equal(expected, EventModelingData.DecodeEntities(input.AsSpan()));
            MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{input}}}");
            Assert.Equal(expected, Assert.Single(All<EventModelingData>(document)).GetValueText());
        }

        const string sample = "#amp;#lt;#gt;#quot;#apos;#nbsp;#copy;#trade;#mdash;#hearts;";
        long allocated = Allocations.Measure(() => EventModelingData.DecodeEntities(sample.AsSpan()));
        Assert.True(allocated <= 64 * 32, $"Allocated {allocated} bytes over 32 decodes.");
    }

    [Fact]
    public void EmptyBlock_BeforeAnotherBlockUsesReferenceGreedyLexer() {
        const string source = "eventmodeling data D {\n}\ndata E {\nbody\n}\ntf 1 evt Order [[E]]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal("D", Assert.Single(All<EventModelingDataBlock>(document)).Name.ToString());
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EventModelingUnknownData);
    }

    [Fact]
    public void DuplicateFrameIds_AreRetained() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt First tf 1 cmd Second");
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.DuplicateIdentifier);
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
    }

    [Fact]
    public void DataRendering_UsesFirstNamedBlockBeforeInlineDataAndKeepsIndentation() {
        const string source = "eventmodeling tf 1 evt Order [[D]] {inline}\n" +
            "data D {\n  first\n    nested\n}\ndata D {\n  ignored\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] texts = [.. root.Descendants(svg + "text")];
        XElement first = Assert.Single(texts, text => text.Value == "first");
        XElement nested = Assert.Single(texts, text => text.Value == "nested");
        Assert.True((float)nested.Attribute("x")! > (float)first.Attribute("x")!);
        Assert.Contains("monospace", (string)first.Attribute("font-family")!);
        Assert.DoesNotContain(texts, text => text.Value is "inline" or "ignored");
    }

    [Fact]
    public void LongNamesAndData_WrapWithinTheBoxWithoutDroppingText() {
        string name = new('W', 100);
        string value = new('a', 160);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt {name} {{{value}}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] labels = [.. root.Descendants(svg + "text").Select(text => text.Value)];
        string[] nameLines = [.. labels.Where(text => text.Length > 0 && text.All(c => c == 'W'))];
        string[] dataLines = [.. labels.Where(text => text.Length > 0 && text.All(c => c == 'a'))];
        Assert.True(nameLines.Length > 1);
        Assert.True(dataLines.Length > 1);
        Assert.Equal(name, string.Concat(nameLines));
        Assert.Equal(value, string.Concat(dataLines));
        Assert.True(scene.PartBounds(0).Max.X - scene.PartBounds(0).Min.X <= 470);
    }

    [Fact]
    public void LongData_WrapsAtGraphemeBoundariesAndRetainsBlankLines() {
        const string emoji = "\U0001f469\u200d\U0001f4bb";
        string value = string.Concat(Enumerable.Repeat(emoji, 50));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order [[D]]\ndata D {{\nfirst\n\n{value}\n}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] labels = [.. root.Descendants(svg + "text")];
        XElement first = Assert.Single(labels, label => label.Value == "first");
        XElement[] wrapped = [.. labels.Where(label => label.Value.Contains(emoji, StringComparison.Ordinal))];
        Assert.True(wrapped.Length > 1);
        Assert.Equal(value, string.Concat(wrapped.Select(label => label.Value)));
        Assert.All(wrapped, label => Assert.True(label.Value.Length % emoji.Length == 0));
        // Two 1.15 em lines down: the blank line is kept.
        Assert.True((float)wrapped[0].Attribute("y")! - (float)first.Attribute("y")! >= (2 * 16 * 1.15f) - 0.01f);
    }

    [Theory]
    [InlineData("\u00a0")]
    [InlineData("\u2003")]
    [InlineData("   ")]
    [InlineData("\u00a0\u2003")]
    public void Data_WrapsAtJavaScriptWhitespaceBeforeSplittingWords(string separator) {
        string first = new('a', 30);
        string second = new('b', 35);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{first}{separator}{second}}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] labels = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()))
            .Descendants(svg + "text").Select(text => text.Value)];
        Assert.Contains(first, labels);
        Assert.Contains(second, labels);
    }

    [Theory]
    [InlineData("", 16.1f)]
    [InlineData("%%{init: {\"themeVariables\": {\"fontSize\": \"20px\"}}}%%\n", 23f)]
    public void Data_Mermaid13UsesReferenceLineSpacing(string config, float expected) {
        string source = config + "eventmodeling tf 1 evt Order [[D]]\ndata D {\nfirst\nsecond\n}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement first = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "first");
        XElement second = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "second");
        Assert.Equal(expected, (float)second.Attribute("y")! - (float)first.Attribute("y")!, 2);
    }

    [Fact]
    public void Data_DecodedCarriageReturnsCreateLinesAtTheOriginalIndent() {
        const string source = "eventmodeling tf 1 evt Order [[D]]\ndata D {\nroot\n  first#13;   second#13;#13;third\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Contains('\r', data.GetValueText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] labels = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "text")];
        XElement first = Assert.Single(labels, label => label.Value == "first");
        XElement second = Assert.Single(labels, label => label.Value == "second");
        XElement third = Assert.Single(labels, label => label.Value == "third");
        Assert.Equal((float)first.Attribute("x")!, (float)second.Attribute("x")!, 2);
        Assert.Equal((float)first.Attribute("x")!, (float)third.Attribute("x")!, 2);
        // One line step between the first two; the blank line between second and third keeps its own step.
        float step = (float)second.Attribute("y")! - (float)first.Attribute("y")!;
        Assert.True(step >= (float)first.Attribute("font-size")!, $"line step {step}");
        Assert.Equal(2 * step, (float)third.Attribute("y")! - (float)second.Attribute("y")!, 2);
    }

    [Fact]
    public void LargeData_ExpandsBoxInsteadOfDroppingText() {
        string payload = string.Join('\n', Enumerable.Range(1, 40).Select(i => $"line{i}"));
        string source = $"eventmodeling tf 1 evt Order [[D]]\ndata D {{\n{payload}\n}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "line40");
    }

    [Fact]
    public void QualifiedName_CommentsAreTriviaInLaneAndLabel() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt Shop /* comment */ . /* comment */ Saved");
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), label => label.Value == "Stream: Shop");
        Assert.Contains(root.Descendants(svg + "text"), label => label.Value == "Saved");
    }

    [Fact]
    public void BodyTrivia_CanAppearBetweenTokens() {
        const string source = "eventmodeling tf %%{init: {'theme':'dark'}}%% 1 evt Shop /* note */ . Saved ---\nignored: value\n--- tf 2 cmd Change";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
        Assert.Single(All<Directive>(document));
    }

    [Fact]
    public void Directives_AreRemovedBeforeLexingAndPreserveSourceRanges() {
        const string directive = "%%{wrap}%%";
        const string source = "eventmodeling tf 0%%{wrap}%%1 e%%{wrap}%%vt Or%%{wrap}%%der " +
            "{%%{wrap}%%before %%{init: {'themeVariables': {'emEventFill': '#123456'}}}%% after%%{wrap}%%} " +
            "tf 2 rmo Read ->> 0%%{wrap}%%1 [[D%%{wrap}%%oc]]\ndata D%%{wrap}%%oc {\nentry\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingFrame[] frames = [.. All<EventModelingFrame>(document)];
        Assert.Equal(2, frames.Length);
        Assert.Equal("01", frames[0].GetIdText());
        Assert.Equal("0" + directive + "1", frames[0].Id.ToString());
        Assert.Equal("Order", frames[0].GetNameText());
        Assert.Equal("Or" + directive + "der", frames[0].Name.ToString());
        Assert.Equal("e" + directive + "vt", frames[0].KindKeyword.ToString());
        Assert.Equal("evt", frames[0].GetKindKeywordText());
        EventModelingData inline = Assert.Single((EventModelingData[])[.. frames[0].InlineData]);
        Assert.Equal(directive + "before %%{init: {'themeVariables': {'emEventFill': '#123456'}}}%% after" + directive, inline.Text.ToString());
        Assert.Equal("before  after", inline.GetValueText());
        EventModelingSource reference = Assert.Single((EventModelingSource[])[.. frames[1].Sources]);
        Assert.Equal("01", reference.GetIdText());
        Assert.Equal("0" + directive + "1", reference.Id.ToString());
        Assert.Equal("Doc", frames[1].GetDataReferenceText());
        Assert.Equal("Doc", Assert.Single(All<EventModelingDataBlock>(document)).GetNameText());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "01");
        Assert.Equal(frames[0].Node.Span, node.SourceSpan);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(root.Descendants(svg + "text"), element => element.Value == "entry");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code is DiagnosticCode.EventModelingUnknownSource or DiagnosticCode.EventModelingUnknownData);
    }

    [Fact]
    public void Directives_SplittingHeaderAcrossLinesStillSelectParser() {
        const string source = "ev%%{init:\n{\"theme\":\"dark\"}}%%entmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Single(All<EventModelingFrame>(document));
        Assert.Single(All<Directive>(document));
    }

    [Fact]
    public void Directives_ImmediatelyBeforeHeaderPreservePreambleConfiguration() {
        const string source = "%%{init: {'themeVariables': {'emEventFill': '#123456'}}}%%ev%%{wrap}%%entmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Equal(2, All<Directive>(document).Count);
    }

    [Fact]
    public void Directives_KeepSourceOrderAndLaterConfigurationWins() {
        const string source = "eventmodeling tf 1 evt A {%%{init: {'themeVariables': {'emEventFill': '#ff0000'}}}%%}" +
            " %%{init: {'themeVariables': {'emEventFill': '#00ff00'}}}%% tf 2 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingDiagram diagram = Assert.Single(All<EventModelingDiagram>(document));
        int previous = -1;
        foreach (SyntaxNode child in diagram.Node.Children()) {
            Assert.True(child.Span.Start >= previous);
            previous = child.Span.Start;
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal(2, root.Descendants(svg + "rect").Count(element => (string?)element.Attribute("fill") == "#00ff00"));
    }

    [Fact]
    public void Directives_UnclosedDirectiveInDataIsNoError() {
        // Mermaid 13 reports the data left unclosed; the directive itself only warns.
        const string source = "eventmodeling tf 1 evt A {abc %%{init: {'theme': 'dark'}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.InvalidDirective && item.Severity == DiagnosticSeverity.Error);
        Assert.True(document.HasErrors);
    }

    /// <summary>
    /// An unclosed directive takes what Mermaid 13's directive regex takes: the word after its name, which may stand on a later
    /// line, or else the rest of the text, with a warning. What is left is lexed, so a statement it cuts in two is an error.
    /// </summary>
    [Theory]
    [InlineData("eventmodeling\n%%{init: {}\ntf 9 evt B", "", "")]
    [InlineData("eventmodeling tf 1 evt A %%{init: {}\r\ntf 9 evt B", "1", "A")]
    [InlineData("eventmodeling\ntf 01 evt A\n%%{wrap}\ntf 02 evt B", "01", "A")]
    [InlineData("eventmodeling\ntf 01 evt A\n%%{ x\n", "01", "A")]
    [InlineData("eventmodeling tf 1 evt %%{init: {}\nB tf 9 evt C", null, null)]
    [InlineData("eventmodeling\n%%{\ntf 01 evt A", null, null)]
    [InlineData("eventmodeling\n%%{ x\ntf 01 evt A\ntf 02 evt B", null, null)]
    [InlineData("eventmodeling\n%%{init:\ntf 01 evt A", null, null)]
    [InlineData("eventmodeling %%{\ntf 9 evt B", null, null)]
    [InlineData("eventmodeling %%{\n\ntf 9 evt B", null, null)]
    [InlineData("eventmodeling data D {\n%%{\nnoName\n}\ntf 9 evt B [[D]]", null, null)]
    public void Directives_UnclosedDirectiveTakesTheTextAfterIt(string source, string? ids, string? names) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        if (ids is null) {
            Assert.True(document.HasErrors);
            return;
        }
        EventModelingFrame[] frames = All<EventModelingFrame>(document).ToArray();
        Assert.Equal(ids.Split(',', StringSplitOptions.RemoveEmptyEntries), frames.Select(frame => frame.GetIdText()));
        Assert.Equal(names!.Split(',', StringSplitOptions.RemoveEmptyEntries), frames.Select(frame => frame.GetNameText()));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.InvalidDirective, DiagnosticSeverity.Warning), (warning.Code, warning.Severity));
    }

    [Fact]
    public void Directives_UnclosedDirectiveCutsUnclosedData() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt A {hi %%{foo}\ntf 9 evt B");
        Assert.True(document.HasErrors);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.InvalidDirective && item.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Directives_RepeatedUnclosedDirectivesParseInLinearTime() {
        string source = "eventmodeling\ntf 9 evt B\n" + string.Concat(Enumerable.Repeat("%%{ init\n", 20000)) + "tf 10 evt C";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("9", Assert.Single(All<EventModelingFrame>(document)).GetIdText());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("eventmodeling\ntf 01 evt A \u2028title B")]
    [InlineData("eventmodeling\ntf 01 evt A\u00a0title B")]
    public void TitleAndAccessibility_OnTheirOwnLineAreRejected(string source) {
        // Mermaid 13 lexes title, accTitle and accDescr only after blanks that follow a token on their line.
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
    }

    [Theory]
    [InlineData("eventmodeling title A\ntf 01 evt A", 1)]
    [InlineData("eventmodeling\ntf 01 evt A title B", 1)]
    [InlineData("eventmodeling\ntf 01 evt A\taccTitle: T", 1)]
    [InlineData("eventmodeling\ntf 01 evt A /* c */ title B", 1)]
    [InlineData("eventmodeling\ntf 01 evt A.title", 1)]
    [InlineData("eventmodeling\ntf 01 evt A title\ntf 02 evt B", 2)]
    public void TitleAndAccessibility_AfterBlanksOnALineAreAccepted(string source, int frames) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(frames, All<EventModelingFrame>(document).Count);
    }

    [Fact]
    public void TitleTokens_ParseInLinearTime() {
        string blanks = "eventmodeling\ntf 01 evt A" + new string(' ', 100000) + "title B";
        string names = "eventmodeling\n" + string.Concat(Enumerable.Repeat("tf 01 evt A accDescr {\n", 10000));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(blanks).HasErrors);
        Assert.True(context.ParseReused(names).HasErrors);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), watch.Elapsed.ToString());
    }

    [Fact]
    public void Directives_ClosedDirectiveAllowsNameOnFollowingLine() {
        const string source = "eventmodeling %%{\nwrap}%% tf 9 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Single(All<Directive>(document));
        Assert.Equal("9", Assert.Single(All<EventModelingFrame>(document)).GetIdText());
    }

    [Theory]
    [InlineData("%%{}%%")]
    [InlineData("%%{!bad}%%")]
    public void Directives_InvalidNamesAreNotRemovedFromData(string text) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A {{before {text} after}}");
        Assert.False(document.HasErrors);
        Assert.Equal($"before {text} after", Assert.Single(All<EventModelingData>(document)).GetValueText());
    }

    [Fact]
    public void Directives_InvalidNamesOutsideDataAreComments() {
        const string source = "eventmodeling tf 1 evt A %%{}%% ignored\n tf 2 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
    }

    [Fact]
    public void Directives_InCommentsStillConfigureTheDiagram() {
        const string source = "eventmodeling /* %%{init: {'themeVariables': {'emEventFill': '#123456'}}}%% */ tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
    }

    [Fact]
    public void Directives_InPreambleCommentsAreCollectedInSourceOrder() {
        const string source = "%% comment %%{init: {'themeVariables': {'emEventFill': '#ff0000'}}}%%\n" +
            "eventmodeling tf 1 evt A {%%{init: {'themeVariables': {'emEventFill': '#00ff00'}}}%%}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(2, All<Directive>(document).Count);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#00ff00");
    }

    [Fact]
    public void Directives_InAccessibilityTextDoNotAppearInSvgMetadata() {
        const string source = "eventmodeling tf 1 evt Order accTitle: before %%{wrap}%% after\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("before %%{wrap}%% after", title.Text.ToString());
        Assert.Equal("before after", title.NormalizedText.ToString());
        Assert.Equal("before after", scene.AccessibleTitle);
    }

    [Fact]
    public void Directives_InHeaderLineAccessibilityTextDoNotAppearInSvgMetadata() {
        const string source = "eventmodeling accTitle: before %%{wrap}%% after\ntf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("before %%{wrap}%% after", title.Text.ToString());
        Assert.Equal("before after", scene.AccessibleTitle);
    }

    [Fact]
    public void Metadata_TitleNormalizesWhitespaceAndMermaidEntities() {
        const string source = "eventmodeling tf 1 evt A title hello  there #amp; #check; &amp;";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Title title = Assert.Single(All<Title>(document));
        Assert.Equal("hello  there #amp; #check; &amp;", title.Text.ToString());
        Assert.Equal("hello there & \u2713 &amp;", title.NormalizedText.ToString());
    }

    [Fact]
    public void Metadata_AccessibleTitleUsesConvertedReferenceText() {
        const string source = "eventmodeling tf 1 evt A accTitle:  one  \t two #amp; &amp; #check;\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.Equal("one two & &amp; \u2713", scene.AccessibleTitle);
    }

    [Theory]
    [InlineData('\u007f')]
    [InlineData('\u0085')]
    [InlineData('\u009f')]
    public void Metadata_XmlValidControlCharactersSurviveInSvgOnly(char character) {
        string value = $"Before{character}After";
        string source = $"eventmodeling accTitle: {value}\ntf 1 evt Order accDescr {{{value}}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.Equal("BeforeAfter", scene.AccessibleTitle);
        Assert.Equal("BeforeAfter", scene.AccessibleDescription);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal(value, root.Element(svg + "title")!.Value);
        Assert.Equal(value, root.Element(svg + "desc")!.Value);
    }

    [Fact]
    public void Metadata_XmlForbiddenControlRemainsRejected() {
        const string source = "eventmodeling accTitle: Before\u0001After\ntf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Theory]
    [InlineData('\ufffe', false)]
    [InlineData('\uffff', false)]
    [InlineData('\ud800', false)]
    [InlineData('\udfff', false)]
    [InlineData('\ufffe', true)]
    [InlineData('\uffff', true)]
    [InlineData('\ud800', true)]
    [InlineData('\udfff', true)]
    public void Metadata_XmlForbiddenCharactersAreNotSilentlyReplaced(char character, bool description) {
        string metadata = description ? $"accDescr {{Before{character}After}}" : $"accTitle: Before{character}After";
        string source = $"eventmodeling {metadata}\ntf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
        Assert.Contains(character, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void Metadata_SupplementaryCharactersSurviveInAccessibilityText() {
        const string value = "Before\U0001f600After";
        const string source = $"eventmodeling accTitle: {value}\ntf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal(value, root.Element(svg + "title")!.Value);
    }

    [Fact]
    public void Metadata_OtherDiagramsKeepTheirExistingControlValidation() {
        const string source = "flowchart TD\naccTitle: Before\u0085After\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Fact]
    public void Metadata_MultilineDescriptionNormalizesTextAndMarkup() {
        const string source = "eventmodeling tf 1 evt A accDescr {  alpha    beta\r\n\r\n   <span class=\"x\"> #amp;  }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.Equal("alpha beta\n<span class='x'> &", scene.AccessibleDescription);
    }

    [Fact]
    public void Directives_DiagnosticsReferToOriginalSource() {
        const string source = "eventmodeling tf 1 evt Order ->> 0%%{wrap}%%2 ->> 0%%{wrap}%%3";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.EventModelingUnknownSource);
        Assert.Equal("0%%{wrap}%%2", document.Text(warning.Span).ToString());
        Assert.Contains("02", warning.Message);
        DiagnosticRelatedInformation related = Assert.Single(warning.Related.ToArray());
        Assert.Equal("0%%{wrap}%%3", document.Text(related.Span).ToString());
    }

    [Fact]
    public void Directives_DetectDuplicateSemanticIds() {
        const string source = "eventmodeling tf 01 evt A tf 0%%{wrap}%%1 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.DuplicateIdentifier);
        Assert.Equal("0%%{wrap}%%1", document.Text(error.Span).ToString());
    }

    [Fact]
    public void Directives_EmptyDataRetainsRawSourceRange() {
        const string source = "eventmodeling tf 1 evt A {%%{wrap}%%}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal("%%{wrap}%%", data.Text.ToString());
        Assert.Empty(data.GetValueText());
    }

    [Fact]
    public void Directives_NormalizeDataTypesNotesAndScenarioSteps() {
        const string source = "eventmodeling tf 0%%{wrap}%%1 evt Start `j%%{wrap}%%son` {data} " +
            "note 0%%{wrap}%%1 {\nhello\n} gwt 0%%{wrap}%%1 given e%%{wrap}%%vt Na%%{wrap}%%me then cmd Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingData inline = All<EventModelingData>(document)[0];
        Assert.Equal("j%%{wrap}%%son", inline.Type.ToString());
        Assert.Equal("json", inline.GetTypeText());
        Assert.Equal("01", Assert.Single(All<EventModelingNote>(document)).GetFrameText());
        EventModelingScenario scenario = Assert.Single(All<EventModelingScenario>(document));
        Assert.Equal("01", scenario.GetFrameText());
        EventModelingStep[] steps = [.. scenario.Steps];
        Assert.Equal("Name", steps[0].GetNameText());
        Assert.Equal("e%%{wrap}%%vt", steps[0].KindKeyword.ToString());
        Assert.Equal("evt", steps[0].GetKindKeywordText());
        Assert.Equal("e%%{wrap}%%vt", document.Text(steps[0].KindKeywordSpan).ToString());
        Assert.Equal(EventModelingKind.Event, steps[0].Kind);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EventModelingUnknownFrame);
    }

    [Theory]
    [InlineData("style x:#123;", "style x:#123")]
    [InlineData("style x:#123; classDef y:#abc;", "style x:{ classDef y:#abc")]
    [InlineData("style x:#12%%{wrap}%%3;", "style x:#123")]
    [InlineData("style x:\u0085#123;", "style x:\u0085#123")]
    [InlineData("style x:\ufeff#123;", "style x:\ufeff{")]
    public void Data_ReferencePreprocessingDropsStyleSemicolons(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt A {{{raw}}}");
        Assert.False(document.HasErrors);
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal(raw, data.Text.ToString());
        Assert.Equal(expected, data.GetValueText());
    }

    [Fact]
    public void Data_TagQuotesAreProcessedBeforeDirectiveRemoval() {
        const string source = "eventmodeling tf 1 evt A {<i x=%%{wrap}%%\"v\">ok</i>}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal("<i x=\"v\">ok</i>", Assert.Single(All<EventModelingData>(document)).GetValueText());
    }

    [Fact]
    public void Data_TagAttributeQuotesCannotCloseInlineData() {
        const string source = "eventmodeling tf 1 evt A \"<div x=\"a\">";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        EventModelingFrame frame = Assert.Single(All<EventModelingFrame>(document));
        Assert.Equal("1", frame.Id.ToString());
        Assert.Empty(All<EventModelingData>(document));
    }

    [Fact]
    public void Metadata_TagQuotesAreProcessedBeforeDirectiveRemoval() {
        const string source = "eventmodeling tf 1 evt A accTitle: <i x=%%{wrap}%%\"v\">ok</i>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.Equal("<i x=\"v\">ok</i>", scene.AccessibleTitle);
    }

    [Fact]
    public void Data_RewritesPreserveOriginalSpansAcrossCrLf() {
        const string raw = "style x:#12%%{wrap}%%3; <i x=\"v\">#65;</i>";
        string source = $"eventmodeling\r\ntf 1 evt A {{{raw}}}\r\ntf 2 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal(raw, data.Text.ToString());
        Assert.Equal("style x:{ <i x='v'>#65</i>", data.GetValueText());
        Assert.Equal("B", All<EventModelingFrame>(document).Last().Name.ToString());
    }

    [Fact]
    public void Configuration_AppliesPaddingAndEventColors() {
        const string body = "eventmodeling tf 1 evt Order";
        const string init = "%%{init: {'eventmodeling': {'padding': 50}, 'themeVariables': {'emEventFill': '#123456', 'emTextColor': '#ffffff'}}}%%\n";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        PixelScene configured = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(init + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(20, configured.PartBounds(0).Min.X - baseline.PartBounds(0).Min.X, 3);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(configured, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(root.Descendants(svg + "text"), element => element.Value == "Order" && (string?)element.Attribute("fill") == "#ffffff");
    }

    [Theory]
    [InlineData("ui", "emUi")]
    [InlineData("pcr", "emProcessor")]
    [InlineData("cmd", "emCommand")]
    [InlineData("rmo", "emReadModel")]
    [InlineData("evt", "emEvent")]
    public void Configuration_AppliesFillAndStrokeForEachFrameKind(string kind, string prefix) {
        string source = $"%%{{init: {{'themeVariables': {{'{prefix}Fill': '#123456', '{prefix}Stroke': '#654321'}}}}}}%%\neventmodeling tf 1 {kind} Box";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == "#654321");
    }

    [Theory]
    [InlineData("0x28")]
    [InlineData("0X28")]
    [InlineData("0b101000")]
    [InlineData("0o50")]
    public void Configuration_ParsesJavaScriptRadixPadding(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'eventmodeling': {{'padding': '{value}'}}}}}}%%\neventmodeling tf 1 evt Order");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init: {'eventmodeling': {'padding': 40}}}%%\neventmodeling tf 1 evt Order", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(expected.PartBounds(0).Min.X, actual.PartBounds(0).Min.X);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Configuration_NegativeUnderflowPaddingFallsBack() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'eventmodeling': {'padding': '-1e-100'}}}%%\neventmodeling tf 1 evt Order");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(expected.PartBounds(0).Min.X, actual.PartBounds(0).Min.X);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("'fontFamily': 'var(--unknown)'", "'var(--unknown)'")]
    [InlineData("'themeVariables': {'fontFamily': 'var(--unknown)'}", "'var(--unknown)'")]
    [InlineData("'themeVariables': {'fontSize': '1000000px'}", "'1000000px'")]
    [InlineData("'themeVariables': {'emEventFill': 'invalid'}", "'invalid'")]
    public void Configuration_WarningsPointToTheDirectiveThatSetTheValue(string setting, string expected) {
        string source = $"%%{{init: {{{setting}}}}}%%\n%%{{init: {{'eventmodeling': {{'padding': 40}}}}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal(expected, document.Text(warning.Span).ToString());
    }

    [Fact]
    public void Configuration_OverriddenWarningPointsToTheWinningDirective() {
        const string source = "%%{init: {'themeVariables': {'emEventFill': 'invalidFirst'}}}%%\n"
            + "%%{init: {'themeVariables': {'emEventFill': 'invalidLast'}}}%%\n"
            + "%%{init: {'eventmodeling': {'padding': 40}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal("'invalidLast'", document.Text(warning.Span).ToString());
    }

    [Fact]
    public void Configuration_FrontMatterWarningSurvivesLaterUnrelatedDirective() {
        const string source = "---\nconfig:\n  themeVariables:\n    emEventFill: invalid\n---\n"
            + "%%{init: {'eventmodeling': {'padding': 40}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal("invalid", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("  themeVariables:\n    emEventFill: 'invalid' # comment", "'invalid'")]
    [InlineData("  themeVariables: { emEventFill: invalid  }", "invalid")]
    [InlineData("  themeVariables:\n    fontSize: 1000000px # comment", "1000000px")]
    public void Configuration_FrontMatterWarningsMapToScalarValues(string setting, string expected) {
        string source = $"---\nconfig:\n{setting}\n---\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal(expected, document.Text(warning.Span).ToString());
    }

    [Fact]
    public void Configuration_HostContextResolvesEffectiveValuesBeforeThemeAndRendering() {
        const string source = "---\nconfig:\n  themeVariables:\n    emEventFill: old\n---\n"
            + "%%{init: {'themeVariables': {'emEventFill': 'var(--event)', 'background': 'var(--bg)', 'fontSize': 'var(--size)'}, 'fontFamily': 'var(--font)'}}%%\n"
            + "eventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        resolver.Values.Add("var(--event)", "#123456");
        resolver.Values.Add("var(--bg)", "#eeeeee");
        resolver.Values.Add("var(--size)", "20px");
        resolver.Values.Add("var(--font)", "Arial");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            ThemeValueResolver = resolver,
        }));
        Assert.Equal(0xeeeeee, scene.Theme!.Background);
        Assert.Equal(4, resolver.Calls.Count);
        Assert.All(resolver.Calls, call => Assert.Equal("'" + call.Value + "'", document.Text(call.Span).ToString()));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(root.Descendants(svg + "text"), element => element.Value == "Order" && (string?)element.Attribute("font-size") == "20");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Configuration_HostContextLeavesUnresolvedOrInvalidColorsDiagnosed(bool useResolver, bool invalidResult) {
        const string source = "%%{init: {'themeVariables': {'emEventFill': 'var(--missing)'}}}%%\neventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        if (invalidResult)
            resolver.Values.Add("var(--missing)", "invalid");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = useResolver ? resolver : null }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal("'var(--missing)'", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("color(srgb 0.2 0.4 0.6)", false)]
    [InlineData("color(srgb 0.2 0.4 0.6)", true)]
    [InlineData("hwb(210 20% 40%)", false)]
    [InlineData("hwb(210 20% 40%)", true)]
    public void Configuration_BackgroundAcceptsLiteralAndResolvedCssColors(string color, bool resolve) {
        string value = resolve ? "var(--background)" : color;
        string source = $"%%{{init: {{'themeVariables': {{'background': '{value}'}}}}}}%%\neventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        resolver.Values.Add("var(--background)", color);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            ThemeValueResolver = resolve ? resolver : null,
        }));
        Assert.Equal(0x336699, scene.Theme!.Background);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("#336699", FlatSvg.EncodeToString(scene, new RasterOptions()));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(new byte[] { 0x33, 0x66, 0x99, 255 }, raster.Pixels.Span[..4].ToArray());
        Directive directive = Assert.Single(All<Directive>(document));
        Assert.Contains($"'{value}'", directive.Arguments.ToString());
        if (resolve) {
            (string Name, string Value, SourceSpan Span) call = Assert.Single(resolver.Calls);
            Assert.Equal($"'{value}'", document.Text(call.Span).ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Configuration_BackgroundDiagnosesUnresolvedOrInvalidHostValues(bool useResolver, bool invalidResult) {
        const string source = "%%{init: {'themeVariables': {'background': 'var(--missing)'}}}%%\neventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        if (invalidResult)
            resolver.Values.Add("var(--missing)", "invalid");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Terminal,
            ThemeValueResolver = useResolver ? resolver : null,
        }));
        Assert.Equal(0xffffff, scene.Theme!.Background);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal("'var(--missing)'", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("emEventFill")]
    [InlineData("background")]
    public void Configuration_SourceThemeDisabledDoesNotConsultHostContext(string key) {
        var resolver = new ThemeResolver();
        string source = $"%%{{init: {{'themeVariables': {{'{key}': 'var(--event)'}}}}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
        Assert.Empty(resolver.Calls);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Configuration_BackgroundOnlyResolvesAndDiagnosesTheWinningValue() {
        const string source = "---\nconfig:\n  themeVariables:\n    background: var(--overridden)\n---\n"
            + "%%{init: {'themeVariables': {'background': 'var(--winning)'}}}%%\neventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        resolver.Values.Add("var(--winning)", "color(srgb 0.2 0.4 0.6)");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
        Assert.Equal(0x336699, scene.Theme!.Background);
        Assert.Empty(document.Diagnostics.ToArray());
        (string Name, string Value, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("var(--winning)", call.Value);
        Assert.Equal("'var(--winning)'", document.Text(call.Span).ToString());
        Assert.True(document.TryGetFrontMatter(out FrontMatter frontMatter));
        Assert.Contains("var(--overridden)", document.Text(frontMatter.ConfigSpan).ToString());
    }

    [Theory]
    [InlineData("currentColor")]
    [InlineData("rgb(from red r g b)")]
    [InlineData("var(--surface)")]
    public void Configuration_HostContextCanResolveEnvironmentDependentColorExpressions(string value) {
        foreach (string key in new[] { "background", "emEventFill" }) {
            string source = $"%%{{init: {{'themeVariables': {{'{key}': '{value}'}}}}}}%%\neventmodeling tf 1 evt Order";
            using var context = new MermaidParserContext();
            MermaidDocument unresolved = context.ParseReused(source);
            Assert.IsType<PixelScene>(OrNull.Arrange(unresolved, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            Diagnostic warning = Assert.Single(unresolved.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
            Assert.Equal($"'{value}'", unresolved.Text(warning.Span).ToString());
            var resolver = new ThemeResolver();
            resolver.Values.Add(value, "#123456");
            MermaidDocument resolved = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(resolved, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
            Assert.Empty(resolved.Diagnostics.ToArray());
            Assert.Contains("#123456", FlatSvg.EncodeToString(scene, new RasterOptions()));
            Assert.Equal($"'{value}'", resolved.Text(Assert.Single(resolver.Calls).Span).ToString());
        }
    }

    [Fact]
    public void Configuration_HostContextAlsoResolvesSharedThemeForOtherDiagrams() {
        const string source = "%%{init: {'themeVariables': {'background': 'var(--bg)'}}}%%\nflowchart LR\nA --> B";
        var resolver = new ThemeResolver();
        resolver.Values.Add("var(--bg)", "#123456");
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
        Assert.Equal(0x123456, scene.Theme!.Background);
        Assert.Single(resolver.Calls);
        Assert.Equal("'var(--bg)'", source.AsSpan(resolver.Calls[0].Span.Start, resolver.Calls[0].Span.Length).ToString());
    }

    [Fact]
    public void Configuration_HostContextOnlyResolvesTheWinningFontFamily() {
        const string source = "%%{init: {'fontFamily': 'var(--old)', 'themeVariables': {'fontFamily': 'var(--font)'}}}%%\neventmodeling tf 1 evt Order";
        var resolver = new ThemeResolver();
        resolver.Values.Add("var(--font)", "Arial");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
        Assert.Equal("var(--font)", Assert.Single(resolver.Calls).Value);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Configuration_HostContextReceivesTheSourceSpanOfAListValue() {
        const string source = "%%{init: {'themeVariables': {'xyChartPlotColorPalette': ['#ff0000', '#00ff00']}}}%%\nflowchart LR\nA --> B";
        var resolver = new ThemeResolver();
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver }));
        (string Name, string Value, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("['#ff0000', '#00ff00']", source.AsSpan(call.Span.Start, call.Span.Length).ToString());
    }

    [Fact]
    public void Configuration_HostFontMeasuresAndRendersTheResolvedFace() {
        const string source = "%%{init: {'themeVariables': {'fontFamily': 'Host Test Sans', 'fontSize': '20px'}}}%%\neventmodeling tf 1 evt Order";
        var face = new TestFont();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = face }));
        Assert.Equal(1, face.ResolveCalls);
        Assert.True(face.BoldMeasures > 0);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Order" && (string?)text.Attribute("font-family") == face.Family);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 2 });
        Assert.True(face.RenderCalls > 0);
    }

    [Fact]
    public void Configuration_HostResolverResolvesDefaultFontWhenNotSpecifiedInSource() {
        var face = new TestFont { ResolveDefault = true };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = face }));
        Assert.Equal(1, face.ResolveCalls);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Order" &&
            (string?)text.Attribute("font-family") == face.Family);
        scene.Rasterize(new RgbaRaster());
        Assert.True(face.RenderCalls > 0);
    }

    [Fact]
    public void Configuration_ExplicitHostFaceIsNotReplacedByDefaultResolution() {
        var explicitFace = new TestFont();
        var resolver = new TestFont { ResolveDefault = true };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = new LabelFont { Face = explicitFace }, FontResolver = resolver };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order", options));
        Assert.Equal(0, resolver.ResolveCalls);
        scene.Rasterize(new RgbaRaster());
        Assert.True(explicitFace.RenderCalls > 0);
    }

    [Fact]
    public void Data_HostResolverMeasuresAndRendersMonospaceOnce() {
        const string source = "eventmodeling tf 1 evt Order {payload}\ntf 2 evt Next {other}";
        var face = new TestFont { ResolveMonospace = true };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = face }));
        Assert.Equal(2, face.ResolveCalls);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] labels = [.. root.Descendants(svg + "text").Where(text => text.Value is "payload" or "other")];
        Assert.Equal(2, labels.Length);
        Assert.All(labels, text => Assert.Equal(face.Family, (string?)text.Attribute("font-family")));
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        Assert.Equal(2, face.RenderCalls);
    }

    [Fact]
    public void Data_UnresolvedMonospaceKeepsEmbeddedFallback() {
        var resolver = new TestFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order {payload}",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = resolver }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement data = Assert.Single(root.Descendants(svg + "text"), text => text.Value == "payload");
        Assert.Equal(LabelFont.MonospaceFamily, (string?)data.Attribute("font-family"));
        Assert.Equal(2, resolver.ResolveCalls);
    }

    [Fact]
    public void Configuration_UnresolvedHostFontIsNamedAndUsesEmbeddedFallback() {
        const string source = "%%{init: {'fontFamily': 'Unavailable'}}%%\neventmodeling tf 1 evt Order";
        var face = new TestFont();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = face }));
        // Mermaid 13 writes the family it is given and measures it with the default table; the embedded face draws it.
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("font-family=\"Unavailable, Arimo, ", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        Assert.Equal(0, face.RenderCalls);
    }

    [Fact]
    public void HostFont_RasterizesScaledCoverageWithOpacity() {
        var face = new TestFont();
        var builder = new PixelSceneBuilder();
        builder.Label(new GeometryLabel {
            X = 5,
            Y = 6,
            Width = 4,
            FontSize = 4,
            LineHeight = 6,
            FontFamily = face.Family,
            FontFace = face,
            Value = "Hi",
            Color = new(0xff0000, 128),
        });
        var raster = new RgbaRaster();
        builder.Build(20, 20).Rasterize(raster, new RasterOptions { Scale = 2 });
        Assert.Equal(1, face.RenderCalls);
        Assert.Equal(new byte[] { 255, 0, 0, 128 }, raster.Pixels.Span.Slice(((12 * raster.Width) + 12) * 4, 4).ToArray());
    }

    [Fact]
    public void HostFont_WrappingMeasuresWholePrefixesForKerning() {
        var face = new TestFont();
        var font = new LabelFont { Face = face, Size = 20 };
        var text = new PixelText("AVX".AsMemory(), font, 12, false, breakLongWords: true);
        Assert.Equal(new[] { "AV", "X" }, text.Lines.ToArray().Select(line => line.Text));
        Assert.Equal(12, text.Lines[0].Width);
    }

    [Theory]
    [InlineData("ab-cdef ghij", 5, new[] { "ab-", "cdef", "ghij" })]
    [InlineData("abc-def", 3, new[] { "abc", "-", "def" })]
    [InlineData("aa\u00adbb", 3, new[] { "aa-", "bb" })]
    [InlineData("aa\u00adbb", 5, new[] { "aabb" })]
    [InlineData("a\u00adb\u00adc", 2, new[] { "a-", "bc" })]
    [InlineData("a\u00adb\u00adc", 3, new[] { "abc" })]
    [InlineData("aa\u200bbbb", 3, new[] { "aa\u200b", "bbb" })]
    [InlineData("日本語、漢字。次", 5, new[] { "日本", "語、", "漢", "字。", "次" })]
    [InlineData("\u200bxabcde", 3, new[] { "xab", "\u200bcde" })]
    [InlineData("abc日本xyz", 5, new[] { "abc日", "本xyz" })]
    [InlineData("&xabcde-っ.xyz", 5, new[] { "&xabc", "de-", "っ.", "xyz" })]
    public void Data_WrapsAtMermaidBreakOpportunities(string value, int width, string[] expected) {
        var font = new LabelFont { Kind = LabelFontKind.Monospace, Face = new DataWrappingFont() };
        var text = new PixelText(value.AsMemory(), font, width, false, breakLongWords: true, javascriptWhitespace: true, mermaidData: true);
        Assert.Equal(expected, text.Lines.ToArray().Select(line => line.Text));
    }

    [Fact]
    public void Data_RendersSoftHyphenOnlyAtTheActualBreak() {
        string first = new('a', 429);
        string source = $"eventmodeling tf 1 evt Order {{{first}\u00adbbbb}}";
        var font = new DataWrappingFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            FontResolver = font,
        }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        string[] labels = [.. root.Descendants(svg + "text").Select(node => node.Value)];
        Assert.Contains(first + "-", labels);
        Assert.Contains("bbbb", labels);
        Assert.DoesNotContain(labels, label => label.Contains('\u00ad'));
    }

    [Fact]
    public void Data_WrappingDoesNotAllocateIntermediateStrings() {
        const string value = "alpha beta gamma delta";
        var font = new LabelFont { Kind = LabelFontKind.Monospace, Face = new DataWrappingFont() };
        long baseline = Allocations.Measure(() => { _ = new PixelText(value.AsMemory(), font, 10, false, breakLongWords: true, javascriptWhitespace: true); });
        long mermaid = Allocations.Measure(() => { _ = new PixelText(value.AsMemory(), font, 10, false, breakLongWords: true, javascriptWhitespace: true, mermaidData: true); });
        Assert.Equal(baseline, mermaid);
    }

    [Fact]
    public void TextWrapping_RetainsWholeStringAndAcceptsMemorySlices() {
        string source = new("ordinary text".ToCharArray());
        var font = new LabelFont();
        var whole = new PixelText(source.AsMemory(), font, float.PositiveInfinity, false);
        Assert.Same(source, Assert.Single(whole.Lines.ToArray()).Text);

        string withPadding = "prefix  first line\n second line  suffix";
        ReadOnlyMemory<char> slice = withPadding.AsMemory(6, withPadding.Length - 12);
        var sliced = new PixelText(slice, font, float.PositiveInfinity, false);
        Assert.Equal(["first line", "second line"], sliced.Lines.ToArray().Select(line => line.Text));
    }

    [Fact]
    public void HostFont_CanBeProvidedDirectlyForAnotherPixelDiagram() {
        var face = new TestFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("flowchart LR\nA[Alpha] --> B[Beta]",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = new LabelFont { Face = face } }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Alpha" && (string?)text.Attribute("font-family") == face.Family);
        scene.Rasterize(new RgbaRaster());
        Assert.True(face.RenderCalls > 0);
    }

    [Fact]
    public void HostFont_RejectsInvalidMetricsInsteadOfSilentlyFallingBack() {
        var face = new TestFont { InvalidAdvance = true };
        var font = new LabelFont { Face = face };
        Assert.Throws<InvalidOperationException>(() => font.Measure("text"));
        face.InvalidAdvance = false;
        face.InvalidBounds = true;
        var builder = new PixelSceneBuilder();
        builder.Label(new GeometryLabel {
            Color = 0,
            X = 5,
            Y = 6,
            Width = 4,
            FontSize = 4,
            LineHeight = 6,
            FontFamily = face.Family,
            FontFace = face,
            Value = "Hi"
        });
        PixelScene scene = builder.Build(20, 20);
        Assert.Throws<InvalidOperationException>(() => scene.Rasterize(new RgbaRaster()));
    }

    [Theory]
    [InlineData("'24px'", 24f)]
    [InlineData("18.5", 18.5f)]
    [InlineData("'0px'", 0f)]
    [InlineData("'0.5px'", 0.5f)]
    public void Configuration_FontSizeScalesFrameLaneAndData(string value, float expected) {
        string source = $"%%{{init: {{'themeVariables': {{'fontSize': {value}}}}}}}%%\neventmodeling tf 1 evt Order {{item}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        foreach (string text in new[] { "Events", "Order", "item" }) {
            XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == text);
            Assert.Equal(expected, (float)label.Attribute("font-size")!);
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("300", 300f)]
    [InlineData("999999", 999999f)]
    [InlineData("999999.999999", 1000000f)]
    public void Configuration_LargeSourceFontSizeIsRendered(string size, float expected) {
        string source = $"%%{{init: {{'themeVariables': {{'fontSize': '{size}px'}}}}}}%%\neventmodeling tf 1 evt A {{B}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        foreach (string value in new[] { "Events", "A", "B" }) {
            XElement text = Assert.Single(root.Descendants(svg + "text"), element => element.Value == value);
            Assert.Equal(expected, (float)text.Attribute("font-size")!);
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Configuration_ZeroFontSizeProducesNoRasterText() {
        const string init = "%%{init: {'themeVariables': {'fontSize': 0}}}%%\n";
        PixelScene first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(init + "eventmodeling tf 1 evt Order {item}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(init + "eventmodeling tf 1 evt Different {other}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        var a = new RgbaRaster();
        var b = new RgbaRaster();
        var options = new RasterOptions { Labels = RasterLabels.Bake };
        first.Rasterize(a, options);
        second.Rasterize(b, options);
        Assert.Equal(a.Pixels.ToArray(), b.Pixels.ToArray());
    }

    [Theory]
    [InlineData("", 14f)]
    [InlineData("'themeVariables': {'emEventFill': '#123456'}", 14f)]
    // Mermaid 13 sets both indigo themes, named or not, at 14 px.
    [InlineData("'theme': 'default'", 14f)]
    [InlineData("'theme': 'dark'", 14f)]
    [InlineData("'theme': 'forest'", 16f)]
    [InlineData("'themeVariables': {'fontSize': '24px'}", 24f)]
    public void Configuration_ReduxAndNamedThemeFontSizes(string config, float expected) {
        string source = $"%%{{init: {{{config}}}}}%%\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "Order");
        Assert.Equal(expected, (float)label.Attribute("font-size")!);
    }

    [Fact]
    public void Configuration_DirectiveFontSizeOverridesFrontMatterAndChangesLayout() {
        const string frontMatter = "---\nconfig:\n  themeVariables:\n    fontSize: 12px\n---\n";
        const string body = "eventmodeling tf 1 evt VeryLongEventName";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(frontMatter + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene configured = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            frontMatter + "%%{init: {'themeVariables': {'fontSize': '24px'}}}%%\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.True(configured.PartBounds(0).Max.X - configured.PartBounds(0).Min.X >
            baseline.PartBounds(0).Max.X - baseline.PartBounds(0).Min.X);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(configured, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "VeryLongEventName");
        Assert.Equal(24f, (float)label.Attribute("font-size")!);
    }

    [Fact]
    public void Configuration_LargeFontKeepsLaneLabelWithinLane() {
        const string source = "%%{init: {'themeVariables': {'fontSize': 256}}}%%\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "Events");
        Assert.True((float)label.Attribute("y")! - (256 * 1.15f / 2) >= 30);
    }

    [Fact]
    public void Configuration_SourceFontCanBeDisabled() {
        const string source = "%%{init: {'themeVariables': {'fontSize': '24px', 'fontFamily': 'Georgia'}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Terminal, Font = new LabelFont { Size = 18 } };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(root.Descendants(svg + "text"), element => element.Value == "Order");
        Assert.Equal(18f, (float)label.Attribute("font-size")!);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("'themeVariables': {'fontSize': '24em'}")]
    [InlineData("'themeVariables': {'fontSize': 1000000}")]
    [InlineData("'themeVariables': {'fontSize': '-1px'}")]
    [InlineData("'themeVariables': {'fontSize': '.5px'}")]
    [InlineData("'fontFamily': 'var(--missing)'")]
    [InlineData("'themeVariables': {'fontFamily': 'var(--missing)'}")]
    public void Configuration_UnsupportedFontReportsWarning(string config) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{{config}}}}}%%\neventmodeling tf 1 evt Order");
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Configuration_ThemeFontFamilyOverridesRootFamily() {
        const string source = "%%{init: {'fontFamily': 'Georgia', 'themeVariables': {'fontFamily': 'Arial'}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("'eventmodeling': {'padding': -1}")]
    [InlineData("'eventmodeling': {'useMaxWidth': 'true'}")]
    [InlineData("'themeVariables': {'emEventFill': 'invalid-color'}")]
    [InlineData("'themeVariables': {'emEventFill': 'rgba(255, 0)'}")]
    [InlineData("'themeVariables': {'canvasLineColor': 'bad-value'}")]
    [InlineData("'lineHops': 'on'")]
    [InlineData("'lineHops': 'true'")]
    public void Configuration_ReportsIgnoredValues(string config) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{{config}}}}}%%\neventmodeling tf 1 evt Order");
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Configuration_UseMaxWidthControlsSvgRoot(bool responsive) {
        string source = $"%%{{init: {{'eventmodeling': {{'useMaxWidth': {responsive.ToString().ToLowerInvariant()}}}}}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(responsive, scene.UseMaxWidth);
        Assert.Empty(document.Diagnostics.ToArray());
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(responsive ? $"max-width:{(string?)root.Attribute("width")}px;width:100%;height:auto" : null, (string?)root.Attribute("style"));
        Assert.NotNull(root.Attribute("height"));
    }

    [Fact]
    public void Configuration_CustomDarkFillChoosesReadableTextUnlessExplicit() {
        const string prefix = "%%{init: {'themeVariables': {'emEventFill': '#111111'";
        foreach ((string suffix, string expected) in new[] { ("", "#ffffff"), (", 'emTextColor': '#ff00ff'", "#ff00ff"), (", 'emTextColor': 'invalid'", "#ffffff") }) {
            string source = prefix + suffix + "}}}%%\neventmodeling tf 1 evt Order";
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            Assert.Equal(suffix.Contains("invalid", StringComparison.Ordinal), document.Diagnostics.ToArray().Any(d => d.Code == DiagnosticCode.NotRendered));
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
            XNamespace svg = "http://www.w3.org/2000/svg";
            Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Order" && (string?)text.Attribute("fill") == expected);
        }
    }

    [Theory]
    [InlineData("", "#5b5e78", "12")]
    [InlineData("'theme': 'dark', ", "#a9acd0", "12")]
    [InlineData("'theme': 'forest', ", "#000000", "16")]
    [InlineData("'themeVariables': {'emTextColor': '#ff0000'}, ", "#5b5e78", "12")]
    [InlineData("'theme': 'forest', 'themeVariables': {'emTextColor': '#ff0000'}, ", "#ff0000", "16")]
    [InlineData("'theme': 'dark', 'themeVariables': {'emSwimlaneLabelColor': '#00aa00'}, ", "#00aa00", "12")]
    public void Mermaid13_LaneLabelsFollowTheFamily(string settings, string expected, string size) {
        string source = "%%{init: {" + settings + "'eventmodeling': {}}}%%\neventmodeling\ntf 01 ui Shop.Browse\ntf 02 command Shop.PlaceOrder";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "text"), text => text.Value == "UI/A: Shop");
        Assert.Equal(expected, (string?)label.Attribute("fill"));
        Assert.Equal(size, (string?)label.Attribute("font-size"));
    }

    [Theory]
    [InlineData("", "ui", 0xf0f1fe, 0x6a6fdc, "8", "1.5")]
    [InlineData("", "cmd", 0xf0f9ff, 0x38bdf8, "8", "1.5")]
    [InlineData("", "evt", 0xfff7ed, 0xfb923c, "8", "1.5")]
    [InlineData("", "rmo", 0xf0fdf4, 0x4ade80, "8", "1.5")]
    [InlineData("", "pcr", 0xf0f1fe, 0x6a6fdc, "8", "1.5")]
    [InlineData("'theme': 'dark', ", "ui", 0x23254a, 0x8a8ff5, "8", "1.5")]
    [InlineData("'theme': 'dark', ", "evt", -1, 0xfb923c, "8", "1.5")]
    [InlineData("'theme': 'forest', ", "evt", 0xffb778, 0xc19a0f, "3", "1.25")]
    public void Mermaid13_BoxesFollowTheFamily(string settings, string kind, int fill, int stroke, string radius, string width) {
        string source = "%%{init: {" + settings + "'eventmodeling': {}}}%%\neventmodeling\ntf 01 " + kind + " Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] rects = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "rect")];
        // The dark theme has no pale fills: a kind's tint is its outline mixed 16 % into the page.
        int expectedFill = fill >= 0 ? fill : ThemeVariables.Mix(stroke, 0x13141f, 0.16);
        Assert.Contains(rects, rect => (string?)rect.Attribute("fill") == $"#{expectedFill:x6}" && (string?)rect.Attribute("rx") == radius);
        XElement outline = Assert.Single(rects, rect => (string?)rect.Attribute("stroke") == $"#{stroke:x6}");
        Assert.Equal((radius, width), ((string?)outline.Attribute("rx"), (string?)outline.Attribute("stroke-width")));
    }

    [Fact]
    public void Mermaid13_RelationsAreOneAndAHalfPixelsInTheIndigoFamily() {
        static string? Width(string settings) {
            string source = "%%{init: {" + settings + "'eventmodeling': {}}}%%\neventmodeling\ntf 01 cmd Order\ntf 02 evt Placed ->> 01";
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            XNamespace svg = "http://www.w3.org/2000/svg";
            return (string?)XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "line").First().Attribute("stroke-width");
        }
        Assert.Equal("1.5", Width(""));
        Assert.Equal("1.25", Width("'theme': 'forest', "));
    }

    // Mermaid 13.0.0 reads each of its event modeling lengths and weights from themeVariables (theme/table.ts, layout.ts):
    // a length is up to six digits, an optional fraction and an optional px; a weight is normal, bold or a hundred.
    [Theory]
    [InlineData("", "12", "7", "3", "2.5", "20", null, "bold")]
    [InlineData("'theme': 'forest', ", "12", "7", "3", "2.5", "20", null, "bold")]
    public void Mermaid13_AuthoredLengthsAndWeightsWinOverTheFamily(string settings, string boxRadius, string laneRadius, string boxWidth, string relationWidth,
        string laneSize, string? laneWeight, string? nameWeight) {
        string source = "%%{init: {" + settings + "'themeVariables': {'emBoxRadius': 12, 'emSwimlaneRadius': '7px', 'emBoxStrokeWidth': 3, " +
            "'emRelationStrokeWidth': '2.5', 'emNameFontWeight': 'Bold', 'emSwimlaneLabelFontSize': 20, 'emSwimlaneLabelFontWeight': 300}}}%%\n" +
            "eventmodeling\ntf 01 cmd Shop.Order\ntf 02 evt Shop.Placed ->> 01";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace svg = "http://www.w3.org/2000/svg";
        var drawn = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement[] outlines = [.. drawn.Descendants(svg + "rect").Where(rect => (string?)rect.Attribute("fill") == "none")];
        Assert.Equal(2, outlines.Count(rect => (string?)rect.Attribute("rx") == laneRadius));
        Assert.Equal(2, outlines.Count(rect => (string?)rect.Attribute("rx") == boxRadius && (string?)rect.Attribute("stroke-width") == boxWidth));
        Assert.Equal(relationWidth, (string?)drawn.Descendants(svg + "line").First().Attribute("stroke-width"));
        XElement lane = Assert.Single(drawn.Descendants(svg + "text"), text => text.Value == "Stream: Shop");
        Assert.Equal((laneSize, laneWeight), ((string?)lane.Attribute("font-size"), (string?)lane.Attribute("font-weight")));
        XElement name = Assert.Single(drawn.Descendants(svg + "text"), text => text.Value == "Placed");
        Assert.Equal(nameWeight, (string?)name.Attribute("font-weight"));
    }

    // What Mermaid 13.0.0 refuses (checkValue): a sign, an exponent, a unit other than px, a weight that is not a hundred.
    [Theory]
    [InlineData("emBoxRadius", "'-1'")]
    [InlineData("emSwimlaneRadius", "'1e1'")]
    [InlineData("emBoxStrokeWidth", "'2em'")]
    [InlineData("emRelationStrokeWidth", "'wide'")]
    [InlineData("emNameFontWeight", "650")]
    [InlineData("emSwimlaneLabelFontSize", "'1234567'")]
    [InlineData("emSwimlaneLabelFontWeight", "'bolder'")]
    [InlineData("emSwimlaneLabelLetterSpacing", "'-0.5'")]
    public void Mermaid13_RefusedLengthsAndWeightsKeepTheFamilyAndWarn(string key, string value) {
        const string body = "eventmodeling\ntf 01 cmd Shop.Order\ntf 02 evt Shop.Placed ->> 01";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'themeVariables': {'" + key + "': " + value + "}}}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(DiagnosticCode.NotRendered, Assert.Single(document.Diagnostics.ToArray()).Code);
        PixelScene family = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(FlatSvg.EncodeToString(family, new RasterOptions()), FlatSvg.EncodeToString(scene, new RasterOptions()));
    }

    // Mermaid 13.0.0 measures a lane label with its letter spacing after each character (layout.ts spaced); the indigo
    // family's own 0.4 px is part of that width. Here the boxes start clear of a long lane label, so they move with it.
    [Theory]
    [InlineData("", 0.4f)]
    [InlineData("'theme': 'forest', ", 0f)]
    public void Mermaid13_LaneLabelLetterSpacingIsPartOfTheLabelWidth(string settings, float family) {
        static float BoxLeft(string settings, string variables) {
            string source = "%%{init: {" + settings + "'themeVariables': {" + variables + "}}}%%\neventmodeling\ntf 01 evt AVeryLongNamespaceForTheLaneLabel.Placed";
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            XNamespace svg = "http://www.w3.org/2000/svg";
            return (float)XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "rect")
                .Where(rect => (string?)rect.Attribute("fill") == "none").Max(rect => (double)rect.Attribute("x")!);
        }
        // "Stream: AVeryLongNamespaceForTheLaneLabel" is forty-one characters, and long enough to move the boxes clear of it.
        float none = BoxLeft(settings, "'emSwimlaneLabelLetterSpacing': 0");
        Assert.Equal(none + 82, BoxLeft(settings, "'emSwimlaneLabelLetterSpacing': '2px'"), 0.01f);
        Assert.Equal(none + (41 * family), BoxLeft(settings, ""), 0.01f);
    }

    [Theory]
    [InlineData("#00a000", "#000000")]
    [InlineData("#808080", "#000000")]
    [InlineData("#ff0000", "#000000")]
    [InlineData("#800000", "#ffffff")]
    public void Configuration_CustomFillUsesHigherContrastText(string fill, string expected) {
        string source = $"%%{{init: {{'themeVariables': {{'emEventFill': '{fill}'}}}}}}%%\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()))
            .Descendants(svg + "text"), text => text.Value == "Order");
        Assert.Equal(expected, (string?)label.Attribute("fill"));
    }

    [Theory]
    [InlineData("#111111", "", "#ffffff")]
    [InlineData("#00a000", "", "#000000")]
    [InlineData("#808080", "", "#000000")]
    [InlineData("rgba(0, 0, 0, 0.9)", "", "#ffffff")]
    [InlineData("rgba(0, 0, 0, 0.2)", "", "#000000")]
    // Mermaid 13's default labels a lane in emSwimlaneLabelColor, not emTextColor; on an authored lane fill the label still reads.
    [InlineData("#111111", ", 'emTextColor': '#ff00ff'", "#ffffff")]
    [InlineData("#111111", ", 'emTextColor': 'invalid'", "#ffffff")]
    [InlineData("#111111", ", 'emSwimlaneLabelColor': '#ff00ff'", "#ff00ff")]
    [InlineData("invalid", "", "#5b5e78")]
    public void Configuration_CustomLaneFillChoosesReadableTextUnlessExplicit(string fill, string textColor, string expected) {
        string source = $"%%{{init: {{'themeVariables': {{'emSwimlaneBackgroundOdd': '{fill}'{textColor}}}}}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(fill == "invalid" || textColor.Contains("invalid", StringComparison.Ordinal), document.Diagnostics.ToArray().Any(d => d.Code == DiagnosticCode.NotRendered));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Events" && (string?)text.Attribute("fill") == expected);
    }

    [Fact]
    public void Configuration_InvalidMissingHslReportsSourceSpan() {
        const string source = "%%{init: {'themeVariables': {'emEventFill': 'hsl(none, 100%, 50%)'}}}%%\neventmodeling tf 1 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.NotRendered);
        Assert.Equal("'hsl(none, 100%, 50%)'", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData("rgba(255, 0, 0, 0.5)", "#ff0000", 128)]
    [InlineData("transparent", "#000000", 0)]
    public void Configuration_TransparentColorsPreserveOpacity(string fill, string rgb, int alpha) {
        string source = $"%%{{init: {{'themeVariables': {{'emEventFill': '{fill}', 'emEventStroke': '#00ff0080', " +
            "'emTextColor': 'rgba(0, 0, 0, 0.5)', 'emRelationStroke': 'rgba(0, 0, 255, 0.25)', 'emArrowhead': '#abcd'}}}%%\n" +
            "eventmodeling tf 1 ui Start tf 2 evt Order";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement eventFill = Assert.Single(root.Descendants(svg + "rect"), e => (string?)e.Attribute("fill") == rgb);
        Assert.Equal(alpha / 255f, (float?)eventFill.Attribute("fill-opacity") ?? 1, 0.0051f);
        XElement eventStroke = Assert.Single(root.Descendants(svg + "rect"), e => (string?)e.Attribute("stroke") == "#00ff00");
        Assert.Equal(128 / 255f, (float?)eventStroke.Attribute("stroke-opacity") ?? 1, 0.0051f);
        XElement label = Assert.Single(root.Descendants(svg + "text"), e => e.Value == "Order");
        Assert.Equal(128 / 255f, (float?)label.Attribute("fill-opacity") ?? 1, 0.0051f);
        XElement line = Assert.Single(root.Descendants(svg + "line"), e => (string?)e.Attribute("stroke") == "#0000ff");
        Assert.Equal(64 / 255f, (float?)line.Attribute("stroke-opacity") ?? 1, 0.0051f);
        XElement arrow = Assert.Single(root.Descendants(svg + "polygon"));
        Assert.Equal("#aabbcc", (string?)arrow.Attribute("fill"));
        Assert.Equal(221 / 255f, (float?)arrow.Attribute("fill-opacity") ?? 1, 0.0051f);
    }

    [Fact]
    public void Configuration_TransparentFillUsesCompositeForTextContrast() {
        const string source = "%%{init: {'themeVariables': {'emEventFill': 'rgba(0, 0, 0, 0)'}}}%%\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "Order" && (string?)text.Attribute("fill") == "#1f2240");
    }

    [Fact]
    public void Configuration_ArrowheadFollowsTheRelationsStroke() {
        const string source = "%%{init: {'themeVariables': {'emRelationStroke': '#ff0000'}}}%%\neventmodeling tf 1 ui Start tf 2 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "line"), line => (string?)line.Attribute("stroke") == "#ff0000");
        Assert.Equal("#ff0000", (string?)Assert.Single(root.Descendants(svg + "polygon")).Attribute("fill"));
    }

    [Fact]
    public void Configuration_CanvasLineColorIsTheFallbackForRelationsAndArrows() {
        const string source = "%%{init: {'themeVariables': {'lineColor': '#112233', 'canvasLineColor': '#44556680', 'emRelationStroke': '#ff0000'}}}%%\n" +
            "eventmodeling tf 1 ui Start tf 2 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "line"), line => (string?)line.Attribute("stroke") == "#ff0000");
        Assert.Equal("#ff0000", (string?)Assert.Single(root.Descendants(svg + "polygon")).Attribute("fill"));
        string fallbackSource = source.Replace(", 'emRelationStroke': '#ff0000'", "", StringComparison.Ordinal);
        PixelScene fallback = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(fallbackSource, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement fallbackRoot = XDocument.Parse(FlatSvg.EncodeToString(fallback, new RasterOptions())).Root!;
        XElement line = Assert.Single(fallbackRoot.Descendants(svg + "line"), e => (string?)e.Attribute("stroke") == "#445566");
        Assert.Equal(128 / 255f, (float?)line.Attribute("stroke-opacity") ?? 1, 0.0051f);
        XElement arrow = Assert.Single(fallbackRoot.Descendants(svg + "polygon"));
        Assert.Equal("#445566", (string?)arrow.Attribute("fill"));
        Assert.Equal(128 / 255f, (float?)arrow.Attribute("fill-opacity") ?? 1, 0.0051f);
    }

    [Fact]
    public void DarkLaneColors_AreDerivedFromThemeBackground() {
        DiagramTheme theme = DiagramTheme.ClassicDark with { Background = 0x202030 };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order", new PixelLayoutOptions { DefaultTheme = theme }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        string fill = $"#{ThemeVariables.Adjust(theme.Background.Rgb, 0, 0, 5):x6}";
        string stroke = $"#{ThemeVariables.Adjust(theme.Background.Rgb, 0, 0, 12):x6}";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == fill);
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("stroke") == stroke);
    }

    [Theory]
    // Mermaid 13's indigo family: the light theme's pale orange whatever the page; the dark theme mixes orange into the page.
    [InlineData("default", "#000000", "#fff7ed")]
    [InlineData("dark", "#ffffff", "#feeee0")]
    public void NamedTheme_UsesThemeTraitRatherThanBackgroundBrightness(string theme, string background, string eventFill) {
        string source = $"%%{{init: {{'theme': '{theme}', 'themeVariables': {{'background': '{background}'}}}}}}%%\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == eventFill);
    }

    [Theory]
    [InlineData(0x000000, "#7c5f3e")]
    [InlineData(0xffffff, "#ffb778")]
    public void CustomTheme_WithoutTraitInfersFromBackground(int background, string eventFill) {
        DiagramTheme theme = DiagramTheme.Classic with { IsDark = null, Background = background };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order", new PixelLayoutOptions { DefaultTheme = theme }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == eventFill);
    }

    [Fact]
    public void SemanticWarnings_IdentifyReferencesAndInvalidSourceKinds() {
        const string source = "eventmodeling tf 1 evt One [[Missing]] tf 2 evt Two ->> 1 ->> 99 note 3 {\n  absent\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        DiagnosticCode[] codes = document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code).ToArray();
        Assert.Contains(DiagnosticCode.EventModelingUnknownData, codes);
        Assert.Contains(DiagnosticCode.EventModelingUnknownSource, codes);
        Assert.Contains(DiagnosticCode.EventModelingInvalidSource, codes);
        Assert.Contains(DiagnosticCode.EventModelingUnknownFrame, codes);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(codes, document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code));
    }

    [Fact]
    public void SemanticWarnings_KeepReferenceDetailsAndRelatedLocations() {
        const string source = "eventmodeling tf 1 ui Start ->> 3 ->> 99 [[No]] tf 2 evt First ->> 1 [[Other]] " +
            "tf 3 cmd End ->> 1 gwt 8 given evt X then evt Y note 9 {\nnote\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Diagnostic[] diagnostics = document.Diagnostics.ToArray();
        Diagnostic invalid = Assert.Single(diagnostics, d => d.Code == DiagnosticCode.EventModelingInvalidSource);
        Assert.Equal("A event can only receive input from a command, not from 'ui'.", invalid.Message);
        Assert.Empty(invalid.Related.ToArray());
        Diagnostic unknownSource = Assert.Single(diagnostics, d => d.Code == DiagnosticCode.EventModelingUnknownSource);
        Assert.Equal("Frame 1 names the source frame 3, which comes after it, so no relation is drawn from it: a source must come first.", unknownSource.Message);
        DiagnosticRelatedInformation relatedSource = Assert.Single(unknownSource.Related.ToArray());
        Assert.Equal("99", source.Substring(relatedSource.Span.Start, relatedSource.Span.Length));
        Assert.Equal("Frame 1 names the source frame 99, which no frame has, so no relation is drawn from it.", relatedSource.Message);
        Diagnostic unknownData = Assert.Single(diagnostics, d => d.Code == DiagnosticCode.EventModelingUnknownData);
        DiagnosticRelatedInformation relatedData = Assert.Single(unknownData.Related.ToArray());
        Assert.Equal("Other", source.Substring(relatedData.Span.Start, relatedData.Span.Length));
        Assert.Equal("Frame 2 refers to the data `Other`, which no `data` block defines, so it shows no data from it.", relatedData.Message);
        Diagnostic unknownFrame = Assert.Single(diagnostics, d => d.Code == DiagnosticCode.EventModelingUnknownFrame);
        Assert.Equal("This `gwt` is on frame 8, which no frame has.", unknownFrame.Message);
        DiagnosticRelatedInformation relatedFrame = Assert.Single(unknownFrame.Related.ToArray());
        Assert.Equal("9", source.Substring(relatedFrame.Span.Start, relatedFrame.Span.Length));
        Assert.Equal("This note is on frame 9, which no frame has.", relatedFrame.Message);
    }

    [Fact]
    public void InvalidSources_KeepWrittenKindAliasForEveryCase() {
        const string source = "eventmodeling tf 1 processor Start tf 2 event First ->> 1 tf 3 evt Second ->> 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        EventModelingFrame first = All<EventModelingFrame>(document)[0];
        Assert.Equal("processor", first.KindKeyword.ToString());
        Diagnostic invalid = Assert.Single(document.Diagnostics.ToArray(), d => d.Code == DiagnosticCode.EventModelingInvalidSource);
        Assert.Equal("A event can only receive input from a command, not from 'processor'.", invalid.Message);
        Assert.Equal(invalid.Message, Assert.Single(invalid.Related.ToArray()).Message);
    }

    [Fact]
    public void MissingDataReference_FallsBackToInlineData() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt Order [[Missing]] {fallback}");
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EventModelingUnknownData);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "fallback");
    }

    [Theory]
    [InlineData("#35; #amp; &amp; #unknown;", "# & &amp; #unknown;")]
    [InlineData("&#35; #x20; #128512;", "&# #x20; \ud83d\ude00")]
    [InlineData("#0; #55296; #1114112; #00000001;", "\ufffd \ufffd \ufffd &#00000001;")]
    [InlineData("A #13; X", "A \r X")]
    [InlineData("a#9;b #10; c", "a   b\n c")]
    [InlineData("<br> #60;br#62; #colon;", "<br> <br> :")]
    public void Data_DecodesMermaidEntitiesWithoutChangingRawText(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{raw}}}");
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal(raw, data.Text.ToString());
        Assert.Equal(expected, data.GetValueText());
    }

    [Theory]
    [InlineData("<img src=\"a\" alt=\"b\">", "<img src='a' alt='b'>")]
    [InlineData("<img src =\"a\" x=\"b\">", "<img src ='a' x='b'>")]
    [InlineData("<img src = \"a\">", "<img src = \"a\">")]
    [InlineData("#60;img src=\"a\"#62;", "<img src=\"a\">")]
    [InlineData("<img src=\"a>b\">", "<img src=\"a>b\">")]
    public void Data_NormalizesLiteralTagQuotesBeforeEntityDecoding(string raw, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"eventmodeling tf 1 evt Order {{{raw}}}");
        EventModelingData data = Assert.Single(All<EventModelingData>(document));
        Assert.Equal(raw, data.Text.ToString());
        Assert.Equal(expected, data.GetValueText());
    }

    [Fact]
    public void Data_UsesDecodedMermaidEntitiesInRenderedText() {
        const string source = "eventmodeling tf 1 evt Order {#35; &amp; #unknown;}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "# &amp; #unknown;");
    }

    [Fact]
    public void DataBlock_DecodesEntitiesWhenReferenced() {
        const string source = "eventmodeling data Example {\n  #35; &amp;\n}\ntf 1 evt Order [[Example]]";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "text"), text => text.Value == "# &amp;");
    }

    [Fact]
    public void Rendering_InfersRelationsAndHonorsExplicitAndResetFrames() {
        const string source = "eventmodeling tf 1 ui App.Start tf 2 cmd App.Change tf 3 evt App.Saved ->> 2 rf 4 evt App.Reset";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart[] nodes = [.. scene.Parts.Where(part => part.Kind == ScenePartKind.Node)];
        ScenePart[] edges = [.. scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)];
        Assert.Equal(4, nodes.Length);
        Assert.Equal(2, edges.Length);
        Assert.Contains(edges, edge => scene.Parts[edge.From].Id == "1" && scene.Parts[edge.To].Id == "2");
        ScenePart explicitEdge = Assert.Single(edges, edge => scene.Parts[edge.From].Id == "2" && scene.Parts[edge.To].Id == "3");
        Assert.Equal("->> 2", source.Substring(explicitEdge.SourceSpan!.Value.Start, explicitEdge.SourceSpan.Value.Length));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Contains(root.Descendants(svg + "rect"), element => (string?)element.Attribute("fill") == "#fff7ed");
    }

    [Fact]
    public void InferredRelations_UseNearestEarlierFrameInAnotherLane() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 ui Start tf 2 evt First tf 3 evt Second", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        ScenePart[] edges = [.. scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)];
        Assert.Equal(2, edges.Length);
        Assert.All(edges, edge => Assert.Equal("1", scene.Parts[edge.From].Id));
        Assert.Contains(edges, edge => scene.Parts[edge.To].Id == "2");
        Assert.Contains(edges, edge => scene.Parts[edge.To].Id == "3");
    }

    [Fact]
    public void ExplicitRelations_AreOrderedByFrameAndKeepFirstDuplicateSpan() {
        const string source = "eventmodeling rf 1 ui Start rf 2 cmd Change tf 3 evt Saved ->> 2 ->> 2 ->> 1 ->> 2";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        ScenePart[] edges = [.. scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)];
        Assert.Equal(2, edges.Length);
        Assert.Equal("1", scene.Parts[edges[0].From].Id);
        Assert.Equal("2", scene.Parts[edges[1].From].Id);
        Assert.Equal(source.IndexOf("->> 2", StringComparison.Ordinal), edges[1].SourceSpan!.Value.Start);
    }

    [Fact]
    public void RepeatedSingleSource_UsesFirstSourceSpan() {
        const string source = "eventmodeling rf 1 ui Start tf 2 evt Saved ->> 1 ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("1", scene.Parts[edge.From].Id);
        Assert.Equal(source.IndexOf("->> 1", StringComparison.Ordinal), edge.SourceSpan!.Value.Start);
    }

    [Theory]
    [InlineData("eventmodeling tf 1 ui Start tf 2 evt End ->> 99")]
    public void Rendering_ReportsUnsupportedRelationsInsteadOfInventingThem(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.EventModelingUnknownSource);
    }

    [Fact]
    public void Frames_PreserveCommentsAndSharedAccessibilityStatements() {
        const string source = "eventmodeling accTitle: Model\n%% comment\ntf 1 ui Start /* comment */\n// comment\ntf 2 evt End";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(2, All<EventModelingFrame>(document).Count);
        Assert.Single(All<AccessibleTitle>(document));
    }

    [Fact]
    public void Accessibility_IsIncludedAndEscapedInSvg() {
        const string source = "eventmodeling accTitle: Model & details\ntf 1 evt Order accDescr: A < B";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Equal("img", (string?)root.Attribute("role"));
        Assert.Equal("Model & details", (string?)root.Element(svg + "title"));
        Assert.Equal("A < B", (string?)root.Element(svg + "desc"));
    }

    [Theory]
    [InlineData("eventmodeling accDescr {test} tf 1 evt Order")]
    [InlineData("eventmodeling tf 2 ui Start accDescr {test\nmore} tf 1 evt Order")]
    public void AccessibilityBlock_AllowsFollowingStatementOnSameLine(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Contains(All<EventModelingFrame>(document), frame => frame.Id.ToString() == "1");
        Assert.Single(All<AccessibleDescription>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "1");
    }

    [Theory]
    [InlineData("eventmodeling accDescr {\n  line one\ntf 9 evt B")]
    [InlineData("eventmodeling tf 1 evt A accDescr {\n accDescr {\n accDescr {\ntf 9 evt B")]
    public void AccessibilityBlock_UnclosedDescriptionRecoversFollowingFrames(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        EventModelingFrame frame = Assert.Single(All<EventModelingFrame>(document), item => item.GetIdText() == "9");
        Assert.Equal("tf 9 evt B", document.Text(frame.Node.Span).ToString());
        Assert.True(document.HasErrors);
        Assert.Empty(All<AccessibleDescription>(document));
    }

    [Fact]
    public void AccessibilityBlock_RecoversPastRepeatedUnclosedDescriptions() {
        string source = "eventmodeling\n" + string.Concat(Enumerable.Repeat("accDescr {\n", 2000)) + "tf 9 evt B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("9", Assert.Single(All<EventModelingFrame>(document)).GetIdText());
        Assert.True(document.HasErrors);
    }

    [Fact]
    public void LongLaneLabels_DoNotRunUnderFrameBoxes() {
        const string space = "AVeryLongNamespaceThatNeedsMoreRoomThanTheDefaultLaneHeader";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"eventmodeling tf 1 evt {space}.Saved", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        int node = scene.Parts.ToList().FindIndex(part => part.Id == "1");
        float labelRight = 60 + new LabelFont().Measure("Stream: " + space, bold: true);
        Assert.True(scene.PartBounds(node).Min.X >= labelRight + 20);
    }

    [Fact]
    public void NamespaceLanes_UseReferenceNumericIndicesWithStableTies() {
        string source = "eventmodeling tf 1 cmd Start "
            + string.Join(' ', Enumerable.Range(1, 101).Select(i => $"tf {i + 1} ui N{i}.Frame"))
            + " tf 103 evt Finish";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        float Top(string id) {
            int part = scene.Parts.ToList().FindIndex(p => p.Kind == ScenePartKind.Node && p.Id == id);
            Assert.True(part >= 0);
            return scene.PartBounds(part).Min.Y;
        }
        Assert.True(Top("100") < Top("1"));
        Assert.True(Top("1") < Top("101"));
        Assert.True(Top("101") < Top("102"));
        Assert.True(Top("102") < Top("103"));
    }

    [Fact]
    public void NamespaceLanes_ReuseMatchingNamespaceOnlyWithinTheSameBand() {
        const string source = "eventmodeling tf 1 evt Order.Saved tf 2 evt Order.Sent tf 3 cmd Order.Create tf 4 evt Other.Done";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        float Top(string id) {
            int part = scene.Parts.ToList().FindIndex(p => p.Kind == ScenePartKind.Node && p.Id == id);
            Assert.True(part >= 0);
            return scene.PartBounds(part).Min.Y;
        }
        Assert.Equal(Top("1"), Top("2"));
        Assert.NotEqual(Top("1"), Top("3"));
        Assert.NotEqual(Top("1"), Top("4"));
    }

    [Fact]
    public void Relations_ArePaintedAfterFrameShapes() {
        const string source = "---\nconfig:\n  themeVariables:\n    emEventFill: '#123456'\n    emRelationStroke: '#654321'\n    emArrowhead: '#abcdef'\n---\neventmodeling tf 1 evt Order tf 2 evt Saved ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
        }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] elements = root.Descendants().ToArray();
        int lastBox = Array.FindLastIndex(elements, element =>
            element.Name == svg + "rect" && (string?)element.Attribute("fill") == "#123456");
        int relation = Array.FindIndex(elements, element =>
            element.Name == svg + "line" && (string?)element.Attribute("stroke") == "#654321");
        int arrow = Array.FindIndex(elements, element =>
            element.Name == svg + "polygon" && (string?)element.Attribute("fill") == "#abcdef");
        Assert.True(lastBox >= 0);
        Assert.True(relation > lastBox);
        Assert.True(arrow > relation);
    }

    [Fact]
    public void Relations_PreserveFrameTextInSvgAndRaster() {
        const string source = "---\nconfig:\n  themeVariables:\n    emRelationStroke: '#ff0000'\n    emTextColor: '#000000'\n---\n"
            + "eventmodeling tf 1 ui Start tf 2 cmd Middle ->> 1 tf 3 evt End ->> 1";
        var face = new TestFont { ResolveDefault = true };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            FontResolver = face,
        }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] elements = root.Descendants().ToArray();
        int text = Array.FindIndex(elements, element => element.Name == svg + "text" && element.Value == "Middle");
        int relation = Array.FindLastIndex(elements, element => element.Name == svg + "line");
        Assert.True(text >= 0);
        Assert.True(relation > text);
        Assert.Equal("round", (string?)elements[relation].Parent!.Attribute("stroke-linecap"));

        int start = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == "1");
        int middle = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == "2");
        int end = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == "3");
        (Vector2 sMin, Vector2 sMax) = scene.PartBounds(start);
        (Vector2 mMin, Vector2 mMax) = scene.PartBounds(middle);
        (Vector2 eMin, Vector2 eMax) = scene.PartBounds(end);
        Vector2 from = new(sMin.X + ((sMax.X - sMin.X) * 2 / 3), sMax.Y);
        Vector2 to = new(eMin.X + ((eMax.X - eMin.X) / 3), eMin.Y);
        float y = (mMin.Y + mMax.Y) / 2;
        float x = from.X + ((to.X - from.X) * ((y - from.Y) / (to.Y - from.Y)));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 4, Labels = RasterLabels.Bake });
        int px = (int)MathF.Floor(x * 4), py = (int)MathF.Floor(y * 4);
        ReadOnlySpan<byte> color = raster.Pixels.Span.Slice(((py * raster.Width) + px) * 4, 4);
        Assert.True(color[0] < 60 && color[1] < 60 && color[2] < 60,
            $"Expected readable black text without a red relation over it, got {color[0]},{color[1]},{color[2]}.");
        foreach (XElement line in root.Descendants(svg + "line")) {
            float x1 = (float)line.Attribute("x1")!, y1 = (float)line.Attribute("y1")!;
            float x2 = (float)line.Attribute("x2")!, y2 = (float)line.Attribute("y2")!;
            if (MathF.Min(y1, y2) > y || MathF.Max(y1, y2) < y || y1 == y2)
                continue;
            float crossing = x1 + ((x2 - x1) * ((y - y1) / (y2 - y1)));
            Assert.False(crossing > mMin.X && crossing < mMax.X, "A relation crosses the middle frame's text row.");
        }
    }

    [Theory]
    [InlineData(30, 435, 190)]
    [InlineData(7, 389, 144)]
    public void Mermaid13_SingleFrameBoundsIncludeReferenceLanePadding(int padding, int width, int height) {
        string source = $"---\nconfig:\n  eventmodeling:\n    padding: {padding}\n---\neventmodeling tf 1 evt Order";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
        }));
        Assert.Equal((width, height), scene.GetSize());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 10)]
    [InlineData(30, 60)]
    [InlineData(50, 100)]
    public void Mermaid13_EmptyDiagramBoundsUseOnlyPadding(int padding, int expectedSize) {
        string source = $"---\nconfig:\n  eventmodeling:\n    padding: {padding}\n---\neventmodeling";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
        }));
        Assert.Equal((expectedSize, expectedSize), scene.GetSize());
    }

    [Theory]
    [InlineData(500000000)]
    [InlineData(1000000000)]
    public void Mermaid13_CollapsedRelationArrowDoesNotExtendToOrigin(int padding) {
        string source = $"%%{{init: {{'eventmodeling': {{'padding': {padding}}}}}}}%%\neventmodeling tf 1 evt A tf 2 evt B ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement arrow = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(svg + "polygon"));
        string[] points = ((string)arrow.Attribute("points")!).Split(' ');
        Assert.All(points, point => {
            string[] xy = point.Split(',');
            Assert.True(double.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture) > padding / 2);
            Assert.True(double.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture) > padding / 2);
        });
    }

    [Fact]
    // Without a theme, Mermaid 13's one layout: no lanes, so no right padding.
    public void Unthemed_EmptyDiagramKeepsMermaidBounds() {
        const string source = "---\nconfig:\n  eventmodeling:\n    padding: 5\n---\neventmodeling";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal((10, 10), scene.GetSize());
    }

    [Fact]
    // Mermaid 13's trailing padding of 25 past the last frame.
    public void Unthemed_SingleFrameKeepsMermaidLanePadding() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("eventmodeling tf 1 evt Order", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal((435, 190), scene.GetSize());
    }

    [Fact]
    public void LargeDiagrams_RenderRelations() {
        string source = "eventmodeling " + string.Join(' ', Enumerable.Range(1, 161).Select(i => $"tf {i} {(i % 2 == 0 ? "ui" : "evt")} Node{i}"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        Assert.Equal(161, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(160, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void SelfAndSkippedSameLaneRelations_AreDrawnUnderBoxes() {
        const string source = "eventmodeling tf 1 evt One ->> 1 tf 2 evt Two tf 3 evt Three ->> 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.From == part.To);
    }

    [Fact]
    public void AdjacentSameLaneRelation_UsesTheGapBetweenBoxes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 evt One tf 2 evt Two ->> 1");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CrossLaneRelation_Mermaid13AvoidsInterveningBoxes(bool downward) {
        string source = downward
            ? "eventmodeling tf 1 ui Start tf 2 cmd Middle ->> 1 tf 3 evt End ->> 1"
            : "eventmodeling tf 1 evt Start tf 2 cmd Middle ->> 1 tf 3 ui End ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int edge = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge
            && scene.Parts[part.From].Id == "1" && scene.Parts[part.To].Id == "3");
        Assert.True(edge >= 0);
        ScenePart relation = scene.Parts[edge];
        Assert.True(relation.Directed);
        Assert.Equal("->> 1", source[relation.SourceSpan!.Value.Start..relation.SourceSpan.Value.End]);
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        int middle = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Node && part.Id == "2");
        (Vector2 min, Vector2 max) = scene.PartBounds(middle);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        foreach (XElement line in root.Descendants(svg + "line")) {
            Vector2 start = new((float)line.Attribute("x1")!, (float)line.Attribute("y1")!);
            Vector2 end = new((float)line.Attribute("x2")!, (float)line.Attribute("y2")!);
            for (int sample = 1; sample < 100; sample++) {
                Vector2 point = start + ((end - start) * (sample / 100f));
                Assert.False(point.X > min.X + 1 && point.X < max.X - 1 && point.Y > min.Y + 1 && point.Y < max.Y - 1,
                    "A relation crosses the unrelated frame; the detour's exact coordinates are not prescribed.");
            }
        }
    }

    [Fact]
    public void CrossLaneRelation_UnobstructedUsesDirectRoute() {
        const string source = "eventmodeling tf 1 ui Start tf 2 evt End ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Single(root.Descendants(svg + "line"));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("1", scene.Parts[edge.From].Id);
        Assert.Equal("2", scene.Parts[edge.To].Id);
        Assert.Equal("->> 1", source[edge.SourceSpan!.Value.Start..edge.SourceSpan.Value.End]);
    }

    [Fact]
    public void CrossLaneRelation_LegacyRoutingStillAvoidsOtherBoxes() {
        const string source = "eventmodeling tf 1 ui Start tf 2 cmd Middle ->> 1 tf 3 evt End ->> 1";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        int edge = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Edge
            && scene.Parts[part.From].Id == "1" && scene.Parts[part.To].Id == "3");
        Assert.True(edge >= 0);
        // Mermaid 13's detour (D743): a column clear of Middle, with at most one jog, not a loop round the outside.
        Vector2[] route = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edge && area.Line).Points!;
        Assert.InRange(route.Length, 2, 4);
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "2"));
        for (int i = 1; i < route.Length; i++) {
            for (int sample = 0; sample <= 100; sample++) {
                var point = Vector2.Lerp(route[i - 1], route[i], sample / 100f);
                Assert.False(point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y);
            }
        }

        Assert.True(scene.PartBounds(edge).Max.X <= scene.PartBounds(scene.Parts[edge].To).Max.X);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("'arc'", true)]
    [InlineData("'gap'", false)]
    public void LineHops_DrawsCrossingRelations(string style, bool arc) {
        const string model = "eventmodeling tf 1 ui Start tf 2 cmd Two ->> 1 tf 3 evt Three ->> 1 " +
            "tf 4 ui Four ->> 2 tf 5 cmd Five ->> 1 ->> 3";
        XElement baseline = Svg(model);
        XElement configured = Svg($"%%{{init: {{'lineHops': {style}}}}}%%\n" + model);
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.Empty(baseline.Descendants(svg + "path"));
        Assert.Equal(arc, configured.Descendants(svg + "path").Any());
        Assert.True(configured.Descendants(svg + "line").Count() > baseline.Descendants(svg + "line").Count());

        static XElement Svg(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        }
    }

    /// <summary>With a curve set the straight runs of a relation hop over the ones they cross, as many as without a curve (Mermaid 13).</summary>
    [Theory]
    [InlineData("linear", true)]
    [InlineData("rounded", true)]
    [InlineData("rounded", false)]
    public void LineHops_AreDrawnOnCurvedRelations(string curve, bool arc) {
        const string Model = "eventmodeling\ntf 01 ui Start\ntf 02 cmd Place ->> 01\ntf 03 evt Placed ->> 02\ntf 04 rmo Orders ->> 03\ntf 05 ui Review ->> 04\ntf 06 cmd Cancel ->> 01";
        int plain = Lines("'curve': '" + curve + "'"), hopping = Lines("'curve': '" + curve + "', 'lineHops': '" + (arc ? "arc" : "gap") + "'");
        Assert.Equal(plain + 2, hopping);

        static int Lines(string config) {
            return Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {" + config + "}}%%\n" + Model, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })) is var scene
            ? XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Count(static element => element.Name.LocalName == "line") : 0;
        }
    }

    /// <summary>Relations that leave one side of a box leave from points of their own, in the order of their targets (Mermaid 13's D743).</summary>
    [Fact]
    public void Relations_LeaveOneSideFromTheirOwnPoints() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "eventmodeling\ntf 01 ui Start\ntf 02 cmd Place ->> 01\ntf 03 evt Placed ->> 02\ntf 04 rmo Orders ->> 03\ntf 05 ui Review ->> 04\ntf 06 cmd Cancel ->> 01",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        (float X1, float Y1, float X2, float Y2)[] lines = [.. Relations(scene)];
        float bottom = lines.Min(static line => line.Y1);
        float[] starts = [.. lines.Where(line => line.Y1 == bottom).Select(static line => line.X1).Order()];
        // Mermaid 13 has them at 316.67 and 327.78, a third of a third of the box's 100 apart.
        Assert.Equal(2, starts.Length);
        Assert.Equal(100f / 9, starts[1] - starts[0], 0.01f);
    }

    /// <summary>A self loop moves to the left corner where a relation down would cross it on the right (Mermaid 13's #1457).</summary>
    [Fact]
    public void SelfLoop_MovesAwayFromARelationThatWouldCrossIt() {
        // The legs stand 50 and 70 px along the box of 80, then 30 and 10.
        Assert.Equal(40, Leg("tf 02 cmd B") - Leg("tf 02 cmd " + new string('W', 30) + " ->> 01"), 0.01f);

        static float Leg(string next) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
                "eventmodeling\ntf 01 ui A ->> 01\n" + next, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            return Relations(scene).First(static line => line.Y1 == line.Y2).X1;
        }
    }

    private static IEnumerable<(float X1, float Y1, float X2, float Y2)> Relations(PixelScene scene) =>
        XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Where(static element => element.Name.LocalName == "line")
            .Select(static line => (Number(line, "x1"), Number(line, "y1"), Number(line, "x2"), Number(line, "y2")));

    private static float Number(XElement line, string name) => float.Parse(line.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void LineHops_HandlesUpstreamEventModelingCrossingFixture() {
        const string model = "eventmodeling\n"
            + "tf 01 ui Start\n"
            + "tf 02 cmd Place ->> 01\n"
            + "tf 03 evt Placed ->> 02\n"
            + "tf 04 rmo Orders ->> 03\n"
            + "tf 05 ui Review ->> 04\n"
            + "tf 06 cmd Cancel ->> 01";
        const string config = "---\nconfig:\n  lineHops: true\n---\n";
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(model, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        PixelScene enabled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(config + model, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement plainRoot = XDocument.Parse(FlatSvg.EncodeToString(baseline, new RasterOptions())).Root!;
        XElement enabledRoot = XDocument.Parse(FlatSvg.EncodeToString(enabled, new RasterOptions())).Root!;
        Assert.Empty(plainRoot.Descendants(svg + "path"));
        Assert.Single(enabledRoot.Descendants(svg + "path"));
        Assert.Equal(5, enabled.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Fact]
    public void LineHops_DirectiveOverridesFrontMatter() {
        const string frontMatter = "---\nconfig:\n  lineHops: true\n---\n";
        const string model = "eventmodeling tf 1 ui Start tf 2 cmd Two ->> 1 tf 3 evt Three ->> 1 tf 4 ui Four ->> 2 tf 5 cmd Five ->> 1 ->> 3";
        PixelScene enabled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(frontMatter + model, new PixelLayoutOptions { Theme = DiagramTheme.Terminal }));
        XElement enabledRoot = XDocument.Parse(FlatSvg.EncodeToString(enabled, new RasterOptions())).Root!;
        XNamespace svg = "http://www.w3.org/2000/svg";
        Assert.NotEmpty(enabledRoot.Descendants(svg + "path"));
        string source = frontMatter + "%%{init: {'lineHops': false}}%%\n" + model;
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Empty(root.Descendants(svg + "path"));
    }

    [Fact]
    public void EdgeLimit_CountsRepeatedSourceReferences() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("eventmodeling tf 1 ui Start tf 2 evt End ->> 1 ->> 1");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, MaxEdges = 1 }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.TooManyEdges);
    }
}
