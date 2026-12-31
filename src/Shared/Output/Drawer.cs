using System.Globalization;
using Diagramma.Editor;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Shared.Output;

/// <summary>What is made of a diagram.</summary>
internal enum Format { Svg, Png, Text, Sixel, Kitty, ITerm2, Mermaid }

/// <summary>A finished drawing.</summary>
/// <param name="Bytes">The file, or what the terminal gets.</param>
/// <param name="Title">The diagram's accessible title.</param>
/// <param name="Description">The diagram's accessible description.</param>
internal sealed record Drawing(byte[] Bytes, string? Title, string? Description);

/// <summary>What is wrong in a diagram.</summary>
/// <param name="File">Where it stands.</param>
/// <param name="Line">Its line there, from 1; 0 where there is none.</param>
/// <param name="Column">Its column there, from 1.</param>
/// <param name="IsError">Whether nothing is drawn because of it.</param>
/// <param name="Code">Such as <c>DGM102</c>; null for what is no mistake in the text.</param>
/// <param name="Message">What it is, for people, on one line.</param>
internal sealed record Finding(string File, int Line, int Column, bool IsError, string? Code, string Message) {
    /// <summary>As compilers write it, which build servers read: <c>file(line,column): error DGM102: text</c>.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{File}{(Line == 0 ? "" : $"({Line},{Column})")}: {(IsError ? "error" : "warning")}{(Code is null ? "" : " " + Code)}: {Message}");
}

/// <summary>How diagrams are drawn; all of a run with the same.</summary>
internal sealed record DrawSettings {
    internal PixelLayoutOptions Layout { get; init; } = new();
    internal CellCharset? Charset { get; init; }
    /// <summary>The columns of a text drawing.</summary>
    internal int? Columns { get; init; }
    internal int? Scale { get; init; }
    /// <summary>What the longest side of a PNG may have, in pixels.</summary>
    internal int? Size { get; init; }
    /// <summary>The terminal that a picture is for, when it has said how large its characters are.</summary>
    internal TerminalPicture? Terminal { get; init; }
    internal string? SvgId { get; init; }
    /// <summary>Mermaid's configuration, for what a diagram does not say itself.</summary>
    internal string? Config { get; init; }
    internal string? ConfigFile { get; init; }
}

/// <summary>Draws diagrams and says what is wrong with them.</summary>
internal sealed class Drawer(DrawSettings settings, Action<Finding> say) : IDisposable {
    private readonly ImageRenderer _renderer = new();
    private readonly DiagramEditor _editor = new();
    private readonly HashSet<string> _said = [];

    internal Drawer(DrawSettings settings, TextWriter error) : this(settings, found => error.WriteLine(found.ToString())) { }

    /// <summary>The drawing, or null after messages about what is wrong.</summary>
    internal Drawing? Draw(SourceText source, Format format, CancellationToken stop = default) {
        if (format == Format.Mermaid)
            return new(Encoding.UTF8.GetBytes(source.Text), null, null);
        if (source.Before is not null)
            return Changes(source, format, stop);
        if (Configured(source) is not { } text)
            return null;
        try {
            if (settings.Layout.Security is { MaxSourceLength: > 0 } security && text.Length > security.MaxSourceLength)
                _ = MermaidDiagram.Arrange(text, settings.Layout, stop); // refused, and not even read
            using var context = new MermaidParserContext();
            // A document of its own: what the drawing finds is added to it.
            MermaidDocument document = context.ParseReused(text);
            Drawing? drawing = format == Format.Text ? Characters(document, stop) : Picture(document, format, stop);
            bool failed = Tell(source, text, document.Diagnostics, drawing is null);
            if (drawing is null && !failed)
                Fail(source, "This diagram cannot be drawn.");
            return failed ? null : drawing;
        }
        catch (MermaidException exception) {
            if (!Tell(source, text, exception.Diagnostics.ToArray(), true))
                Fail(source, exception.ShortMessage);
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException) {
            // The library's own limits on the size of a picture.
            Fail(source, exception.Message);
            return null;
        }
    }

    /// <summary>The diagram's text with the settings of the run; null after a message.</summary>
    private string? Configured(SourceText source) {
        if (settings.Config is not { } config)
            return source.Text;
        EditResult changed = _editor.Apply(source.Text, DiagramEdit.MergeSettings(config));
        if (changed.IsApplied)
            return changed.Source;
        Fail(source, changed.Error);
        return null;
    }

    /// <summary>What changed since the older version of a diagram; null after messages about what is wrong in one of them.</summary>
    internal DiagramComparison? Compare(SourceText source, string? before = null, string? after = null) {
        SourceText older = source.Before!;
        (before, after) = (before ?? older.Text, after ?? source.Text);
        try {
            return MermaidDiagram.Compare(before, after, settings.Layout.Security);
        }
        catch (MermaidException exception) {
            // It is about the first of the two with a mistake.
            bool isOlder = IsRefused(before);
            if (!Tell(isOlder ? older : source, isOlder ? before : after, exception.Diagnostics.ToArray(), true))
                Fail(isOlder ? older : source, exception.ShortMessage);
        }
        catch (ArgumentException) {
            Fail(source, $"This is another type of diagram than '{older.Name}'. Only two of one type can be compared.");
        }
        return null;
    }

    private bool IsRefused(string text) {
        try {
            _ = MermaidDiagram.Compare(text, text, settings.Layout.Security);
            return false;
        }
        catch (MermaidException) {
            return true;
        }
    }

    private Drawing? Changes(SourceText source, Format format, CancellationToken stop) {
        if (Configured(source.Before!) is not { } before || Configured(source) is not { } after || Compare(source, before, after) is not { } comparison)
            return null;
        try {
            Drawing drawing;
            if (format == Format.Text) {
                string text = comparison.ToText(settings.Columns, settings.Charset, new TextLayoutOptions { Security = settings.Layout.Security }, stop);
                drawing = new(Encoding.UTF8.GetBytes(text.TrimEnd('\n') + "\n"), null, null);
            }
            else {
                drawing = Picture(comparison.Arrange(layout: settings.Layout with { ForPicture = format != Format.Svg }, cancellationToken: stop), format, stop);
            }

            if (!comparison.ShowsRemovedParts) {
                string[] gone = [.. comparison.Changes.Where(static change => change is { Kind: DiagramChangeKind.Removed, Part: not DiagramPartKind.Member }).Select(static change => change.Name)];
                say(new(source.Name, 0, 0, false, null, Names.Clean($"What was removed is not in the picture: {string.Join("; ", gone.Take(10))}{(gone.Length > 10 ? $"; and {gone.Length - 10} more" : "")}")));
            }
            return drawing;
        }
        catch (MermaidException exception) {
            if (!Tell(source, after, exception.Diagnostics.ToArray(), true))
                Fail(source, exception.ShortMessage);
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException) {
            Fail(source, exception.Message);
            return null;
        }
    }

    private Drawing? Characters(MermaidDocument document, CancellationToken stop) {
        var options = new TextLayoutOptions { Security = settings.Layout.Security };
        if (settings.Columns is { } columns)
            options = options with { Width = columns };
        return MermaidDiagram.TryArrangeText(document, out TextScene? scene, options, stop)
            ? new(Encoding.UTF8.GetBytes((settings.Charset is { } charset ? scene.ToText(charset) : scene.ToText()).TrimEnd('\n') + "\n"), scene.AccessibleTitle, scene.AccessibleDescription) : null;
    }

    private Drawing? Picture(MermaidDocument document, Format format, CancellationToken stop) =>
        MermaidDiagram.TryArrange(document, out PixelScene? scene, settings.Layout with { ForPicture = format != Format.Svg }, stop) ? Picture(scene, format, stop) : null;

    private Drawing Picture(PixelScene scene, Format format, CancellationToken stop) {
        int scale = settings.Scale ?? (settings.Size is { } size && scene.CanRasterize(out int width, out int height) ? Math.Clamp(size / Math.Max(1, Math.Max(width, height)), 1, 8) : settings.Terminal?.Scale ?? 1);
        (int cellWidth, int cellHeight) = (settings.Terminal ?? default).Cell;
        var options = new ImageOptions { Raster = new() { Scale = scale, CellWidth = cellWidth, CellHeight = cellHeight }, Security = settings.Layout.Security, Svg = new() { IdPrefix = settings.SvgId } };
        byte[] bytes = format switch {
            Format.Svg => Encoding.UTF8.GetBytes(_renderer.RenderSvg(scene, options, stop)),
            Format.Png => _renderer.RenderPng(scene, options, stop),
            Format.Sixel => Terminal(ImageProtocol.Sixel),
            Format.Kitty => Terminal(ImageProtocol.Kitty),
            Format.ITerm2 => Terminal(ImageProtocol.ITerm2),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
        return new(bytes, scene.AccessibleTitle, scene.AccessibleDescription);

        byte[] Terminal(ImageProtocol protocol) {
            return Encoding.UTF8.GetBytes(_renderer.RenderTerminal(scene, options with { Protocol = protocol }, stop) + "\n");
        }
    }

    /// <summary>Writes the messages; true when one of them is an error.</summary>
    private bool Tell(SourceText source, string drawn, ReadOnlySpan<Diagnostic> found, bool isRefused) {
        bool failed = false;
        foreach (Diagnostic diagnostic in found) {
            failed |= diagnostic.Severity == DiagnosticSeverity.Error;
            if (diagnostic.Severity == DiagnosticSeverity.Info || (diagnostic.Severity == DiagnosticSeverity.Warning && source.IsGenerated)
                || (diagnostic.Code == DiagnosticCode.CellsTooWide && settings.Columns is null)) { // nobody asked for a width
                continue;
            }

            var finding = new Finding(settings.ConfigFile ?? source.Name, 0, 0, diagnostic.Severity == DiagnosticSeverity.Error,
                string.Create(CultureInfo.InvariantCulture, $"DGM{(int)diagnostic.Code}"), diagnostic.Message);
            if (Own(source.Text, drawn, diagnostic.Span.Start) is { } offset) {
                (int line, int column) = source.Place(offset);
                say(finding with { File = source.Name, Line = line, Column = column });
            }
            else if (_said.Add(finding.ToString())) {
                say(finding);
            }
        }
        return failed && isRefused;
    }

    /// <summary>The place in the diagram's own text; null when it stands in the settings that were written into it.</summary>
    private static int? Own(string own, string drawn, int offset) {
        if (ReferenceEquals(own, drawn))
            return offset;
        int same = own.AsSpan().CommonPrefixLength(drawn);
        if (offset < same)
            return offset;
        int tail = 0;
        while (tail < own.Length - same && own[^(tail + 1)] == drawn[^(tail + 1)])
            tail++;
        return offset >= drawn.Length - tail ? own.Length - (drawn.Length - offset) : null;
    }

    private void Fail(SourceText source, string message) {
        (int line, int column) = source.Place(0);
        say(new(source.Name, line, column, true, null, Names.Clean(message)));
    }

    public void Dispose() => _editor.Dispose();
}
