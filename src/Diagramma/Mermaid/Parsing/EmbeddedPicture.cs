using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Parsing;

/// <summary>What the diagrams embedded in a document need of the options the outermost one was arranged with.</summary>
internal sealed class EmbeddingContext(LayoutSettings original) {
    /// <summary>The options before the outermost diagram's configuration was applied: each embedded diagram applies its own to them.</summary>
    internal LayoutSettings Original { get; } = original;
}

/// <summary>What a host's graph layout needs to draw an embedded diagram in one of its nodes.</summary>
/// <param name="Host">The document the block is in.</param>
/// <param name="Block">The block.</param>
/// <param name="FillsFrame">Whether the frame takes the theme's background, as Mermaid 13's indigo themes fill it.</param>
internal readonly record struct EmbeddedSource(MermaidDocument Host, EmbeddedDiagramData Block, bool FillsFrame);

/// <summary>
/// An embedded diagram in its host's pixel drawing (Mermaid 13's <c>svg/framed.ts</c> and <c>svg/folded.ts</c>): the inner diagram
/// arranged by its own type's layout at its natural size, in a frame that is its host's node, under its title; or, folded, a box
/// with its title and its type.
/// </summary>
internal sealed class EmbeddedPicture {
    /// <summary>Between the frame and the panel the diagram is on: left, right, bottom, and the top of an untitled one.</summary>
    private const float Inset = 8, TitlePad = 6;
    /// <summary>The size of a block whose type has no pixel drawing.</summary>
    private static readonly Vector2 s_standIn = new(120, 60);
    private const float FoldedPad = 16, RowPad = 8, IconScale = 0.8f, IconWidth = 18 * IconScale, IconHeight = 16 * IconScale, IconGap = 6,
        CornerInset = 4, Arm = 9, TypeSize = 10, TypeSpacing = 0.65f;

    private PixelSceneBuilder? _scene;
    private Vector2 _inner;
    private PixelText? _title;
    private PixelText? _type;
    private int _typeLength;
    private MermaidDocument? _document;

    /// <summary>The size of the host's node.</summary>
    internal Vector2 Size { get; private set; }
    internal bool IsFolded { get; private set; }
    /// <summary>The title, or for a folded block its id when it has none; null for an untitled open one.</summary>
    internal PixelText? Title => _title;
    private float Strip => _title is null ? 0 : _title.Size.Y + (2 * TitlePad);

    /// <summary>
    /// The picture of <paramref name="host"/>'s block <paramref name="data"/>: the inner diagram arranged, or for a folded one its type
    /// read. False when the inner diagram could not be arranged; its diagnostics are then in the host.
    /// </summary>
    /// <param name="host">The document the block is in.</param>
    /// <param name="data">The block.</param>
    /// <param name="options">The host's options.</param>
    /// <param name="title">The title as the host draws its labels; null when it has none.</param>
    /// <param name="picture">The picture.</param>
    internal static bool TryCreate(MermaidDocument host, in EmbeddedDiagramData data, in LayoutSettings options, PixelText? title, out EmbeddedPicture picture) {
        picture = new EmbeddedPicture { _title = title, IsFolded = data.Folded };
        if (data.Folded) {
            string type = EmbeddedBlocks.FoldedType(host, data).ToUpperInvariant();
            picture._title ??= new PixelText(host.Text(data.Id).ToString().AsMemory(), options.Font, float.PositiveInfinity, false);
            picture._type = new PixelText(type.AsMemory(), options.Font with { Size = TypeSize }, float.PositiveInfinity, false);
            picture._typeLength = type.Length;
            Vector2 text = picture._title.Size;
            picture.Size = new(MathF.Max(text.X, picture.RowWidth) + (2 * FoldedPad),
                text.Y + (2 * TitlePad) + (2 * RowPad) + MathF.Max(IconHeight, picture._type.Size.Y));
            return true;
        }
        MermaidDocument? inner = host.Embedded(data.Inner);
        if (inner is null)
            return false;
        picture._document = inner;
        if (inner.Parser is IPixelLayout layout) {
            LayoutSettings original = options.Embedding?.Original ?? options;
            MermaidLabelText caption = SceneParser.Caption(inner);
            LayoutSettings own = ThemeReader.Apply(inner, original with { Width = null, Embedding = options.Embedding }) with { Caption = caption, DrawnOnce = false };
            PixelSceneBuilder scene = null!;
            Vector2 size = default;
            bool arranged = false;
            try {
                arranged = !inner.Unread && layout.Arrange(inner, own, caption.Text, out scene, out size);
            }
            catch (InsufficientExecutionStackException) {
                inner.NestsTooDeeply();
            }
            host.Adopt(inner);
            if (!arranged)
                return false;
            (picture._scene, picture._inner) = (scene, size);
        }
        else {
            host.Report(DiagnosticSeverity.Warning, data.Opener, DiagnosticCode.NotRendered, "This diagram type has no pixel drawing; its block is drawn empty.", default);
            picture._inner = s_standIn;
        }
        float strip = picture.Strip;
        picture.Size = new(MathF.Max(picture._inner.X, title?.Size.X ?? 0) + (2 * Inset), strip > 0 ? strip + picture._inner.Y + Inset : picture._inner.Y + (2 * Inset));
        return true;
    }

    /// <summary>
    /// The text form of a block in <paramref name="node"/>: its title over the inner diagram's own text drawing; folded, its title
    /// and type. A type without a text drawing is named instead, with a warning. False when the inner diagram could not be drawn.
    /// </summary>
    /// <param name="document">The host.</param>
    /// <param name="node">The node that is the block.</param>
    /// <param name="block">The block.</param>
    /// <param name="title">Its title as the host writes labels; empty when it has none.</param>
    /// <param name="width">The host's width in cells.</param>
    /// <param name="culture">The culture the host's cells write dates and numbers in.</param>
    /// <param name="now">The time the host's cells read as now; null reads the local clock.</param>
    internal static bool Cells(MermaidDocument document, Layout.Cells.GraphLayout.Node node, in EmbeddedDiagramData block, string title, int width, CultureInfo? culture, DateTime? now) {
        if (block.Title.IsEmpty)
            title = string.Empty;
        if (block.Folded) {
            node.Label = (title.Length > 0 ? title : document.Text(block.Id).ToString()) + "\n" + EmbeddedBlocks.FoldedType(document, block);
            return true;
        }
        node.Label = title;
        if (document.Embedded(block.Inner) is not { } inner)
            return false;
        if (inner.Parser is not ITextLayout) {
            document.Report(DiagnosticSeverity.Warning, block.Opener, DiagnosticCode.NotRendered, "This diagram type has no text drawing; its block shows its type.", default);
            node.Label = (title.Length > 0 ? title + "\n" : string.Empty) + "[" + EmbeddedBlocks.FoldedType(document, block) + "]";
            return true;
        }
        bool arranged = SceneParser.TryArrange(inner, Diagrams.MermaidLimits.TextColumns(width), culture, now, out TextScene? content);
        document.Adopt(inner);
        if (!arranged)
            return false;
        node.Content = Rendering.Cells.CellCanvas.Cropped(content!);
        return true;
    }

    private float RowWidth => IconWidth + IconGap + _type!.Size.X + (_typeLength * TypeSpacing);

    /// <summary>Where the title's middle is, for a box centred on <paramref name="center"/>.</summary>
    internal Vector2 TitleCenter(Vector2 center) => IsFolded
        ? new(center.X, center.Y - (Size.Y / 2) + TitlePad + (_title!.Size.Y / 2))
        : new(center.X, center.Y - (Size.Y / 2) + (Strip / 2));

    /// <summary>Where the inner diagram's origin is, for a box centred on <paramref name="center"/>.</summary>
    private Vector2 Origin(Vector2 center) => new(center.X - (_inner.X / 2), center.Y - (Size.Y / 2) + (Strip > 0 ? Strip : Inset));

    /// <summary>
    /// The panel and the inner diagram, over the frame the host drew for a box centred on <paramref name="center"/>. The panel is
    /// left out when <paramref name="panel"/> is null, as when no theme gives the colors.
    /// </summary>
    internal void Draw(PixelSceneBuilder scene, Vector2 center, float radius, int? panel) {
        Vector2 origin = Origin(center);
        Vector2 min = new(center.X - (Size.X / 2) + Inset, origin.Y), max = center + (Size / 2) - new Vector2(Inset);
        if (panel is { } fill && max.X > min.X && max.Y > min.Y)
            scene.FillRectangle(min, max, MathF.Max(0, radius - Inset), fill);
        if (_scene is not null)
            scene.Include(_scene, origin);
    }

    /// <summary>The parts of the inner diagram, after the host's: they are hit before the frame they are in.</summary>
    internal void AddParts(PixelSceneBuilder scene, Vector2 center) {
        if (_scene is not null && _document is { } inner) {
            int first = scene.PartCount;
            scene.IncludeParts(_scene, Origin(center), inner.ToHostSpan);
            if (!AstNames.On)
                return;
            // They keep the names of their own diagram type.
            string?[] ids = SvgAstIds.Of(_scene.SceneParts, SvgClassNames.Of(inner.Parser)?.Ast);
            for (int i = 0; i < ids.Length; i++)
                scene.Name(first + i, ids[i] is { } id ? new(string.Empty, Suffix: id) : AstName.None);
        }
    }

    /// <summary>A folded block: its border, the corner marks, the title, a rule, and an icon beside its type.</summary>
    internal void DrawFolded(PixelSceneBuilder scene, Vector2 center, int stroke, float strokeWidth, int title, int muted) {
        Vector2 half = Size / 2;
        scene.StrokeRectangle(center - half, center + half, 2, stroke, strokeWidth);
        Span<Vector2> corner = stackalloc Vector2[3];
        for (int sx = -1; sx <= 1; sx += 2) {
            for (int sy = -1; sy <= 1; sy += 2) {
                float x = center.X - (sx * (half.X - CornerInset)), y = center.Y - (sy * (half.Y - CornerInset));
                corner[0] = new(x, y + (sy * Arm));
                corner[1] = new(x, y);
                corner[2] = new(x + (sx * Arm), y);
                scene.StrokePolyline(corner, stroke, 1.6f, false);
            }
        }
        float top = center.Y - half.Y;
        _title!.Draw(scene, TitleCenter(center), title, LabelDecoration.None);
        float divider = top + _title.Size.Y + (2 * TitlePad);
        scene.StrokeLine(new(center.X - half.X + FoldedPad, divider), new(center.X + half.X - FoldedPad, divider), new RgbaColor(stroke == PixelScene.Foreground ? 0 : stroke, 140), 1);
        float row = MathF.Max(IconHeight, _type!.Size.Y), middle = divider + RowPad + (row / 2), left = center.X - (RowWidth / 2);
        Vector2 icon = new(left, middle - (IconHeight / 2));
        const float s = IconScale;
        scene.StrokeRectangle(icon + new Vector2(0.5f * s), icon + new Vector2(17.5f * s, 15.5f * s), s, stroke, 1.1f * s);
        scene.FillRectangle(icon + new Vector2(3 * s, 4 * s), icon + new Vector2(7.5f * s, 7.2f * s), 0, stroke);
        scene.FillRectangle(icon + new Vector2(10.5f * s, 8.8f * s), icon + new Vector2(15 * s, 12 * s), 0, stroke);
        corner[0] = icon + new Vector2(7.5f * s, 5.6f * s);
        corner[1] = icon + new Vector2(12.75f * s, 5.6f * s);
        corner[2] = icon + new Vector2(12.75f * s, 8.8f * s);
        scene.StrokePolyline(corner, stroke, 1.1f * s, false);
        _type.Draw(scene, new(left + IconWidth + IconGap + ((_type.Size.X + (_typeLength * TypeSpacing)) / 2), middle), muted, LabelDecoration.None);
    }
}
