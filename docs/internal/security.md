# Reviewing untrusted diagram input

Use this checklist when changing the parser, renderer or a host that displays a diagram. The [public guide](../guide/limits-and-security.md) covers configuration. [Limits](limits.md) records the budgets, diagnostics and drawing overloads.

## Follow the input through the renderer

| Boundary | Invariant to test |
| --- | --- |
| Source to model | A diagram cannot initiate file or network access. Host resolvers supply fonts, images, icons and class definitions. Keep callbacks as inert metadata. |
| Model to SVG | Escape text and attribute values. Write parsed colours and finite numbers. Keep scripts, foreign objects and embedded style elements out of the result. |
| Model to terminal | Keep control characters from the source out of terminal text. Only the image encoder supplies protocol escapes. |
| Model to layout | Bound recursion and work. Check deep nesting, wide graphs and interrupted rendering. Preserve the diagnostic when a budget stops layout. |

## Responsibilities of the host

- Choose a `SecurityProfile` for the input. The web editor and VS Code use `Strict`. Library callers get `Standard` by default. Check both layout and output options when adding an overload.
- Treat `ScenePart.Link.Url` as raw source. Call `SceneLink.TryGetSafeUrl` before using it in a click handler or hyperlink. A host may impose a narrower link policy.
- Resolvers receive references from the diagram. Apply the host's allowlist before fetching resources. A hostname can resolve to a private address even if the spelling passes `ReferencePolicy.Checked`.
- Treat a shared diagram as untrusted input. The editor loads scripts and WebAssembly from its host. The server controls which ancestors may frame the editor through its CSP response header.

## Regression tests

| Change | Evidence |
| --- | --- |
| Public drawing API or profile | [ProfileCoverageTests](../../tests/Diagramma.Tests/Imaging/Security/ProfileCoverageTests.cs) checks the API table in [limits.md](limits.md#which-limits-hold-for-which-call) and profile behavior. |
| Parser or layout failure | Add a small reproducer to `HostileInputTests` or `HostileTypeTests`. For an upstream advisory, record the affected input and advisory ID in [AdvisoryTests](../../tests/Diagramma.Tests/Imaging/Security/AdvisoryTests.cs). |
| Encoding, output or determinism | [CorpusMutationFuzzTests](../../tests/Diagramma.Tests/Fuzz/CorpusMutationFuzzTests.cs) mutates corpus examples and checks repeated rendering, SVG structure, links and terminal output. |
| Process failures such as stack exhaustion | Run the [out-of-process harness](../../tools/fuzz/README.md) and retain a regression case for any failure. |
