# Maintaining Diagramma

Start with the [repository map](../../STRUCTURE.md) for code locations or the [user guide](../guide/index.md) for examples. The notes here explain decisions and checks that span multiple projects.

| When you change… | Start here |
| --- | --- |
| A parser or renderer | [Comparison policy](../../tools/mermaid-comparison/README.md#meaning-comparison) and [Mermaid support matrix](support-matrix.md) |
| The C# builder API | [Builder design](fluent-api-design.md) and [C# export fallbacks](csharp-fallbacks.md) |
| A diagnostic or suggested correction | [Diagnostic fix table](diagnostic-fixes.md) |
| Layout budgets, input handling or output encoding | [Limits by API](limits.md#which-limits-hold-for-which-call) and [security review](security.md) |
| The browser editor, VS Code or share links | [Editor architecture and bridge](live-editor.md) |
| A package, workflow or release | [Release runbook](releasing.md) |

## Files maintained by tools

- [mermaid-coverage.json](mermaid-coverage.json) stores feature inventory and test evidence. Follow the [comparison instructions](../../tools/mermaid-comparison/README.md) to update the inventory and regenerate [support-matrix.md](support-matrix.md) together.
- The [C# fallback counts](csharp-fallbacks.md) come from the editor tests. Regenerate them when the C# writer changes.
- The diagnostic and security profile tables are hand-maintained test inputs. Change the corresponding rows when adding a diagnostic or drawing overload.

## Check the documentation

Run these checks from the repository root. For the three upstream discovery tests, set `MERMAID_SOURCE_ROOT` to a Mermaid checkout at the exact revision in [the support matrix](support-matrix.md).

```sh
dotnet test tests/Diagramma.Tests -c Release --filter "FullyQualifiedName~DiagnosticFixTableTests|FullyQualifiedName~ProfileCoverageTests"
dotnet test tests/Diagramma.Editor.Tests -c Release --filter FullyQualifiedName~FallbackPage_IsCurrent
node --test tools/mermaid-comparison/coverage.test.mjs tools/mermaid-comparison/projection.test.mjs tools/mermaid-comparison/support-matrix.test.mjs
```

If many snapshots fail together, check `git ls-files --eol` before regenerating anything. The coverage checks hash the bytes of each input. A checkout that converts LF to CRLF changes those hashes.
