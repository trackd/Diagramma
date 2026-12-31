namespace Diagramma.Mermaid;

/// <summary>How urgent a card of a Kanban board is, which colours its edge.</summary>
public enum KanbanPriority : byte {
    /// <summary>Not said.</summary>
    None,
    /// <summary>Very low.</summary>
    VeryLow,
    /// <summary>Low.</summary>
    Low,
    /// <summary>Between low and high, which Mermaid draws without a colour.</summary>
    Medium,
    /// <summary>High.</summary>
    High,
    /// <summary>Very high.</summary>
    VeryHigh,
}

/// <summary>Builds a Kanban board: cards in columns. Start with <see cref="MermaidDiagram.Kanban"/>.</summary>
/// <remarks>Columns and cards are known by their name, which no two of them share.</remarks>
/// <example><code>
/// var board = MermaidDiagram.Kanban()
///     .Column("To do", todo =&gt; todo.Cards("Write", "Test"))
///     .Columns("Doing", "Done");
/// Console.WriteLine(board.ToMermaid());
/// </code></example>
public sealed class KanbanBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(indentNests: true, words: ["kanban"]);
    private List<KanbanColumnBuilder?>? _columns;

    internal KanbanBuilder() : base("kanban\n", s_syntax) { }

    /// <summary>Adds a column, or goes on with the one that has this name.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <param name="cards">Adds its cards.</param>
    public KanbanBuilder Column(string name, Action<KanbanColumnBuilder> cards) => Column(name, default, cards);

    /// <summary>Adds a column that does not show its name, or goes on with the one that has this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">What it shows.</param>
    /// <param name="cards">Adds its cards.</param>
    public KanbanBuilder Column(string name, MermaidLabel label, Action<KanbanColumnBuilder> cards) {
        ArgumentNullException.ThrowIfNull(cards);
        cards(InColumn(name, label));
        return this;
    }

    /// <summary>Adds columns without cards, or none for those that are there.</summary>
    /// <param name="names">Their names, which are also what they show.</param>
    public KanbanBuilder Columns(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            InColumn(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Columns(ReadOnlySpan{string})"/>
    public KanbanBuilder Columns(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Columns(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a column for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's column.</param>
    /// <param name="cards">Adds the cards of an item's column.</param>
    public KanbanBuilder Columns<T>(IEnumerable<T> items, Func<T, string> name, Action<KanbanColumnBuilder, T> cards) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(cards);
        foreach (T item in items)
            cards(InColumn(name(item)), item);
        return this;
    }

    /// <summary>The builder of a column, which is added if there is none with this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">A card has this name, or the column shows something else.</exception>
    public KanbanColumnBuilder InColumn(string name, MermaidLabel label = default) {
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, 0, "column", name, label.Text, label.IsMarkdown, direction: null);
        }
        else {
            entry = ref Source.Names.Declare(name);
            string shown = label.Text ?? name;
            entry.Number = Source.Containers.Add(0, shown, label.IsMarkdown);
            WriteItem(Source.Elements, entry.Id!, shown, label.IsMarkdown);
            Source.Elements.Write('\n');
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _columns, this, entry.Number, static (board, part) => new KanbanColumnBuilder(board.Source, part));
    }

    internal static void WriteItem(SourceText output, string id, string label, bool isMarkdown) {
        output.Write(id);
        output.Write('[');
        SourceWriter.Quoted(output, label, isMarkdown, TextPlace.Item);
        output.Write(']');
    }
}

/// <summary>Builds a column of a Kanban board. <see cref="KanbanBuilder.InColumn"/> returns it.</summary>
public sealed class KanbanColumnBuilder : MermaidBuilder {
    internal KanbanColumnBuilder(MermaidSource source, int container) : base(source) {
        Container = container;
    }

    /// <summary>Adds a card.</summary>
    /// <param name="name">Its name, which no other card or column has.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="assigned">Who works on it.</param>
    /// <param name="ticket">The number of its ticket. The setting <c>ticketBaseUrl</c> makes a link of it.</param>
    /// <param name="priority">How urgent it is.</param>
    /// <exception cref="ArgumentException">There is a card or a column with this name already.</exception>
    public KanbanColumnBuilder Card(string name, MermaidLabel label = default, string? assigned = null, string? ticket = null, KanbanPriority priority = KanbanPriority.None) {
        string? urgent = priority switch {
            KanbanPriority.None => null,
            KanbanPriority.VeryLow => "Very Low",
            KanbanPriority.Low => "Low",
            KanbanPriority.Medium => "Medium",
            KanbanPriority.High => "High",
            KanbanPriority.VeryHigh => "Very High",
            _ => throw new ArgumentOutOfRangeException(nameof(priority)),
        };
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        KanbanBuilder.WriteItem(output, id, label.Text ?? name, label.IsMarkdown);
        bool any = false;
        Detail(output, ref any, "assigned", assigned);
        Detail(output, ref any, "ticket", ticket);
        Detail(output, ref any, "priority", urgent);
        output.Write(any ? " }\n" : "\n");
        return this;
    }

    /// <summary>Adds a card for each name.</summary>
    /// <param name="names">Their names, which are also what they show.</param>
    public KanbanColumnBuilder Cards(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Card(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Cards(ReadOnlySpan{string})"/>
    public KanbanColumnBuilder Cards(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Cards(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a card for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's card.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="assigned">Who works on it, or null.</param>
    /// <param name="ticket">The number of its ticket, or null.</param>
    /// <param name="priority">How urgent it is.</param>
    public KanbanColumnBuilder Cards<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? assigned = null,
        Func<T, string?>? ticket = null, Func<T, KanbanPriority>? priority = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Card(name(item), label?.Invoke(item), assigned?.Invoke(item), ticket?.Invoke(item), priority?.Invoke(item) ?? KanbanPriority.None);
        return this;
    }

    private static void Detail(SourceText output, ref bool any, string key, string? value) {
        if (string.IsNullOrWhiteSpace(value))
            return;
        output.Write(any ? ", " : "@{ ");
        output.Write(key);
        output.Write(": ");
        SourceWriter.Quoted(output, value, isMarkdown: false, TextPlace.Item);
        any = true;
    }
}
