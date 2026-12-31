using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid.Comparison;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Mermaid;

public sealed partial class DiagramComparison {
    private bool? _showsRemovedParts;

    /// <summary>
    /// Whether the pictures and the text show all that was removed, or nothing was. When false, only <see cref="Changes"/> says what is gone: the newer
    /// diagram is drawn with the rest marked. So it is for the types where a removed part would change what the others say, as in a pie or a gantt chart, for
    /// those whose names are their texts, as in a git graph, and where the two versions do not go into one.
    /// </summary>
    public bool ShowsRemovedParts => _showsRemovedParts ??= !Changes.Any(static change => change.Kind == DiagramChangeKind.Removed)
        || (SourceOf(0, signLinks: false, out UnionSource.Written? union) is var source && union is { Complete: true } && IsValid(source));

    private bool IsValid(string source) {
        using ThreadParser parser = ThreadParser.Take();
        return !HasErrors(parser.Parse(source, _security));
    }

    /// <summary>
    /// Arranges the newer diagram with its changes marked, and with the removed parts still in it. What was added has a thick green line and a "+" before its text,
    /// what was removed a dashed red line and a "−", and what was changed or moved a dotted amber line, a "~" and the older text under the newer. The members of a class and the fields of an entity have these colours and say it behind them, as
    /// "(added)", "(removed)" and "(was: +int total)". Without
    /// <see cref="Changes"/> it is the newer diagram as it is. The picture never holds its source, whatever <see cref="PixelLayoutOptions.IncludeSource"/>
    /// says: it is neither of the two.
    /// </summary>
    /// <param name="theme">
    /// The colours and fonts. They win over a theme in the newer source; when null, that one is used, or else that of
    /// <paramref name="layout"/>, or else Mermaid's own look.
    /// </param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">
    /// Everything else about the layout; the defaults when null. Without a <see cref="PixelLayoutOptions.Security"/> of its own, the profile that the versions
    /// were compared with holds for the drawing too.
    /// </param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="MermaidException">The newer version cannot be drawn, or one of them breaks a limit of the profile.</exception>
    public PixelScene Arrange(DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) =>
        ArrangeWith(MermaidBuilder.Options(theme, width, layout), cancellationToken);

    /// <summary>Draws the changes as an SVG document, as <see cref="Arrange"/> arranges them.</summary>
    /// <inheritdoc cref="Arrange" path="/param"/>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    public string ToSvg(DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) =>
        new ImageRenderer().RenderSvg(Arrange(theme, width, layout, cancellationToken), new ImageOptions { Security = layout?.Security ?? _security }, cancellationToken);

    /// <summary>Draws the changes as a PNG image, as <see cref="Arrange"/> arranges them.</summary>
    /// <param name="theme">The colours and fonts, as for <see cref="Arrange"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="scale">How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. The limits on its size hold for the picture at this scale.</param>
    /// <param name="layout">Everything else about the layout, as for <see cref="Arrange"/>.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    /// <exception cref="ArgumentOutOfRangeException">The scale is out of its range.</exception>
    public byte[] ToPng(DiagramTheme? theme = null, float? width = null, float scale = 1, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        var options = new ImageOptions { Raster = RasterOptions.At(scale), Security = layout?.Security ?? _security };
        PixelScene scene = ArrangeWith(MermaidBuilder.Options(theme, width, layout) with { ForPicture = true }, cancellationToken);
        return new ImageRenderer().RenderPng(scene, options, cancellationToken);
    }

    /// <summary>Draws the changes as text that a terminal shows as an image, as <see cref="Arrange"/> arranges them.</summary>
    /// <param name="theme">The colours and fonts, as for <see cref="Arrange"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="protocol">What the terminal supports: sixel, kitty or iTerm2.</param>
    /// <param name="layout">Everything else about the layout, as for <see cref="Arrange"/>.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    public string ToTerminal(DiagramTheme? theme = null, float? width = null, ImageProtocol protocol = ImageProtocol.Sixel, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        PixelScene scene = ArrangeWith(MermaidBuilder.Options(theme, width, layout) with { ForPicture = true }, cancellationToken);
        return new ImageRenderer().RenderTerminal(scene, new ImageOptions { Protocol = protocol, Security = layout?.Security ?? _security }, cancellationToken);
    }

    /// <summary>Draws the changes as terminal text. The signs tell them apart there, so a link without a text gets one for its sign.</summary>
    /// <param name="width">The columns to fit into, at least 8; when null, those of <paramref name="layout"/>, 80 by default.</param>
    /// <param name="charset">
    /// The glyphs: Unicode box drawing or ASCII. When null, the newer source's own <c>ascii.charset</c> setting, or else Unicode.
    /// </param>
    /// <param name="layout">Everything else about the layout; the defaults when null. The profile is as for <see cref="Arrange"/>.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <exception cref="MermaidException">The newer version is over a limit, or Diagramma cannot draw it as cells.</exception>
    public string ToText(int? width = null, CellCharset? charset = null, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        layout ??= TextLayoutOptions.Default;
        int columns = width ?? layout.Width;
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 8, nameof(width));
        SecurityProfile? security = layout.Security ?? _security;
        foreach (string source in (ReadOnlySpan<string>)[_old.Source, _new.Source]) {
            if (SceneParser.Refused(source.Length, security) is { } limit)
                throw MermaidException.From(source, [SceneParser.Refusal(limit, source.Length, security)]);
        }
        TextScene? scene = null;
        for (int attempt = 0; attempt < 3; attempt++) {
            string source = SourceOf(attempt, signLinks: true, out UnionSource.Written? union);
            using ThreadParser parser = ThreadParser.Take();
            MermaidDocument document = parser.Parse(source, security);
            document.MemberNotes = union?.Notes;
            if ((attempt == 2 || !HasErrors(document)) && SceneParser.TryArrange(document, columns, layout.Culture, layout.Now, Unmeasured(security), out scene)) {
                scene!.Security = security;
                break;
            }
            if (attempt == 2)
                throw MermaidException.From(source, document.Diagnostics);
        }
        return charset is { } chosen ? scene!.ToText(chosen) : scene!.ToText();
    }

    private PixelScene ArrangeWith(LayoutSettings options, CancellationToken cancellationToken) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        SecurityProfile? security = options.Security ?? _security;
        foreach (string source in (ReadOnlySpan<string>)[_old.Source, _new.Source]) {
            if (SceneParser.RefusedForPixels(source.Length, security))
                throw MermaidException.From(source, [SceneParser.Refusal(DiagnosticCode.SourceOverSecurityLimit, source.Length, security)]);
        }
        options = options with { IncludeSource = false, Security = Unmeasured(security) };
        for (int attempt = 0; ; attempt++) {
            string source = SourceOf(attempt, signLinks: false, out UnionSource.Written? union);
            using ThreadParser parser = ThreadParser.Take();
            MermaidDocument document = parser.Parse(source, security);
            document.MemberNotes = union?.Notes;
            if (attempt < 2 && HasErrors(document))
                continue;
            // The layout can refuse what the parser took.
            if (attempt == 1 && ShowsRemovedParts)
                _showsRemovedParts = !Changes.Any(static change => change.Kind == DiagramChangeKind.Removed);
            if (SceneParser.Arrange(document, options) is { } scene) {
                scene.Security = security;
                if (Changes.Count > 0)
                    scene.MarkChanges(ChangesOf(scene, union), over: Type is DiagramType.Json or DiagramType.EventModeling);
                return scene;
            }
            if (attempt == 2)
                throw MermaidException.From(source, document.Diagnostics);
        }
    }

    /// <summary>What to draw: both versions in one, or if that cannot be drawn, the newer one with its signs, or at last as it is.</summary>
    internal string SourceOf(int attempt, bool signLinks, out UnionSource.Written? union) {
        union = Changes.Count == 0 || attempt == 2 || !UnionSource.CanSign(Type) ? null
            : UnionSource.Write(Type, _old, _new, _match, _members, signLinks, removed: attempt == 0 && UnionSource.CanPutBack(Type));
        return union?.Source ?? _new.Source;
    }

    // Both versions kept to the length; the two in one are longer.
    private static SecurityProfile? Unmeasured(SecurityProfile? security) => security is { MaxSourceLength: > 0 } ? security with { MaxSourceLength = 0 } : security;

    private static bool HasErrors(MermaidDocument document) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Severity == DiagnosticSeverity.Error && (int)diagnostic.Code < 300)
                return true;
        }
        return false;
    }

    /// <summary>What happened to each part of the drawing.</summary>
    private DiagramChangeKind?[] ChangesOf(PixelScene scene, UnionSource.Written? union) {
        var ids = new Dictionary<ulong, int>();
        // The first name of a relation can begin where the relation does.
        var places = new Dictionary<(int, bool), int>();
        Dictionary<(ulong, ulong), Queue<int>>? links = Type == DiagramType.UseCase ? [] : null;
        VersionPart[] parts = _new.Parts;
        for (int i = parts.Length - 1; i >= 0; i--) {
            if (parts[i].Kind != DiagramPartKind.Link && !parts[i].Id.IsEmpty)
                ids[parts[i].IdHash] = i;
            places[(parts[i].Statement.Start, parts[i].Kind == DiagramPartKind.Link)] = i;
        }
        for (int i = 0; links is not null && i < parts.Length; i++) {
            if (parts[i].Kind == DiagramPartKind.Link)
                (CollectionsMarshal.GetValueRefOrAddDefault(links, (parts[i].FromHash, parts[i].ToHash), out _) ??= new()).Enqueue(i);
        }
        IReadOnlyList<ScenePart> drawn = scene.Parts;
        var changes = new DiagramChangeKind?[drawn.Count];
        int note = 0;
        for (int i = 0; i < changes.Length; i++) {
            ScenePart part = drawn[i];
            if (part.Kind != ScenePartKind.Edge && part.Id.Length > 0 && ids.TryGetValue(TextHash.Of(part.Id), out int known))
                changes[i] = _kinds[known];
            else if (part.Kind == ScenePartKind.Edge && links is not null) {
                // These say what they join, not where they are written.
                if (part.From >= 0 && part.To >= 0)
                    changes[i] = links.TryGetValue((TextHash.Of(drawn[part.From].Id), TextHash.Of(drawn[part.To].Id)), out Queue<int>? same) && same.TryDequeue(out known) ? _kinds[known] : DiagramChangeKind.Removed;
            }
            else if (part.Kind == ScenePartKind.Note && links is not null) {
                // Nor do the notes, but they are in the order of the source, with the removed ones at its end.
                while (note < parts.Length && parts[note].Syntax != SyntaxKind.UsecaseNote)
                    note++;
                changes[i] = note < parts.Length ? _kinds[note++] : DiagramChangeKind.Removed;
            }
            else if (part.SourceSpan is { } span) {
                int place = span.Start;
                if (union is not null && union.IsRemoved(span.Start, out place))
                    changes[i] = DiagramChangeKind.Removed;
                else if (places.TryGetValue((place, part.Kind == ScenePartKind.Edge), out known))
                    changes[i] = _kinds[part.Kind == ScenePartKind.Edge ? Joined(known, part) : known];
            }
        }
        // The line to a branch of a tree is not a part of either version: it came and went with the branch.
        for (int i = 0; i < changes.Length; i++) {
            if (drawn[i] is { Kind: ScenePartKind.Edge, SourceSpan: null, To: >= 0 and var to } && changes[to] is DiagramChangeKind.Added or DiagramChangeKind.Removed)
                changes[i] = changes[to];
        }
        // The bars of a series are drawn, and not the series.
        if (Type == DiagramType.XyChart) {
            var seen = new bool[changes.Length];
            foreach (ref readonly SceneArea area in scene.PartAreas)
                seen[area.Part] = true;
            for (int i = 0; i < changes.Length; i++) {
                if (drawn[i].From is >= 0 and var series && !seen[series])
                    changes[i] ??= changes[series];
            }
        }
        return changes;

        // Links written as one, such as A & B --> C, begin at one place.
        int Joined(int first, ScenePart edge) {
            for (int i = first; i < parts.Length && parts[i].Statement.Start == parts[first].Statement.Start; i++) {
                if (edge.From >= 0 && edge.To >= 0 && parts[i].FromHash == TextHash.Of(drawn[edge.From].Id) && parts[i].ToHash == TextHash.Of(drawn[edge.To].Id))
                    return i;
            }
            return first;
        }
    }
}
