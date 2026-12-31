using System.Linq;

namespace Diagramma.Mermaid;

/// <summary>Builds a user journey: what people do, step by step, and how good each step is. Start with <see cref="MermaidDiagram.Journey"/>.</summary>
/// <remarks>
/// Each section has a builder of its own. Tasks that are added to the journey itself stand before all sections, because Mermaid has
/// no end of a section.
/// </remarks>
/// <example><code>
/// var day = MermaidDiagram.Journey()
///     .Task("Make tea", 5, "Me")
///     .Task("Go upstairs", 3, "Me", "Cat");
/// Console.WriteLine(day.ToMermaid());
/// </code></example>
public sealed class JourneyBuilder : MermaidBuilder {
    private const double MaxScore = 5;
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, ownFirst: true);
    private readonly JourneyBuilder _journey;
    private List<JourneyBuilder?>? _sections;

    internal JourneyBuilder() : base("journey\n", s_syntax) {
        _journey = this;
    }

    private JourneyBuilder(JourneyBuilder journey, int container) : base(journey.Source) {
        _journey = journey;
        Container = container;
    }

    /// <summary>Adds a task.</summary>
    /// <param name="text">What is done. Another task may have the same text.</param>
    /// <param name="score">How good it is, from 0, the worst, to 5.</param>
    /// <param name="people">Who takes part. Each gets a colour and a place in the legend.</param>
    public JourneyBuilder Task(MermaidLabel text, double score, params ReadOnlySpan<string> people) {
        ArgumentNullException.ThrowIfNull(text.Text, nameof(text));
        if (score is not (>= 0 and <= MaxScore))
            throw new ArgumentOutOfRangeException(nameof(score), score, "Mermaid draws a score from 0 to 5.");
        foreach (string person in people)
            ArgumentNullException.ThrowIfNull(person, nameof(people));
        SourceText output = Source.Containers.Line(Container);
        SourceWriter.Label(output, text, TextPlace.Journey);
        output.Write(": ");
        SourceWriter.Number(output, score);
        for (int index = 0; index < people.Length; index++) {
            output.Write(index == 0 ? ": " : ", ");
            SourceWriter.Required(output, people[index], TextPlace.JourneyPerson);
        }
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Task(MermaidLabel, double, ReadOnlySpan{string})"/>
    public JourneyBuilder Task(MermaidLabel text, double score, params string[] people) {
        ArgumentNullException.ThrowIfNull(people);
        return Task(text, score, new ReadOnlySpan<string>(people));
    }

    /// <summary>Adds a task for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="text">What is done.</param>
    /// <param name="score">How good it is, from 0, the worst, to 5.</param>
    /// <param name="people">Who takes part; nobody when left out.</param>
    public JourneyBuilder Tasks<T>(IEnumerable<T> items, Func<T, string> text, Func<T, double> score, Func<T, IEnumerable<string>>? people = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(score);
        foreach (T item in items)
            Task(text(item), score(item), people?.Invoke(item).ToArray() ?? []);
        return this;
    }

    /// <summary>Adds a section, or goes on with the one that has this title.</summary>
    /// <param name="title">Its title.</param>
    /// <param name="content">Adds its tasks.</param>
    public JourneyBuilder Section(string title, Action<JourneyBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InSection(title));
        return this;
    }

    /// <summary>Adds a section for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="title">The title of an item's section.</param>
    /// <param name="content">Adds the tasks of an item's section.</param>
    public JourneyBuilder Sections<T>(IEnumerable<T> items, Func<T, string> title, Action<JourneyBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InSection(title(item)), item);
        return this;
    }

    /// <summary>The builder of a section, which is added if there is none with this title. What is added there stands in it.</summary>
    /// <param name="title">Its title.</param>
    /// <exception cref="InvalidOperationException">This is a section itself.</exception>
    public JourneyBuilder InSection(string title) {
        ArgumentNullException.ThrowIfNull(title);
        int section = Source.Section(Container, title, title, TextPlace.Journey);
        return BuilderParts.Open(ref _journey._sections, _journey, section, static (journey, part) => new JourneyBuilder(journey, part));
    }
}
