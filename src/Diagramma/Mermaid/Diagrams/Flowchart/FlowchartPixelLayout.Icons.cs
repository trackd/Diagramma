using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal sealed partial class FlowchartPixelLayout {
    private enum IconForm : byte { None, Square, Circle, Rounded }
    private enum AssetKind : byte { Icon, Image }
    private readonly record struct MetadataAsset(DiagramIcon Glyph, Vector2 Size, float Height, float GlyphWidth, IconForm Form, bool LabelAbove) {
        internal AssetKind Kind { get; init; }
        internal GeometryImage Image { get; init; }
        /// <summary>Whether the host has no such icon, so that a question mark stands for it.</summary>
        internal bool Missing { get; init; }
    }
    private Dictionary<int, MetadataAsset>? _metadataAssets;

    private bool HasIconMetadata(int row) => IconProperty(row, "icon") >= 0;

    private int IconProperty(int row, ReadOnlySpan<char> name) {
        if (_document.Row(row).Kind != SyntaxKind.FlowchartNode)
            return -1;
        ref FlowchartNodeData owner = ref Data<FlowchartNodeData>(row);
        if (_agentflowSettings is not null && owner.AgentflowConnector)
            return -1;
        int after = _agentflowSettings is null ? 0 : Math.Max(owner.AgentflowReservedUntil,
            owner.AgentflowConnector ? owner.AgentflowConnectorDeclaration.Start : 0);
        int found = -1;
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            ref SyntaxRow property = ref _document.Row(child);
            if (property.Kind == SyntaxKind.FlowchartNodeProperty && property.Span.Start >= after &&
                Data<FlowchartPairData>(child).Name(_document).SequenceEqual(name) &&
                (found < 0 || property.Span.Start >= _document.Row(found).Span.Start)) {
                found = child;
            }
        }
        return found;
    }

    private ReadOnlySpan<char> IconValue(int property, out SourceSpan span, out bool quoted) {
        ref FlowchartPairData pair = ref Data<FlowchartPairData>(property);
        span = pair.Value;
        ReadOnlySpan<char> value = pair.ValueText(_document);
        quoted = pair.QuotedValue;
        bool single = quoted && span.Start > 0 && _document.SourceText[span.Start - 1] == '\'';
        if (!quoted && value.Length >= 2 && value[0] is '\'' or '"' && value[^1] == value[0]) {
            single = value[0] == '\'';
            value = value[1..^1];
            span = new(span.Start + 1, Math.Max(0, span.Length - 2));
            quoted = true;
        }
        if (quoted && pair.ProjectedValue is null && (value.IndexOfAny('\\', '\r', '\n') >= 0 || (single && value.Contains("''", StringComparison.Ordinal))) &&
            AgentflowQuotedScalar.TryDecode(value, single, out string decoded)) {
            return decoded.AsSpan().Trim();
        }

        return value.Trim();
    }

    private bool ReadNodeAsset(int row, out MetadataAsset asset) => ReadNodeImage(row, out asset) || ReadNodeIcon(row, out asset);

    private bool ReadNodeIcon(int row, out MetadataAsset icon) {
        icon = default;
        int property = IconProperty(row, "icon");
        if (property < 0)
            return false;
        ReadOnlySpan<char> reference = IconValue(property, out SourceSpan referenceSpan, out bool quoted);
        if (reference.IsEmpty || (!quoted && reference is "null" or "false" or "~"))
            return false;
        float height = 48;
        int heightProperty = IconProperty(row, "h");
        if (heightProperty >= 0) {
            ReadOnlySpan<char> value = IconValue(heightProperty, out SourceSpan span, out bool heightQuoted);
            if (!(value.IsEmpty || (!heightQuoted && value is "null" or "~"))) {
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float requested) || !float.IsFinite(requested) || requested <= 0) {
                    IconWarning(span, DiagnosticCode.InvalidValue);
                }
                else {
                    height = Math.Clamp(requested, 48, 256);
                    if (requested > 256)
                        IconWarning(span, DiagnosticCode.InvalidValue);
                }
            }
        }
        IconForm form = IconForm.None;
        int formProperty = IconProperty(row, "form");
        if (formProperty >= 0) {
            ReadOnlySpan<char> value = IconValue(formProperty, out SourceSpan span, out bool formQuoted);
            form = value switch {
                "square" => IconForm.Square,
                "circle" => IconForm.Circle,
                "rounded" => IconForm.Rounded,
                _ => IconForm.None,
            };
            if (!value.IsEmpty && form == IconForm.None && (formQuoted || value is not ("null" or "false" or "~")))
                IconWarning(span, DiagnosticCode.NotRendered);
        }
        bool above = false;
        int positionProperty = IconProperty(row, "pos");
        if (positionProperty >= 0) {
            ReadOnlySpan<char> value = IconValue(positionProperty, out SourceSpan span, out bool positionQuoted);
            above = value is "t";
            if (!value.IsEmpty && value is not ("t" or "b") && (positionQuoted || value is not ("null" or "~")))
                IconWarning(span, DiagnosticCode.InvalidValue);
        }
        bool missing = false;
        if (!PixelIcons.Resolve(reference, referenceSpan, _options.IconResolver, out DiagramIcon glyph)) {
            glyph = new() { Glyph = "?" };
            missing = true;
            IconWarning(referenceSpan, DiagnosticCode.NotRendered);
        }
        var font = new LabelFont { Size = height, Face = glyph.Face };
        float width = font.Measure(glyph.Glyph);
        if (width is not (> 0 and <= 16_384)) {
            glyph = new() { Glyph = "?" };
            missing = true;
            width = (font with { Face = null }).Measure(glyph.Glyph);
            IconWarning(referenceSpan, DiagnosticCode.NotRendered);
        }
        Vector2 size = new(MathF.Max(width, height), height);
        // The frame leaves a quarter of `flowchart.padding` on each side (diagram-flowchart render/assets.ts frameSize).
        if (form != IconForm.None)
            size = new((form == IconForm.Circle ? size.Length() : MathF.Max(size.X, size.Y)) + (FlowPadding / 2));
        icon = new(glyph, size, height, width, form, above) { Missing = missing };
        return true;
    }

    private void IconWarning(SourceSpan span, DiagnosticCode code) {
        foreach (Diagnostic diagnostic in _document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span == span && diagnostic.Severity == DiagnosticSeverity.Warning)
                return;
        }

        _document.Report(DiagnosticSeverity.Warning, span, code);
    }

    /// <summary>Between an asset and its label: 6 px, or 8 from an icon's frame (diagram-flowchart render/assets.ts).</summary>
    private static float AssetGap(in MetadataAsset asset) => asset.Form == IconForm.None ? 6 : 8;

    private static Vector2 AssetNodeSize(in MetadataAsset asset, PixelText text, bool hasLabel) =>
        new(MathF.Max(asset.Size.X, hasLabel ? text.Size.X + 8 : 0), asset.Size.Y + (hasLabel ? text.Size.Y + AssetGap(asset) : 0));

    private bool TryAsset(int row, out MetadataAsset icon) {
        icon = default;
        return _metadataAssets is not null && _metadataAssets.TryGetValue(row, out icon);
    }

    private Vector2 AssetLabelCenter(Box box, Vector2 center) {
        if (!TryAsset(box.Row, out MetadataAsset icon) || box.Label.Length == 0)
            return center;
        return center + new Vector2(0, (icon.LabelAbove ? -1 : 1) * (icon.Size.Y + AssetGap(icon)) / 2);
    }

    private bool DrawAsset(PixelSceneBuilder scene, Box box, Vector2 center) {
        if (!TryAsset(box.Row, out MetadataAsset icon))
            return false;
        if (box.Label.Length > 0)
            center += new Vector2(0, (icon.LabelAbove ? 1 : -1) * (box.Text.Size.Y + AssetGap(icon)) / 2);
        if (icon.Kind == AssetKind.Image) {
            Vector2 min = center - (icon.Size / 2), max = center + (icon.Size / 2);
            if (icon.Image.Available) {
                scene.Image(icon.Image, min, max);
            }
            else {
                scene.StrokeRectangle(min, max, 2, box.Stroke, 1);
                scene.StrokeLine(min, max, box.Stroke, 1);
                scene.StrokeLine(new(min.X, max.Y), new(max.X, min.Y), box.Stroke, 1);
            }
            return true;
        }
        if (icon.Form != IconForm.None) {
            ShapeKind shape = icon.Form == IconForm.Circle ? ShapeKind.Circle
                : icon.Form == IconForm.Rounded ? ShapeKind.RoundedRectangle : ShapeKind.Rectangle;
            // An icon's frame has no outline; that of one which is not there has.
            PixelShapes.Draw(scene, shape, center, icon.Size, box.Fill, icon.Missing ? box.Stroke : box.Fill ?? box.Stroke, box.StrokeWidth, box.Style.StrokeDash,
                icon.Form == IconForm.Rounded ? 5 : null);
        }
        PixelIcons.Draw(scene, icon.Glyph.Glyph, new LabelFont { Size = icon.Height, Face = icon.Glyph.Face }, center, box.Color, icon.GlyphWidth);
        return true;
    }
}
