# Out-of-process fuzzing (SharpFuzz + libFuzzer)

`Diagramma.Fuzz` is the second harness of the security audit (`tools/security/audit-2026-12-22.md`, section 4). It runs the
same stages as the in-process fuzzer (`tests/Diagramma.Tests/Fuzz/CorpusMutationFuzzTests.cs`): parse, cells, arrange, SVG
and PNG within 4 MP, on UTF-8 input decoded with replacement. A source with an image in it (`<img` or `![`) is arranged and
drawn a second time with `PixelLayoutOptions.ImageLabels` on, through a resolver that throws when a label image URL that the
image check (`SvgLinks.CheckImage`, Mermaid 13's `checkImageUrl`) refuses reaches it. Out of process, libFuzzer also catches
what the in-process harness cannot survive: stack overflow, fail-fast and hard hangs.

## Tools

- **libFuzzer driver**: `libfuzzer-dotnet-windows.exe` from
  [libfuzzer-dotnet v2025.05.02.0904](https://github.com/Metalnem/libfuzzer-dotnet/releases/tag/v2025.05.02.0904),
  1,512,448 bytes, sha256 `17af5b3f6ff4d2c57b44b9a35c13051b570eb66f0557d00015df3832709050bf`. The release publishes no
  checksum; the size matches its listing. It is not in the repository: keep it outside the tree and check the hash first.
- **Instrumenter**: the `sharpfuzz` command of `SharpFuzz.CommandLine` 2.2.0 (matching the `SharpFuzz` 2.2.0 package of the
  project), a local tool in `tools/fuzz/dotnet-tools.json`: `dotnet tool restore` in `tools/fuzz` installs it from nuget.org.
- **Dictionary**: `mermaid.dict`, the in-process fuzzer's dictionary plus image-label tokens (`<img`, `![`, `data:`, `//host`,
  `\\host` and encoded schemes).

## Running it

From Git Bash, with `$RUN` a scratch folder outside the repository and `$LIBFUZZER` the checked driver:

```sh
# from the repository root
dotnet build tools/fuzz -c Release -o $RUN/bin
(cd tools/fuzz && dotnet tool restore && dotnet sharpfuzz $RUN/bin/Diagramma.dll)   # instrument the library copy in place
mkdir -p $RUN/corpus $RUN/findings $RUN/seeds
# seeds: every source of the Mermaid 13 corpora and the ASCII goldens, the repros in tests/Diagramma.Tests/Fixtures/Fuzz,
# one file each (the in-process fuzzer's LoadSeeds reads the same set)
cp tests/Diagramma.Tests/Fixtures/Fuzz/*.mmd $RUN/seeds/
# two independent workers, below normal priority; each stops at its first finding (-fork stalls on Windows: its
# child target sits at 0 CPU), so check $RUN/findings and restart a worker that stopped early
for n in 1 2; do
  powershell -NoProfile -Command "\$p = Start-Process '$LIBFUZZER' -ArgumentList '--target_path=\"C:/Program Files/dotnet/dotnet.exe\" --target_arg=$RUN/bin/Diagramma.Fuzz.dll -seed=$((20261223 + n)) -timeout=10 -rss_limit_mb=1024 -max_len=16384 -max_total_time=3900 -print_final_stats=1 -dict=tools/fuzz/mermaid.dict -artifact_prefix=$RUN/findings/w$n- $RUN/corpus $RUN/seeds' -NoNewWindow -PassThru -RedirectStandardError $RUN/w$n.log; \$p.PriorityClass = 'BelowNormal'; \$p.Id" &
done
wait
```

- New inputs go to the first corpus folder (`$RUN/corpus`), so a later run resumes from it.
- `-timeout=10` and `-rss_limit_mb=1024` match the in-process oracles (10 s, 512 MB per case plus the runtime).
- Below-normal priority keeps the machine responsive; the dotnet target each worker starts inherits it.
- Instrumented code must not run before `Fuzzer.LibFuzzer.Run`, which sets up the coverage map: `Program.cs` makes its
  renderer on the first input.
- A finding is written to `-artifact_prefix` as `crash-*`, `timeout-*` or `oom-*`. Minimise it with
  `-minimize_crash=1 -runs=100000 <file>`, then add it as a row of `HostileTypeTests.SurvivesEveryStage` and as a seed in
  `tests/Diagramma.Tests/Fixtures/Fuzz`.
- The in-process oracles that need the output (well-formed SVG, no script or `on*` attribute, hrefs that pass their check,
  no terminal control in the cells) live only in the in-process harness; this one looks for crashes, hangs, out-of-memory
  and a refused image URL at the resolver.

## Campaigns

| Date | Build | Workers | Time | Runs | exec/s | Features | Corpus | Peak RSS | Findings |
|---|---|---|---|---|---|---|---|---|---|
| 2026-12-23 | 93351844 (lane/security-2), `ImageLabels` on | 2, seeds 20261224 and 20261225, 8,764 seeds | 3,902 s each | 538,708 + 535,920 = 1,074,628 | 138 + 137 | 328,040 / 328,133 | 21,391 files | 150 / 151 MB | none: no crash, no timeout over 10 s, no RSS over 1,024 MB, no refused image URL at the resolver |
| 2026-12-29 | lane/security with the `sankey` fix that the run before it asked for | 1, seed 20261229, 8,353 seeds with the advisories' inputs | 901 s | 422,847 | 469 | 337,577 | 12,760 files | 146 MB | none; the run before, 50,086 inputs, ended at an `IndexOutOfRangeException` in the reader of `sankey` |

`cov: 2` is how libfuzzer-dotnet reports SharpFuzz's edge map; the feature count (`ft`) is the coverage that grows.
The three crashes fixed on lane/security-2 (an empty boxed treeView description, a directive inside a venn size, a
cell-layout graph with no node) came from the in-process campaigns before this one, and their repros seed it.
