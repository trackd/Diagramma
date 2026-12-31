# Internal notes

Notes for the people who work on Diagramma. What a user needs is in [the guide](../guide/index.md).

- [support-matrix.md](support-matrix.md): how each type stands against Mermaid 13, generated from
  [mermaid-coverage.json](mermaid-coverage.json), the inventory of features and their tests.
- [release-plan.md](release-plan.md): what is still open for the first release (0.1) and after.
- [limits.md](limits.md): every limit with its reason and measurements, and which call applies which.
- [diagnostic-fixes.md](diagnostic-fixes.md): which mistakes have a correction, and why the others have none.
- [fluent-api-design.md](fluent-api-design.md): why the builders are as they are, and what they cost.
- [csharp-fallbacks.md](csharp-fallbacks.md): what "Copy as C#" has no builder call for, per type.
- [live-editor.md](live-editor.md): how the editor, the extension for VS Code and the pages on x64.se are made;
  [x64-site.patch](x64-site.patch) is the change to the site.
- [security.md](security.md): what a hostile source can't do, why, and how that is tested.
- [recordings](recordings): the scripts for the website's terminal recordings, and how to use them.

Outside this folder: [bench/Comparison](../../bench/Comparison), the comparison that is published.

These pages say what there is and why. Plans that are done, reviews and measurements of a day are deleted, not kept here: git has them.
