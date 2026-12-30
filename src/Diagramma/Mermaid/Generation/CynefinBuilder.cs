using Diagramma.Mermaid.Diagrams.Cynefin;

namespace Diagramma.Mermaid;

/// <summary>Builds a Cynefin diagram: what stands in its five domains, and what moves between them. Start with <see cref="MermaidDiagram.Cynefin"/>.</summary>
/// <remarks>The five domains are always drawn, and always in the same places.</remarks>
/// <example><code>
/// var problems = MermaidDiagram.Cynefin()
///     .Items(CynefinDomainKind.Clear, "Disk is full")
///     .Items(CynefinDomainKind.Complex, "Slow now and then");
/// Console.WriteLine(problems.ToMermaid());
/// </code></example>
public sealed class CynefinBuilder : MermaidBuilder {
    private const int Domains = 5;
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    /// <summary>The container of each domain, zero for one without items: Mermaid keeps only the last block of a domain.</summary>
    private readonly int[] _domains = new int[Domains];

    internal CynefinBuilder() : base("cynefin\n", s_syntax) { }

    /// <summary>Adds items to a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="items">What stands in it.</param>
    public CynefinBuilder Items(CynefinDomainKind domain, params ReadOnlySpan<string> items) {
        _ = Keyword(domain);
        foreach (string item in items)
            Item(domain, item);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Items(CynefinDomainKind, ReadOnlySpan{string})"/>
    public CynefinBuilder Items(CynefinDomainKind domain, params string[] items) {
        ArgumentNullException.ThrowIfNull(items);
        return Items(domain, new ReadOnlySpan<string>(items));
    }

    /// <summary>Adds an item for each of some data, each to its domain.</summary>
    /// <param name="items">The data.</param>
    /// <param name="domain">The domain an item stands in.</param>
    /// <param name="text">What it shows.</param>
    public CynefinBuilder Items<T>(IEnumerable<T> items, Func<T, CynefinDomainKind> domain, Func<T, string> text) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(text);
        foreach (T item in items)
            Item(domain(item), text(item));
        return this;
    }

    /// <summary>Adds an arrow from one domain to another.</summary>
    /// <param name="from">The domain it leaves.</param>
    /// <param name="to">The domain it reaches.</param>
    /// <param name="label">What it shows; nothing when left out.</param>
    /// <exception cref="ArgumentException">Both are the same domain, which Mermaid does not draw.</exception>
    public CynefinBuilder Transition(CynefinDomainKind from, CynefinDomainKind to, string? label = null) {
        string source = Keyword(from), target = Keyword(to);
        if (from == to)
            throw new ArgumentException("An arrow leads to another domain: Mermaid draws none from a domain to itself.", nameof(to));
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(" --> ");
        output.Write(target);
        if (!string.IsNullOrWhiteSpace(label)) {
            output.Write(" : ");
            SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Cynefin);
        }
        output.Write('\n');
        return this;
    }

    private protected override void Start() => Array.Clear(_domains);

    private void Item(CynefinDomainKind domain, string text) {
        ArgumentNullException.ThrowIfNull(text);
        string keyword = Keyword(domain);
        ref int container = ref _domains[(int)domain];
        if (container == 0) {
            container = Source.Containers.Add(0, keyword);
            Source.Elements.Write(keyword);
            Source.Elements.Write('\n');
            Source.Containers.EndHead();
        }
        SourceText output = Source.Containers.Line(container);
        SourceWriter.Quoted(output, text, isMarkdown: false, TextPlace.Cynefin);
        output.Write('\n');
    }

    private static string Keyword(CynefinDomainKind domain) => domain switch {
        CynefinDomainKind.Complex => "complex",
        CynefinDomainKind.Complicated => "complicated",
        CynefinDomainKind.Clear => "clear",
        CynefinDomainKind.Chaotic => "chaotic",
        CynefinDomainKind.Confusion => "confusion",
        _ => throw new ArgumentOutOfRangeException(nameof(domain)),
    };
}
