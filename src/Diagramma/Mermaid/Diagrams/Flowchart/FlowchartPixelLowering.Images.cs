using System.Globalization;
using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal sealed partial class FlowchartPixelLowering {
    private bool HasImageMetadata(int row) => _agentflowSettings is null && ImageProperty(row, "img") >= 0;

    // Native metadata assignments ignore null, false, zero and empty values when reopening an asset.
    private int ImageProperty(int row, ReadOnlySpan<char> name, int before = int.MaxValue) {
        if (_agentflowSettings is not null || _document.Row(row).Kind != SyntaxKind.FlowchartNode)
            return -1;
        int found = -1;
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            ref SyntaxRow property = ref _document.Row(child);
            if (property.Kind != SyntaxKind.FlowchartNodeProperty || property.Span.Start >= before ||
                found >= 0 && property.Span.Start <= _document.Row(found).Span.Start)
                continue;
            ref FlowchartPairData pair = ref Data<FlowchartPairData>(child);
            if (!pair.Name(_document).SequenceEqual(name))
                continue;
            ReadOnlySpan<char> value = pair.ValueText(_document).Trim();
            bool quoted = pair.QuotedValue;
            if (!quoted && value.Length >= 2 && value[0] is '\'' or '"' && value[^1] == value[0]) {
                value = value[1..^1];
                quoted = true;
            }
            if (value.IsEmpty || !quoted && (value is "~" || value.Equals("null", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && number == 0))
                continue;
            found = child;
        }
        return found;
    }

    /// <summary>The side of an image whose size is not known (diagram-flowchart render/assets.ts <c>IMG</c>).</summary>
    private const float MissingImage = 80;

    private bool ReadNodeImage(int row, out MetadataAsset asset) {
        asset = default;
        int property = ImageProperty(row, "img");
        if (property < 0)
            return false;
        ReadOnlySpan<char> reference = IconValue(property, out SourceSpan referenceSpan, out _);
        GeometryImage image = default;
        if (reference.IsEmpty || _options.ImageResolver is null ||
            !_options.ImageResolver.TryResolve(reference, referenceSpan, out image) || !image.Available) {
            image = default;
            IconWarning(referenceSpan, DiagnosticCode.NotRendered);
        }
        float naturalWidth = image.Available ? image.Width : MissingImage, naturalHeight = image.Available ? image.Height : MissingImage;
        float? authoredWidth = ImageLength(row, "w"), authoredHeight = ImageLength(row, "h");
        float width = authoredWidth ?? naturalWidth, height = authoredHeight ?? naturalHeight;
        int constraint = ImageProperty(row, "constraint");
        if (constraint >= 0) {
            ReadOnlySpan<char> value = IconValue(constraint, out SourceSpan span, out _);
            if (value is "on") {
                if (authoredHeight.HasValue || !authoredWidth.HasValue)
                    width = height * (naturalWidth / naturalHeight);
                else
                    height = width * (naturalHeight / naturalWidth);
                if (!float.IsFinite(width) || !float.IsFinite(height) || width > 16_384 || height > 16_384) {
                    IconWarning(span, DiagnosticCode.InvalidValue);
                    (width, height) = (naturalWidth, naturalHeight);
                }
            }
            else if (value is not "off")
                IconWarning(span, DiagnosticCode.InvalidValue);
        }
        bool above = false;
        int position = ImageProperty(row, "pos");
        if (position >= 0) {
            ReadOnlySpan<char> value = IconValue(position, out SourceSpan span, out _);
            above = value is "t";
            if (value is not ("t" or "b"))
                IconWarning(span, DiagnosticCode.InvalidValue);
        }
        asset = new(default, new(width, height), 0, 0, IconForm.None, above) { Kind = AssetKind.Image, Image = image };
        return true;
    }

    private float? ImageLength(int row, ReadOnlySpan<char> name) {
        int before = int.MaxValue;
        while (true) {
            int property = ImageProperty(row, name, before);
            if (property < 0)
                return null;
            ReadOnlySpan<char> value = IconValue(property, out SourceSpan span, out _);
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number)) {
                if (number > 0 && number <= 4000)
                    return number;
                IconWarning(span, DiagnosticCode.InvalidValue);
                return null;
            }
            IconWarning(span, DiagnosticCode.InvalidValue);
            before = _document.Row(property).Span.Start;
        }
    }
}
