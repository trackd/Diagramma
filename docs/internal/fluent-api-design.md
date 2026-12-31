# C# builder design

The builders in [Mermaid/Generation](../../src/Diagramma/Mermaid/Generation) produce Mermaid source. Rendering that source goes through the same parser and layout code as a handwritten diagram. The [builder guide](../guide/builders.md) covers usage and the [examples](../guide/builder-examples.md) cover individual diagram types.

## Names and references

A name identifies an element throughout the diagram. A label controls what the reader sees. Keep the name first in the method signature so that a call with one argument can use the name as its label.

- Distinct nodes may share a label. Reusing an ID for two declarations makes a reference ambiguous.
- Edges may refer to nodes declared later. Validate unresolved names when writing the diagram so that a misspelling cannot silently create an extra node. An edge to an item filtered out of a collection follows the same rule.
- Reopening a container continues its contents. Keep its title, parent and direction consistent across calls.
- Preserve the mapping from caller names to legal Mermaid identifiers. Include spaces, reserved words and names that normalize to the same spelling in tests.

## Source generation

[MermaidBuilder.cs](../../src/Diagramma/Mermaid/Generation/MermaidBuilder.cs) owns the shared output methods. Type-specific builders write into character buffers. The name table tracks declarations and references, and the source writer assembles pieces in container order. This lets a caller populate two subgraphs in alternating steps without changing their nesting.

Keep plain labels literal. Test quotes, line breaks, entity codes, comment delimiters and keywords. Use explicit entry points for syntax such as `MermaidLabel.Markdown` and `Raw`. The parser checks raw fragments when it reads the completed diagram. The editor's [C# fallback table](csharp-fallbacks.md) records where the exporter needs those fragments.

## Extending the API

- Use the Mermaid vocabulary for constructs such as `Alt`, `Opt` and `Par`. Keep fluent chains usable alongside ordinary loops and conditionals. Container handles such as `InSubgraph` let callers add items without capturing a lambda.
- For collections, take selectors for names, labels and relationships. Model inspection through `TypesFrom` uses reflection. Review [TypeMembers.cs](../../src/Diagramma/Mermaid/Generation/TypeMembers.cs) and its trimming annotations when changing which members are visible.
- Keep shared render options consistent across source and builder entry points. Diagram settings belong in front matter when they should travel with exported Mermaid text.
- Test both the emitted Mermaid and the rendered result. A syntactically valid diagram can still reverse an inheritance arrow, lose a label or move a task to another section.

## Reuse and performance

Use `Clear()` to reuse a builder for another diagram with the same settings. `WriteTo` can write to a caller-owned buffer or text writer. Compare fresh and reused builders separately. Capturing lambdas, generated identifiers and intermediate collections can dominate allocations in small diagrams.

Use `NestedGenerationBenchmarks` for trees and sections and `BoxGenerationBenchmarks` for containers with links. Record the runtime, input size and allocation counts with a benchmark result so another maintainer can reproduce it.
