using System.Buffers;

namespace Diagramma.Mermaid;

/// <summary>Builds a tree of folders and files. Start with <see cref="MermaidDiagram.TreeView"/>.</summary>
/// <remarks>
/// Nothing refers to a file, so every call adds one, also when there is one with the same name. To go on with a folder later, keep
/// the builder that <see cref="InFolder"/> returns.
/// </remarks>
/// <example><code>
/// var files = MermaidDiagram.TreeView()
///     .Folder("src", src =&gt; src.Files("index.ts", "app.ts"))
///     .File("README.md");
/// Console.WriteLine(files.ToMermaid());
/// </code></example>
public sealed class TreeViewBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, indentNests: true);
    private static readonly SearchValues<char> s_iconLetters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");
    private readonly TreeViewBuilder _tree;
    private List<TreeViewBuilder?>? _folders;

    internal TreeViewBuilder() : base("treeView-beta\n", s_syntax) => _tree = this;

    private TreeViewBuilder(TreeViewBuilder tree, int container) : base(tree.Source) {
        _tree = tree;
        Container = container;
    }

    /// <summary>Adds a file, or anything else that holds nothing.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="description">What stands behind it, in grey; nothing when left out.</param>
    /// <param name="icon">Its icon, <c>name</c> or <c>pack:name</c>; the one for its ending when left out.</param>
    /// <param name="highlight">Whether its line is marked.</param>
    public TreeViewBuilder File(string name, string? description = null, string? icon = null, bool highlight = false) {
        Check(name, icon);
        Write(Source.Containers.Line(Container), name, isFolder: false, description, icon, highlight);
        return this;
    }

    /// <summary>Adds a file for each name.</summary>
    /// <param name="names">Their names.</param>
    public TreeViewBuilder Files(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            File(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Files(ReadOnlySpan{string})"/>
    public TreeViewBuilder Files(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Files(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a folder or a file for each item, and what stands in the folders.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item.</param>
    /// <param name="children">What stands in an item, which makes it a folder, or null for a file.</param>
    /// <param name="description">What stands behind the name, or null.</param>
    public TreeViewBuilder Entries<T>(IEnumerable<T> items, Func<T, string> name, Func<T, IEnumerable<T>?>? children = null, Func<T, string?>? description = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items) {
            if (children?.Invoke(item) is { } below)
                InFolder(name(item), description?.Invoke(item)).Entries(below, name, children, description);
            else
                File(name(item), description?.Invoke(item));
        }
        return this;
    }

    /// <summary>Adds a folder.</summary>
    /// <param name="name">Its name, without a slash.</param>
    /// <param name="content">Adds what stands in it.</param>
    /// <param name="description">What stands behind it, in grey; nothing when left out.</param>
    /// <param name="icon">Its icon, <c>name</c> or <c>pack:name</c>; the one for folders when left out.</param>
    /// <param name="highlight">Whether its line is marked.</param>
    public TreeViewBuilder Folder(string name, Action<TreeViewBuilder> content, string? description = null, string? icon = null, bool highlight = false) {
        ArgumentNullException.ThrowIfNull(content);
        content(InFolder(name, description, icon, highlight));
        return this;
    }

    /// <summary>Adds a folder and returns its builder, for what is added to it in a loop or later.</summary>
    /// <param name="name">Its name, without a slash.</param>
    /// <param name="description">What stands behind it, in grey; nothing when left out.</param>
    /// <param name="icon">Its icon, <c>name</c> or <c>pack:name</c>; the one for folders when left out.</param>
    /// <param name="highlight">Whether its line is marked.</param>
    public TreeViewBuilder InFolder(string name, string? description = null, string? icon = null, bool highlight = false) => Open(name, isFolder: true, description, icon, highlight);

    /// <summary>Adds an entry with others below it that is no folder, such as a chapter.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="content">Adds what stands below it.</param>
    /// <param name="description">What stands behind it, in grey; nothing when left out.</param>
    /// <param name="icon">Its icon, <c>name</c> or <c>pack:name</c>; the one for files when left out.</param>
    /// <param name="highlight">Whether its line is marked.</param>
    public TreeViewBuilder Entry(string name, Action<TreeViewBuilder> content, string? description = null, string? icon = null, bool highlight = false) {
        ArgumentNullException.ThrowIfNull(content);
        content(InEntry(name, description, icon, highlight));
        return this;
    }

    /// <summary>Adds an entry with others below it that is no folder, and returns its builder.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="description">What stands behind it, in grey; nothing when left out.</param>
    /// <param name="icon">Its icon, <c>name</c> or <c>pack:name</c>; the one for files when left out.</param>
    /// <param name="highlight">Whether its line is marked.</param>
    public TreeViewBuilder InEntry(string name, string? description = null, string? icon = null, bool highlight = false) => Open(name, isFolder: false, description, icon, highlight);

    private TreeViewBuilder Open(string name, bool isFolder, string? description, string? icon, bool highlight) {
        Check(name, icon);
        int entry = Source.Containers.Add(Container, name);
        Write(Source.Elements, name, isFolder, description, icon, highlight);
        Source.Containers.EndHead();
        return BuilderParts.Open(ref _tree._folders, _tree, entry, static (tree, part) => new TreeViewBuilder(tree, part));
    }

    private static void Check(string name, string? icon) {
        ArgumentNullException.ThrowIfNull(name);
        if (icon is null)
            return;
        ReadOnlySpan<char> rest = icon;
        if (rest.IndexOf(':') is > 0 and int colon && colon < icon.Length - 1)
            rest = string.Concat(rest[..colon], rest[(colon + 1)..]);
        if (rest.IsEmpty || rest.ContainsAnyExcept(s_iconLetters))
            throw new ArgumentException($"'{ControlText.Visible(icon)}' names no icon. Write 'name' or 'pack:name'.", nameof(icon));
    }

    private static void Write(SourceText output, string name, bool isFolder, string? description, string? icon, bool highlight) {
        output.Write('"');
        SourceWriter.Required(output, name, TextPlace.TreeView);
        output.Write(isFolder ? "/\"" : "\"");
        if (highlight)
            output.Write(" :::highlight");
        if (icon is not null) {
            output.Write(" icon(");
            output.Write(icon);
            output.Write(')');
        }
        if (!string.IsNullOrWhiteSpace(description)) {
            output.Write(" ## ");
            SourceWriter.Text(output, description, TextPlace.Pie);
        }
        output.Write('\n');
    }
}
