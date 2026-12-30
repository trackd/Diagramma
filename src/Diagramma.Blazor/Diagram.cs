using System.Globalization;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Diagramma.Blazor;

/// <summary>Draws a Mermaid diagram as SVG in the page: <c>&lt;Diagram Source="@text" /&gt;</c>. It needs no JavaScript.</summary>
/// <remarks>
/// The SVG stands in a <c>&lt;div&gt;</c>, which has the attributes that are no parameter here. It shrinks when that is narrower than the drawing, unless
/// the diagram sets <c>useMaxWidth</c> to <c>false</c>. It is drawn again only when something in it has changed.
/// </remarks>
/// <example><code>
/// @using Diagramma.Blazor
///
/// &lt;Diagram Source="@text" /&gt;
///
/// @code {
///     private string text = """
///         flowchart LR
///         Cart --&gt; Order --&gt; Invoice
///         """;
/// }
/// </code></example>
public sealed class Diagram : ComponentBase {
    // A page can have components of the server and of WebAssembly, and each counts from 1.
    private static readonly uint s_process = (uint)Random.Shared.NextInt64(uint.MaxValue);

    private static int s_count;

    private readonly string _id = string.Create(CultureInfo.InvariantCulture, $"d{s_process:x}-{Interlocked.Increment(ref s_count)}");

    private Drawn? _drawn;

    private string? _svg;

    private MermaidException? _mistake;

    private IReadOnlyDictionary<string, object>? _attributes;

    private bool _hasChanged;

    /// <summary>The diagram as Mermaid text. Set this or <see cref="Builder"/>.</summary>
    [Parameter] public string? Source { get; set; }

    /// <summary>A diagram that your program built, in place of <see cref="Source"/>. It may change: each render of the parent looks at it again.</summary>
    [Parameter] public MermaidBuilder? Builder { get; set; }

    /// <summary>The theme, which wins over the one that the diagram names.</summary>
    [Parameter] public DiagramTheme? Theme { get; set; }

    /// <summary>The width in pixels, for the types of diagram that can fit one.</summary>
    [Parameter] public float? Width { get; set; }

    /// <summary>
    /// Every other setting: distances, fonts, and what finds icons and images. Without a <see cref="PixelLayoutOptions.Security"/> of its own the
    /// diagram is drawn under <see cref="SecurityProfile.Strict"/>, except that the text of a <see cref="Builder"/> may have any length.
    /// </summary>
    /// <remarks>
    /// <see cref="PixelLayoutOptions.IncludeSource"/> has no effect here: the SVG never holds the Mermaid text, which every visitor would load and
    /// whose comments they could read. For <see cref="PixelLayoutOptions.IdPrefix"/> there is <see cref="Id"/>.
    /// </remarks>
    [Parameter] public PixelLayoutOptions? Layout { get; set; }

    /// <summary>
    /// The id of the SVG, for a style sheet or a test that needs a fixed one: a letter or <c>_</c>, then letters, digits, <c>_</c> and <c>-</c>.
    /// Without it, each component has one of its own.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>What to show when the diagram has a mistake or is too large; the line and the message when null.</summary>
    [Parameter] public RenderFragment<MermaidException>? ErrorContent { get; set; }

    /// <summary>Attributes for the <c>&lt;div&gt;</c> around the SVG, such as <c>class</c>.</summary>
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>What the SVG was drawn from.</summary>
    private sealed record Drawn(string Text, bool IsBuilt, DiagramTheme? Theme, float? Width, PixelLayoutOptions? Layout, string? Id);

    /// <inheritdoc/>
    protected override void OnParametersSet() {
        if (Source is not null && Builder is not null)
            throw new InvalidOperationException("A Diagram takes a Source or a Builder, not both.");
        // The content of the parent may show anything of the parent, so only the parent knows whether it is the same.
        _hasChanged = _mistake is not null && ErrorContent is not null || !IsSame(_attributes, AdditionalAttributes);
        _attributes = AdditionalAttributes;
        // A builder is compared by its text, for it can have more in it than last time.
        Drawn? drawn = (Source ?? Builder?.ToMermaid()) is { } text ? new(text, Builder is not null, Theme, Width, Layout, Id) : null;
        if (drawn == _drawn)
            return;
        _hasChanged = true;
        _drawn = null;
        _svg = null;
        _mistake = null;
        if (drawn is null)
            return;
        try {
            PixelLayoutOptions layout = (Layout ?? new()) with { IdPrefix = Id ?? _id, IncludeSource = false, Security = Security() };
            layout = layout with { Theme = Theme ?? layout.Theme, Width = Width ?? layout.Width };
            PixelScene scene = MermaidDiagram.Arrange(drawn.Text, layout);
            string svg = new ImageRenderer().RenderSvg(scene);
            // An SVG of its own has a fixed size unless the diagram says useMaxWidth. In a page it shrinks with its place, as Mermaid's does.
            _svg = scene.UseMaxWidth is null ? string.Concat("<svg style=\"max-width:100%;height:auto\"", svg.AsSpan("<svg".Length)) : svg;
        }
        catch (MermaidException mistake) {
            _mistake = mistake;
        }
        _drawn = drawn;
    }

    private SecurityProfile Security() => Layout?.Security ?? (Builder is null ? SecurityProfile.Strict : SecurityProfile.Strict with { MaxSourceLength = 0 });

    /// <inheritdoc/>
    protected override bool ShouldRender() => _hasChanged;

    /// <inheritdoc/>
    protected override void BuildRenderTree(RenderTreeBuilder builder) {
        ArgumentNullException.ThrowIfNull(builder);
        if (_drawn is null)
            return;
        builder.OpenElement(0, "div");
        builder.AddMultipleAttributes(1, AdditionalAttributes);
        if (_mistake is null)
            builder.AddMarkupContent(2, _svg);
        else if (ErrorContent is not null)
            builder.AddContent(3, ErrorContent, _mistake);
        else {
            builder.OpenElement(4, "pre");
            builder.AddAttribute(5, "class", "diagramma-error");
            builder.AddAttribute(6, "role", "alert");
            // The other codes are about the text as a whole, such as its length.
            builder.AddContent(7, _mistake.Code is "SYNTAX" or "SEMANTIC" ? string.Create(CultureInfo.InvariantCulture, $"Line {_mistake.Line}: {_mistake.ShortMessage}") : _mistake.ShortMessage);
            builder.CloseElement();
        }
        builder.CloseElement();
    }

    private static bool IsSame(IReadOnlyDictionary<string, object>? before, IReadOnlyDictionary<string, object>? now) {
        if ((before?.Count ?? 0) != (now?.Count ?? 0))
            return false;
        if (before is not null && now is not null) {
            foreach ((string name, object value) in now) {
                if (!before.TryGetValue(name, out object? known) || !Equals(known, value))
                    return false;
            }
        }
        return true;
    }
}
