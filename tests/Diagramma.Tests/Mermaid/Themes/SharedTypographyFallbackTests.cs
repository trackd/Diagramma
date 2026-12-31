using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Themes;

[Collection(SerialAllocations.Name)]
public sealed class SharedTypographyFallbackTests {
    private sealed class HostFont : ILabelFontFace, ILabelFontResolver {
        internal int DefaultRequests;
        internal int SourceRequests;
        internal int RasterCalls;
        internal bool SourceAvailable;
        public string Family => "Host Fallback Sans";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            if (family == LabelFont.SansFamily) {
                DefaultRequests++;
                return this;
            }
            SourceRequests++;
            return SourceAvailable && family == "Source Face" ? this : null;
        }
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * 0.75f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            coverage.Fill(255);
        }
    }

    private static string Source(string body, string family, bool variable) =>
        "%%{init:{" + (variable ? "\"themeVariables\":{" : string.Empty) + "\"fontFamily\":\"" + family.Replace("'", "\\u0027", StringComparison.Ordinal) + "\"" + (variable ? "}" : string.Empty) + "}}%%\n" + body;

    [Theory]
    [InlineData("zenuml\nApi.read()")]
    [InlineData("classDiagram\nA --> B")]
    public void UnavailableSourceFamily_UsesTheHostFallback_AndWarnsOnlyOfAnUnreadableOne(string body) {
        foreach (bool variable in new[] { false, true }) {
            foreach (string family in new[] { "Source Face", "var(--missing)", "'Missing, monospace, Face'", "'monospace'" }) {
                foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                    string source = Source(body, family, variable);
                    using var parser = new MermaidParserContext();
                    MermaidDocument document = parser.ParseReused(source);
                    var face = new HostFont();
                    var options = new PixelLayoutOptions { DefaultTheme = theme, FontResolver = face, Width = 300 };
                    for (int retry = 0; retry < 2; retry++) {
                        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                        Assert.Contains(face.Family, SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
                        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
                        Assert.True(face.RasterCalls > 0);
                        Assert.Equal(retry + 1, face.DefaultRequests);
                        if (family != "var(--missing)") {
                            // Mermaid 13 writes any family list CSS reads, and measures one with no table by the default face.
                            Assert.Empty(document.Diagnostics.ToArray());
                            continue;
                        }
                        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
                        Assert.Equal(DiagnosticCode.ThemeVariableDropped, warning.Code);
                        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
                        Assert.Equal("\"" + family.Replace("'", "\\u0027", StringComparison.Ordinal) + "\"", document.Text(warning.Span).ToString());
                        Assert.True(document.SourceText.SequenceEqual(source));
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("monospace", false)]
    [InlineData("'Missing, Face', monospace", false)]
    [InlineData("Source Face", true)]
    public void SupportedSourceFamily_SuppressesTheHostFallback(string family, bool available) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("zenuml\nApi.read()", family, false));
        var face = new HostFont { SourceAvailable = available };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { FontResolver = face }));
        Assert.Equal(0, face.DefaultRequests);
        Assert.Equal(1, face.SourceRequests);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(available ? face.Family : "monospace", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeOptOut_RetainsTheHostDefaultAndSkipsSourceWarnings() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("zenuml\nApi.read()", "var(--missing)", true));
        var face = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { FontResolver = face, Theme = DiagramTheme.Default }));
        Assert.Contains(face.Family, SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.Equal(1, face.DefaultRequests);
        Assert.Equal(0, face.SourceRequests);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SourceAvailability_IsResolvedAgainForEachArrangement() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("zenuml\nApi.read()", "Source Face", false));
        var face = new HostFont();
        var options = new PixelLayoutOptions { FontResolver = face };
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Equal(1, face.SourceRequests);
        Assert.Equal(1, face.DefaultRequests);
        face.SourceAvailable = true;
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Equal(2, face.SourceRequests);
        Assert.Equal(1, face.DefaultRequests);
    }

    [Fact]
    public void SuppliedHostFace_IsRetainedWhenTheSourceFamilyIsUnavailable() {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(Source("zenuml\nApi.read()", "Source Face", false));
        var supplied = new HostFont();
        var resolver = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            Font = new LabelFont { Face = supplied },
            FontResolver = resolver,
        }));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(supplied.RasterCalls > 0);
        Assert.Equal(0, resolver.RasterCalls);
        Assert.Equal(0, resolver.DefaultRequests);
        Assert.Equal(1, resolver.SourceRequests);
    }

    [Theory]
    [InlineData("'Missing, monospace, Face'", false, LabelFontKind.Sans)]
    [InlineData("\"Missing, monospace, Face\"", false, LabelFontKind.Sans)]
    [InlineData("\"Missing, Arial, Face\", monospace", true, LabelFontKind.Monospace)]
    [InlineData("'Missing, Face', Arial", true, LabelFontKind.Sans)]
    [InlineData("'monospace'", false, LabelFontKind.Sans)]
    [InlineData("\"sans-serif\"", false, LabelFontKind.Sans)]
    [InlineData("'ui-monospace'", false, LabelFontKind.Sans)]
    [InlineData("'Arial'", true, LabelFontKind.Sans)]
    // The first family with a table wins, through Mermaid 13's aliases (core/src/text/table.ts).
    [InlineData("\"trebuchet ms\", verdana, arial, sans-serif", true, LabelFontKind.Trebuchet)]
    [InlineData("Missing, Verdana, Arial", true, LabelFontKind.Verdana)]
    [InlineData("Helvetica, Verdana", true, LabelFontKind.Sans)]
    [InlineData("Arimo", true, LabelFontKind.Sans)]
    [InlineData("\"Recursive Variable\", Recursive, Arimo", true, LabelFontKind.Recursive)]
    [InlineData("recursive", true, LabelFontKind.Recursive)]
    [InlineData("'Courier New', Verdana", true, LabelFontKind.Monospace)]
    [InlineData("Menlo", true, LabelFontKind.Monospace)]
    [InlineData("'Trebuchet MS, Verdana'", false, LabelFontKind.Sans)]
    public void BuiltinLookup_OnlySplitsCommasOutsideQuotedFamilyNames(string family, bool supported, LabelFontKind expected) {
        void Read() {
            if (ConfigurationFontFamily.TryBuiltin(family.AsSpan(), out LabelFontKind kind) != supported || kind != expected)
                throw new InvalidOperationException("Unexpected font family classification.");
        }
        Read();
        Assert.Equal(0, Allocations.Measure(Read, warmup: 256));
    }
}
