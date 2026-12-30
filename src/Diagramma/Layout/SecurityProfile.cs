using Diagramma.Imaging;
using Diagramma.Rendering;

namespace Diagramma.Layout;

/// <summary>Which links a drawing keeps (<see cref="SecurityProfile.Links"/>).</summary>
public enum LinkPolicy : byte {
    /// <summary>What Mermaid 13 allows: http, https, mailto and relative URLs.</summary>
    Default,
    /// <summary>Relative URLs only, as Mermaid 13's <c>stricter</c> (<see cref="SvgOptions.RelativeLinksOnly"/>).</summary>
    RelativeOnly,
    /// <summary>No link and no interaction (<see cref="SvgOptions.DisableInteractions"/>).</summary>
    None,
}

/// <summary>What labels do with bidirectional controls (<see cref="SecurityProfile.Bidi"/>).</summary>
public enum BidiPolicy : byte {
    /// <summary>
    /// Not set, which is what each output does without a profile. Text (<see cref="Mermaid.MermaidDiagram.ToText"/> and every other cell drawing)
    /// isolates as <see cref="Isolate"/> does, since a control in one label would reorder the rest of its row; that holds for a cell
    /// scene written as SVG too. The SVG of a pixel layout and the texts of its parts keep them as written, as <see cref="Keep"/> does,
    /// since each stands on its own there. PNG reorders nothing, whatever the policy.
    /// </summary>
    Default,
    /// <summary>Kept as written in every output, on purpose: in text, one label can then reorder what is beside it.</summary>
    Keep,
    /// <summary>
    /// A text that holds one is wrapped in FIRST STRONG ISOLATE … POP DIRECTIONAL ISOLATE, and a pop that would close more than
    /// it opened is dropped, so it cannot reorder what is written around it.
    /// </summary>
    Isolate,
    /// <summary>Dropped: the embeddings, overrides and isolates (U+202A-202E, U+2066-2069) and the marks LRM, RLM and ALM.</summary>
    Strip,
}

/// <summary>Which references reach the host's resolvers, and which label images an SVG names (<see cref="SecurityProfile.References"/>).</summary>
public enum ReferencePolicy : byte {
    /// <summary>Every reference, decoded and trimmed, as written.</summary>
    Any,
    /// <summary>
    /// Icons only as a name or <c>pack:name</c> of letters, digits, <c>_</c> and <c>-</c>; images only from a URL the image check
    /// keeps (http, https, relative or a <c>data:image</c> png, jpeg, gif or webp) with no <c>..</c> segment and no IP-literal host.
    /// </summary>
    Checked,
    /// <summary>
    /// No resolver is called: icons and images draw their fallback. A label image that names a URL is its alt text; a <c>data:image</c> stays.
    /// </summary>
    None,
}

/// <summary>
/// How much a host trusts diagram text, for <see cref="PixelLayoutOptions.Security"/> and <see cref="TextLayoutOptions.Security"/>
/// (what is read and laid out) and <see cref="ImageOptions.Security"/> (what is written). The levels follow Mermaid 13's <c>securityLevel</c> names;
/// <see cref="Standard"/>, the default, is the library's behaviour without a profile, output for output.
/// </summary>
/// <remarks>
/// A profile only narrows: its caps lower the library's own (<see cref="PixelScene.MaxRasterPixels"/>, the options' <c>Max*</c>
/// budgets) and never raise them, and <see cref="SvgOptions.RelativeLinksOnly"/> and <see cref="SvgOptions.DisableInteractions"/>
/// still apply on top of <see cref="Links"/>. A scene keeps the profile it was laid out under, and what writes it applies that
/// profile's output limits as well as its own, the stricter of each. Nothing in a source changes a profile. See docs/guide/limits-and-security.md.
/// <para>
/// To change a setting, write <c>SecurityProfile.Strict with { MaxSourceLength = 10_000 }</c>, or call <see cref="With"/> from a language
/// without <c>with</c>. Each read of <see cref="Standard"/>, <see cref="Strict"/> and <see cref="Stricter"/> gives an instance of its
/// own, equal to the others.
/// </para>
/// <para>
/// With or without a profile, a source that nests deeper than the calling thread's stack holds is refused with
/// <see cref="Mermaid.Syntax.DiagnosticCode.NestingTooDeep"/>. .NET keeps 128 KB in reserve for that, so a thread with a small stack, such as 256 KB,
/// refuses deep nesting sooner than the caps say; a larger stack avoids it.
/// </para>
/// </remarks>
/// <example><code>
/// string source = "flowchart LR\nA[Read me] --&gt; B";
/// var options = new PixelLayoutOptions { Theme = DiagramTheme.Default, Security = SecurityProfile.Strict };
///
/// var renderer = new ImageRenderer();
/// if (MermaidDiagram.TryArrange(source, out PixelScene? scene, options) &amp;&amp; renderer.TryRenderSvg(scene, out string? svg))
///     File.WriteAllText("diagram.svg", svg);
/// </code></example>
public sealed partial record SecurityProfile {
    // Each call makes a new one: PowerShell sets an init property of any object it holds, and one set on a shared instance would
    // change the profile of everything else in the process.

    /// <summary>
    /// The default: Mermaid 13's links, every reference, the source's configuration, no caps beyond the library's. A cell layout
    /// (<see cref="LayoutMode.Cells"/>) takes at most 13,000,000 steps to route its links.
    /// </summary>
    public static SecurityProfile Standard => new();

    /// <summary>
    /// Mermaid 13's <c>strict</c> with resource caps: unchecked links and callbacks are dropped from the scene, BiDi controls are
    /// isolated, sources over 50,000 characters (Mermaid's <c>maxTextSize</c>) and SVG over 10 MB are refused, references
    /// are checked, and a layout that takes over 2 s is stopped (<see cref="Deadline"/>). A cell layout takes at most 4,000,000 steps to route its links.
    /// </summary>
    public static SecurityProfile Strict => new() {
        KeepUncheckedLinks = false,
        KeepCallbacks = false,
        Bidi = BidiPolicy.Isolate,
        MaxSourceLength = 50_000,
        MaxOutputLength = 10_000_000,
        References = ReferencePolicy.Checked,
        Deadline = TimeSpan.FromSeconds(2),
    };

    /// <summary>
    /// Mermaid 13's <c>stricter</c> and more: relative links only, BiDi controls dropped, SVG over 2 MB and rasters over
    /// 4 megapixels refused, no resolver called, the source's configuration not read, and a drawing that took over 1 s refused.
    /// </summary>
    public static SecurityProfile Stricter => Strict with {
        Links = LinkPolicy.RelativeOnly,
        Bidi = BidiPolicy.Strip,
        MaxOutputLength = 2_000_000,
        MaxRasterPixels = 4_194_304,
        References = ReferencePolicy.None,
        UseSourceConfig = false,
        Deadline = TimeSpan.FromSeconds(1),
    };

    /// <summary>Output: the links SVG keeps. <see cref="SvgOptions.RelativeLinksOnly"/> and <see cref="SvgOptions.DisableInteractions"/> narrow it further.</summary>
    public LinkPolicy Links { get; init; }
    /// <summary>
    /// Input and output: the hosts that a link or an image may name, such as <c>contoso.com</c>, or <c>*.contoso.com</c> for its sub-domains
    /// without itself. Null, the default, allows every host. It allows nothing that <see cref="Links"/> or <see cref="References"/> forbids.
    /// </summary>
    /// <remarks>
    /// <para>A URL of another host is in no output and in no <see cref="ScenePart.Link"/>, whatever <see cref="KeepUncheckedLinks"/> says, and no
    /// image resolver gets it.</para>
    /// <para>Relative URLs, and pictures written into the diagram (<c>data:image</c>), name no host and stay. A <c>mailto</c> link stays only when the
    /// list has <c>mailto:</c>. Case, a port and one dot at the end do not matter.</para>
    /// <para>A URL that readers may take for another host is dropped whatever the list says: one with a user name, a backslash, an escape or a letter
    /// outside ASCII in the host, an IPv6 address, an empty host, or without the two slashes. Write a name with other letters in its
    /// <c>xn--</c> form, in the list and in the diagram.</para>
    /// <para>The list is copied. When a drawing has two profiles, a host must be allowed by both.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">An entry is no host, such as <c>http://contoso.com</c>, <c>contoso.com:80</c>, <c>*</c> or an empty text.</exception>
    public IReadOnlyList<string>? AllowedHosts {
        get => _hosts;
        init => _hosts = value is null ? null : HostList.Of(value);
    }
    private readonly HostList? _hosts;
    internal HostList? Hosts => _hosts;
    /// <summary>Input: whether <see cref="ScenePart.Link"/> keeps a URL that <see cref="SceneLink.TryGetSafeUrl"/> refuses under <see cref="Links"/>; false drops it.</summary>
    public bool KeepUncheckedLinks { get; init; } = true;
    /// <summary>Input: whether <see cref="ScenePart.Callbacks"/> keeps the <c>click … call</c> callbacks for the host to dispatch.</summary>
    public bool KeepCallbacks { get; init; } = true;
    /// <summary>Input: what labels, part texts and SVG text do with BiDi controls; <see cref="BidiPolicy.Default"/> says it per output.</summary>
    public BidiPolicy Bidi { get; init; }
    /// <summary>Input: the longest source arrange reads, in UTF-16 characters; a longer one is <see cref="Mermaid.Syntax.DiagnosticCode.SourceOverSecurityLimit"/>. 0 for no limit.</summary>
    public int MaxSourceLength { get; init; }
    /// <summary>
    /// Input: the types of diagram that are drawn; null, the default, for all, and an empty list for none. Another type is refused with
    /// <see cref="Mermaid.Syntax.DiagnosticCode.DiagramTypeNotAllowed"/>, also as a diagram embedded in another. A call that takes a source
    /// refuses it before its type's parser runs. A type counts under each name it has, such as <c>graph</c> and <c>flowchart</c>; a swimlane
    /// diagram is <see cref="DiagramType.Swimlane"/> and no flowchart. The list is copied.
    /// </summary>
    /// <exception cref="ArgumentException">An entry is no value of <see cref="DiagramType"/>.</exception>
    public IReadOnlyList<DiagramType>? AllowedTypes {
        get => _types;
        init => _types = value is null ? null : TypeList.Of(value);
    }
    private readonly TypeList? _types;
    internal TypeList? Types => _types;
    /// <summary>Output: the longest SVG written, in UTF-8 bytes. <see cref="ImageRenderer.TryRenderSvg"/> returns false for a longer one, and every other call throws. 0 for no limit.</summary>
    public long MaxOutputLength { get; init; }
    /// <summary>Output: the most pixels a raster may have; it lowers <see cref="PixelScene.MaxRasterPixels"/> and never raises it.</summary>
    public long MaxRasterPixels { get; init; } = PixelScene.MaxRasterPixels;
    /// <summary>
    /// Input and output: which icon and image references reach <see cref="PixelLayoutOptions.IconResolver"/> and
    /// <see cref="PixelLayoutOptions.ImageResolver"/>, and which images of labels (<see cref="PixelLayoutOptions.ImageLabels"/>) an SVG
    /// names, since a viewer fetches those.
    /// </summary>
    public ReferencePolicy References { get; init; }
    /// <summary>
    /// Input: whether the source's configuration (front matter <c>config</c> and <c>%%{init}%%</c>) is read: its theme, numbers,
    /// fonts and layout keys. False draws with the host's options alone.
    /// </summary>
    public bool UseSourceConfig { get; init; } = true;
    /// <summary>
    /// Input: how long the layout of a drawing may take. One that takes longer is stopped, for the largest diagrams about a tenth of a second late,
    /// and refused with <see cref="Mermaid.Syntax.DiagnosticCode.DeadlineExceeded"/>. Null for no deadline.
    /// </summary>
    /// <remarks>
    /// <para>It is no limit for reading the source before it or writing the drawing after it. A <see cref="CancellationToken"/> stops the writing too.</para>
    /// <para>With a deadline, the search for the paths of links also gets fewer steps. In text and in the cell grid (<see cref="LayoutMode.Cells"/>) it
    /// gets 4,000,000 and not 13,000,000; a drawing that needs more is refused with <see cref="Mermaid.Syntax.DiagnosticCode.DrawingTooLarge"/>. In a
    /// layout with lanes it gets at most 40,000,000 and not 130,000,000; the links that are left then get plain paths, with a
    /// <see cref="Mermaid.Syntax.DiagnosticCode.StraightRoutes"/> warning.</para>
    /// </remarks>
    public TimeSpan? Deadline { get; init; }

    internal void Validate() {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxSourceLength);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxOutputLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxRasterPixels, 1);
        if (Deadline is { } deadline)
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(deadline, TimeSpan.Zero);
    }

    /// <summary>Where a policy stands from loose to strict: one that is not set is stricter than one that keeps them on purpose.</summary>
    private static int Strictness(BidiPolicy policy) => policy switch { BidiPolicy.Keep => 0, BidiPolicy.Default => 1, BidiPolicy.Isolate => 2, _ => 3 };

    // A drawing can have two profiles: the one it was laid out under, which its scene keeps, and the one it is written under. The
    // stricter wins limit by limit, so each check asks both; no third profile is made.

    /// <summary>The most pixels a raster may have under a scene's profile and the writer's: the lowest of them and the library's.</summary>
    internal static long RasterCap(SecurityProfile? scene, SecurityProfile? output = null) =>
        Math.Min(PixelScene.MaxRasterPixels, Math.Min(scene?.MaxRasterPixels ?? long.MaxValue, output?.MaxRasterPixels ?? long.MaxValue));

    internal const string SvgTooLong = "The SVG is longer than the security profile allows.";

    /// <summary>The longest SVG under a scene's profile and the writer's, in UTF-8 bytes; <see cref="long.MaxValue"/> when neither limits it.</summary>
    internal static long OutputCap(SecurityProfile? scene, SecurityProfile? output) =>
        Math.Min(scene is { MaxOutputLength: > 0 } ? scene.MaxOutputLength : long.MaxValue, output is { MaxOutputLength: > 0 } ? output.MaxOutputLength : long.MaxValue);

    /// <summary>The SVG options under this profile's <see cref="Links"/>, <see cref="AllowedHosts"/>, <see cref="References"/> and <see cref="Bidi"/>, on top of what they say themselves.</summary>
    internal SvgOptions Apply(in SvgOptions svg) {
        bool relative = svg.RelativeLinksOnly || Links == LinkPolicy.RelativeOnly, none = svg.DisableInteractions || Links == LinkPolicy.None;
        BidiPolicy bidi = Strictness(Bidi) > Strictness(svg.Bidi) ? Bidi : svg.Bidi;
        HostList? hosts = HostList.Both(svg.Hosts, _hosts);
        ReferencePolicy references = References > svg.References ? References : svg.References;
        return relative == svg.RelativeLinksOnly && none == svg.DisableInteractions && bidi == svg.Bidi && ReferenceEquals(hosts, svg.Hosts) && references == svg.References ? svg
            : svg with { RelativeLinksOnly = relative, DisableInteractions = none, Bidi = bidi, Hosts = hosts, References = references };
    }
}
