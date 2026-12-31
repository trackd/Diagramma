using System.Numerics;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

[Collection(SerialImaging.Name)]
public sealed class KanbanTicketLinkTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static string Source(string url, string metadata = "ticket: 'APP-42'", string title = "Fix rendering") =>
        "%%{init: {\"kanban\": {\"ticketBaseUrl\":" + JsonSerializer.Serialize(url) + "}}}%%\nkanban\n  todo[Todo]\n    task[" + title + "]@{ " + metadata + " }";
    private static PixelScene Render(string source, bool modern) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XElement Xml(PixelScene scene, SvgOptions options = default) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions(), options)).Root!;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TicketLink_HitRegionBelongsToTheTicketFieldAndRetainsItsSource(bool modern) {
        string source = Source("https://example.test/issues/#TICKET#", "assigned: 'Ada', ticket: 'APP-42', priority: 'High'");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        int card = scene.Parts.ToList().FindIndex(part => part.Id == "task");
        (ScenePart Part, int Index) ticket = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Link is not null);
        Assert.Equal(card, ticket.Part.From);
        Assert.Equal("APP-42", ticket.Part.Text);
        Assert.Equal("https://example.test/issues/APP-42", ticket.Part.Link!.Url);
        Assert.Equal("_blank", ticket.Part.Link.Target);
        Assert.Equal("APP-42", source[ticket.Part.Link.SourceSpan!.Value.Start..ticket.Part.Link.SourceSpan.Value.End]);
        (Vector2 Min, Vector2 Max) field = scene.PartBounds(ticket.Index);
        (Vector2 Min, Vector2 Max) body = scene.PartBounds(card);
        Assert.True(field.Min.X >= body.Min.X && field.Max.X <= body.Max.X && field.Min.Y > body.Min.Y && field.Max.Y <= body.Max.Y);
        Assert.Equal(ticket.Index, scene.HitTest((field.Min + field.Max) / 2));
        Assert.Null(scene.Parts[card].Link);
        Assert.Equal(card, scene.HitTest(new(body.Min.X + 2, body.Min.Y + 2)));
        XElement anchor = Assert.Single(Xml(scene).Descendants(Svg + "a"));
        Assert.Equal("https://example.test/issues/APP-42", anchor.Attributes().Single(attribute => attribute.Name.LocalName == "href").Value);
        context.ParseReused("kanban\n  other[Other]");
        Assert.Equal("https://example.test/issues/APP-42", ticket.Part.Link.Url);
    }

    [Theory]
    [InlineData("https://example.test/#TICKET#/#TICKET#", "https://example.test/APP-42/#TICKET#")]
    [InlineData("/issues/#TICKET#", "/issues/APP-42")]
    [InlineData("https://example.test/issues", "https://example.test/issues")]
    public void TicketTemplate_ReplacesOnlyTheFirstPlaceholder(string template, string expected) {
        PixelScene scene = Render(Source(template), true);
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Link is not null).Link!.Url);
    }

    [Fact]
    public void MissingTemplateOrTicket_DoesNotCreateAnInteraction() {
        foreach (string source in new[] { Source(""), Source("/issues/#TICKET#", "assigned: 'Ada'"), "kanban\n  todo[Todo]\n    task[Fix]@{ ticket: 42 }" })
            Assert.DoesNotContain(Render(source, true).Parts, part => part.Link is not null);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,test")]
    public void UnsafeTicketUrls_RemainInertMetadataAndAreOmittedFromSvg(string template) {
        PixelScene scene = Render(Source(template), true);
        Assert.Equal(template, Assert.Single(scene.Parts, part => part.Link is not null).Link!.Url);
        Assert.Empty(Xml(scene).Descendants(Svg + "a"));
    }

    [Fact]
    public void TicketLinks_RespectSvgExportOptOutAndRelativeOnlyPolicy() {
        PixelScene absolute = Render(Source("https://example.test/#TICKET#"), true);
        Assert.Empty(Xml(absolute, new SvgOptions { Links = LinkPolicy.None }).Descendants(Svg + "a"));
        Assert.Empty(Xml(absolute, new SvgOptions { Links = LinkPolicy.RelativeOnly }).Descendants(Svg + "a"));
        PixelScene relative = Render(Source("/issues/#TICKET#"), true);
        Assert.Single(Xml(relative, new SvgOptions { Links = LinkPolicy.RelativeOnly }).Descendants(Svg + "a"));
    }

    [Fact]
    public void DirectiveTemplate_OverridesFrontMatterAndTicketSurvivesLabelReplacement() {
        string source = "---\nconfig:\n  kanban:\n    ticketBaseUrl: '/old/#TICKET#'\n---\n" + Source("/new/#TICKET#", "ticket: 42, label: 'Replacement'");
        PixelScene scene = Render(source, true);
        ScenePart ticket = Assert.Single(scene.Parts, part => part.Link is not null);
        Assert.Equal("/new/42", ticket.Link!.Url);
        Assert.Equal("42", ticket.Text);
        Assert.Contains("Replacement", scene.Parts[ticket.From].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void NonStringTemplates_ReportUnsupportedConfigurationWithoutInventingLinks(string value) {
        string source = "%%{init: {\"kanban\": {\"ticketBaseUrl\":" + value + "}}}%%\nkanban\n  todo[Todo]\n    task[Fix]@{ ticket: 42 }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.DoesNotContain(scene.Parts, part => part.Link is not null);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedTicketField_RemainsInsideItsCardAndDoesNotMakeTheTitleClickable(bool modern) {
        string source = Source("/issues/#TICKET#", "ticket: 'A long ticket title containing spaces', assigned: 'Ada'")
            .Replace("\"ticketBaseUrl\":", "\"sectionWidth\":100,\"ticketBaseUrl\":", StringComparison.Ordinal);
        PixelScene scene = Render(source, modern);
        int index = scene.Parts.ToList().FindIndex(part => part.Link is not null);
        (Vector2 Min, Vector2 Max) ticket = scene.PartBounds(index);
        (Vector2 Min, Vector2 Max) card = scene.PartBounds(scene.Parts[index].From);
        Assert.True(ticket.Max.X <= card.Max.X && ticket.Max.Y <= card.Max.Y);
        Assert.Equal(index, scene.HitTest((ticket.Min + ticket.Max) / 2));
        Assert.Null(scene.Parts[scene.Parts[index].From].Link);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TicketInteractions_PreserveCpuRenderedCardAndMetadataPixels(bool modern) {
        PixelScene plain = Render(Source(""), modern);
        PixelScene linked = Render(Source("/issues/#TICKET#"), modern);
        var before = new RgbaRaster();
        var after = new RgbaRaster();
        plain.Rasterize(before, new RasterOptions { Labels = RasterLabels.Bake });
        linked.Rasterize(after, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(before.Width, after.Width);
        Assert.Equal(before.Height, after.Height);
        // A linked ticket is underlined, as in 13.0.0 (diagram-kanban render/render.ts); nothing else changes.
        (Vector2 Min, Vector2 Max) ticket = linked.PartBounds(linked.Parts.ToList().FindIndex(part => part.Link is not null));
        float scale = new RasterOptions().Scale;
        for (int at = 0; at < before.Pixels.Length; at += 4) {
            if (before.Pixels.Span.Slice(at, 4).SequenceEqual(after.Pixels.Span.Slice(at, 4)))
                continue;
            float x = at / 4 % after.Width / scale, y = at / 4 / after.Width / scale;
            Assert.InRange(x, ticket.Min.X - 1, ticket.Max.X + 1);
            Assert.InRange(y, ticket.Min.Y, ticket.Max.Y + 1);
        }
    }
}
