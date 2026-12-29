namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>The <c>style</c> lines of a c4-beta diagram, read once: what they give each kind or tag, a later line over an earlier one.</summary>
internal sealed class C4BetaStyles {
    /// <summary>Where the values of one kind or tag, or those an element takes from several, are written.</summary>
    internal struct Keys {
        internal SourceSpan Fill, Stroke, Color, Line;
        internal bool Cylinder;

        internal void Merge(in Keys over) {
            if (over.Fill.Length > 0)
                Fill = over.Fill;
            if (over.Stroke.Length > 0)
                Stroke = over.Stroke;
            if (over.Color.Length > 0)
                Color = over.Color;
            if (over.Line.Length > 0)
                Line = over.Line;
            Cylinder |= over.Cylinder;
        }
    }

    private readonly MermaidDocument _document;
    private readonly Dictionary<string, int> _targets = new(StringComparer.Ordinal);
    private readonly List<(string Name, Keys Keys)> _styles = [];

    internal C4BetaStyles(MermaidDocument document, int limit = MermaidLimits.MaxStyleEntries) {
        _document = document;
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> targets = _targets.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (C4BetaStyle style in document.Descendants<C4BetaStyle>()) {
            if (!style.IsValid)
                continue;
            if (!targets.TryGetValue(style.Target, out int index)) {
                if (_styles.Count >= limit) {
                    Over = style;
                    return;
                }
                index = _styles.Count;
                string name = style.Target.ToString();
                _targets.Add(name, index);
                _styles.Add((name, default));
            }
            Keys keys = _styles[index].Keys;
            foreach (C4BetaStyleEntry entry in style.Entries) {
                switch (entry.Kind) {
                    case C4BetaStylePropertyKind.Fill:
                        keys.Fill = entry.ValueSpan;
                        break;
                    case C4BetaStylePropertyKind.Stroke:
                        keys.Stroke = entry.ValueSpan;
                        break;
                    case C4BetaStylePropertyKind.Color:
                        keys.Color = entry.ValueSpan;
                        break;
                    case C4BetaStylePropertyKind.Line when entry.Value is "solid" or "dashed" or "dotted":
                        keys.Line = entry.ValueSpan;
                        break;
                    case C4BetaStylePropertyKind.Shape when entry.Value is "cylinder":
                        keys.Cylinder = true;
                        break;
                }
            }
            _styles[index] = (_styles[index].Name, keys);
        }
    }

    /// <summary>The first line whose kind or tag is one more than the limit; null when all are read.</summary>
    internal C4BetaStyle? Over { get; }

    /// <summary>Each styled kind or tag in the order they were first written.</summary>
    internal ReadOnlySpan<(string Name, Keys Keys)> All => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_styles);

    /// <summary>What an element or a relation takes from its kind and then from its tags in order; <paramref name="kind"/> is empty for a relation.</summary>
    internal Keys Of(SyntaxNode node, SourceSpan kind) {
        var keys = new Keys();
        if (_styles.Count == 0)
            return keys;
        Add(_document.Text(kind), ref keys);
        foreach (C4BetaTag tag in node.Children<C4BetaTag>())
            Add(tag.Name, ref keys);
        return keys;
    }

    /// <summary>What the lines give the kind or tag <paramref name="target"/>.</summary>
    internal Keys Of(ReadOnlySpan<char> target) {
        var keys = new Keys();
        Add(target, ref keys);
        return keys;
    }

    private void Add(ReadOnlySpan<char> target, ref Keys keys) {
        if (_targets.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(target, out int index))
            keys.Merge(_styles[index].Keys);
    }
}
