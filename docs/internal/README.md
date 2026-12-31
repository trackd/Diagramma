# Internal notes

Notes for the people who work on Diagramma. What a user needs is in [the guide](../guide/index.md).

- [support-matrix.md](support-matrix.md): how each type stands against Mermaid 13, generated from
  [mermaid-coverage.json](mermaid-coverage.json), the inventory of features and their tests.
- [release-plan.md](release-plan.md): what is still open for the first release (0.1) and after.
- [limits.md](limits.md): every limit with its reason and measurements, and which call applies which.
- [diagnostic-fixes.md](diagnostic-fixes.md): which mistakes have a correction, and why the others have none.
- [ast-audit.md](ast-audit.md): what each parser and model covers, and the evidence.
- [fluent-api-design.md](fluent-api-design.md): why the builders are as they are, and what they cost.
- [csharp-fallbacks.md](csharp-fallbacks.md): what "Copy as C#" has no builder call for, per type.
- [reviews](reviews): the architecture, the look against Mermaid 13, and terminal text.
- [recordings](recordings): the scripts for the website's terminal recordings, and how to use them.
- [history](history): finished plans, and every change before the first preview.

Outside this folder: `bench/` ([the comparison](../../bench/Comparison) that is published, and older timings), `artifacts/evaluation/` (saved comparisons) and `tools/security/` (the security
audit).
