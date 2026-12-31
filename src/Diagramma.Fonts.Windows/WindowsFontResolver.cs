using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Diagramma.Rendering;

namespace Diagramma.Fonts.Windows;

/// <summary>Resolves installed Windows fonts and measures and rasterizes them using WPF text formatting.</summary>
/// <remarks>
/// This optional provider requires Windows Desktop. It is not Native AOT compatible.
/// SVG viewers must have the selected family installed; font files are not embedded.
/// </remarks>
public sealed class WindowsFontResolver : ILabelFontResolver {
    /// <inheritdoc />
    public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
        ArgumentNullException.ThrowIfNull(family);
        var matches = new List<string>();
        foreach ((string name, bool quoted) in ParseFamilies(family)) {
            string requested = quoted ? name : name.ToLowerInvariant() switch {
                "sans-serif" or "system-ui" => "Segoe UI",
                "serif" => "Times New Roman",
                "monospace" => "Consolas",
                "cursive" => "Comic Sans MS",
                "fantasy" => "Impact",
                _ => name,
            };
            foreach (FontFamily installed in System.Windows.Media.Fonts.SystemFontFamilies) {
                if (string.Equals(installed.Source, requested, StringComparison.OrdinalIgnoreCase) ||
                    installed.FamilyNames.Values.Any(value => string.Equals(value, requested, StringComparison.OrdinalIgnoreCase))) {
                    matches.Add(installed.Source);
                    break;
                }
            }
        }
        return matches.Count == 0 ? null : new WindowsFontFace(matches);
    }

    private static List<(string Name, bool Quoted)> ParseFamilies(string text) {
        var result = new List<(string, bool)>();
        var name = new StringBuilder();
        char quote = '\0';
        bool quoted = false, closed = false, whitespace = false;
        for (int i = 0; i <= text.Length; i++) {
            char c = i == text.Length ? ',' : text[i];
            if (quote != '\0') {
                if (c == quote) {
                    quote = '\0';
                    closed = true;
                }
                else if (c == '\\') {
                    if (!Escape(text, ref i, name))
                        return [];
                }
                else if (i == text.Length || c is '\r' or '\n' or '\f') {
                    return [];
                }
                else {
                    name.Append(c);
                }

                continue;
            }
            if (c == ',') {
                if (name.Length == 0)
                    return [];
                result.Add((name.ToString(), quoted));
                name.Clear();
                (quoted, closed, whitespace) = (false, false, false);
            }
            else if (char.IsWhiteSpace(c)) {
                if (name.Length > 0 && !closed)
                    whitespace = true;
            }
            else {
                if (closed)
                    return [];
                if (name.Length == 0 && c is '\'' or '"') {
                    quote = c;
                    quoted = true;
                    continue;
                }
                if (c is '\'' or '"')
                    return [];
                if (whitespace) {
                    name.Append(' ');
                    whitespace = false;
                }
                if (c == '\\') {
                    if (!Escape(text, ref i, name))
                        return [];
                }
                else {
                    name.Append(c);
                }
            }
        }
        return result;
    }

    private static bool Escape(string text, ref int index, StringBuilder output) {
        if (++index >= text.Length || text[index] is '\r' or '\n' or '\f')
            return false;
        int start = index, value = 0;
        while (index < text.Length && index - start < 6 && Uri.IsHexDigit(text[index])) {
            value = (value * 16) + Convert.ToInt32(text[index].ToString(), 16);
            index++;
        }
        if (index == start) {
            output.Append(text[index]);
            return true;
        }
        output.Append(Rune.IsValid(value) && value != 0 ? new Rune(value).ToString() : "\ufffd");
        if (index >= text.Length || !char.IsWhiteSpace(text[index]))
            index--;
        return true;
    }

    private sealed class WindowsFontFace(List<string> names) : ILabelFontFace {
        private readonly string _families = string.Join(", ", names);
        public string Family { get; } = string.Join(", ", names.Select(name =>
            "\"" + name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\""));

        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) {
            if (size == 0 || text.IsEmpty)
                return 0;
            float scale = size > MaxFormattedSize ? size / MaxFormattedSize : 1;
            return (float)(Format(text.ToString(), size / scale, decoration).WidthIncludingTrailingWhitespace * scale);
        }

        public LabelInkBounds GetInkBounds(in GeometryLabel label) {
            if (label.FontSize == 0 || string.IsNullOrEmpty(label.Value))
                return new(new(label.Left, label.Y), new(label.Left, label.Y));
            Geometry geometry = Build(label);
            Rect bounds = geometry.Bounds;
            return bounds.IsEmpty ? new(new(label.Left, label.Y), new(label.Left, label.Y))
                : new(new((float)bounds.Left, (float)bounds.Top), new((float)bounds.Right, (float)bounds.Bottom));
        }

        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            if (label.FontSize == 0 || string.IsNullOrEmpty(label.Value))
                return;
            Geometry geometry = Build(label);
            var visual = new DrawingVisual();
            using (DrawingContext drawing = visual.RenderOpen())
                drawing.DrawGeometry(Brushes.White, null, geometry);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            byte[] pixels = new byte[checked(width * height * 4)];
            bitmap.CopyPixels(pixels, checked(width * 4), 0);
            for (int i = 0; i < coverage.Length; i++)
                coverage[i] = pixels[(i * 4) + 3];
        }

        private Geometry Build(in GeometryLabel label) {
            float scale = label.FontSize > MaxFormattedSize ? label.FontSize / MaxFormattedSize : 1;
            FormattedText formatted = Format(label.Value, label.FontSize / scale, label.Decoration);
            var decorations = new TextDecorationCollection();
            if ((label.Decoration & LabelDecoration.Underline) != 0)
                decorations.Add(TextDecorations.Underline);
            if ((label.Decoration & LabelDecoration.Strikethrough) != 0)
                decorations.Add(TextDecorations.Strikethrough);
            if (decorations.Count > 0)
                formatted.SetTextDecorations(decorations);
            Geometry geometry = formatted.BuildGeometry(new Point(label.Left / scale, (label.Y / scale) - (formatted.Height / 2)));
            if (scale != 1 && label.Rotation != 0) {
                var transforms = new TransformGroup();
                transforms.Children.Add(new ScaleTransform(scale, scale));
                transforms.Children.Add(new RotateTransform(label.Rotation, label.X, label.Y));
                geometry.Transform = transforms;
            }
            else if (scale != 1) {
                geometry.Transform = new ScaleTransform(scale, scale);
            }
            else if (label.Rotation != 0) {
                geometry.Transform = new RotateTransform(label.Rotation, label.X, label.Y);
            }

            return geometry;
        }

        // WPF's FormattedText rejects em sizes above roughly 35,791 pixels.
        private const float MaxFormattedSize = 32000;

        private FormattedText Format(string text, float size, LabelDecoration decoration) =>
            new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily(_families), (decoration & LabelDecoration.Italic) != 0 ? FontStyles.Italic : FontStyles.Normal,
                    (decoration & LabelDecoration.Bold) != 0 ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, Brushes.White, 1);
    }
}
