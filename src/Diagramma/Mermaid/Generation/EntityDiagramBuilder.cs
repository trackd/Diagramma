using Diagramma.Mermaid.Diagrams.Entity;

namespace Diagramma.Mermaid;

/// <summary>Builds an entity relationship diagram: entities with their fields, and how they relate. Start with <see cref="MermaidDiagram.EntityDiagram"/>.</summary>
/// <remarks>Entities are known by their name. A relationship may come before the entities it names.</remarks>
/// <example><code>
/// var tables = MermaidDiagram.EntityDiagram()
///     .Entity("Customer", customer =&gt; customer.PrimaryKey("id", "int"))
///     .Entity("Order")
///     .OneToMany("Customer", "Order", "places");
/// Console.WriteLine(tables.ToMermaid());
/// </code></example>
public sealed partial class EntityDiagramBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "}\n", namesAreIds: false);

    private readonly DiagramDirection _direction;

    internal EntityDiagramBuilder(DiagramDirection direction) : base("erDiagram\n", s_syntax) {
        _direction = direction;
        Start();
    }

    /// <summary>Adds an entity without fields.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <exception cref="ArgumentException">There is an entity with this name already.</exception>
    public EntityDiagramBuilder Entity(string name) {
        Declare(name);
        SourceText output = Source.Containers.Line(0);
        WriteName(output, name);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds an entity with the fields that <paramref name="fields"/> adds.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <param name="fields">Adds the fields.</param>
    /// <exception cref="ArgumentException">There is an entity with this name already.</exception>
    public EntityDiagramBuilder Entity(string name, Action<EntityBuilder> fields) {
        ArgumentNullException.ThrowIfNull(fields);
        fields(Open(name));
        return this;
    }

    /// <summary>Adds an entity for each item.</summary>
    /// <param name="items">The items, for example the tables of a schema.</param>
    /// <param name="name">The name of an item's entity.</param>
    /// <param name="fields">Adds its fields.</param>
    public EntityDiagramBuilder Entities<T>(IEnumerable<T> items, Func<T, string> name, Action<EntityBuilder, T> fields) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(fields);
        foreach (T item in items)
            fields(Open(name(item)), item);
        return this;
    }

    /// <summary>Relates one of an entity to one of another.</summary>
    /// <param name="from">The name of the first entity.</param>
    /// <param name="to">The name of the other entity.</param>
    /// <param name="label">What the relationship is called, read from the first to the other.</param>
    public EntityDiagramBuilder OneToOne(string from, string to, string label) => Relation(from, EntityCardinality.ExactlyOne, to, EntityCardinality.ExactlyOne, label);

    /// <summary>Relates one of an entity to any number of another.</summary>
    /// <inheritdoc cref="OneToOne"/>
    public EntityDiagramBuilder OneToMany(string from, string to, string label) => Relation(from, EntityCardinality.ExactlyOne, to, EntityCardinality.ZeroOrMore, label);

    /// <summary>Relates any number of an entity to one of another.</summary>
    /// <inheritdoc cref="OneToOne"/>
    public EntityDiagramBuilder ManyToOne(string from, string to, string label) => Relation(from, EntityCardinality.ZeroOrMore, to, EntityCardinality.ExactlyOne, label);

    /// <summary>Relates any number of an entity to any number of another.</summary>
    /// <inheritdoc cref="OneToOne"/>
    public EntityDiagramBuilder ManyToMany(string from, string to, string label) => Relation(from, EntityCardinality.ZeroOrMore, to, EntityCardinality.ZeroOrMore, label);

    /// <summary>Adds a one-to-many relationship for each item, for example for each foreign key.</summary>
    /// <param name="items">The items.</param>
    /// <param name="one">The name of the entity there is one of, such as the table a foreign key points to.</param>
    /// <param name="many">The name of the entity there are many of, such as the table that has the foreign key.</param>
    /// <param name="label">What the relationship is called.</param>
    public EntityDiagramBuilder OneToMany<T>(IEnumerable<T> items, Func<T, string> one, Func<T, string> many, Func<T, string> label) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(many);
        ArgumentNullException.ThrowIfNull(label);
        foreach (T item in items)
            OneToMany(one(item), many(item), label(item));
        return this;
    }

    /// <summary>Relates two entities in any way.</summary>
    /// <param name="from">The name of the first entity.</param>
    /// <param name="fromCardinality">How many there can be of the first.</param>
    /// <param name="to">The name of the other entity.</param>
    /// <param name="toCardinality">How many there can be of the other.</param>
    /// <param name="label">What the relationship is called, read from the first to the other.</param>
    /// <param name="identifying">Whether one is needed to identify the other. If not, the line is dashed.</param>
    public EntityDiagramBuilder Relation(string from, EntityCardinality fromCardinality, string to, EntityCardinality toCardinality, string label, bool identifying = true) {
        ArgumentNullException.ThrowIfNull(label);
        string left = fromCardinality switch {
            EntityCardinality.ExactlyOne => " ||",
            EntityCardinality.ZeroOrOne => " |o",
            EntityCardinality.ZeroOrMore => " }o",
            EntityCardinality.OneOrMore => " }|",
            _ => throw new ArgumentOutOfRangeException(nameof(fromCardinality)),
        };
        string right = toCardinality switch {
            EntityCardinality.ExactlyOne => "|| ",
            EntityCardinality.ZeroOrOne => "o| ",
            EntityCardinality.ZeroOrMore => "o{ ",
            EntityCardinality.OneOrMore => "|{ ",
            _ => throw new ArgumentOutOfRangeException(nameof(toCardinality)),
        };
        _ = Source.Names.Use(from);
        _ = Source.Names.Use(to);
        SourceText output = Source.Steps;
        WriteName(output, from);
        output.Write(left);
        output.Write(identifying ? "--" : "..");
        output.Write(right);
        WriteName(output, to);
        output.Write(" : ");
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Entity);
        output.Write('\n');
        return this;
    }

    internal void AddField(int entity, string name, string type, EntityKeys keys, string? comment) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)keys, (int)(EntityKeys.Primary | EntityKeys.Foreign | EntityKeys.Unique), nameof(keys));
        SourceText output = Source.Containers.Line(entity);
        WriteWord(output, type);
        output.Write(' ');
        WriteWord(output, name);
        char separator = ' ';
        WriteKey(output, keys, EntityKeys.Primary, "PK", ref separator);
        WriteKey(output, keys, EntityKeys.Foreign, "FK", ref separator);
        WriteKey(output, keys, EntityKeys.Unique, "UK", ref separator);
        if (!string.IsNullOrEmpty(comment)) {
            output.Write(' ');
            SourceWriter.Quoted(output, comment, isMarkdown: false, TextPlace.Entity);
        }
        output.Write('\n');
    }

    private protected override string Missing => "with Entity.";

    private protected override void Start() {
        if (_direction == DiagramDirection.TopToBottom)
            return;
        Source.Elements.Write("direction ");
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private void Declare(string name) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _ = Source.Names.Declare(name);
    }

    private EntityBuilder Open(string name) {
        Declare(name);
        int entity = Source.Containers.Add(0, name);
        WriteName(Source.Elements, name);
        Source.Elements.Write(" {\n");
        Source.Containers.EndHead();
        return new(this, entity);
    }

    /// <summary>The name in quotes, which makes any text a name and no word a keyword.</summary>
    private static void WriteName(SourceText output, string name) => SourceWriter.Quoted(output, name, isMarkdown: false, TextPlace.Entity);

    private static void WriteKey(SourceText output, EntityKeys keys, EntityKeys key, string name, ref char separator) {
        if ((keys & key) == 0)
            return;
        output.Write(separator);
        output.Write(name);
        separator = ',';
    }

    /// <summary>A type or field name: as it is when it is a plain word, else between backticks, which hold any text.</summary>
    private static void WriteWord(SourceText output, string word) {
        if (IsPlainWord(word)) {
            output.Write(word);
            return;
        }
        output.Write('`');
        SourceWriter.Text(output, word, TextPlace.Entity);
        output.Write('`');
    }

    private static bool IsPlainWord(string word) {
        if (!char.IsAsciiLetter(word[0]) || word is "PK" or "FK" or "UK")
            return false;
        char previous = ' ';
        foreach (char value in word) {
            // An underscore beside another one or at the end could be emphasis.
            if (!char.IsAsciiLetterOrDigit(value) && (value is not ('_' or '(' or ')') || value == '_' && previous == '_'))
                return false;
            previous = value;
        }
        return previous != '_';
    }
}

/// <summary>Adds fields to an entity of an <see cref="EntityDiagramBuilder"/>.</summary>
public readonly struct EntityBuilder {
    private readonly EntityDiagramBuilder? _diagram;

    private readonly int _entity;

    internal EntityBuilder(EntityDiagramBuilder diagram, int entity) {
        _diagram = diagram;
        _entity = entity;
    }

    /// <summary>Adds a field.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="type">Its type, in the words of your database or language.</param>
    /// <param name="keys">Whether it is a primary, foreign or unique key.</param>
    /// <param name="comment">A remark shown beside it.</param>
    public EntityBuilder Field(string name, string type, EntityKeys keys = EntityKeys.None, string? comment = null) {
        (_diagram ?? throw new InvalidOperationException("Use the entity that the diagram gives to the lambda.")).AddField(_entity, name, type, keys, comment);
        return this;
    }

    /// <summary>Adds a field that is the primary key.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="type">Its type.</param>
    public EntityBuilder PrimaryKey(string name, string type) => Field(name, type, EntityKeys.Primary);

    /// <summary>Adds a field that is a foreign key. Draw the relationship itself with <see cref="EntityDiagramBuilder.OneToMany(string, string, string)"/>.</summary>
    /// <param name="name">The field's name.</param>
    /// <param name="type">Its type.</param>
    public EntityBuilder ForeignKey(string name, string type) => Field(name, type, EntityKeys.Foreign);

    /// <summary>Adds a field for each item.</summary>
    /// <param name="items">The items, for example the columns of a table.</param>
    /// <param name="name">The name of an item's field.</param>
    /// <param name="type">The type of an item's field.</param>
    /// <param name="keys">Whether an item's field is a key.</param>
    public EntityBuilder Fields<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string> type, Func<T, EntityKeys>? keys = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);
        foreach (T item in items)
            Field(name(item), type(item), keys?.Invoke(item) ?? EntityKeys.None);
        return this;
    }
}
