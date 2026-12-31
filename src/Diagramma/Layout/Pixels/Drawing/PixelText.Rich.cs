using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

internal enum PixelTextScript : byte { None, Subscript, Superscript }
internal readonly record struct PixelTextRun(string Text, LabelDecoration Decoration = LabelDecoration.None, bool Monospace = false, PixelTextScript Script = PixelTextScript.None, LabelLink? Link = null) {
    // The text, or the text and its link in one object: a run keeps the size of an ordinary one, and few have a link.
    private readonly object? _text = Link is null ? Text : new LinkedText(Text, Link);

    internal string Text {
        get => _text is LinkedText linked ? linked.Text : (string)_text!;
        init => _text = _text is LinkedText linked ? linked with { Text = value } : value;
    }

    /// <summary>The link this run is part of, or null.</summary>
    internal LabelLink? Link {
        get => (_text as LinkedText)?.Link;
        init => _text = value is null ? Text : new LinkedText(Text, value);
    }

    private sealed record LinkedText(string Text, LabelLink Link);

    // An image run's text is a placeholder string of its own, which keys its image here, so that a run keeps the size of an
    // ordinary one; a run copied with its text keeps the image.
    private static readonly ConditionalWeakTable<string, PixelLabelImage> s_images = new();

    /// <summary>The image this run draws in place of its text, with <c>ImageLabels</c> on; null for text.</summary>
    internal PixelLabelImage? Image => Text is [PixelLabelImage.PlaceholderCharacter] && s_images.TryGetValue(Text, out PixelLabelImage? image) ? image : null;

    /// <summary>Whether the run draws differently from its text alone.</summary>
    internal bool Styled => Decoration != LabelDecoration.None || Monospace || Script != PixelTextScript.None || Link is not null || Image is not null;

    /// <summary>A run that draws <paramref name="image"/>, in the style its text would have.</summary>
    internal static PixelTextRun ForImage(PixelLabelImage image, LabelDecoration decoration, PixelTextScript script) {
        string text = new(PixelLabelImage.PlaceholderCharacter, 1);
        s_images.Add(text, image);
        return new(text, decoration, Script: script);
    }
}

/// <summary>
/// An image in a label (Mermaid 13's <c>imageLabels</c>): a checked URL, the width and height written (a side given alone makes
/// a square, none a 5 em one), its alt text and title, and the host's pixels for PNG output when it has them.
/// </summary>
internal sealed record PixelLabelImage(string Href, float? Width, float? Height, string? Alt, string? Title) {
    /// <summary>The text of a run that draws an image.</summary>
    internal const char PlaceholderCharacter = '\uFFFC';
    internal GeometryImage Pixels { get; init; }
    /// <summary>The link the image is in, or null.</summary>
    internal LabelLink? Link { get; init; }

    /// <summary>The box's size in a label whose font is <paramref name="fontSize"/> pixels (<c>makeImageBox</c>).</summary>
    internal Vector2 Size(float fontSize) {
        float side = Width ?? Height ?? (fontSize * 5);
        return new(Width ?? side, Height ?? side);
    }
}
internal readonly record struct PixelTextLine(List<PixelTextRun> Runs, int Bullet = -1) {
    /// <summary>The runs' text end to end.</summary>
    internal static string Concat(List<PixelTextRun> runs) {
        switch (runs.Count) {
            case 0:
                return string.Empty;
            case 1:
                return runs[0].Text;
        }
        int length = 0;
        foreach (PixelTextRun run in runs)
            length += run.Text.Length;
        return string.Create(length, runs, static (into, runs) => {
            foreach (PixelTextRun run in runs) {
                run.Text.CopyTo(into);
                into = into[run.Text.Length..];
            }
        });
    }
}
internal readonly record struct PixelRichLabel(int Node, List<PixelTextLine>? Header, List<PixelTextLine>? Body) {
    /// <summary>The header's runs say themselves which are bold: a class's name, but not the annotation over it.</summary>
    internal bool OwnWeight { get; init; }
    /// <summary>Class body row decorations in source order; wrapped continuations retain their row's flags.</summary>
    internal IReadOnlyList<LabelDecoration>? TableRowDecorations { get; init; }
    /// <summary>
    /// An entity's styled attribute cells: for each body row in source order (null when plain), the runs of its type, name
    /// and remaining column (null where a cell is plain). A cell whose runs do not spell its drawn text is drawn plain.
    /// </summary>
    internal IReadOnlyList<List<PixelTextRun>?[]?>? TableCells { get; init; }
    /// <summary>A positive per-label wrapping width, or zero to use the graph's policy. Null runs retain plain text.</summary>
    internal float WrapWidth { get; init; }
    /// <summary>C4's independently measured type section. A complemented negative Node index identifies an edge label.</summary>
    internal List<PixelTextLine>? C4Type { get; init; }
    /// <summary>Optional styled runs at the corresponding relationship endpoint.</summary>
    internal List<PixelTextLine>? FromMultiplicity { get; init; }
    /// <summary>Optional styled runs at the corresponding relationship endpoint.</summary>
    internal List<PixelTextLine>? ToMultiplicity { get; init; }
    /// <summary>An icon reference no glyph was found for, shown as written in the node's icon slot, as Mermaid 13's mindmap does.</summary>
    internal ReadOnlyMemory<char> IconText { get; init; }
}

internal sealed partial class PixelText {
    private readonly List<StyledLine>? _styledLines;
    // An image makes a line taller than the others; else every line is one line height tall.
    private readonly bool _baseBold, _leftAligned, _tallLines;

    /// <summary>A line's runs, how far it is indented and how tall it is.</summary>
    private readonly record struct StyledLine(List<PixelTextRun> Runs, float Offset, float Height);

    internal bool IsStyled => _styledLines is not null;
    /// <summary>Its runs say which words are bold, so a box that draws bold leaves them.</summary>
    internal bool OwnsWeight => IsStyled && !_baseBold;
    /// <summary>Whether a run of it is an image.</summary>
    internal bool HasImages {
        get {
            if (_styledLines is not null) {
                foreach (StyledLine line in _styledLines) {
                    foreach (PixelTextRun run in line.Runs) {
                        if (run.Image is not null)
                            return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>This styled text, none of it wrapped yet, in lines of at most <paramref name="wrap"/>; one with list items stays as it is.</summary>
    internal PixelText Wrapped(float wrap) {
        if (_leftAligned)
            return this;
        var lines = new List<PixelTextLine>(_styledLines!.Count);
        foreach (StyledLine line in _styledLines)
            lines.Add(new(line.Runs));
        return new(lines, _font, wrap, _baseBold, _lineHeight);
    }

    /// <summary>The smallest drawn run font, without retained fitting state.</summary>
    internal float MinimumFontSize {
        get {
            if (_styledLines is not null) {
                foreach (StyledLine line in _styledLines) {
                    foreach (PixelTextRun run in line.Runs) {
                        if (run.Script != PixelTextScript.None)
                            return FontOf(run).Size;
                    }
                }
            }

            return _font.Size;
        }
    }

    /// <summary>Measures styled logical lines, preserving style across wrapping and optionally splitting oversized words.</summary>
    internal PixelText(IReadOnlyList<PixelTextLine> lines, in LabelFont font, float wrap, bool bold, float? lineHeight = null, bool breakLongWords = false) {
        WorkWatch.Check();
        _font = font;
        _baseBold = bold;
        _lineHeight = lineHeight ?? font.LineHeight;
        List<(string Text, float Width)> flat = [];
        _lines = new(flat);
        _styledLines = [];
        _leftAligned = false;
        for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            _leftAligned |= lines[lineIndex].Bullet >= 0;
        float widest = 0, height = 0;
        bool tallLines = false;
        // Mermaid 13 keeps every line of a label one line height tall and only shifts a sub- or superscript run
        // (core text measuredBox: height = lines × lineHeight), so a script run does not grow the lines.
        for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++) {
            PixelTextLine logical = lines[lineIndex];
            var current = new List<PixelTextRun>();
            var word = new List<PixelTextRun>();
            PixelTextRun? space = null;
            var prefix = new PixelTextRun(logical.Bullet == 0 ? "• " : "◦ ");
            float hang = logical.Bullet >= 0 ? Measure(prefix) : 0;
            float indent = logical.Bullet > 0 ? Measure(new PixelTextRun("• ")) : 0;
            bool first = true;
            int completed = 0; // where the last word asked for ends, past its soft hyphens
            float rough = 0; // the width of `current`, word by word
            string content = PixelTextLine.Concat(logical.Runs);
            int position = 0, runIndex = 0, runOffset = 0, wordEnd = 0;
            while (position < content.Length) {
                int end = MermaidPieceEnd(content, position);
                // A word also breaks where a plain one does (core text label.ts, lineBreaks).
                for (int at = position + 1; at < end; at++) {
                    if (BreaksBetween(at > 1 ? content[at - 2] : ' ', content[at - 1], content[at]))
                        end = at;
                }

                while (position < end) {
                    PixelTextRun source = logical.Runs[runIndex];
                    int count = Math.Min(end - position, source.Text.Length - runOffset);
                    ReadPiece(source with { Text = source.Text.Substring(runOffset, count) }, position);
                    position += count;
                    runOffset += count;
                    if (runOffset == source.Text.Length) {
                        runIndex++;
                        runOffset = 0;
                    }
                }
                CommitWord();
            }
            CommitLine();

            void ReadPiece(PixelTextRun run, int absoluteStart) {
                // An image is a word of its own, with a break opportunity before and after it (core text label.ts, wrap).
                if (run.Image is not null) {
                    CommitWord();
                    word.Add(run);
                    wordEnd = absoluteStart + run.Text.Length;
                    CommitWord();
                    return;
                }
                int start = 0;
                for (int at = 0; at <= run.Text.Length; at++) {
                    if (at != run.Text.Length && !JavaScriptWhitespace.IsSpace(run.Text[at]))
                        continue;
                    if (at > start) {
                        Append(word, run with { Text = run.Text[start..at] });
                        wordEnd = absoluteStart + at;
                    }
                    if (at < run.Text.Length) {
                        CommitWord();
                        space ??= run with { Text = " " };
                    }
                    start = at + 1;
                }
            }

            void CommitWord() {
                if (word.Count == 0)
                    return;
                if (breakLongWords && float.IsFinite(wrap) && word[0].Image is null && Measure(word) > wrap - indent - hang) {
                    if (current.Count > 0)
                        CommitLine(broken: true);
                    int length = 0;
                    foreach (PixelTextRun run in word)
                        length += run.Text.Length;
                    int chunk = 0, at = 0;
                    float width = 0;
                    (int Run, int Offset) from = default; // the run that holds the chunk's start
                    while (at < length) {
                        int count = TerminalCells.NextClusterLength(content.AsSpan(wordEnd - length + at, length - at));
                        float measuredWidth = _font.Face is null ? width + MeasureRange(word, from, at, count)
                            : MeasureRange(word, from, chunk, at + count - chunk);
                        if (at > chunk && measuredWidth > wrap - indent - hang) {
                            AppendRange(current, word, from, chunk, at - chunk);
                            CommitLine(broken: true);
                            chunk = at;
                            while (from.Offset + word[from.Run].Text.Length <= chunk)
                                from = (from.Run + 1, from.Offset + word[from.Run].Text.Length);
                            measuredWidth = MeasureRange(word, from, at, count);
                        }
                        width = measuredWidth;
                        at += count;
                    }
                    AppendRange(current, word, from, chunk, length - chunk);
                    rough = Measure(current);
                    word.Clear();
                    space = null;
                    return;
                }
                // Without a width to keep to, no word goes on a line of its own: the line so far needs no measuring.
                float wide = float.IsFinite(wrap) ? Measure(word) : 0;
                if (current.Count > 0 && float.IsFinite(wrap) && Overflows(wide))
                    CommitLine(broken: true);
                if (current.Count > 0 && space is { } between) {
                    Append(current, between);
                    rough += float.IsFinite(wrap) ? Measure(between) : 0;
                }
                rough += wide;
                foreach (PixelTextRun part in word)
                    Append(current, part);
                word.Clear();
                space = null;
            }

            // Whether the line is too wide with the word on it, and with the hyphen the word shows when the line ends there.
            bool Overflows(float wide) {
                // The widths of a font's own table add up, so only a word near the limit, its hyphen included, needs its line measured: measuring it for each
                // word would take time that grows with the square of the line.
                if (_font.Face is null) {
                    float about = rough + wide + (space is { } blank ? Measure(blank) : 0), near = _font.Size * 3;
                    if (about - near > wrap - indent - hang)
                        return true;
                    if (about + near < wrap - indent - hang)
                        return false;
                }
                var candidate = new List<PixelTextRun>(current);
                if (candidate.Count > 0 && space is { } gap)
                    Append(candidate, gap);
                foreach (PixelTextRun part in word)
                    Append(candidate, part);
                float next = Measure(candidate);
                float hyphen = 0;
                if (word[^1].Text.EndsWith('\u00ad') && wordEnd < content.Length) {
                    int end = Completed();
                    var whole = new List<PixelTextRun>(candidate);
                    int offset = 0;
                    float reach = next;
                    foreach (PixelTextRun run in logical.Runs) {
                        int from = Math.Max(offset, wordEnd), to = Math.Min(offset + run.Text.Length, end);
                        if (to > from) {
                            PixelTextRun rest = run with { Text = run.Text.Substring(from - offset, to - from).TrimEnd() };
                            Append(whole, rest);
                            reach += Measure(rest);
                        }
                        offset += run.Text.Length;
                        // It is too wide already: a long chain of soft hyphens is not gone through for each word.
                        if (offset >= end || (_font.Face is null && reach - (_font.Size * 3) > wrap - indent - hang))
                            break;
                    }
                    if (Measure(whole) > wrap - indent - hang)
                        hyphen = Measure(word[^1] with { Text = "-" });
                }
                return next + hyphen > wrap - indent - hang;
            }

            // Where the word that breaks at a soft hyphen here ends without one: the same place for all its parts.
            int Completed() {
                if (wordEnd < completed)
                    return completed;
                int end = wordEnd;
                do {
                    end = MermaidPieceEnd(content, end);
                }
                while (end < content.Length && content[end - 1] == '\u00ad');
                return completed = end;
            }

            void CommitLine(bool broken = false) {
                if (broken && current.Count > 0 && current[^1].Text.EndsWith('\u00ad')) {
                    string prefixText = current[^1].Text[..^1];
                    current[^1] = current[^1] with { Text = prefixText + "-" };
                    if (breakLongWords && Measure(current) > wrap - indent - hang)
                        current[^1] = current[^1] with { Text = prefixText };
                }
                for (int index = 0; index < current.Count; index++)
                    current[index] = current[index] with { Text = WithoutSoftHyphens(current[index].Text) };
                float width = Measure(current);
                float offset = indent + (first ? 0 : hang);
                if (first && logical.Bullet >= 0) {
                    var marked = new List<PixelTextRun> { prefix };
                    foreach (PixelTextRun run in current)
                        Append(marked, run);
                    current = marked;
                    width = Measure(current);
                }
                // A line holding an image taller than the font grows around it, the image centered (core text label.ts, grownBaselines).
                float tall = _lineHeight;
                foreach (PixelTextRun run in current) {
                    if (run.Image is { } image)
                        tall = MathF.Max(tall, image.Size(_font.Size).Y);
                }

                tallLines |= tall > _lineHeight;
                height += tall;
                _styledLines.Add(new(current, offset, tall));
                string text = PixelTextLine.Concat(current);
                flat.Add((text, width));
                widest = MathF.Max(widest, offset + width);
                current = [];
                rough = 0;
                first = false;
            }
        }
        _tallLines = tallLines;
        Size = new(widest, tallLines ? height : _lines.Count * _lineHeight);
    }

    private static void Append(List<PixelTextRun> runs, PixelTextRun run) {
        if (run.Text.Length == 0)
            return;
        if (runs.Count > 0 && run.Image is null && runs[^1].Image is null && runs[^1].Decoration == run.Decoration && runs[^1].Monospace == run.Monospace && runs[^1].Script == run.Script && runs[^1].Link == run.Link)
            runs[^1] = run with { Text = runs[^1].Text + run.Text };
        else
            runs.Add(run);
    }

    private static void AppendRange(List<PixelTextRun> target, List<PixelTextRun> source, (int Run, int Offset) at, int start, int count) {
        int offset = at.Offset, end = start + count;
        for (int index = at.Run; index < source.Count; index++) {
            PixelTextRun run = source[index];
            int from = Math.Max(start, offset), to = Math.Min(end, offset + run.Text.Length);
            if (to > from)
                Append(target, run with { Text = run.Text.Substring(from - offset, to - from) });
            offset += run.Text.Length;
            if (offset >= end)
                break;
        }
    }

    /// <summary>The width of <paramref name="count"/> characters from <paramref name="start"/>; <paramref name="at"/> is a run at or before it, and where that run starts.</summary>
    private float MeasureRange(List<PixelTextRun> runs, (int Run, int Offset) at, int start, int count) {
        int offset = at.Offset, end = start + count;
        float width = 0;
        for (int index = at.Run; index < runs.Count; index++) {
            PixelTextRun run = runs[index];
            int from = Math.Max(start, offset), to = Math.Min(end, offset + run.Text.Length);
            if (to > from) {
                ReadOnlySpan<char> fragment = run.Text.AsSpan(from - offset, to - from);
                width += MeasureFragment(run, fragment);
            }
            offset += run.Text.Length;
            if (offset >= end)
                break;
        }
        return width;
    }

    private float MeasureFragment(PixelTextRun run, ReadOnlySpan<char> fragment) => MeasureFragment(run, fragment, _font, _baseBold);

    internal static float MeasureFragment(PixelTextRun run, ReadOnlySpan<char> fragment, in LabelFont baseFont, bool baseBold = false) {
        LabelFont font = FontOf(run, baseFont);
        LabelDecoration decoration = baseBold ? run.Decoration | LabelDecoration.Bold : run.Decoration;
        if (!fragment.Contains('\u00ad'))
            return font.Measure(fragment, decoration);
        char[]? rented = null;
        Span<char> text = fragment.Length <= 256 ? stackalloc char[fragment.Length]
            : (rented = ArrayPool<char>.Shared.Rent(fragment.Length));
        try {
            int count = 0;
            foreach (char character in fragment) {
                if (character != '\u00ad')
                    text[count++] = character;
            }

            return font.Measure(text[..count], decoration);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    private LabelFont FontOf(PixelTextRun run) => FontOf(run, _font);
    private static LabelFont FontOf(PixelTextRun run, in LabelFont baseFont) {
        LabelFont font = run.Monospace ? baseFont with { Kind = LabelFontKind.Monospace, Face = null, AuthoredFamily = null } : baseFont;
        return run.Script == PixelTextScript.None ? font : font with { Size = font.Size / 1.2f };
    }
    private static float ScriptShift(PixelTextScript script, float size) => script switch {
        PixelTextScript.Subscript => size * 0.3f,
        PixelTextScript.Superscript => size * -0.4f,
        _ => 0
    };
    private static string WithoutSoftHyphens(string text) => text.Contains('\u00ad') ? text.Replace("\u00ad", "", StringComparison.Ordinal) : text;
    private float Measure(PixelTextRun run) => run.Image is { } image ? image.Size(_font.Size).X : FontOf(run).Measure(WithoutSoftHyphens(run.Text), _baseBold ? run.Decoration | LabelDecoration.Bold : run.Decoration);
    private float Measure(List<PixelTextRun> runs) {
        float width = 0;
        foreach (PixelTextRun run in runs)
            width += Measure(run);
        return width;
    }

    /// <summary>Keeps styled labels with a chart's deferred labels so later fills cannot cover them.</summary>
    internal void AppendStyledLabels(List<GeometryLabel> target, Vector2 center, int color, LabelDecoration decoration, byte? alpha = null, bool leftAligned = false, PixelSceneBuilder? images = null) =>
        DrawStyled(images, center, color, decoration, leftAligned, target, alpha);

    /// <summary>Draws a styled label turned by <paramref name="degrees"/> about its middle.</summary>
    internal void DrawTurned(PixelSceneBuilder scene, Vector2 center, int color, LabelDecoration decoration, float degrees) {
        var labels = new List<GeometryLabel>(_lines.Count);
        DrawStyled(null, center, color, decoration, leftAligned: false, labels);
        PixelChart.Turn(CollectionsMarshal.AsSpan(labels), center, degrees);
        foreach (ref readonly GeometryLabel label in CollectionsMarshal.AsSpan(labels))
            scene.Label(label);
    }

    private void DrawStyled(PixelSceneBuilder? scene, Vector2 center, int color, LabelDecoration decoration, bool leftAligned, List<GeometryLabel>? target = null, byte? alpha = null, bool rightAligned = false) {
        float y = center.Y - ((_lines.Count - 1) * _lineHeight / 2), top = center.Y - (Size.Y / 2);
        for (int line = 0; line < _styledLines!.Count; line++) {
            StyledLine styled = _styledLines[line];
            float x = rightAligned ? center.X + (Size.X / 2) - _lines[line].Width
                : _leftAligned || leftAligned ? center.X - (Size.X / 2) + styled.Offset : center.X - (_lines[line].Width / 2);
            if (_tallLines) {
                y = top + (styled.Height / 2);
                top += styled.Height;
            }
            foreach (PixelTextRun run in styled.Runs) {
                if (run.Image is { } image) {
                    Vector2 size = image.Size(_font.Size);
                    // Deferred chart labels hold text only, so a chart's image goes to its scene at once.
                    scene?.LabelImage(run.Link is null ? image : image with { Link = run.Link }, new Vector2(x, y - (size.Y / 2)), new Vector2(x + size.X, y + (size.Y / 2)));
                    x += size.X;
                    continue;
                }
                LabelFont font = FontOf(run);
                float width = Measure(run);
                var label = new GeometryLabel {
                    X = x,
                    Y = y + ScriptShift(run.Script, _font.Size),
                    Anchor = GeometryAnchor.Start,
                    Width = width,
                    FontSize = font.Size,
                    LineHeight = run.Script == PixelTextScript.None ? _lineHeight : font.LineHeight,
                    FontFamily = font.Family,
                    FontFace = font.Face,
                    Weight = font.Weight,
                    LetterSpacing = font.LetterSpacing,
                    Value = run.Text,
                    Color = new(color, alpha ?? 255),
                    Decoration = decoration | run.Decoration,
                    Link = run.Link,
                };
                if (target is null)
                    scene!.Label(label);
                else
                    target.Add(label);
                x += width;
            }
            if (!_tallLines)
                y += _lineHeight;
        }
    }
}
