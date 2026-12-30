using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Diagramma.Markdig;

/// <summary>Writes the mermaid blocks of one <see cref="HtmlRenderer"/>, which Markdig uses for one text after another, on one thread at a time.</summary>
internal sealed class DiagramBlockRenderer(DiagrammaMarkdownOptions options, string drawing) : HtmlObjectRenderer<FencedCodeBlock> {
    private const string Language = "mermaid";
    /// <summary>A larger buffer is not kept for the next text.</summary>
    private const int KeptBytes = 1 << 20;
    /// <summary>How many deadlines the diagrams of one text may take together, so that many slow ones do not add up.</summary>
    private const int DeadlinesPerText = 10;

    private readonly PixelLayoutOptions _layout = (options.Layout ?? new()) with { Security = options.Security, IncludeSource = false }; // a page gives away no comments
    private readonly ImageRenderer _encoder = new();
    private ArrayBufferWriter<byte> _svg = new();
    private bool _shrinks;

    // The text that is being written. Weak, for Markdig keeps its renderers.
    private readonly WeakReference<Block?> _text = new(null), _first = new(null);
    private string _prefix = "";
    private int _number;
    private TimeSpan _spent;

    protected override void Write(HtmlRenderer renderer, FencedCodeBlock block) {
        // Without HTML, as in Markdown.ToPlainText, a diagram is its text.
        if (!renderer.EnableHtmlForBlock || !IsDiagram(block)) {
            WriteAsBefore(renderer, block);
            return;
        }
        Follow(block);
        string id = string.Create(CultureInfo.InvariantCulture, $"{_prefix}-{++_number}");
        string source = block.Lines.ToString();
        _svg.ResetWrittenCount();
        int light = 0;
        string? mistake = Draw(source, options.Theme, id);
        if (mistake is null && options.DarkTheme is { } dark) {
            light = _svg.WrittenCount;
            mistake = Draw(source, dark, id + "-dark");
        }

        renderer.EnsureLine();
        if (mistake is not null)
            WriteMistake(renderer, block, mistake);
        else {
            WriteStart(renderer, block, "diagramma", options.CssClass);
            if (options.DarkTheme is null)
                WriteSvg(renderer, _svg.WrittenSpan, _shrinks);
            else {
                renderer.WriteLine("<div class=\"diagramma-light\">");
                WriteSvg(renderer, _svg.WrittenSpan[..light], _shrinks);
                renderer.WriteLine("</div>").WriteLine("<div class=\"diagramma-dark\" hidden>");
                WriteSvg(renderer, _svg.WrittenSpan[light..], _shrinks);
                renderer.WriteLine("</div>");
            }
            renderer.WriteLine("</div>");
        }
        if (_svg.Capacity > KeptBytes)
            _svg = new();
    }

    /// <summary>
    /// Whether the fence asks for a diagram: <c>mermaid</c>, or as Pandoc and others write it, <c>{.mermaid}</c> and <c>{mermaid}</c>, which Markdig's
    /// generic attributes have read already if they are on.
    /// </summary>
    private static bool IsDiagram(FencedCodeBlock block) {
        ReadOnlySpan<char> info = block.Info;
        if (info.IsEmpty) {
            return block.TryGetAttributes() is { } attributes
                && (attributes.Classes?.Contains(Language, StringComparer.OrdinalIgnoreCase) == true || attributes.Properties?.Exists(static property => property.Key == Language) == true);
        }
        if (info[0] == '{') {
            info = info[1..].TrimStart();
            // "{ .mermaid }" has a space, behind which Markdig finds the arguments.
            if (info.IsEmpty)
                info = block.Arguments.AsSpan().TrimStart();
            info = info.StartsWith('.') ? info[1..] : info;
        }
        return info.StartsWith(Language, StringComparison.OrdinalIgnoreCase) && (info.Length == Language.Length || !(char.IsLetterOrDigit(info[Language.Length]) || info[Language.Length] is '-' or '_'));
    }

    /// <summary>Hands the block to the renderer that comes after this one, whoever put it there.</summary>
    private void WriteAsBefore(HtmlRenderer renderer, FencedCodeBlock block) {
        Type type = block.GetType();
        for (int i = renderer.ObjectRenderers.IndexOf(this) + 1; i < renderer.ObjectRenderers.Count; i++) {
            if (renderer.ObjectRenderers[i].Accept(renderer, type)) {
                renderer.ObjectRenderers[i].Write(renderer, block);
                return;
            }
        }
        renderer.WriteLeafRawLines(block, true, true);
    }

    /// <summary>Starts the numbers and the time again when another text begins, or the same one once more.</summary>
    private void Follow(Block block) {
        Block text = block;
        while (text.Parent is { } parent)
            text = parent;
        if (_text.TryGetTarget(out Block? known) && known == text && !(_first.TryGetTarget(out Block? first) && first == block))
            return;
        _text.SetTarget(text);
        _first.SetTarget(block);
        _number = 0;
        _spent = default;
        _prefix = Prefix(text);
    }

    /// <summary>
    /// A name for the ids of this text's drawings. It comes from the diagrams and the options alone, so the same text always gives the same
    /// HTML, and two texts on one page have two.
    /// </summary>
    private string Prefix(Block text) {
        uint hash = 2166136261; // FNV-1a
        Add(drawing, ref hash);
        if (text is ContainerBlock container) {
            foreach (FencedCodeBlock block in container.Descendants<FencedCodeBlock>()) {
                if (IsDiagram(block))
                    AddLines(block, ref hash);
            }
        }
        else if (text is FencedCodeBlock block)
            AddLines(block, ref hash);
        return string.Create(CultureInfo.InvariantCulture, $"d{hash:x8}");

        static void AddLines(FencedCodeBlock block, ref uint hash) {
            for (int i = 0; i < block.Lines.Count; i++) {
                Add(block.Lines.Lines[i].Slice.AsSpan(), ref hash);
                Add("\n", ref hash);
            }
        }

        static void Add(ReadOnlySpan<char> text, ref uint hash) {
            foreach (char c in text)
                hash = (hash ^ c) * 16777619;
        }
    }

    /// <summary>Adds the SVG to the buffer, or says why there is none.</summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One diagram never costs the page: not by a mistake here, nor by one in a resolver of the host.")]
    private string? Draw(string source, DiagramTheme? theme, string id) {
        TimeSpan? limit = options.Security.Deadline * DeadlinesPerText;
        if (_spent > limit)
            return "The diagrams before this one took all the time that a text may take.";
        long start = Stopwatch.GetTimestamp();
        try {
            PixelScene scene = MermaidDiagram.Arrange(source, _layout with { IdPrefix = id, Theme = theme ?? _layout.Theme, UseSourceTheme = theme is null && _layout.UseSourceTheme });
            _encoder.WriteSvg(scene, _svg);
            // An SVG of its own has a fixed size unless the diagram says useMaxWidth. In a page it shrinks with its place, as Mermaid's does.
            _shrinks = scene.UseMaxWidth is null;
            return null;
        }
        catch (MermaidException mistake) {
            // The other codes are about the text as a whole, such as its length.
            return mistake.Code is "SYNTAX" or "SEMANTIC" ? string.Create(CultureInfo.InvariantCulture, $"Line {mistake.Line}: {mistake.ShortMessage}") : mistake.ShortMessage;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            // The message may be about the host, which is no reader's business.
            return $"This diagram can't be drawn ({exception.GetType().Name}).";
        }
        finally {
            _spent += Stopwatch.GetElapsedTime(start);
        }
    }

    /// <summary>The attributes that the text gives the block, <c>{#overview .wide}</c>, stand on the element that takes its place.</summary>
    private static void WriteStart(HtmlRenderer renderer, FencedCodeBlock block, string name, string? more) {
        renderer.Write("<div class=\"").Write(name);
        if (!string.IsNullOrWhiteSpace(more))
            renderer.Write(' ').WriteEscape(more);
        if (block.TryGetAttributes() is not { } attributes) {
            renderer.WriteLine("\">");
            return;
        }
        foreach (string own in attributes.Classes ?? []) {
            if (!own.Equals(Language, StringComparison.OrdinalIgnoreCase) && !own.StartsWith("language-", StringComparison.Ordinal))
                renderer.Write(' ').WriteEscape(own);
        }
        renderer.Write('"');
        if (attributes.Id is not null || attributes.Properties is { Count: > 0 }) {
            renderer.WriteAttributes(new HtmlAttributes {
                Id = attributes.Id,
                Properties = attributes.Properties?.FindAll(static property => property.Key != Language),
            });
        }
        renderer.WriteLine(">");
    }

    private static void WriteMistake(HtmlRenderer renderer, FencedCodeBlock block, string mistake) {
        WriteStart(renderer, block, "diagramma-error", null);
        renderer.Write("<p>").WriteEscape(mistake).WriteLine("</p>");
        renderer.Write("<pre><code class=\"language-mermaid\">");
        renderer.WriteLeafRawLines(block, true, true);
        renderer.WriteLine("</code></pre>").WriteLine("</div>");
    }

    private static void WriteSvg(HtmlRenderer renderer, ReadOnlySpan<byte> svg, bool shrinks) {
        if (shrinks) {
            renderer.Write("<svg style=\"max-width:100%;height:auto\"");
            svg = svg["<svg".Length..];
        }
        char[] chars = ArrayPool<char>.Shared.Rent(Encoding.UTF8.GetCharCount(svg));
        renderer.Write(chars.AsSpan(0, Encoding.UTF8.GetChars(svg, chars)));
        ArrayPool<char>.Shared.Return(chars);
        renderer.EnsureLine();
    }
}
