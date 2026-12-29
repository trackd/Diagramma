# Profiling recipe

Where the time and the allocation go, per diagram type, on typical sources and on hostile ones at the size caps.

```sh
# from the repository root; Node is only needed for the corpus
dotnet build tools/profiling -c Release
P="dotnet tools/profiling/bin/Release/net10.0/Diagramma.Profiling.dll"
MERMAID_SOURCE_ROOT=<mermaid checkout> node tools/profiling/corpus.mjs $TMP/corpus   # docs, grammar, fixtures, review, e2e-mmd
$P gen $TMP/gen                                                                    # hostile sources at the caps
$P measure $TMP/corpus $TMP/gen --out before.json --n 5    # time, allocation and output hashes per source
$P compare before.json after.json --ledger ledger.json     # per-type before/after; non-zero exit when an output differs
$P trace $TMP/gen --filter "gen/block/nested" --stage pixels --seconds 10   # methods by CPU time and allocation
```

- `gen` writes `Generators.cs`' sources: most nodes, edges, nesting and the longest labels per type, each at Mermaid 13's
  limits or the type's tighter cap (deliberate-differences.json, "Size limits") and under 50,000 characters. They are
  measured with `MaxNodes` 10,000, `MaxEdges` 5,000 and `MaxDepth` 100, as an integrator would set for Mermaid's limits.
- `measure` times parse, cells (160 columns), pixels (Mermaid 13 theme, 800 px), SVG and PNG, best of N, with the
  allocation of the least-allocating run; it hashes the cells at 80 and 160 columns and the SVG and PNG under the
  `mermaid13` and `default` themes. `--no-time` only hashes. `--filter`/`--skip` take a regex over ids and types.
- `compare` is the byte-identity check of a performance change: every hash of every source must match.
- `trace` runs the chosen stage (`cells`, `pixels`, `svg`, `png` or `all`) over the sources in a loop under an
  in-process EventPipe session and ranks Diagramma methods by own time (framework callees count to their Diagramma
  caller), self time, inclusive time, and allocation by method and by type.

Timing on a shared machine is noisy: alternate the base and head builds and take the best of each.
