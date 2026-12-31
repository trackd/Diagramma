using System.Diagnostics;
using System.Globalization;
using Diagramma.Mermaid;

namespace Diagramma.Editor;

/// <summary>
/// Reads a Mermaid source for an editor, changes it, and writes C# for it. The text is the only state: an edit takes a source and gives
/// a new one, in which whatever the edit does not touch stays as it was, comments and spacing included.
/// </summary>
/// <remarks>
/// No source and no edit makes it throw. It keeps the memory of the reader for the next call, so use one instance per thread at a time.
/// A source that is longer than its profile allows is refused, as it is when it is drawn.
/// </remarks>
/// <example><code>
/// string source = "flowchart LR\n%% Ask first\ncart[Cart] --&gt; paid{Paid?}";
///
/// using var editor = new DiagramEditor();
/// EditResult renamed = editor.Apply(source, DiagramEdit.Rename("cart", "Basket"));
/// EditResult added = editor.Apply(renamed.Source, DiagramEdit.Add("Ship it", from: "paid"));
/// Console.WriteLine(added.Source);
///
/// EditResult wrong = editor.Apply(source, DiagramEdit.Delete("nobody"));
/// Console.WriteLine($"{wrong.IsApplied}: {wrong.Error}");
/// </code></example>
public sealed class DiagramEditor : IDisposable {
    private readonly MermaidParserContext _reader = new();
    private readonly SecurityProfile _security;
    private bool _isDisposed;

    /// <summary>An editor under <see cref="SecurityProfile.Strict"/>, for sources of anybody.</summary>
    public DiagramEditor() : this(SecurityProfile.Strict) {
    }

    /// <summary>An editor under the profile that the diagrams are drawn with, so that it takes the same sources.</summary>
    /// <param name="security">The profile: <see cref="SecurityProfile.MaxSourceLength"/> is the longest source, and <see cref="GetFixes"/> draws with it.</param>
    public DiagramEditor(SecurityProfile security) {
        ArgumentNullException.ThrowIfNull(security);
        _security = security;
    }

    /// <summary>Gives the reader's memory back. After it, every other method throws an <see cref="ObjectDisposedException"/>.</summary>
    public void Dispose() {
        _isDisposed = true;
        _reader.Dispose();
    }

    /// <summary>Reads a source and lists its elements, groups and links, with their places in the text. One that cannot be read, or is too long, gives an empty model, whose <see cref="DiagramModel.Error"/> says why.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <returns>What is in the source.</returns>
    /// <example><code>
    /// using var editor = new DiagramEditor();
    /// DiagramModel model = editor.Read("flowchart LR\ncart[Cart] --&gt;|check out| paid{Paid?}");
    ///
    /// foreach (DiagramElement element in model.Elements)
    ///     Console.WriteLine($"{element.Id}: {element.Label}, a {element.Kind}, at {element.Span.Start}");
    /// foreach (DiagramLink link in model.Links)
    ///     Console.WriteLine($"{link.From} to {link.To}: {link.Label}");
    /// </code></example>
    public DiagramModel Read(string source) {
        Check(source);
        try {
            Limit(source);
            return DiagramModel.From(_reader.ParseReused(source));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return new DiagramModel(Refusal(exception, "This diagram cannot be read."));
        }
    }

    /// <summary>Makes one change. It is refused when the new source would have a mistake that the old one had not.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="edit">The change.</param>
    /// <returns>The new source, or why the change was refused.</returns>
    /// <example><code>
    /// string source = "flowchart LR\ncart[Cart] --&gt; pay[Pay]";
    /// using var editor = new DiagramEditor();
    /// EditResult result = editor.Apply(source, DiagramEdit.Rename("pay", "Pay by card"));
    /// Console.WriteLine(result.IsApplied ? result.Source : result.Error);
    /// </code></example>
    public EditResult Apply(string source, DiagramEdit edit) {
        Check(source);
        ArgumentNullException.ThrowIfNull(edit);
        EditRequest request = edit.Request;
        try {
            Limit(source);
            MermaidDocument document = _reader.ParseReused(source);
            int errors = Errors(document);
            (string changed, SourceSpan select) = Change(document, request);
            MermaidDocument after = _reader.ParseReused(changed);
            if (Errors(after) > errors) {
                throw new EditException(request is { Op: "add", Kind: "group" } && DiagramTypes.Name(DiagramTypes.Diagram(after)) == "class"
                    ? "A namespace needs a class: move one into a new group." : "Mermaid cannot read the diagram with this change.");
            }

            return new EditResult(changed, select);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return new EditResult(source, Refusal(exception, "This change cannot be made here."));
        }
    }

    /// <summary>
    /// Corrections for the mistakes of a source, for buttons beside their messages; none is made by itself. As <see cref="MermaidDiagram.GetFixes"/>, and
    /// also for what only the drawing finds, such as a layout that nobody knows. None for a source that is too long.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <returns>The corrections; empty when there are none.</returns>
    /// <example><code>
    /// string source = "flowchart LR\nsubgraph Shop\nCart --&gt; Pay";
    /// using var editor = new DiagramEditor();
    /// if (editor.GetFixes(source) is [var fix, ..])
    ///     Console.WriteLine(fix.Apply(source));
    /// </code></example>
    public IReadOnlyList<DiagnosticFix> GetFixes(string source) {
        Check(source);
        try {
            Limit(source);
            MermaidDocument document = _reader.ParseReused(source);
            if (Errors(document) == 0)
                _ = MermaidDiagram.TryArrange(document, out _, new PixelLayoutOptions { Security = _security, IncludeSource = false });
            return MermaidDiagram.GetFixes(document);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            _ = Refusal(exception);
            return [];
        }
    }

    /// <summary>
    /// What may be written at a place, while somebody types: types of diagram, keywords, settings and their values, shapes, lines, icons, and the ids that
    /// the diagram has. Nothing in a text or a comment, and nothing for a source that is too long.
    /// </summary>
    /// <param name="source">The Mermaid source as it is, with the word that is being typed.</param>
    /// <param name="position">The place of the caret.</param>
    /// <returns>The offers, and the part of the text that one of them replaces.</returns>
    /// <example><code>
    /// string source = "flowchart LR\nsub";
    /// using var editor = new DiagramEditor();
    /// foreach (Completion offer in editor.Complete(source, source.Length).Items)
    ///     Console.WriteLine($"{offer.Text}, a {offer.Kind}");
    /// </code></example>
    public CompletionList Complete(string source, int position) {
        Check(source);
        try {
            Limit(source);
            return new Completer(new SourceModel(_reader.ParseReused(source)), Math.Clamp(position, 0, source.Length)).Find();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            _ = Refusal(exception);
            return CompletionList.None;
        }
    }

    /// <summary>The id at a place, with all its uses, for <see cref="DiagramEdit.RenameId"/>; null where there is none.</summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="position">A place in it: in the id, or at one of its ends.</param>
    public DiagramId? FindId(string source, int position) {
        Check(source);
        try {
            Limit(source);
            return IdEdit.Find(new SourceModel(_reader.ParseReused(source)), Math.Clamp(position, 0, source.Length));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            _ = Refusal(exception);
            return null;
        }
    }

    /// <summary>
    /// The settings that the type of a diagram has, with the values that the source gives them. Lists and the theme's variables are left out; the title and
    /// the direction are no settings. None for a source that is too long. <see cref="DiagramEdit.SetSetting"/> changes one.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    public IReadOnlyList<DiagramSetting> GetSettings(string source) {
        Check(source);
        try {
            Limit(source);
            MermaidDocument document = _reader.ParseReused(source);
            if (document.Type is not { } type)
                return [];
            var written = new ConfigEdit(document);
            var settings = new List<DiagramSetting>();
            foreach (MermaidSetting setting in MermaidNames.GetSettings(type)) {
                if (setting.Type != MermaidSettingType.List)
                    settings.Add(new(setting, written.Read(setting.Key)));
            }
            return settings;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            _ = Refusal(exception);
            return [];
        }
    }

    /// <summary>
    /// Writes a C# program that builds the same diagram. A type without a builder gets one that draws the source.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <returns>The program.</returns>
    /// <example><code>
    /// using var editor = new DiagramEditor();
    /// CSharpProgram program = editor.WriteCSharp("pie\n\"Paid\" : 42\n\"Open\" : 8");
    /// Console.WriteLine(program.Code);
    /// </code></example>
    public CSharpProgram WriteCSharp(string source) {
        Check(source);
        var code = new CSharpCode();
        string program = "";
        try {
            Limit(source);
            MermaidDocument document = _reader.ParseReused(source);
            if (DiagramTypes.Name(DiagramTypes.Diagram(document)).Length > 0 && Errors(document) == 0)
                program = CSharpDiagram.Write(document, code);
            else
                code.Note("Mermaid cannot read the diagram as it is; its messages say why.");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            code.Note(Refusal(exception, "The C# for this diagram could not be written."));
        }
        return new CSharpProgram(program, code.Notes.AsReadOnly());
    }

    private (string Source, SourceSpan Select) Change(MermaidDocument document, EditRequest request) {
        if (request.Op == "config") {
            var config = new ConfigEdit(document);
            config.Set(request.Key ?? "", request.Value);
            return config.Finish();
        }
        if (request.Op == "setting") {
            string key = request.Key ?? "", value = request.Value?.Trim() ?? "";
            if (value.Length > 0)
                DiagramSetting.Check(document.Type, key, value);
            int remarks = document.Diagnostics.Length;
            var config = new ConfigEdit(document);
            config.Set(key, value);
            (string made, SourceSpan at) = config.Finish();
            if (value.Length > 0 && _reader.ParseReused(made).Diagnostics.Length > remarks)
                throw new EditException($"“{key}” does not take this value.");
            return (made, at);
        }
        if (request.Op == "configs") {
            var config = new ConfigEdit(document);
            config.AddBelow(request.Value ?? "");
            return config.Finish();
        }
        var model = new SourceModel(document);
        if (request.Op == "renameId") {
            string named = IdEdit.Apply(model, Math.Clamp(request.Index, 0, document.Source.Length), request.Id ?? "", source => new SourceModel(_reader.ParseReused(source)));
            return (named, new(Math.Clamp(request.Index, 0, named.Length), 0));
        }
        if (!model.HasLinks && model.Editable)
            return ItemEdit.Run(model, request, _reader.ParseReused, Errors);
        if (request is { Op: "group", Label: { } title } && (string.IsNullOrEmpty(request.Group) || !model.TryFindGroup(request.Group, out _))) {
            // A new group: it is made first, and found by its place.
            (string made, SourceSpan name) = Run(model, new("add") { Kind = "group", Label = title, Id = request.Group });
            model = new SourceModel(_reader.ParseReused(made));
            Element? group = null;
            foreach (Element known in model.Groups) {
                if (known.Span.Start <= name.Start && name.Start < known.Span.End)
                    group = known;
            }
            request = request with { Group = group?.Id };
        }
        return Run(model, request);

        static (string Source, SourceSpan Select) Run(SourceModel model, EditRequest request) {
            var work = SourceEdit.For(model);
            work.Run(request);
            return work.Finish();
        }
    }

    /// <summary>
    /// Takes over settings that were kept beside a source, such as those of a Mermaid Live link, into its front matter. A setting that the source
    /// has itself stays as it is there, as Mermaid reads it.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    /// <param name="settings">Each setting's name, with dots for nested ones (<c>flowchart.curve</c>), and its value.</param>
    /// <returns>The new source; <see cref="EditResult.LeftOut"/> has the settings that Mermaid does not take from a diagram's text.</returns>
    /// <example><code>
    /// using var editor = new DiagramEditor();
    /// var settings = new Dictionary&lt;string, string&gt; { ["theme"] = "dark", ["flowchart.curve"] = "linear" };
    /// EditResult result = editor.MergeSettings("flowchart LR\nCart --&gt; Pay", settings);
    /// Console.WriteLine(result.Source);
    /// </code></example>
    public EditResult MergeSettings(string source, IEnumerable<KeyValuePair<string, string>> settings) {
        Check(source);
        ArgumentNullException.ThrowIfNull(settings);
        var leftOut = new List<string>();
        string changed = source;
        try {
            Limit(source);
            // The settings are somebody else's: each is tried by itself in a small diagram, and only one that is read without a remark is written.
            var known = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> setting in settings) {
                if (known.Count < MaxSettings && setting.Value.Length <= MaxSettingLength && setting.Key is not ("title" or "displayMode")
                    && With(_reader.ParseReused(Probe), setting) is { } tried && _reader.ParseReused(tried).Diagnostics.IsEmpty) {
                    known.Add(setting);
                }
                else {
                    leftOut.Add(setting.Key);
                }
            }
            MermaidDocument document = _reader.ParseReused(changed);
            int errors = Errors(document);
            foreach (KeyValuePair<string, string> setting in known) {
                if (new ConfigEdit(document).Read(setting.Key).Length > 0)
                    continue;
                if (With(document, setting) is { } next && next.Length <= MaxLength && Errors(document = _reader.ParseReused(next)) <= errors) {
                    changed = next;
                    continue;
                }
                leftOut.Add(setting.Key);
                document = _reader.ParseReused(changed);
            }
            return new EditResult(changed, default(SourceSpan)) { LeftOut = leftOut.AsReadOnly() };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return new EditResult(source, Refusal(exception, "These settings cannot be read."));
        }
    }

    // A diagram has a handful; the source is read again for each.
    private const int MaxSettings = 100, MaxSettingLength = 1000;

    private const string Probe = "flowchart LR\na\n";

    private static string? With(MermaidDocument document, KeyValuePair<string, string> setting) {
        if (string.IsNullOrWhiteSpace(setting.Value))
            return null;
        try {
            var config = new ConfigEdit(document);
            config.Set(setting.Key, setting.Value);
            return config.Finish().Source;
        }
        catch (EditException) {
            return null;
        }
    }

    private int MaxLength => _security.MaxSourceLength is > 0 and var most ? most : int.MaxValue;

    private void Check(string source) {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(source);
    }

    /// <summary>What is too long to draw is too long to change.</summary>
    private void Limit(string source) {
        if (source.Length > MaxLength)
            throw new EditException(string.Create(CultureInfo.InvariantCulture, $"The source is longer than the {MaxLength} characters that this editor takes."));
    }

    /// <summary>What to say of an exception. One that is neither a refusal nor a limit of the reader is a defect here, which a debug build shows.</summary>
    private static string Refusal(Exception exception, string otherwise = "") {
        if (exception is EditException)
            return exception.Message;
        Debug.Assert(exception is MermaidException, exception.ToString());
        return otherwise;
    }

    private static int Errors(MermaidDocument document) {
        int count = 0;
        foreach (Diagnostic diagnostic in document.Diagnostics)
            count += diagnostic.Severity == DiagnosticSeverity.Error ? 1 : 0;
        return count;
    }
}
