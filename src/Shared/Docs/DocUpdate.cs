namespace Diagramma.Shared.Docs;

/// <summary>What there is to say of a picture.</summary>
internal enum DocState {
    /// <summary>It was drawn.</summary>
    Written,
    /// <summary>It is not there, and this run writes nothing.</summary>
    Missing,
    /// <summary>It is older than its diagram, and this run writes nothing.</summary>
    Outdated,
    /// <summary>Another program made it, so it is not replaced.</summary>
    Foreign,
    /// <summary>It shows another diagram already.</summary>
    Taken,
    /// <summary>It would be written outside of the page's folder.</summary>
    Outside,
    /// <summary>Something stands between it and the diagram below it.</summary>
    Detached,
}

/// <summary>A picture of a page, and what there is to say of it.</summary>
/// <param name="State">What there is to say.</param>
/// <param name="Page">The page.</param>
/// <param name="Image">Where the page shows it.</param>
/// <param name="Target">Its full path; null for <see cref="DocState.Outside"/>.</param>
/// <param name="Other">The page that has the diagram it shows, for <see cref="DocState.Taken"/>.</param>
internal sealed record DocNote(DocState State, DocPage Page, DocImage Image, string? Target, string? Other = null);

/// <summary>One run over pages, which draws every picture that is missing or older than its diagram.</summary>
/// <param name="isCheck">Whether to write nothing and tell of what would be written.</param>
/// <param name="isForced">Whether to replace pictures of other programs.</param>
/// <param name="draw">Draws a diagram as a PNG or an SVG; null after messages about what is wrong.</param>
/// <param name="say">Gets what there is to say.</param>
internal sealed class DocUpdate(bool isCheck, bool isForced, Func<DocPage, MarkdownBlock, string, bool, byte[]?> draw, Action<DocNote> say) {
    private readonly Dictionary<string, (byte[] Picture, string Page)> _drawn = new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
    private readonly List<DocNote> _lost = [];

    /// <summary>Asked before a file is written.</summary>
    internal Func<string, bool> MayWrite { get; init; } = static _ => true;

    internal int Diagrams { get; private set; }

    /// <param name="page">The page.</param>
    /// <param name="text">Its Markdown.</param>
    internal void Draw(DocPage page, string text) {
        foreach (DocDiagram diagram in DocPictures.Find(text)) {
            Diagrams++;
            string? target = null;
            bool isPng = false;
            if (diagram.Image is { } image) {
                target = page.Inside(image.Target);
                if (target is null)
                    say(new(DocState.Outside, page, image, null));
                isPng = IsPng(image.Target);
            }
            else if (diagram.Lost is { } lost && page.Inside(lost.Target) is { } old) {
                _lost.Add(new(DocState.Detached, page, lost, old));
            }
            // Git may change the ends of the lines, and the picture holds the text: it is the same picture on every machine.
            string source = diagram.Block.Source.Replace("\r\n", "\n", StringComparison.Ordinal);
            if (draw(page, diagram.Block, source, isPng) is { } picture && target is not null)
                Keep(new(DocState.Written, page, diagram.Image!, target), DocMark.Add(picture, isPng), isPng);
        }
    }

    private static bool IsPng(string path) => Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);

    private void Keep(DocNote note, byte[] picture, bool isPng) {
        string target = note.Target!;
        if (!_drawn.TryAdd(target, (picture, note.Page.Name))) {
            if (!_drawn[target].Picture.AsSpan().SequenceEqual(picture))
                say(note with { State = DocState.Taken, Other = _drawn[target].Page });
            return;
        }
        byte[]? old = File.Exists(target) ? File.ReadAllBytes(target) : null;
        if (old is not null && DocMark.AreSame(old, picture, isPng))
            return;
        if (old is not null && !isForced && !DocMark.IsIn(old, isPng)) {
            say(note with { State = DocState.Foreign });
        }
        else if (isCheck) {
            say(note with { State = old is null ? DocState.Missing : DocState.Outdated });
        }
        else if (MayWrite(target)) {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, picture);
            say(note);
        }
    }

    /// <summary>Tells of the pictures that lost their diagrams; after the last page.</summary>
    internal void Finish() {
        // Only a picture that was made here, and that no other page's diagram draws: then somebody wrote something between the two.
        foreach (DocNote lost in _lost) {
            if (!_drawn.ContainsKey(lost.Target!) && File.Exists(lost.Target) && DocMark.IsIn(File.ReadAllBytes(lost.Target), IsPng(lost.Target)))
                say(lost);
        }
    }
}
