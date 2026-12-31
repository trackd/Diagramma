using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

public sealed class TreeViewIconMappingTests {
    [Theory]
    [InlineData("index.js", ThemeReader.TreeViewIcon.Folder)]
    [InlineData("Index.js", ThemeReader.TreeViewIcon.None)]
    [InlineData("other.JS", ThemeReader.TreeViewIcon.None)]
    [InlineData("archive.tar.gz", ThemeReader.TreeViewIcon.File)]
    [InlineData(".js", ThemeReader.TreeViewIcon.Missing)]
    [InlineData("constructor", ThemeReader.TreeViewIcon.File)]
    [InlineData("note.txt", ThemeReader.TreeViewIcon.Folder)]
    [InlineData("note.TXT", ThemeReader.TreeViewIcon.Folder)]
    public void FilenameAndExtensionPrecedence_UsesExactNamesAndTheLastLowercaseExtension(string name, object expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treeView\":{\"filenameIcons\":{\"index.js\":\"folder\",\"constructor\":\"file\",\"note.txt\":\"\"},\"extensionIcons\":{\".js\":\"none\",\"js\":\"folder\",\"gz\":\"file\",\"txt\":\"folder\",\"TXT\":\"none\"}}}}%%\ntreeView-beta\nindex.js");
        ThemeReader.TreeViewIcon actual = TreeViewConfiguration.DetectTreeViewIcon(TreeViewConfiguration.TreeViewIconMappings(document), name, out SourceSpan span);
        Assert.Equal(expected, actual);
        if (actual != ThemeReader.TreeViewIcon.Missing)
            Assert.False(document.Text(span).IsEmpty);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MappedBuiltinsAndNone_ReachPixelsWhileExplicitIconsAndFoldersWin(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "treeView-beta\nindex.js\nother.js\nexplicit.js icon(file)\nhidden.js icon(none)\nfolder/";
        string configuration = "%%{init:{\"treeView\":{\"showIcons\":true,\"filenameIcons\":{\"index.js\":\"folder\",\"folder\":\"none\"},\"extensionIcons\":{\"js\":\"none\"}}}}%%\n";
        MermaidDocument document = context.ParseReused(configuration + body);
        PixelScene scene = Arrange(document, modern);
        // Root folder + mapped folder + explicit file + directory folder.
        Assert.Equal(4, Polygons(scene));
        Assert.Contains(scene.Parts, part => part.Text == "index.js");
        Assert.Contains(scene.Parts, part => part.Text == "other.js");
        Assert.Equal(6, scene.Parts.Count);
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.ParseReused(configuration.Replace("\"showIcons\":true", "\"showIcons\":false", StringComparison.Ordinal) + body);
        Assert.Equal(1, Polygons(Arrange(document, modern)));
    }

    [Fact]
    public void YamlAndDirectives_MergeDecodedKeysAndKeepTheWinningValueSpan() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  treeView:\n    filenameIcons:\n      'a:b.js': folder\n      'index.js': file\n    extensionIcons:\n      js: file\n---\n%%{init:{\"treeView\":{\"filenameIcons\":{\"index\\u002ejs\":\"none\"},\"extensionIcons\":null}}}%%\ntreeView-beta\nindex.js");
        ReadOnlySpan<ThemeReader.TreeViewIconMapping> mappings = TreeViewConfiguration.TreeViewIconMappings(document);
        Assert.Equal(ThemeReader.TreeViewIcon.Folder, TreeViewConfiguration.DetectTreeViewIcon(mappings, "a:b.js", out _));
        Assert.Equal(ThemeReader.TreeViewIcon.None, TreeViewConfiguration.DetectTreeViewIcon(mappings, "index.js", out SourceSpan span));
        Assert.Equal("\"none\"", document.Text(span).ToString());
        Assert.Equal(ThemeReader.TreeViewIcon.File, TreeViewConfiguration.DetectTreeViewIcon(mappings, "other.js", out _));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("{\"filenameIcons\":{\"index.js\":23}}", "23")]
    [InlineData("{\"filenameIcons\":false}", "false")]
    [InlineData("{\"filenameIcons\":[]}", "[")]
    public void InvalidMappings_WarnOnceAtTheirValueAndKeepTheAutomaticFile(string configuration, string expectedSpan) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treeView\":" + configuration[..^1] + ",\"showIcons\":true}}}%%\ntreeView-beta\nindex.js");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Equal(2, Polygons(Arrange(document, true)));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(expectedSpan, document.Text(warning.Span).ToString());
        }
    }

    [Fact]
    public void UnavailableMappedPack_RetainsTheLabelAndReportsTheMapValueOnce() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treeView\":{\"showIcons\":true,\"filenameIcons\":{\"index.js\":\"fa:code\"}}}}%%\ntreeView-beta\nindex.js\nother.js");
        for (int retry = 0; retry < 2; retry++) {
            PixelScene scene = Arrange(document, true);
            Assert.Equal(2, Polygons(scene));
            Assert.Contains(scene.Parts, part => part.Text == "index.js");
            Diagnostic info = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Info, info.Severity);
            Assert.Equal("\"fa:code\"", document.Text(info.Span).ToString());
        }
    }

    [Fact]
    public void WarmedMapLookup_DoesNotAllocateKeysOrLowercaseStringsAndResetsWithTheContext() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treeView\":{\"extensionIcons\":{\"js\":\"folder\"}}}}%%\ntreeView-beta\nindex.js");
        for (int i = 0; i < 100; i++)
            TreeViewConfiguration.DetectTreeViewIcon(TreeViewConfiguration.TreeViewIconMappings(document), "other.JS", out _);
        int folders = 0;
        long allocated = Allocations.Measure(() => {
            folders = 0;
            for (int i = 0; i < 1000; i++) {
                if (TreeViewConfiguration.DetectTreeViewIcon(TreeViewConfiguration.TreeViewIconMappings(document), "other.JS", out _) == ThemeReader.TreeViewIcon.Folder)
                    folders++;
            }
        });
        Assert.Equal(1000, folders);
        Assert.Equal(0, allocated);
        document = context.ParseReused("%%{init:{\"treeView\":{\"showIcons\":true}}}%%\ntreeView-beta\nindex.js");
        Assert.True(TreeViewConfiguration.TreeViewIconMappings(document).IsEmpty);
    }

    [Fact]
    public void ReplacingAMapWithAScalar_DropsItsOldEntriesAndLaterObjectsRecover() {
        using var context = new MermaidParserContext();
        const string prefix = "%%{init:{\"treeView\":{\"filenameIcons\":{\"index.js\":\"folder\"},\"extensionIcons\":{\"js\":\"file\"}}}}%%\n%%{init:{\"treeView\":{\"filenameIcons\":false}}}%%\n";
        MermaidDocument document = context.ParseReused(prefix + "treeView-beta\nindex.js");
        Assert.Equal(ThemeReader.TreeViewIcon.File, TreeViewConfiguration.DetectTreeViewIcon(TreeViewConfiguration.TreeViewIconMappings(document), "index.js", out _));
        Assert.Equal("false", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        document = context.ParseReused(prefix + "%%{init:{\"treeView\":{\"filenameIcons\":{\"index.js\":\"none\"}}}}%%\ntreeView-beta\nindex.js");
        Assert.Equal(ThemeReader.TreeViewIcon.None, TreeViewConfiguration.DetectTreeViewIcon(TreeViewConfiguration.TreeViewIconMappings(document), "index.js", out _));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OversizedMaps_AreBoundedAndReportTheFirstUnretainedValue() {
        using var context = new MermaidParserContext();
        string entries = string.Join(",", Enumerable.Range(0, 257).Select(index => "\"file" + index + ".js\":\"folder\""));
        MermaidDocument document = context.ParseReused("%%{init:{\"treeView\":{\"filenameIcons\":{" + entries + "}}}}%%\ntreeView-beta\nfile0.js");
        ReadOnlySpan<ThemeReader.TreeViewIconMapping> mappings = TreeViewConfiguration.TreeViewIconMappings(document);
        Assert.Equal(256, mappings.Length);
        Assert.Equal(ThemeReader.TreeViewIcon.Folder, TreeViewConfiguration.DetectTreeViewIcon(mappings, "file255.js", out _));
        Assert.Equal(ThemeReader.TreeViewIcon.Missing, TreeViewConfiguration.DetectTreeViewIcon(mappings, "file256.js", out _));
        Assert.Equal("\"folder\"", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static int Polygons(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants()
        .Count(element => element.Name.LocalName == "polygon");
}
