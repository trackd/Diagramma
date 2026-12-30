# Mermaid visual comparison

## Everything at once

`npm run check -- --source-root ../mermaid-13` builds the exporter, runs every
comparison with Mermaid 13 and the tools' own tests, and prints one line for
each; it ends with 1 when one of them fails. `CHROME_PATH` names the Chromium
that the PNG check draws with. `--only meaning,text` runs some of them, and
each one's whole output is in `output/check`.

## Current comparison policy

Always review **latest stable Mermaid 13 and Diagramma** side by side. Mermaid 12
is not a reference: Diagramma targets Mermaid 13 only (see
[the release plan](../../docs/internal/release-plan.md)). `npm run compare` and
`npm run width-sweep` check npm on every run and install the resolved stable
13.x package into that run's output directory with lifecycle scripts disabled.
A failed update check stops the run instead of silently using an older build.
`reference-versions.json` and `manifest.json` record the exact version and check
time so a completed review can be reproduced.

For repeated runs, set `DIAGRAMMA_REFERENCE_CACHE` to a generated-data directory
to reuse installations keyed by the exact v13 version. Every run still checks
npm first and verifies the installed version and renderer entry file. An update
check failure never substitutes a cached version. Concurrent initial installs
fail clearly rather than writing into the same installation. Each run records
its reference directory and whether the installation was reused. Without this
optional setting, packages remain in the run's output directory.

The lock file pins one Mermaid package, `mermaid13` (13.0.0, the reference); every
corpus is recorded against it. The npm package ships no source maps, so the
coverage inventory is built from a checkout of the upstream repository at the
`mermaid@13.0.0` tag (commit `4a8460282dc6`), passed as `--source-root`. The
Event Modeling corpus reads `eventModelStructure`, which 13.0.0 no longer exports,
from the same checkout (`node eventmodeling-corpus.mjs --source-root ../mermaid-13`):

```sh
git clone --depth 1 --branch mermaid@13.0.0 https://github.com/mermaid-js/mermaid.git ../mermaid-13
```

Prefer modern styling of our own while keeping recognizable placement, authored
order, grouping and unambiguous relationships. Use the Mermaid 13 source and model to
understand intent when either reference overlaps text or draws poorly. Do not
copy a reference defect to improve image similarity. Renderer failures stay
visible in their own panel and do not hide successful output from other engines.
Renderer warnings are expanded beside their own image and counted in console
output. In particular, current v13 requires strict JSON inside `init` directives;
an unquoted key can leave the diagram rendered with default configuration. Keep
that warning visible, and use valid JSON when comparing configuration behavior.

Prefer clear direct connectors. Preserve distinct ports, cardinality glyphs,
labels and containment; use a detour only when those constraints require it.
Explicit stepped curves and semantic loops keep their authored meaning.

Versioned grammar/configuration corpora below are historical regression
snapshots. Their exact reference versions remain recorded; they are not the
default current visual reference or a claim of latest-version conformance.

The December 13 check finds 35 bundled renderer modules in v13 beta.6, including
ZenUML. The historical 33-module inventory excludes ZenUML and the new
JSON/YAML family (`json`, `json-beta`, `yaml`, `yaml-beta`),
which Diagramma now supports at a substantial JSON/YAML checkpoint: source-spanned
collections/scalars, anchors and cycles, block/flow grammar, path styling/folding,
measured typography, theme roles and readable table connections. General group
opacity, blurred/context-dependent filters and advanced font contexts remain
open; see [the current ledger](../../docs/internal/ast-audit.md#current-json-checkpoint).
Keep these gaps and partial ZenUML conformance visible when reporting overall
coverage. Mermaid 13 registers ZenUML as
[a first-party diagram](https://github.com/mermaid-js/mermaid/blob/732e564fa5e802f1e48cc90874e30a63326051ea/packages/mermaid/src/generated/registry.gen.ts). Async, nested sync and
conditional probes render in v13 beta.6. Diagramma now has a source-spanned
ZenUML parser/model and pixel implementation with independent corpus evidence.
See the [release plan](../../docs/internal/release-plan.md) for remaining work.

The [frozen backlog](../../docs/internal/history/todo-2026-12.md#one-execution-queue) separates confirmed
missing behavior, audit uncertainty, rendering defects and documented exceptions.
The strict coverage validator checks historical vocabulary and linked evidence;
its counts are not a current completion percentage. Move evidence references
with the tests they name, without changing historical corpus reference versions.

`compare.mjs --classic` selects Diagramma's classic appearance; the default is
modern. Both use the same two panels (Mermaid 13 and Diagramma) and retain the selected
appearance in the run manifest. The exporter also accepts a trailing `--classic`
after its existing width/parts options. Review both appearances when auditing a
family; a successful modern render does not establish classic behavior.
`--available-width` supplies the same layout budget to Diagramma and v13. Preview images are still fitted into a common
frame; use intrinsic geometry and actual displayed-size measurements for width
audits. `--parts` exporter data includes endpoint ownership and source ranges,
not just primitive or label counts.

Run `node reference-drift.mjs --source-root CHECKOUT --output DIRECTORY` with a
checkout of a newer tag to discover vocabulary/source drift from the committed
inventory (`--baseline-root` adds a checkout at the inventory tag, so manually
added rows are not reported as removed).
The report includes added/removed modules, syntax/configuration/theme rows,
changed source hashes and historical claims whose originating source changed.
Unknown modules are surfaced as missing in this discovery snapshot; the strict
baseline validator still rejects unexpected modules or versions. The report
does not transfer support claims or rewrite historical corpora. Unchanged docs
or hashes do not prove conformance, and source changes are review candidates,
not evidence of a Diagramma bug. Optional runtime settings still require manual
source tracing beyond the generated defaults.
It compares freshly generated vocabulary at both versions, keeping manually
added reconciliation rows in a separate `historicalSupplementalRows` list rather
than falsely reporting those rows as removed upstream features.

## Pixel completion baseline

Run `npm test` for the Node harness checks and `npm run coverage` for the
machine-readable feature inventory in `docs/internal/mermaid-coverage.json`. These
commands do not require a browser. The inventory pins the `mermaid@13.0.0` tag
and commit and the installed package's lock integrity. It covers the 35 upstream
diagram modules (34 packages plus flowchart lanes); ZenUML has no generated
keyword docs, so it has configuration, theme and audit rows only. Programmatic
charts remain separate work. Cell rendering is outside this completion gate.
Discovery tests in `coverage.test.mjs` run only with `MERMAID_SOURCE_ROOT` set
to a checkout.

### Conformance corpus and support matrix

`conformance-corpus.mjs --record --source-root CHECKOUT` copies every source in
upstream's conformance corpus (`packages/conformance/corpus`: cases, v12 specs,
recovery cases) and grammar samples into
`tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-corpus.json` (MIT; see the
notices file there) with Mermaid 13's accept/reject result. It runs Diagramma on
the same sources (`Exporter --acceptance`) and writes the known differences to
`mermaid13-mismatches.json`: `rejects-valid`, `accepts-invalid`, `no-scene`
(no errors, but nothing drawn) and `crash`. `ConformanceAcceptanceTests` fails
when Diagramma and that list disagree, so new gaps and unrecorded fixes both
show up. A rejected case also records `errorAt`: the code of Mermaid's first
diagnostic and its 1-based line and column (upstream's corpus `errors` rows are
`[code, line]`). `mermaid13-error-positions.json` counts, per type, how often
Diagramma's first error sits on that line and on that line and column, and names
the cases that miss; `ErrorPositionTests` fails when any other case misses.
Without `--record` the script only checks the recorded Mermaid results (and
error positions) against the installed `mermaid13`.

`treemap-value-format.mjs --record --source-root CHECKOUT` records Mermaid 13's
`treemap.valueFormat` output for every specifier × value of upstream's
`corpus/treemap-value-format.json` (the conformance filename filter above skips
it) in `mermaid13-treemap-value-formats.json`; without `--record` it re-checks
the recording against the installed `mermaid13`.
`TreemapValueFormatConformanceTests` runs each specifier through Diagramma's
configuration reader and fails when the differences and
`mermaid13-treemap-value-format-mismatches.json` disagree; rewrite that list
with `DIAGRAMMA_UPDATE_BASELINES=1` and review the diff.

`audit-probes.mjs --add FILE` adds small sources written while auditing a type (an alias, a recovery, a duplicate, a
limit; `---- module/name` lines, each followed by its source) to
`tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-audit-probes.json` with Mermaid 13's verdict and first error
line; `--record` records every verdict again, and without flags it re-checks them against the installed `mermaid13`.
`AuditProbeTests` fails when Diagramma accepts what Mermaid rejects, rejects or draws nothing for what it accepts, or
puts its first error on another line.

`ascii-goldens.mjs --record --source-root CHECKOUT` copies the 142 mermaid-ascii
flowchart goldens Mermaid 13 ships (`packages/conformance/ascii`; MIT, see the
notices file) into `mermaid-ascii-flowchart-goldens.json`, and its 96 ER goldens
(`er`, `er-ascii`, `er-v13`) into `mermaid-ascii-er-goldens.json`, with the installed
`mermaid13` package's own text drawing of each input in both charsets (it fails
unless they equal the folders' reviewed `expected*.txt`) and the model it draws
(nodes, groups, edges with ends, stroke and label; for ER, each entity's
attribute rows in the columns drawn and each relationship's cardinalities,
whether it is identifying, and its label). `Mermaid13AsciiMeaningTests`
compares meaning, not characters: `GridFacts` reads Mermaid 13's drawing and
Diagramma's, in the golden's charset, back into nodes, edges with their ends,
stroke and label, group titles and nesting, and for ER the table rows and the
cardinality marks. The reader is calibrated: it reads all 236 Mermaid 13
drawings, in both charsets, exactly as the model says. The test fails on any
finding: every golden must say what Mermaid 13 says. It also records
`mermaid-ascii-text-goldens.json`, the journey, timeline and mindmap drawings compared
as text in both charsets: those Mermaid pins (its fixture files, or the text its
mindmap spec pins inline, checked when recorded) and label fixtures whose text the
installed `mermaid13` draws.

Recording also annotates syntax rows of the inventory. Mermaid's language
tokenizer gives the tokens each case uses. A rejection is charged to the Mermaid
token at Diagramma's first error. A row's parser status moves from `unverified` to
`partial` when Diagramma accepts the cases using it, and to `missing` when it
rejects all of them at that token. Acceptance never makes a row `implemented`
and never demotes a reviewed one: those are flagged for review instead.
`acceptance.reviewed` keeps the statuses from before the first annotation.
Config and theme rows get `check: "render"`, syntax rows `check: "projection"`
(phase 3 of the release plan).

`support-matrix.mjs --write` regenerates `docs/internal/support-matrix.md` from both,
the meaning baseline's `deliberate` rulings and `deliberate-differences.json`
(hand-written rulings no meaning case records, a table per section). Every line
of the matrix comes from these inputs, so edit them, never the matrix. Without
`--write` it fails when the committed file is stale, and so does
`support-matrix.test.mjs`.

`data-ast-ids.mjs` records the `data-ast` ids Mermaid 13 writes for the comparison
fixtures, which `SvgEncoderTests` compares with those of `PixelLayoutOptions.DataAst`.

### Meaning comparison

`meaning-corpus.mjs` checks that a diagram means the same in both renderers
(the "Same meaning" table in `docs/internal/release-plan.md`). It covers every corpus
case that both accept, apart from the recorded mismatches, for the tier A types.
`projection.mjs` reduces each side to named lists of facts: Mermaid's from
`prepare(source).parse.model`, and Diagramma's from `Exporter --project`, which
gives the scene parts with their boxes and the chart model. Examples of facts are
labels, endpoints, containment, order, values, links and tooltips. Lists are
compared as multisets, and lists of messages, tasks, periods, fields and commits
must also match in order. Coordinates, colors and fonts are not facts.

It also covers the sources of `meaning-sources.mjs`, read from committed files:

- `docs`: the examples upstream's documentation site draws (`packages/docs`, fences
  whose name starts with `mermaid`) and the conformance corpus does not hold, in
  `mermaid13-docs-corpus.json`. Re-record it from a checkout with
  `node meaning-corpus.mjs --record-docs --source-root CHECKOUT`, then `--write`.
- `fixtures`: this repository's own sources, read where they are: the `.mmd` files,
  `mermaid.md` and JSON fixtures under `tests/Diagramma.Tests/Fixtures`, and the
  examples in `samples` and `width-fixtures`.

A source that repeats an earlier one (line ends, trailing blanks and outer blank
lines aside) is left out. Accept/reject differences of these sources are recorded
too, as `acceptance`, and the run prints how many cases were not compared, and why.

The known differences are recorded in
`tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-meaning-differences.json`.
Labels are compared as drawn: Mermaid's model keeps them as written, so the
projection reads its markdown (with the source's `markdownAlwaysOn`) and breaks
the line at a written `\n`.
Without flags the script fails when the differences change. `--write` records
them again, and the diff should be reviewed. `--show MODULE N` prints the first N
differing cases. Set `DIAGRAMMA_EXPORTER` to a built `Exporter.dll` to skip the
build. Arrow and line kinds, shapes, authored styling, direction, and the titles
of types that have no chart model are not projected yet.

Completion requires matching language features, semantics and configuration
behavior, with clear, readable output. Aim for a close visual resemblance;
identical coordinates, fonts, SVG bytes and pixels are not requirements.
Readability takes priority when the reference overlaps text or routes poorly.
Review visual differences for missing content, incorrect connections and
unreadable layouts rather than enforcing an image-similarity threshold.

The inventory scans every non-test TypeScript file under `packages/diagram-*/src`
in the checkout and extracts grammar-derived keyword documentation, defaulted
configuration and theme vocabulary, recording repository-relative source paths
and hashes.
Nested defaults retain their qualified paths, rather than treating an object's
children as unrelated top-level settings. Railroad dialects are
listed separately by their token kind. Swimlanes share flowchart keyword
documentation, which still needs reconciliation against the swimlane dialect.
This is a starting inventory, not an exhaustive grammar or runtime audit:
optional configuration without defaults, grammar alternatives, aliases,
semantics and malformed-input behavior must be reconciled per module. Each
module has explicit audit rows for these gaps. Existing implementation files
are navigation aids, not evidence that their features are complete.

Each feature tracks parser, model, pixel layout, SVG and CPU raster support
independently. `unverified` means no feature-level evidence has been entered;
it does not mean the feature is absent. Agentflow remains `partial`; its role
palettes and Neo light/dark gradient styling now have direct evidence. Broader
CSS contexts and exact shadow blur remain incomplete. Agentflow source typography,
stroke widths and task/connector radii have computed-browser and direct scene checks;
relative CSS values require host resolution, otherwise their source spans diagnose.
Known rendering gaps are `partial`. To mark a stage `implemented`, attach
stage-specific evidence and valid, malformed, recovery and expected-output
probes; explain a non-applicable probe explicitly instead of leaving it empty.
An intentional `exception` additionally requires a reason. The validator
accepts `not-applicable` only with a reason for that specific stage, for example
when a geometry contract introduces no extra grammar or public model feature.
Such rows are not counted as unverified parser work. The validator
rejects duplicate IDs, missing modules, invalid states, reference drift and
unsupported completion claims. Passing it validates inventory structure,
resolves linked files/test symbols/reference-case IDs, and checks reconciled
corpus snapshots. It does not execute the linked tests or certify Mermaid
conformance.

Run `npm run eventmodeling-corpus -- --source-root ../mermaid-13` to verify the
checked-in Eventmodeling reference corpus against the pinned upstream parser; add
`--write` to regenerate it for review. Its expectations come from upstream's
normalized model, AST source ranges, diagnostics and structure, independently of
Diagramma. The checkout's Eventmodeling sources are hashed into the corpus.
The .NET `EventModelingConformanceTests` consume the saved corpus without
requiring Node or a browser and check models, diagnostics, frame/reference
spans, SVG labels and connection semantics. The own-line accessibility
extension is recorded separately. Update the matrix's reconciliation hash
and evidence deliberately when changing the corpus.

The Eventmodeling feature audit is reconciled with explicit renderer and syntax
exceptions. Its host color contract uses `IThemeValueResolver` for CSS context
and unsupported expressions; unresolved values warn at their source location.
The image renderer uses single-precision coordinates and bounded integer frame
sizes. These limits and readable geometry differences do not require matching
arbitrary JavaScript double values or identical pixels. Shared metadata/name
extensions have separate pinned-reference rejection probes. This gate does not
claim exhaustive malformed-input tree identity or all browser CSS features.

The domain-pattern cases use the Event Modeling cheat sheet as a conceptual
reference and keep the pinned Mermaid spelling and warning policy. The
supplementary `lgazo/event-modeling-tools` grammar has richer scenario
constructs and a stricter validator; these differences are recorded in the
coverage inventory rather than silently changing the compatibility target.
`EventModelingRuntimeTests` check valid-corpus CPU callback content and sampled
visible ink using a deterministic font, navigation, dense layouts and limits.
Malformed corpus cases check rejection, not raster output. These tests do not
replace platform-specific or embedded-font glyph tests.

Run `npm run agentflow-corpus` to verify the initial Agentflow fixtures against
the pinned upstream parser (`-- --write` explicitly regenerates them). This is
a partial flow-family implementation: model roles, group membership, the three
edge meanings, globals, connectors, collapsed projection and refdoc are checked.
Collapsed rendering preserves the parsed model and source edge indices; SVG/CPU
checks cover card indicators and the refdoc rule. Source nesting is separate
from membership, collapse and cycle-cut parent assignment. Quoted/multiline
metadata and arrays, warning aggregation, geometry configuration, container
stroke and visible-projection budgets now have direct checks. Anonymous flows
have close-order generated identities, references, collapse and vertex-collision
checks. Quoted labels decode scalar escapes while retaining raw source spans.
Fixed role palettes and stable full-forest flow slots have a separate computed
color corpus. Run `npm run agentflow-themes` with `CHROME_PATH` to check it, or
`npm run agentflow-themes -- --write` to explicitly regenerate it after review.
It records 36 cases across nine named themes, custom/empty palettes, collapse,
author styles and source selection. Source `agentflow.theme` overrides the root
theme; init wins over front matter, as in the pinned renderer. Use strict JSON
in init directives for reference comparisons; Diagramma also accepts lenient syntax.
`DiagramTheme.Default` opts into role colors when no source theme is selected;
the host's default theme remains monochrome. Palette outlines override
`flowContainerStroke`, which still colors card trim. Expanded frames stay
unfilled without palette/author fills. The earlier host extension also tints
non-palette frame outlines with `flowContainerStroke`; the pin uses it for trim only.
Remaining YAML and label behavior, exhaustive generated-ID collisions,
Broader CSS palette contexts, exact shadow blur and complete interaction/recovery
behavior remain open. `agentflow-basic.mmd`, `agentflow-scopes.mmd`,
`agentflow-anonymous.mmd` and `agentflow-roles-dark.mmd` are representative comparisons.

Run `npm run agentflow-interactions` to check the 26-case pinned interaction
model corpus (`-- --write` explicitly regenerates it). Agentflow scene parts
expose `Link` (URL and optional window target), ordered `Callbacks`, and the last
literal `Tooltip`, each with source provenance. `DescribeAt(point)` prefers the
tooltip; `Describe(part)` still describes the visible content. The metadata is
owned by the scene and survives parser reuse. Hosts can inspect it after hit testing:

```csharp
int index = scene.HitTest(point);
if (index >= 0) {
    ScenePart part = scene.Parts[index];
    string? tooltip = scene.DescribeAt(point);
    SceneLink? link = part.Link;
    IReadOnlyList<SceneCallback> callbacks = part.Callbacks;
}
```

Links bind to vertices present at the declaration; a later link replaces the
prior link and its window target. Tooltips can refer forward, and connector
replacement drops an earlier active link. Flow link declarations remain in the
syntax model without becoming active links. Hidden member actions do not move
to collapsed cards. Callbacks for visible vertex/flow ids are retained as inert declarations
for the host, with an aggregated warning that rendering does not invoke them.
URLs and callback arguments are retained as written; the host supplies action
handling and URL policy. Callbacks never become SVG scripts. Raster pixels stay
unchanged. Exhaustive malformed-interaction recovery remains partial.

Native SVG exports use transparent retained hit regions for links and vertex/card
tooltips. Expanded-flow tooltips remain host-only, as in the reference. Export
allows HTTP, HTTPS, mail and relative links after bounded raw/deep URL checks;
script/data schemes, network paths and markup-looking URLs are omitted. Raw scene
metadata is preserved. `new SvgOptions { RelativeLinksOnly = true }` restricts links
to relative URLs. This is an integrator setting; source directives do not change it.
`new SvgOptions { DisableInteractions = true }` restores static SVG output.
`_blank` links include `rel="noopener noreferrer"`. Refused URLs and dropped targets
currently have no SVG-export diagnostic channel; full warning parity and integrator
custom schemes remain open.

Run `npm run agentflow-svg` with `CHROME_PATH` to check the 33-case pinned SVG corpus
(`-- --write` explicitly regenerates it). For the native browser integration check,
also set `DIAGRAMMA_SVG_EXPORTER` to the built `Exporter.dll` before `npm test`.
The test exports a temporary fixture with .NET, prevents navigation, exercises
mouse/keyboard activation and compares browser pixels with annotations removed.

Run `npm run agentflow-clickable` with `CHROME_PATH` to check 28 pinned model/color
cases for clickable styles (`-- --write` explicitly regenerates them). A click adds
the `clickable` class only to a vertex/flow present at that declaration. Class order
is retained across inline classes, `class` assignments and clicks; later classes
override earlier ones, and direct `style` remains last. Connector replacement
clears the prior classes, while repeated connectors and named flows retain them.
`AgentflowNode.Classes` exposes the resolved order; written `StyleClassReference` spans remain
unchanged. As in the pinned parser, the value in `class A before,after` is one
literal class name, not two classes.

Comma-separated click targets are available through `Click.Targets`; the original
`Click.Target` text is retained. Each id has independent declaration-time binding,
tooltips and callback metadata. Unknown ids create no nodes, and forward links stay
inactive. The class marker does not execute callbacks or create a missing active
link. Named/generated edge classes are covered separately below; broader CSS and
full malformed-class recovery remain open.

`node coverage.mjs --rebuild --source-root CHECKOUT [--drift FILE]` rediscovers
the inventory and merges it into the existing one. Reviewed statuses, probes,
evidence and notes are kept for rows that still exist, and hand-added categories
are kept. Rows no longer discovered are dropped and listed in the drift report.

Comparison and width-sweep runs write `manifest.json` with the commit, tracked
diff hash, source-file hashes (including new harness files), working-tree status,
dependency versions, lock and coverage-inventory hashes, runtime and browser
versions, browser path, options and fixture hashes. Reports retain known info-version,
block-arrow and Cynefin-readability exceptions. Pixel scores never serve as
the completion gate.

The width sweep writes `measurements.json` after every completed case, before
acceptance assertions. Failed collection or validation also writes
`failure.json` with the error and completed-case count. Gantt checks intrinsic
task duration ratios, dependency endpoints and nonoverlapping rows at 300,
600 and 1200 px. This fixture's width-response contract expects compile widths
60, 180 and 420; the 1200 px result may equal the baseline. Vertical spacing
may differ from the reference. Fill and outline primitives count as one task.
Screenshots remain inspection aids.

Both renderers are attempted for each source, and each failure retains its
own error. A failed
renderer has an explicit error panel. V13 or Diagramma failures set a nonzero
exit code after writing the report. The portable report embeds only previews
and SVG downloads that actually exist.

For a complete local baseline, run the core and optional Windows font test
projects explicitly; `Diagramma.Fonts.Windows.Tests` is outside the solution.
Then run the comparison and width sweep with the configured browser. Retain
their TRX and output directories with the inventory revision. A baseline can
pass while the inventory still contains partial and unverified features.

The `.mmd` files in `tests\Diagramma.Tests\Fixtures\Comparison` cover every
built-in Diagramma parser, plus swimlanes and a flowchart with an unsupported
`step` curve. The latter is expected to produce a `NotRendered` diagnostic;
the corpus test checks this and rejects unexpected diagnostics.

Install .NET 10, Node.js 22.12 or later and chrome-headless-shell, Chromium or Chrome. From
`tools\mermaid-comparison` on Windows:

```powershell
npm ci --ignore-scripts
$env:CHROME_PATH = 'C:\path\to\chrome-headless-shell.exe'
npm run compare
```

Set `CHROME_PATH` to the actual browser executable; `npm install` in
`tools/benchmarks/js` puts a chrome-headless-shell in `tools/benchmarks/.cache/puppeteer`.
Microsoft Edge is refused: it copies your browsing data into each new profile.
Every script starts its browser through `openBrowser` in `browser.mjs`, with an
empty profile in the temp folder that is removed when the run ends, fails or is
stopped with Ctrl+C; the next run removes what a killed one left.

The repository npm lock file
retains historical corpus dependencies and the browser/image tools. Visual runs
resolve current Mermaid versions separately. The command builds the local .NET
exporter with at most four MSBuild workers, then writes a new `output\run-*`
directory and prints its `comparison.html` path. `comparison-portable.html`
embeds previews, original SVG downloads, exact source and diagnostics for sharing.
Each source always has v13 and Diagramma panels. The output directory is
ignored by Git. Run through npm/pnpm, or set `DIAGRAMMA_PACKAGE_MANAGER_JS` to
the package manager's JavaScript CLI when invoking Node directly.

`--fixture name` selects one fixture. `--fixtures path` selects a different
source directory, and `--output path` uses a new empty output directory.
`--available-width pixels` sets the Diagramma host budget (default 800px).
`DIAGRAMMA_SVG_EXPORTER` can name an already built exporter DLL to avoid rebuilding.

Mermaid uses its default theme; Diagramma uses the
opt-in `DiagramTheme.Default` approximation unless source configuration
overrides it. SVGs are fit independently into the same
960 × 640 white viewport, and are rasterized by the same browser. When the
Diagramma SVG has a solid background, reference previews are composited over
that color within their viewBox; downloaded SVGs remain unchanged. The applied
color is recorded per fixture as `compositingBackground` in the metadata.
Background differences themselves therefore require inspecting the SVGs. Gantt's
today marker is disabled in the fixture. Metadata's pixel differences
are noisy inspection aids, **not parity scores or pass/fail thresholds**:
differences in layout, aspect ratios, fonts, browser versions, operating
systems and antialiasing can be substantial even when semantics match.
Mermaid SVGs use deterministic IDs, but SVG bytes and screenshots are not
guaranteed identical across browsers or platforms. Review labels, shapes,
connections and missing elements side by side rather than comparing raw XML.

Run the Diagramma-only fixture and parser coverage checks without Node:

```powershell
dotnet test tests\Diagramma.Tests\Diagramma.Tests.csproj --no-restore -m:4 --filter FullyQualifiedName~ComparisonCorpusTests
```

Run that command from the repository root. The command does not test Mermaid.js
generation; `npm run compare` records every renderer's outcome and retains the
other panels when one cannot render a fixture.

## PNG against SVG

`size-corpus.mjs` compares the drawn size and the text, fill and stroke colours
of every upstream corpus and docs source both sides draw, for the types outside
the layered engine: `node size-corpus.mjs [--type a,b] [--worst 20] [--json <file>]`.
It prints a table per type and the worst sources, takes about ten seconds and
needs Chromium (`CHROME_PATH`).

`text-size.mjs` compares how many columns and rows the terminal text of every
flowchart, class, state, ER, requirement, use case and agentflow source takes in
Mermaid 13 and in Diagramma, at 80 and 160 columns:
`node text-size.mjs [--type a,b] [--worst 10] [--json <file>]`.

`lane-routes.mjs` counts the edge crossings, the bends, the lines over titles, the lines through
a node (behind its own box too), the pairs of lines on one track and the cramped pairs in
every swimlane source of a Mermaid 13 checkout, in Mermaid 13 and in one or more
Exporter builds, and fails unless every edge is read on every side:
`node lane-routes.mjs --source-root <checkout> --out <folder> --json <file> now=<Exporter.dll>`
(needs `CHROME_PATH`; about five minutes).

`lane-recordings.mjs` records what every step of Mermaid 13's swimlane routing does to those sources and to 500 generated
ones. `LaneRouteTests` holds our port to the small set in `Fixtures/SwimlaneRoutes`, and to the lot when
`DIAGRAMMA_LANE_RECORDINGS` names the folder:
`node lane-recordings.mjs --source-root <checkout> --out <folder>` (about four minutes, 14 MB; `--write` replaces the small set).

`layered-routes.mjs` does the same for every accepted conformance source of the layered types, notes'
links included: crossings by the sides a line comes from and leaves to (two lines that share a few
pixels of a track and leave it swapped cross), lines through another node's box, lines behind their
own, pairs of lines on one track for more than 10 px, cramped ones (side by side for more than 10 px, less than 8 px
apart), and apart from those the trunks both sides draw
on purpose, from the one point two edges start at or to the one they end at; the quarter turns, which see the corners in front of a
run under 3 px that the bends leave out; and the drawings whose boxes and lines all stand as in Mermaid 13 ("same"):
`node layered-routes.mjs --out <folder> --json <file> now=<Exporter.dll>`
(needs `CHROME_PATH`; about a minute and a half).
With `--generated 400` it takes its sources from `generated-graphs.mjs` instead: flowchart, state, class and ER graphs
of 5 to 25 boxes in up to four groups, made by chance from a fixed seed, the same on every machine. It then names
every drawing with more crossings, turns, shared tracks, cramped pairs or lines through boxes than Mermaid 13 (about
two minutes). `node generated-graphs.mjs <index>` prints one of the sources.

`architecture-routes.mjs` counts crossings, bends, lines through a service or a junction's point, pairs of lines on one
track and lines through a group's title for every architecture source of the corpus and the fixtures and 150 made from a
fixed seed, and names each drawing where ours is worse in one of them:
`node architecture-routes.mjs --out <folder> --json <file> now=<Exporter.dll>` (needs `CHROME_PATH`; about 15 seconds).

`refusals.mjs` looks for graphs Diagramma refuses and Mermaid 13 draws. `growing-graphs.mjs` makes twelve shapes (chains, rows, stars, links
back to the first box, dense and nested ones) in eight types, each larger than the one before; the first one refused, in text and in SVG
under the default, grid and tidy-tree engines, is a row of its table, if Mermaid 13 draws it.
`tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-refusals.json` records the rows, and the tool fails when a graph is refused at a
smaller size than recorded, or where none was. `--only text/default` does one of the four, `--out <folder>` keeps the sources, `--write`
records. Run it after a change to a limit or a budget. Mermaid 13 gets a
minute for each source; one it has not drawn by then is no row, and the output says so.

`render-faults.mjs` looks for text a reader cannot read: outside the canvas or
cut by a clip, over other text, over a line, wider than its box, covered,
under 8 px, or under 3:1 contrast (1.5:1 for a line). It draws every corpus and
docs source both sides accept without a width and at 300, 600 and 1,200 px, in
the light and the dark theme, and by the same rules Mermaid 13.0.0's drawing,
so a fault both have is told apart. The rules are in `render-rules.mjs`.

```
node render-faults.mjs                    # the table; exits with 1 on a fault render-faults-baseline.json does not hold
node render-faults.mjs --type gantt --kind over-line --list 20
node render-faults.mjs --write            # re-record the baseline; give each new row in `reasons` its reason
```

`png-check.mjs` asks whether Diagramma's PNG draws what its SVG draws. Both
come from one arranged scene (`Exporter --png-cases <cases.json> <directory>
[--scale N] [--theme name]` writes `<n>.svg`, `<n>.png` and `cases.json`), so
a difference is the PNG painter's or the SVG writer's, never the layout's.
Chromium draws the SVG onto a canvas of the PNG's pixel size, on the theme's
background, and the page compares the two; no pixels cross to Node and no npm
package is added.

```sh
# from tools/mermaid-comparison; about a minute for the 5566 cases on four shared cores
npm run png-check                        # fails when a case is worse than png-check-baseline.json
node png-check.mjs --show c4 10          # the 10 worst c4 cases into $TMPDIR/png-check/c4 (ours | Chromium | difference)
node png-check.mjs --show all 20         # the 20 worst of every type
node png-check.mjs --write               # re-record the baseline; review the diff
node png-check.mjs --sample 6            # a quick look: at most 6 cases per type
node png-check.mjs --json scores.json    # every case's scores
```

The browser is `CHROME_PATH`, as for the other scripts here. `DIAGRAMMA_EXPORTER` names
a built `Exporter.dll` and skips the build. The corpus is the comparison
fixtures plus the conformance corpus's accepted, drawn sources.

| Score | Meaning | Limit of `same` |
|---|---|---|
| `size` | the PNG's size is the SVG's viewBox times the scale, rounded up | must hold |
| `pixels`, `mean` | share of pixels over 48 apart in a channel; mean absolute difference | reported only |
| `geometry` | outside the SVG's text boxes: share of drawn pixels over 48 apart that the other image's 3×3 neighbourhood cannot explain | 0.005 |
| `fills` | share of the 8×8 blocks flat in both images whose colour is more than 6 apart | 0.002 |
| `blocks` | text included: share of drawn 8×8 blocks whose mean colour is more than 32 apart | 0.12 |
| `text` | text boxes where one side draws ink and the other (nearly) none | 0 |

Text is the expected difference: the PNG bakes the embedded outline font,
Chromium uses the font the SVG names or this machine's fallback. So the check
is strict where no glyph is (`geometry` masks the text boxes as Chromium lays
them out, grown by 2 pixels and 4% of their width; `fills` looks only at flat
blocks) and tolerant where one is (`blocks` averages glyph shapes away, `text`
only asks that both sides drew something). Label boxes from the scene were the
alternative; the SVG's own `<text>` boxes need no reflection into the scene and
mask what the reference actually painted.

A case is `same`, `known` (listed in `png-check-baseline.json` with its scores;
`known` there gives the reason per type) or `different`. The check exits
non-zero when a case outside the list differs, or a listed one measures worse
than its record by more than the slack (fonts differ between machines). A
listed case that is now the same is reported, not failed. The baseline was
recorded on Linux with headless Chromium; re-record it once on the machine
that will run it if its fonts move a score.

## Machine-readable triage

Each comparison writes `metadata.json` and `triage.tsv`, sorted by the number
of potentially missing v13 labels. The JSON includes viewBoxes, primitive and
heuristic node/edge counts, labels, computed fill/stroke palettes, opacity,
stroke widths, gradient counts, diagnostics and pixel differences. Counts
and label matches are approximate: wrapped text, backgrounds, CSS and different
SVG structures produce false positives and negatives. Pixel differences are
noisy visual aids, not proof of a bug or a parity score. Inspect the SVG/source
before changing rendering; the v13 block arrow remains a known exception.
The v13 Cynefin fixture also draws its transition through domain text; that
overlap is not a parity target.
For anomalous v13 behavior, read the Mermaid 13 model (`mermaid.prepare`) to
separate meaning from a layout defect; preserve verified semantics while
retaining the modern v13 style, and do not assume all v13 changes are cosmetic.

To re-analyze an existing report without rendering the corpus again:

```powershell
$env:WIDTH_REPORT = 'output\width-example\measurements.json' # optional
npm run metadata -- output\run-example
```

For a quick one-fixture visual check, run
`npm run compare -- --fixture sankey-colored`; only that source is exported and
captured by both renderers.

Set `WIDTH_REPORT` to a width sweep's `measurements.json` when those metrics
should be included. Standalone metadata cannot recover Mermaid warnings that
were not persisted by older reports; those are `null` rather than no warnings.

Rank an existing v13 comparison without re-rendering it:

```powershell
npm run assess -- output\run-example
```

This writes self-contained `assessment.html`, plus `assessment.tsv` and
`assessment.json`. The HTML embeds both previews and available source, diff
and SVG downloads, so it can be shared without the output directory. It
matches foreground colors in both directions within two pixels (RGB tolerance
36, white threshold 245), after each SVG is independently fitted into the
960 × 640 viewport. Scores below 90% are prioritized for review, not declared
noncompliant: large fills, dark backgrounds, font rasterization, scaling and
layout can dominate. A high score cannot rule out crossed lines, overlaps or
missing content. Missing-text and diagnostics flags are separate heuristics;
raw differing pixel counts remain noisy. Reference errors and missing previews
are reported as unavailable. Always inspect the underlying comparisons, including
known defects regardless of score.

## Mermaid 13 reference

`npm run compare` checks for the newest stable 13.x on every run. The v13
renderer runs in Node without a DOM; Chromium is needed only for the shared
screenshot viewport. This tool requires Node 22.12 or later.

Render success is acceptance of those examples, **not syntax or visual
parity**. `npm run header-corpus` checks every diagram header variant against
the pinned 13.0.0 parser; its fixture is also read by `HeaderParityTests`.

The v13 report also includes collapsible text side-by-side for manual inspection
of labels and connections, not an exact layout comparison. Unsupported text and
other width-80 failures are explicitly marked in the report. SVG and text
outputs may each omit different content, so neither alone proves parity.

The block fixture's edge renders as a zero-length path with the arrowhead
overlapping a node in v13. This reference defect is not a target for
Diagramma's edge routing.

## Width sweep

For a corpus-wide score and diagnostics at 320, 480, 768 and 1200 px, run
`npm run layout-corpus` with the same prerequisites. `-- --fixture cynefin`
limits the comparison to one fixture (the exporter still processes the corpus).
The new `output\layout-*` directory contains a self-contained `layout.html`,
`layout.json`, and each width's Diagramma SVG, diagnostics and scene-part
bounds. Labels are matched only when their normalized text is unique in both
SVGs; their position/size score is a triage aid, not compliance. Unmatched and
ambiguous text, scene-part bounds, intrinsic viewBoxes and displayed dimensions
are reported. Unique node/group IDs where the reference exposes them are compared
against Diagramma part bounds. Different group semantics may change the bounds and
missing IDs are reported rather than inferred. Rows rank by the lower available
label or part score; missing scores are not counted as matches. Candidate
stroke/text and later-fill/text intersections are reported
separately. Sampling may miss intersections and does not fully model paint
order, opacity, glyphs, clipping or knockout bubbles; inspect each candidate
manually.

Run `npm run width-sweep` with the same prerequisites and `CHROME_PATH`. It
builds the exporter and renders only the seven local `width-fixtures`, without
regenerating or changing the normal corpus report. It creates a separate
`output\width-*` directory with `index.html`, `measurements.json`, SVGs and
PNG captures. The HTML embeds its previews; the SVG/PNG links are local.
The sweep fails if its expected v13 direction or task-geometry changes,
Diagramma's narrow flowchart/class/usecase layouts or Gantt task geometry do
not change as expected, if rendering emits diagnostics or warnings, or previews
fail.

The v13 **per-render** option is `availableWidth` in pixels, not a browser
viewport or an `initialize` config property. Its DOM `mount` also supports
`availableWidth: true` for container-driven rerenders. This sweep calls the
Node API afresh at 300, 600 and 1200 px, without a Gantt `useWidth` override.
It renders Diagramma once without `Width` as a baseline, and again
for each width with that option set. `WrapWidth` remains a separate label
wrapping setting. Diagramma responds to the budget in flowchart, class and
usecase pixel layouts, and in Gantt's timeline geometry; swimlanes, cell
layouts, mindmap and C4 do not currently adapt. Gantt rounds the budget up and
caps it at 16,384 px. The source `gantt.useWidth` setting is not parsed.
The fixed-width Gantt renderer can omit section names or truncate task labels
when space is very limited. The option does not guarantee a fit and rejects
non-positive or non-finite values.
CSS forces all SVGs to the container width, including upscaling.
The report records intrinsic viewBoxes,
node group translation origins or task rectangles separately from displayed
dimensions and scale (the origins are centers for flowchart and use case, but
not necessarily class):
resizing an unchanged viewBox is **output scaling**, not layout adaptation.

On the pinned alpha and the supplied inputs, a recent Windows/Edge run gave:

| Case | v13 at 300 px | v13 at 600 / 1200 px | Diagramma baseline → adaptive |
|---|---|---|---|
| LR flowchart | viewBox 168 × 327; A→B down | 168 × 327 at 600 (down); 774 × 57 at 1200 (right) | 499 × 60 → 114 × 342 at 300 (down); unchanged at 600 and 1200 |
| LR class | 380 × 547; Request above Result | 405 × 560 at 600 (still down); 749 × 287 at 1200 (right) | 772 × 222 → 413 × 435 at 300, 438 × 460 at 600; unchanged at 1200 |
| Use case | 240 × 752; Customer→Browse down | 240 × 752 at 600 (down); 1153 × 157 at 1200 (right) | 814 × 123 → 155 × 602 at 300 and 600; unchanged at 1200 |
| Gantt | 300 × 148; Compile bar width 60 | 600 × 148 / 1200 × 148; bar width 180 / 420 | 881 × 140 → 300 × 140 / 600 × 140 / 1200 × 140; Compile bar widths 91.55 / 211.55 / 451.55 |
| Mindmap | 663 × 259 | unchanged | 746 × 277, unchanged |
| C4 containers | 1264 × 267 | unchanged | 886 × 286, unchanged |
| LR swimlane | 1973 × 381 | unchanged | 819 × 216, unchanged |

Gantt changes its timeline geometry, not direction; its fixed padding means
the bar widths are not a uniform scaling of the 300 px drawing. The class and
usecase fixtures intentionally exceed the narrow width so the responsive
layered layout can be observed. These observations do not establish behavior
of other inputs, diagram types, configurations, browser mounts or widths; the
dedicated flowchart above avoids the unsupported step curve. The 480 px-high
captures can clip tall images; inspect the SVG and intrinsic measurements when
in doubt.
Mermaid v13 remains an unstable alpha. The two engines use different text
metrics and graph algorithms, so a budget can trigger at different widths.
Diagramma follows the alpha layered engine's selection policy: try the original
layout, then a tighter layout only if it overflows and tightening reduces width;
below 640 px, horizontal layouts that still overflow may turn downward if that
is narrower. Tightening halves node spacing, multiplies rank spacing by 0.75
and cluster padding by 0.6. A failed trial retains the last valid layout.

Run `npm run agentflow-labels` to verify 36 independently pinned block-label cases (`-- --write` regenerates them). Literal/folded text, indentation, paragraphs and newline controls are compared separately from authored spans. Remaining YAML semantics stay partial.

Run `npm run agentflow-quotes` to verify 29 quoted-label cases. The corpus retains
reference text and errors, with an explicit exception for valid YAML escaped
quotes that the pinned lexer rejects. Tests check LF/CRLF, raw spans, invalid
escape recovery and rendered label text. Other YAML/label semantics remain partial.

Run `npm run agentflow-identities` to verify 23 pinned identity cases. The tests
check semantic membership, collapse, source nesting and drawn edge endpoints.
Expanded-container-to-member edges now use reserved interior lanes, removing the
two earlier routing exceptions. Seventeen focused checks cover boundary ports,
source/hit metadata, nested/collapsed members, narrow layouts, styles, curve
selection and layout vertex limits. Labels remain beside their connections;
the additional interior space can widen frames.

Run `npm run agentflow-shapes` to check 64 pinned shape cases. Role aliases and
bracket forms resolve separately from accepted-but-unsupported shape names.
Removed/unsupported fallbacks carry distinct warnings at the winning bracket
or metadata block. Hidden nodes, connectors and flows suppress those findings;
invalid names remain errors with recovery to later nodes.

Run `npm run agentflow-label-values` to check 82 pinned label-value cases, both
with and without an earlier label. Numbers, booleans, nulls and flow lists
follow the pinned truthiness/conversion rules, with warnings for non-text values.
Tests retain raw metadata spans and check rendered text, replacement, parser
reuse and warning multiplicity. General YAML maps remain partial.

Run `npm run agentflow-label-types` to check 51 pinned label-type cases. The
resolved public `AgentflowNode.LabelType` differs from the authored quote form.
Types apply with a truthy label in the same block, independent of key ordering;
invalid types warn and use markdown. Tests include bracket/flow titles, block
labels, converted values, source quote preservation and parser reuse. Markdown
uses the measured inline styles described below; exhaustive label grammar remains
partial.

Run `npm run agentflow-collections` to check 43 collection/recovery cases, tested
with LF and CRLF. Indented maps, lists, list-map items, empty values and comments
retain raw ranges. Brace-style maps are rejected by the pin's lexer; valid comment
punctuation is an explicit exception. Nesting limits and parser reuse are checked.

Run `npm run agentflow-edge-classes` with `CHROME_PATH` to check 32 pinned model
and browser-painted cases. `AgentflowEdge` exposes resolved IDs, original ID spans,
endpoints and ordered classes. Checks cover duplicate IDs, fan-in/fan-out ownership,
shared node/edge IDs, implicit clickable classes, stroke color/width/dash and
link-style overrides. Edge classes apply at declaration time; direct `style` and
implicit `default` classes do not style edges. Broader CSS remains partial.
Separate CPU checks verify authored stroke colors in both host and Mermaid themes
and retain the written class reference's edge owner.

Run `npm run agentflow-reserved` to check 22 reserved-ID cases, each tested with
LF/CRLF. Ordinary `connectors` placeholders omit vertices and their incident
edges; semantic label/shape/view values are ignored, and later connector
declarations use their own labels. Unresolved IDs warn at their original range.
Raw metadata remains retained. Flow and connector declarations ignore vertex-only
metadata, including reserved placeholder promotion. Full related-location warning
parity remains partial.

Run `npm run agentflow-rich-labels` with `CHROME_PATH` to check 59 browser-painted
inline label cases. Agentflow pixel labels retain mixed bold/italic, code fonts,
HTML emphasis and literal text/string distinctions across nodes, flows and edges.
Runs use their own measured advances, keep long words whole and share baselines.
Separate checks cover wrapping, CPU style output, raw spans and parser reuse.
Standard numeric HTML entities decode once as an explicit exception to extra
ampersands left by the pinned preprocessor. Exhaustive rich-label wrapping remains
partial.

Run `npm run agentflow-bullets` with `CHROME_PATH` to check 15 browser-painted list
cases. Markdown dash/star bullets use shared indentation, one nested marker and
measured hanging continuation lines. Plain text/string labels retain their list
markers. Separate narrow-layout checks cover alignment and unchanged source labels.

Run `npm run agentflow-label-wraps` with `CHROME_PATH` to check 24 browser cases
at widths 40, 80 and 160. Rich runs retain content and styles across CJK, hyphen,
zero-width-space and soft-hyphen breaks. Soft hyphens are hidden unless chosen as
a line break. Separate boundaries check fitting words, punctuation attachment
and whole emoji. Exact line geometry and exhaustive Unicode wrapping stay partial.

Run `npm run agentflow-scalars` to check 58 pinned metadata scalar cases.
These cover plain-value rejection, ignored and nested metadata, quoted/literal
text, and recovery without partially applying node attributes. Local tests run
each case with LF and CRLF and arrange accepted diagrams as pixel scenes.

Run `npm run agentflow-joined-metadata` for 28 pinned adjacent-block cases.
They cover ordinary field boundaries, shared label/type resolution, empty blocks,
duplicate keys, rollback and coercion warning ranges. Splitting a key or scalar
across delimiters is covered separately by the fragment corpus below.

Run `npm run agentflow-plain-labels` for 29 pinned scalar-continuation cases.
They cover folding, blank lines, nested map/list values, ignored metadata and
malformed indentation. Local LF/CRLF tests check model text, types, warning ranges,
pixel scene content and retained raw spans.

Run `npm run agentflow-flow-lists` for 68 pinned flow-list cases, checking labels
and ignored payloads. Comment placement, nested lists, multiline plain items and
quoted-value boundaries are covered. Escaped quotes retain the existing explicit
YAML compatibility exception. Local cases run with LF and CRLF.

Run `npm run agentflow-label-diagnostics` for 29 pinned render-warning cases.
The pixel path reports unsupported HTML styling and literal math/icon syntax,
aggregating source locations while retaining useful text. Hidden members and
non-label metadata do not warn; repeated arrangement does not repeat the same
reports. Inline math/icon drawing and broader caption/export warnings remain open.

Run `npm run agentflow-metadata-keys` for 20 pinned key-decoding cases, including
decoded duplicate detection, colon-containing names, malformed escapes and flow
collapse. `FlowchartNodeProperty.NormalizedKey` gives lookup text; `Key`/`KeySpan`
remain raw. Escaped quotes retain the documented YAML compatibility exception.

Run `npm run agentflow-metadata-commas` for 37 pinned block/flow comma cases.
Multiline plain values retain commas. Syntax failure alone selects the one
line-trailing-comma retry; semantic shape errors do not. Quotes, flow collections
and block scalar content protect their commas. Local LF/CRLF checks cover source
ranges, coercion warnings, recovery and independent repeated mappings.

Run `npm run agentflow-metadata-fragments` for 37 pinned fragment cases. Keys,
plain/single-quoted values, lists, shape/type names and block scalar content can
cross adjacent block delimiters. Double-quoted chunks protect literal delimiters.
Local LF/CRLF tests check joined semantics, collapsed flows, raw source ranges,
warning locations, chained statements and replacement edge properties. Logical
metadata retains an authored-offset map; the original document stays unchanged.

Run `npm run agentflow-nested-collections` for 68 pinned nested collection cases.
Compact nested sequences, quoted-key sequence maps and multiline flow-list values
are checked for labels and ignored payloads. Local LF/CRLF tests cover coercion
warnings, raw ranges, comments, closing indentation, retry/fragments, malformed
recovery and bounded nesting. Brace maps and broader YAML remain partial.

Agentflow shadow controls now include explicit `dropShadow: none`, monochrome Redux defaults,
and sharp literal `drop-shadow(x y [0] color)` values. Signed numeric/px offsets
are bounded to 100px; literal colors retain alpha and the canvas expands for the
extra ink. Expanded-frame shadows preserve filled versus outline-only silhouettes.
Thirty-six pinned browser-filter cases cover defaults and disabling.
Literal sharp filters intentionally honor valid authored values where the pinned
renderer falls back. Blur, multiple filters and unresolved CSS contexts remain
diagnosed with usable defaults; source-theme opt-out and host resolution apply.

Run `npm run agentflow-shadows` with `CHROME_PATH` to reproduce the pinned filter corpus.
Sharp outline shadows retain authored dash patterns in both SVG and CPU raster output.

Run `npm run agentflow-sequence-keys` for the pinned key corpus.
Agentflow flow-sequence metadata keys now normalize before field lookup and
duplicate detection, including nested/quoted keys and typed scalar items. A
36-case pinned corpus covers aliases for labels, shapes, label types and flow
collapse, malformed keys, fragments and recovery. Raw key/value spans stay
authored; key nesting is bounded to 64. Implicit sequence keys must stay on one
line. Valid single-line sequence keys in block mappings are an explicit YAML
extension where the pinned block-key reader rejects them.

Run `npm run agentflow-scalar-keys` for the pinned scalar-key corpus.

Run `npm run three-diagram-corpus` to reproduce the pinned Pie, ER and Architecture
core-audit corpora (`-- --write` explicitly refreshes them). The corresponding
`DiagramCompletionTests` compare parsing, semantic content and topology, retain
source spans, verify recovery, and exercise SVG/CPU output. Similar, readable
diagrams are the rendering gate; pixel identity is excluded. See `ast-audit.md`
for remaining partial configuration and presentation areas.

Run `npm run last-eleven-corpus` for Agentflow, Block, Class, Flowchart,
Flowchart lanes, Gantt, Info, Railroad, Usecase, Wardley and XYChart
(`-- --write` explicitly refreshes snapshots). The 175 pinned cases include
independent Gantt scheduler results. `LastElevenCompletionTests` checks grammar,
models, source retention, topology and readable SVG/CPU exports in both themes
at narrow/wide budgets. The inventory preserves the remaining full-spec work;
all bundled modules having a core pass does not imply full compliance.

Run `npm run configuration-corpus` to reproduce twelve prepared Mermaid 13
configuration snapshots (`-- --write` explicitly refreshes them). These use
strict JSON directives and YAML front matter through the real configuration
resolver. `FlowchartConfigurationTests` checks authored layout/SVG options,
scoped theme precedence, null omission, invalid fallbacks, source retention and
readable SVG/CPU exports in both appearances. Diagramma's lenient directive
syntax remains an extension; absent settings keep its existing default metrics.

The runnable sources in `samples/mermaid-configuration` show Sequence role fonts,
alignment and frames, Packet row geometry, and Kanban column metrics. From the
repository root, export them with the existing comparison exporter:

```text
dotnet run --project tools/mermaid-comparison/Exporter -- samples/mermaid-configuration artifacts/configuration-examples --available-width 800 --parts
```

Each source uses ordinary Mermaid front matter. The width argument is a host
budget supported by selected layouts, not a hard fit guarantee. Source column
widths may expand to preserve readable text. These samples cover selected pixel
settings; they do not imply complete configuration or cell-rendering support.

To look at every diagram of a Markdown file (its `mermaid` blocks) or of a folder
of `.mmd` files, `--images` writes the pixel scene as SVG and PNG and the
80-column cell scene as SVG, baked PNG and cell-mode PNG, on a dark background:

```text
dotnet run --project tools/mermaid-comparison/Exporter -- --images tests/Diagramma.Tests/Fixtures/mermaid.md artifacts/images
```

Run `npm run kanban-geometry-corpus` for fifteen native-rendered width/padding
cases with actual column widths and independent outer-bound deltas. Pixel checks
cover actual column/card sizing, translated labels, readable narrow metadata,
source-backed parts, invalid fallback/deduplication and CPU/SVG exports. Source
column widths remain minima when unbroken words require more room.

Run `npm run render-semantic-corpus` to verify the pinned native rendered-content
snapshot for Venn, Radar, Cynefin, Sequence and Packet. The .NET companion checks
painted labels in both appearances, Sequence endpoints/fragments and Packet
split-field ranges/counts. Pixel equality is not required; corresponding data
and relationships are. This representative corpus does not establish full
conformance for these families.

The same corpus includes Flowchart branches/cycles, State transitions, Class
markers, ER cardinalities, Kanban columns/metadata and Ishikawa causes. Graph
checks compare native node identities and semantic endpoints, then verify route
ends reach the corresponding nodes. Group/card bounds enforce authored
containment; nested cause bones must meet their parent bones. Class SVG
declaration order is resolved through native marker semantics. Compact Kanban
uses explicit metadata role labels, so its independent expected text is derived
from the native model rather than requiring identical badge presentation.

Zero-value examples cover all-zero and mixed Sankey flows plus empty Venn sets
and intersections. Sankey keeps zero data/hit values while drawing thin
connectors and reserving room for zero-node labels. Venn omits zero-area paint
without changing the authored source and accepts a titled, all-zero diagram.

C4 examples cover generic/fixed-type boundaries and deployment nodes, including
named descriptions, omitted/empty types, literal `$` text, repeated named types,
sprite/tag/link slots and nested membership. Assertions compare actual native
caption content and check that nested groups/applications remain inside their
native parents. Unsupported metadata stays in source and is reported once;
this does not certify all C4 named structural attributes or interactions.

Block examples cover horizontal/vertical grids, nested groups, spans, return
paths, opposite-direction links and self-links. Pixel checks keep routes clear
of intervening blocks and captions clear of node text and each other. Wrapped
captions retain every word. Spacing may expand beyond the native grid so the
connections remain readable; cells and authored block order are unchanged.
Block identities and directed endpoints are extracted independently from native
SVG annotations; retained paths must reach those endpoints, including self-links.

Gitgraph examples use explicit commit IDs and native SVG parent links, branch
identities and commit centers. Both appearances retain the same parents and
relative commit/lane order in LR, TB and BT directions, including merges and
highlight/reverse commits. These checks do not require equal spacing or generated
hashes, and do not cover every Gitgraph command or configuration option.

Run `npm run cynefin-description-corpus` for thirteen native-rendered visibility
cases with subtitle/domain counts, including scalar/collection truthiness and
merged nulls. Pixel tests verify actual subtitle visibility, name/badge positions,
retained items and transitions, malformed recovery, source spans and CPU/SVG ink.
Confusion shows the native first three items plus a `+N more` summary, with omitted labels retained in hit metadata.

Run `npm run ishikawa-padding-corpus` for fourteen native-rendered outer-padding
cases with reference view boxes. The corpus checks the native canvas deltas;
pixel tests check unchanged bone/text sizes, translated content, zero-padding
stroke containment, source retention, warning deduplication and CPU/SVG output.
The host appearance defaults remain in effect when no source padding is supplied.

Run `npm run venn-canvas-corpus` for twenty-six native-rendered canvas/padding
and scoped classic-theme cases. Pixel tests check actual fitting, preserved area
ratios/overlaps, theme precedence/opt-out, source retention and CPU/SVG output.
Configured tiny canvases use proportionate fonts and preserve every text line.
Circles grow uniformly to fit text in the correct set/intersection regions,
preserving area and overlap ratios; detached label stacks are not used.

Run `npm run radar-canvas-corpus` for twenty native-rendered plot/margin cases
with independent spoke origins, lengths and view boxes. Source plot sizing is
distinct from the host's whole-image width budget. Pixel tests cover rectangular
plots, independent margins, axes-only consistency, readable tiny layouts,
title/legend/curve containment, invalid settings and source-retaining CPU/SVG output.

Run `npm run radar-factor-corpus` for fifteen native-rendered axis/label/tension
cases with reference spoke lengths and curve paths. Tests verify actual spoke
lengths, independent label/data effects, contour changes, polygon invariance,
axes-only pixels, source retention, diagnostics and unclipped CPU/SVG geometry.
Axis/label factors are bounded to 0–10 and tension to 0–1; canvas sizing/margins
and full typography/theme behavior remain separate work.

Run `npm run palette-escaping-corpus` with `CHROME_PATH` set for thirteen
native-rendered escaped palette cases with computed browser colors. Agentflow
border/fill and XY flat/nested/shared palette colors are checked in both
appearances, SVG and CPU pixels. Host resolvers keep raw lists and original spans;
double-quoted entries decode at color consumption, while YAML single quotes stay
literal. Invalid lists retain atomic fallbacks and stable diagnostics.

Run `npm run packet-configuration-corpus` for twenty-two native-rendered Packet
settings cases, including independently captured piece rectangles and bit labels.
Tests verify row splitting, ascending/descending placement, numeric strings,
padding, visibility/truthiness, retained source/parts and CPU/SVG output in both
appearances. Tiny pieces use readable range/label legends; row heights have text
minima. Lengths are bounded to 10,000px and whole bits-per-row to 1–4,096.

Run `npm run sequence-font-corpus` for twenty-three native-rendered typography
cases. Native SVG font group attributes provide independent size, family and
weight evidence. Tests exercise actual wrapping/paint, title/root/scoped
inheritance, CSS size units, embedded and host raster faces, source spans and
fallbacks. Sizes are bounded to 1–256px; intermediate weights explicitly warn
and approximate normal/bold. Complete CSS/browser font behavior remains open.

Run `npm run sequence-alignment-corpus` for ten independently prepared
message/note alignment cases. Tests compare real label anchors against arrow
endpoints and note padding, including replies, self routes and participant
creation. Escaped keys, YAML/JSON, precedence and null omission are retained.
Individual lines inside multiline blocks keep centered line layout.

Run `npm run sequence-details-corpus` for twelve independently prepared
Sequence frame/note/activation and self-loop settings cases. Geometry tests check
bar widths and endpoints, note interiors, nested frame/tab spacing, grouped
participants and square/curved route hit testing in both appearances. Authored
zero lengths retain readable text/tab minima and one-pixel activation bars.
Alignment, font settings, native coercions and cell parity remain open.

Run `npm run sequence-configuration-corpus` for thirteen independently prepared
Sequence configuration snapshots (`-- --write` refreshes them). The accompanying
`SequenceConfigurationTests` checks both appearances' source dimensions, spacing,
margins, wrap/number/mirror behavior, precedence, typed invalid fallbacks and
SVG/CPU outputs. The inventory also discovers Sequence defaults from its shared
pixel metric table, keeping unsupported frame/note/activation settings visible.

Run `npm run chart-configuration-corpus` for the nine Cartesian and thirteen
Sankey prepared-config cases (`-- --write` refreshes them). `ChartConfigurationTests`
checks source merging, dimensions, orientation, node metrics/labels/alignment,
invalid fallbacks, retained chart data and SVG/CPU outputs in both appearances.

Run `npm run svg-configuration-corpus` for 108 native-rendered responsive-sizing
cases across 27 more families (`-- --write` refreshes them). The root SVG's width
is checked against the requested boolean. `SvgConfigurationTests` checks both
appearances, YAML/JSON, LF/CRLF, null merging, invalid/repeated settings and exact
CPU-pixel invariance. Absent settings keep Diagramma's current default sizing.

Run `npm run configuration-escaping-corpus` for twenty-two prepared-config quoting
and escape cases (`-- --write` refreshes them). `ConfigurationEscapingTests`
checks decoded values and real setting effects, retained source, invalid-escape
recovery and readable multiline affixes. Legacy lenient directives remain an
extension; full YAML and canonical array settings are not certified by this pass.

Run `npm run second-three-corpus` for Timeline, Requirement and Sequence
(`-- --write` explicitly refreshes the snapshots). Sequence message-number
expectations are extracted from the pinned renderer's SVG; they are not computed
by Diagramma or a copied counter implementation. The corresponding
`SecondDiagramCompletionTests` cover semantic content, topology, source spans,
recovery and representative SVG/CPU exports. Large number badges deliberately
expand for readability rather than matching the reference's small circles.

Run `npm run five-diagram-corpus` for Journey, Kanban, Gitgraph, State and C4
(`-- --write` explicitly refreshes snapshots). `FiveDiagramCompletionTests`
checks the pinned grammar/model, topology, retained authored syntax, recovery
and representative SVG/CPU exports. Readable multiline Kanban metadata is an
explicit extension; invalid Journey scores and cyclic duplicate Git commits
retain diagnostics. See `ast-audit.md` for the remaining partial areas.

Run `npm run ten-diagram-corpus` for Quadrant, Radar, Sankey, Packet, Treemap,
Mindmap, Ishikawa, Cynefin, Venn and TreeView (`-- --write` explicitly refreshes
snapshots). `TenDiagramCompletionTests` checks grammar, values, hierarchy,
recovery, retained source and representative readable SVG/CPU exports. Radar
skips positional curves with the wrong value count; Cynefin retains earlier
domain blocks while rendering the last; Venn retains authored nonpositive sizes
but omits their zero-area paint. All-zero Sankey flows retain zero labels and
thin connectors. Strict invalid Sankey flow diagnostics remain an explicit
difference. These core fixtures do not replace the rendered-content and route
checks described above.

Typed scalar metadata keys now use canonical YAML/JavaScript property names: null
and empty keys, booleans, decimal/radix/exponent numbers and nonfinite numbers.
Quoted keys stay literal; sequence nulls retain their distinct empty-string name.
Sixty-nine pinned cases cover aliases, duplicate rejection, separate and joined
mappings, LF/CRLF and recovery. Authored key/value spans survive pixel arrangement.
Unquoted alias, anchor, tag and reserved-prefix keys are rejected with recovery;
quoted equivalents and interior punctuation stay literal. Broader YAML key
grammar validation remains separate work.

Run `npm run three-diagram-corpus` to reproduce the pinned Pie, ER and Architecture
core-audit corpora (`-- --write` explicitly refreshes them). The corresponding
`DiagramCompletionTests` compare parsing, semantic content and topology, retain
source spans, verify recovery, and exercise SVG/CPU output. Similar, readable
diagrams are the rendering gate; pixel identity is excluded. See `ast-audit.md`
for remaining partial configuration and presentation areas.

## Visual review

`visual-review.mjs` renders a corpus with Mermaid 13 (its browser bundle, in
Chromium) and with Diagramma (the Exporter's SVG, rasterised in the same
Chromium page, so both use the same fonts) and writes per-type contact sheets:
Mermaid 13 left, Diagramma right, the source collapsed below each pair.

```sh
dotnet build Exporter/Exporter.csproj -m:1
DIAGRAMMA_EXPORTER=$PWD/Exporter/bin/Debug/net10.0/Exporter.dll \
CHROME_PATH=/path/to/chrome \
node visual-review.mjs --upstream /path/to/mermaid-checkout --output /tmp/visual-run \
  [--type flowchart,class] [--limit 20] [--jobs 2] [--sources docs,grammar,fixtures,e2e-specs] \
  [--theme forest]
```

`--theme` draws both engines in one host theme: `default`, `forest`,
`neutral`, `dark` or `base` (Diagramma's classic host themes, against Mermaid
13's `classic`, `forest`, `neutral`, `classic-dark` and `base`), or
`mermaid13` / `mermaid13-dark` (Mermaid's `default` and `dark`). Mermaid takes
it through `initialize({ theme })`, Diagramma through the Exporter's trailing
`--theme NAME`. A source's own theme still wins on both sides. A verdict keyed
`<theme>:<id>` in `visual-reviewed.json` wins over the plain one under that
theme, and `summary.json` records the theme.

Sources: `docs` (every docs example; from the committed docs corpus without
`--upstream`), `grammar` (the `.sample`/`.agree` sources of the conformance
corpus Mermaid accepts), `fixtures` (the diagrams of
`tests/Diagramma.Tests/Fixtures/mermaid.md`), `e2e-specs` (static template
literals in upstream `e2e/rendering/**/*.spec.*` that Mermaid detects as a
diagram) and, opt-in, `review` (the committed review-only cases in
`review-fixtures/`, `<type>-<engine>-<n>.mmd`: the `layout: swimlane` and
`layout: compass` peer layouts on every graph type), `e2e-mmd` (upstream
`e2e/diagrams/**/*.mmd`) and
`e2e-rendering` (the graph argument of each `imgSnapshotTest`, `renderGraph`
and `renderForDom` call in those specs: literals, `dedent`, arrays and
`const` names, dedented; arguments built at run time are counted). Sources
are deduplicated by normalised text and grouped by Mermaid's detected type;
`--limit` caps each type. The output directory must be outside the repository
and empty; it holds `index.html`, `sheets/<type>.html`, `img/` (PNG and SVG of
both engines), `ranking.json` and `summary.json`.

Each pair gets a first-pass `badness` (`visual-metrics.mjs`, tested by
`visual-metrics.test.mjs`): word recall and precision of the drawn text
(Mermaid's SVG text against Diagramma's SVG text), the aspect difference of
the two drawings, node and edge counts (Mermaid's `data-ast` marks against
Diagramma's scene parts, counted alike: `mermaidCounts` and `sceneCounts`, so
kanban columns, block composites and use case notes count on both sides, and
a ticket link or a class note anchor on neither) and a pixelmatch distance of both images stretched
into the same box. A Diagramma failure or crash on a source Mermaid renders
ranks above every drawn pair. Sheets and `ranking.json` list each type worst
first. The score orders the review; it is not a verdict: look at the pairs.

A pair is flagged (`flagged` in `visual-metrics.mjs`) when Diagramma fails,
Mermaid draws words Diagramma does not, or the node or edge counts differ.
`visual-reviewed.json` records the flagged pairs a person has looked at, by
corpus id, with a verdict: `a` (a meaning difference, fixed; `fixedBy` names
the commit), `a-left` (a meaning difference left, with the reason), `b`
(cosmetic or layout) or `c` (deliberate, recorded in
`deliberate-differences.json`). Each card shows its verdict or "Flagged, not
reviewed"; `summary.json` gives `review.flagged` and the `review.unreviewed`
pairs, and the index and the log give the counts. Add a pair there once it
is looked at.

## Config key warnings

`node config-key-schema.mjs --source-root CHECKOUT` writes
`src/Diagramma/Mermaid/Parsing/Configuration/ConfigKeySchema.Generated.cs` from Mermaid 13's
key tree (`packages/core/src/config/generated/keys.ts`), its integrator-only
keys (`secure.ts` and the default `secure` list) and the layout-grid and
layout-tidy-tree config fragments, which Diagramma builds in. `node
config-key-warnings.mjs` records Mermaid 13's `CONFIG_UNKNOWN_KEY`,
`CONFIG_REMOVED_KEY`, `CONFIG_SECURE_KEY` and `LOOK_REMOVED` warnings for 26
probes and every corpus case that sets config, into
`tests/Diagramma.Tests/Fixtures/Conformance/mermaid13-config-key-warnings.json`;
`ConfigKeyWarningTests` compares codes and messages in order.

`config-key-gaps.txt` triages the config keys Mermaid 13 accepts from diagram
text that Diagramma did not read: inert, read (implemented or open, with the
read site), JS-only, or done elsewhere. `node config-key-triage.mjs` re-runs
its render-diff half: each key rendered by Mermaid 13.0.0 with and without it,
on a diagram of its type, and the SVGs compared byte for byte.
