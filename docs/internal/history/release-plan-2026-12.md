# Release plan: Diagramma 1.0

The plan from 2026-12-19 to 2026-12-28, as it stood. What is still open is in [the release plan](../release-plan.md), which gives the
line of each item here, so add no lines. It replaced the queue in the old [`todo-2026-12.md`](todo-2026-12.md);
that and [`ast-audit.md`](../ast-audit.md) stay as evidence.

## Goal

Support every diagram type in **Mermaid 13** so that a person comparing
Diagramma's output with Mermaid's sees the **same diagram**: the same things,
with the same labels, connected the same way, grouped the same way, in the same
order and direction. Exact geometry, pixels, fonts and routing are **not**
goals. Clear, readable output may differ in style.

**The only reference is Mermaid 13** (13.0.x as it ships). Mermaid 12 is no
longer a comparison target: where the two disagree, 13 wins, and v12 is not
used to settle ambiguous cases.

Upstream changes quickly in its newer diagram types. The plan therefore
separates finishing what is stable now from following upstream as it moves.

## What changed since the todo was last reassessed

1. **Mermaid 13.0.0 is stable** (published 2026-12-16; `latest` on npm). The
   repository still treats `13.0.0-beta.6` as the newest reference.
   `tools/mermaid-comparison/package.json` pins `13.0.0-alpha.4`, and
   `docs/internal/mermaid-coverage.json` is a 13.0.0-alpha.4 inventory.
2. **13.0.0 ships the same 35 diagram modules Diagramma registers**, so no
   diagram type is missing. 13.0.0 registers 41 diagram ids (plus `error` and `---`),
   because the four railroad grammars, flowchart/flowchart-elk/swimlane,
   c4/c4beta and json/yaml count separately.
3. **13.0.0 dropped the `-beta` header requirement** for most new types.
   Checked against 13.0.0's own parser on 2026-12-19:

   | Header 13.0.0 accepts | Diagramma |
   |---|---|
   | `radar` | rejects |
   | `railroad`, `railroad-ebnf`, `railroad-abnf`, `railroad-peg` | rejects |
   | `swimlane` | rejects |
   | `treeView` | rejects |
   | `venn` | rejects |
   | `wardley` | rejects |
   | `cynefin` | rejects |
   | `usecase` | rejects |
   | `architecture`, `ishikawa`, `sankey`, `packet`, `block`, `treemap`, `xychart`, `json`, `yaml`, `zenuml`, `agentflow`, `flowchart-elk` | accepts |

   This is the first concrete fix (phase 1).
4. **Mermaid 13 exposes its semantic model headlessly.** In Node with jsdom
   and no browser, `mermaid.prepare(source)` returns `.parse` with `model`,
   `ast`, `diagnostics` and `symbols`. Two examples:
   - Flowchart: `direction`, `vertices` (id, text, shape type, classes, styles),
     `edges` (start, end, arrow type, stroke, text, length), `subgraphs`
     (title, members), `links`, `tooltips` and `callbacks`.
   - Sequence: `participants`, `boxes` and ordered `statements`.

   This gives an automated oracle for "same meaning" (phase 3), much cheaper
   than rendered-SVG checks.
5. **Mermaid 13 also renders ASCII for every type**
   (`supportsFormat(id, "ascii")`). That is a possible reference for the
   deferred cell path. It is not needed for 1.0.
6. The npm packages contain **no grammar sources or source maps**. Rebuilding
   the inventory needs the upstream repository at tag `v13.0.0`.

## Backward compatibility with v12 (checked 2026-12-19)

Mermaid 13 is backward compatible in **syntax**, with one known exception in
**behavior**:

- Accept/reject: 354 sources from this repository (tests, samples, width
  fixtures) plus 20 hand-written legacy forms were parsed by 12.4.1 and
  13.0.0. Every source 12.4.1 accepts, 13.0.0 also accepts; 104 are accepted
  only by 13.0.0. The legacy forms covered `graph`, `classDiagram-v2`,
  `stateDiagram` v1, `click`, sequence `rect`/`critical`/activations,
  markdown strings, `@{ shape }`, classic C4, gantt, pie, ER, git, journey,
  mindmap, timeline, quadrant, requirement and `init` directives.
- Behavior change: an `%%{init}%%` directive that is not JSON is ignored by
  13.0.0, with an `INVALID_DIRECTIVE` warning, and the diagram uses default
  configuration. Unquoted keys (`{theme: 'forest'}`) fall in this case.
  Single-quoted JSON (`{'theme':'dark'}`) is still accepted. Diagramma
  currently applies unquoted-key directives, which is v12 behavior (phase 1).
- `%%{config: …}%%` is not a configuration directive in 13.0.0 (no effect,
  no warning).

Only this behavioral sample was checked, not every family's semantics under
both versions. Since v12 is no longer a target, other v12-only behavior needs
no further search: phase 3 compares against 13 directly.

## Definitions

### Same meaning (the acceptance contract)

Each diagram type gets a written **semantic projection**: the facts that must
match between Mermaid 13's `model` and Diagramma's syntax tree and scene.

| Fact | Examples | Must match |
|---|---|---|
| Elements | nodes, participants, classes, states, entities, tasks, commits, slices, cards, blocks | set of ids and kinds |
| Text | labels, titles, notes, member lists, descriptions | decoded text (whitespace-normalized; markdown reduced to text plus emphasis runs) |
| Relationships | edges, messages, relations, transitions, links between sets | endpoints, direction, arrow/line kind, label, cardinality/multiplicity |
| Grouping | subgraphs, boxes, namespaces, composite states, boundaries, lanes, sections | membership and nesting |
| Order | sequence statements, gantt tasks, git history, timeline periods, packet bits, kanban columns | authored order wherever order carries meaning |
| Direction / layout intent | `LR`/`TB`, per-subgraph direction, horizontal xychart | same orientation |
| Values | chart data, axis ranges, scores, dates and durations, bit ranges | same numbers after Mermaid's coercion |
| Meaningful styling | `classDef`/`class`/`style`, `:::`, critical/done/active, highlights | applied to the same elements; colors may be re-themed only where nobody authored them |
| Interaction | `click`, links, tooltips | exposed as metadata (never executed) |
| Acceptance | valid and invalid input | Mermaid accepts → Diagramma accepts; Mermaid rejects → Diagramma reports an error diagnostic |

The following are **not** part of the contract: coordinates, sizes, routing
shape, default-theme colors, fonts and pixel similarity.

**Readability floor** (Diagramma's own requirement): no clipped text, no
overlapping labels, and at least 8 px text in the default layout. A
narrow-host fit that shrinks text is a host decision, not a meaning failure
(see phase 5).

### Tiers

- **Tier A — long-standing types** (must meet the full gate for 1.0):
  flowchart, sequence, class, state, ER, gantt, pie, mindmap, timeline,
  gitGraph, journey, requirement, quadrant, classic C4, xychart, sankey,
  packet, block, kanban, architecture, radar, treemap, info.
- **Tier B — new in v13 and still changing upstream**: ZenUML, JSON/YAML,
  swimlane, treeView, venn, wardley, cynefin, usecase, railroad (4 grammars),
  ishikawa, eventmodeling, agentflow, c4-beta.

  Tier B ships in 1.0 marked **preview**. It must meet the gate for a written
  core subset per type. Everything else is listed in the support matrix, and
  each type is re-checked on every upstream release (phase 7). Work beyond the
  core subset waits for upstream to settle.

### Gap triage rule

- **Must (1.0)**: anything that changes meaning (contract table above), any
  accept/reject mismatch, and any crash or unreadable ordinary diagram.
- **Should**: configuration and theme options that change appearance only.
- **Exception**: a documented, deliberate difference, such as a reference
  defect (already 3 listed), host-only behavior (callbacks, external CSS,
  browser filters) or sizing contracts. Each exception needs one line of
  reasoning in the inventory.

## Phases

Sizes: S ≈ a day or less, M ≈ a few days, L ≈ a week or more of focused work.
Phases 1–3 come first and in order, because phase 2 produces the real gap list
for phase 4. Phase 6 (code health) can run alongside phases 3–4.

### Phase 0 — Housekeeping (S)

- [x] Point the comparison tools at Mermaid 13 only. `mermaid13` is
      `mermaid@13.0.0`; `latest-references.mjs` resolves the latest stable 13.x.
      `mermaid13-alpha4` (13.0.0-alpha.4) stays pinned for two reasons: it is
      the last release with source maps, so `coverage.mjs` builds the frozen
      inventory from it, and 33 older corpus scripts were recorded against it
      and still verify against it.
- [x] Drop v12 from the comparison tooling: the v12 package, the ZenUML
      extension loader, the journey v12 audit scripts and three-way reports
      are gone. `compare.mjs` and `width-sweep.mjs` render Mermaid 13 and
      Diagramma. Recorded fixtures that mention v12 stay as evidence.
- [x] Update the tools README. `ast-audit.md` and the frozen todo keep their
      v12 notes as dated history.
- [x] Stop committing evaluation evidence: `artifacts/` was already ignored but
      force-added; only each run's `report.md` stays tracked. The 1,884 other
      files (25 MB, 5 zips) remain in history until the planned rewrite.
- [x] Freeze `todo.md` into `docs/internal/history/todo-2026-12.md`.
- [x] Move the 33 alpha.4 corpora to 13.0.0 (done 2026-12-19: every
      corpus script records against `mermaid13`; Event Modeling and
      last-eleven were rewritten off internal files; all 125 reconciliation
      records read 13.0.0; the `mermaid13-alpha4` pin is gone).
      Each differing fixture was judged, not blindly re-recorded, because the
      C# tests read the same fixtures. What differed:
      - fixture drift: `agentflow-corpus`, `chart-configuration-corpus`,
        `configuration-corpus`, `five-diagram-corpus`,
        `packet-configuration-corpus`, `sequence-configuration-corpus`,
        `svg-configuration-corpus`;
      - `kanban-geometry-corpus`: native column widths changed;
      - `ten-diagram-corpus`: quadrant cases `negative`, `above` and
        `malformed` now error;
      - `eventmodeling-corpus` and `last-eleven-corpus` import internal files
        that 13.0.0 no longer ships (`dist/node.js`, gantt `schedule`);
      - the rest only failed their `13.0.0-alpha.4` version check.
      Agentflow `@{ label }` without `labelType` is text now, as in 13.0.0.
- [x] Re-enable the cases skipped for the rendering lane: kanban's 36 px
      minimum column width, packet's end-bit label at zero padding, and
      agentflow shadows and palettes under 13.0.0's `default` and `dark`.
      Done (plan-sweep check): `kanban-geometry-corpus` expects `max(36, w)`;
      packet drops an end label beside the next start at `paddingX: 0`;
      agentflow `shadows.json` recorded under 13.0.0 (c3ed9142).

### Phase 1 — Known fixes found during review (S)

- [x] Accept the bare 13.0.0 headers in the table above (8 families, 11
      headers), keeping the `-beta` forms. Add a header-acceptance test that
      reads Mermaid 13's detector list. Mermaid rejects `RAILROAD-beta`,
      `WARDLEY-beta` and bare `requirement`; keep rejecting them.
      Done with `HeaderParityTests` over 398 header variants
      (`Fixtures/Completion/mermaid13-headers.json`, checked by
      `npm run header-corpus`). 21 variants are listed exceptions: Mermaid's
      erDiagram, ishikawa, kanban, mindmap and timeline tokenizers read text
      glued to the header (`kanban-beta`) as content, which Diagramma rejects.
- [x] `init` directives that are not valid JSON (for example unquoted keys):
      follow 13.0.0. Ignore the directive and report a warning diagnostic at
      its span, as Mermaid's `INVALID_DIRECTIVE` does. Today Diagramma applies
      it. Keep accepting single-quoted JSON, which 13.0.0 accepts.
      Done: every `'` is read as `"`, then RFC 8259 JSON is required; a single
      bare word (`%%{init: x}%%`) is skipped without a warning, as in Mermaid.
      `InitDirectiveParityTests` checks 316 cases recorded from 13.0.0
      (`npm run init-json-corpus`). About 1,100 test cases used non-JSON init and
      were rewritten to valid JSON. The lenient JSON reader in `ThemeReader` now
      only sees valid JSON and can be simplified in phase 6.
- [x] Input-size limit: inputs over 32,768 UTF-16 chars return `null` with no
      diagnostic. Add an error diagnostic (and preferably a
      `PixelLayoutOptions`/parser option for the limit). Document it on
      `MermaidDiagram.Parse` and `Arrange`.
      Done: the limit applies only to cell scenes (`Parse`, `Render`); pixel
      `Arrange` has none. `Render` now reports `SourceTooLarge` (MD308) and both
      are documented. No option was added: nothing has needed a different
      limit yet.

### Phase 2 — Rebuild the inventory against 13.0.0 (M)

The alpha.4 inventory had 1,705 rows: 351 implemented, 531 partial, 810
unverified. It was badly stale: `flowchart LR`, gantt `title` and xychart
`x-axis` were still listed as partial or unverified.

- [x] Fetch upstream source at tag `mermaid@13.0.0` (the npm tarballs have no
      maps). Regenerate rows for grammar keywords, the config schema and
      `themeVariables`.
      Done: `coverage.mjs --rebuild --source-root <checkout>` reads
      `packages/diagram-*/src`, checks the tag's commit, and merges into the
      reviewed inventory. Result: 2,026 rows in 35 modules (`json` and `zenuml`
      are new). 345 rows were added (mostly theme variables, plus JSON/YAML
      syntax). 24 were removed: 10 EventModeling tokens and its `useWidth`, 7
      architecture layout options, flowchart (and lanes) `curve`, sequence
      `wrap` and 3 journey colour options. 22
      descriptions changed (the bare headers). `reference-drift.mjs` now
      compares the inventory with a checkout of a newer tag.
- [x] Probe each syntax row against Mermaid 13 and Diagramma.
      Done at acceptance level with upstream's own corpus rather than
      generated probes: 8,022 sources (conformance cases, v12 specs, recovery
      cases, grammar samples; MIT) in
      `tests/Diagramma.Tests/Fixtures/Conformance`, 5,457 of them valid in
      13.0.0. Mermaid's tokenizer maps each case to the token rows it uses. A
      rejection is charged to the token at Diagramma's first error. 545 of
      682 syntax rows have corpus cases. Status rules: Diagramma accepts →
      `partial`; rejects every case at the token → `missing`; never
      `implemented` from acceptance alone; reviewed `implemented` rows with
      rejections are flagged, not demoted (50 rows). Semantic projections
      (phase 3) decide `implemented`.
      `ConformanceAcceptanceTests` pins the known differences:
      568 rejects-valid, 775 accepts-invalid, 237 no-scene, 0 crashes.
- [x] Mark theme and config rows that need a rendered check (`check:
      "render"`, 680 still unverified at the pixel stage); syntax rows are
      `check: "projection"`.
- [x] **Output:** `docs/internal/support-matrix.md`, generated by
      `support-matrix.mjs` with per-type counts, the missing rows, the flagged
      implemented rows and partly accepted syntax. It is the phase 4 backlog.
      Now generated whole, deliberate differences included
      (`deliberate-differences.json`, the gantt schedule and cell-path
      rulings); `support-matrix.test.mjs` fails on drift.
- [x] **Default theme changed:** 13.0.0's default theme is `default`; alpha.4
      used `redux-color`, and `DiagramTheme.Mermaid13` copies the redux look.
      Decide whether the modern appearance should follow 13.0.0's default.
      This affects appearance only (a "Should"). Decided: follow Mermaid 13;
      done with the named `theme: default` item in phase 4.
- [x] **One chart layout in every theme:** Mermaid 13 has one geometry per
      chart type; the theme sets only colours and fonts. Done for pie, radar,
      treemap, quadrant, packet, timeline, journey, railroad, venn, wardley,
      cynefin (its "fits" fallback dropped too), sankey, gantt and xychart;
      a host margin is told from the default by a flag, not by the value 8.
- [x] The 125 reconciled corpora named in the inventory were recorded against
      alpha.4; they now read 13.0.0. `coverage.mjs` lists them. Move them with the phase 0 item.

### Phase 3 — Meaning-equivalence harness (M–L)

- [x] **Headless Mermaid side:** `projection.mjs` reads
      `prepare(source).parse.model` from `mermaid@13.0.0`. No jsdom is
      needed.
- [x] **Diagramma side:** `Exporter --project` writes the scene parts with
      their boxes, and the chart model, for each source. Facts that only the
      syntax tree holds are not projected yet: arrow and line kinds, shapes,
      authored styling, direction, and the titles of types without a chart
      model.
- [x] **Projection schemas:** one adapter for each tier A type except info,
      which has no facts beyond its version line. `projection.test.mjs`
      covers the helpers.
- [x] **Corpora:** all four sources below are in the meaning corpus.
      1. [x] Upstream's conformance corpus (`meaning-corpus.mjs`). This covers
         3,220 cases that both sides accept, including the v12 docs examples.
         On 2026-12-19, 2,962 of them meant the same. The other 258 are
         recorded in `mermaid13-meaning-differences.json`.
      2. [x] Examples in upstream `packages/docs` at `v13.0.0`: 656 found,
         299 added after dedupe, 121 compared for meaning
      3. [x] The existing fixtures and stock examples: 4,497 found, 4,193
         added, 986 compared. Labels are now projected as Mermaid draws
         them (markdown, links, code spans, escapes, written `\n`): 64 known
         meaning differences and 116 acceptance differences over 4,881
         cases. Every type now has a projection adapter (lane/projections).
      4. [x] Accept/reject parity: phase 2's `mermaid13-mismatches.json`
- [x] **Row status from agreement:** move syntax rows to `implemented` where
      every case using them means the same. Done (verify-2): `agreement.mjs`
      (`node meaning-corpus.mjs --agreement [--write]`) records an
      `agreement` on each syntax row whose token the adapters project
      (`projectedTokens` in projection.mjs) and moves its parser and model to
      `implemented` when every compared case using the token means the same
      (deliberate rulings allowed), no conformance mismatch, acceptance
      difference or error-position miss is at it, the conformance acceptance
      rejects nothing at it, and a case both sides reject at the same line and
      column probes it. 56 rows are projected, 47 qualify, 46 moved (parser
      721 → 767 implemented). Left: arrow and line kinds, shapes, styling,
      classes, direction, accessibility text, callbacks, date and axis formats
      and c4-beta are not projected, so their rows still need tests or reviews;
      flowchart-lanes rows are left to swimlane-only evidence.
- [x] **C4, kanban and mindmap rows (verify-2):** every open kanban row (18)
      and mindmap row (5) and 132 of C4's 134 are `implemented` with tests,
      corpus cases or Edge probes against Mermaid 13. Fixed on the way: kanban
      icons sit beside the title and an unresolved icon draws Mermaid's `?`
      square; a C4 person scales its head and body with its width (Mermaid 13
      shapes/kit.ts `personSize`), with its text below the head, and element
      text wraps by default where a relation's label does not. Mindmap `layoutAlgorithm` changes nothing,
      as in Mermaid 13. Left: C4 `audit/interaction` (Mermaid 13 parses
      `$link` but draws nothing; no test pins Diagramma doing the same) and
      `known-gap/assets` (sprites); C4 font families reach the host resolver
      and fall back with a warning when it has no face.
- [ ] **Render checks:** clipping, overlap, contrast and minimum font at
      300/600/1,200 px and without a width, light and dark, over the SVG
      of every corpus and docs source both sides accept (5,713), run in
      the node suite (`render-faults.test.mjs`, about 15 s). A fault not
      in `render-faults-baseline.json`, which has a reason per type and
      kind, fails it. Left, the faults of Diagramma alone, 14 sources (44
      before 2026-12-25): labels of a crowded sankey at 300 px (3); in gantt
      the grid in nearly the colour of a day left out (2, 13.0.0's colours),
      with a label over that band in one of them, and a drawing's labels over
      grid lines without a width (1, where 13.0.0's are less readable); wide
      glyphs, which the reader's font decides: packet emoji and a line
      separator (2), a treemap leaf's emoji (1); wardley at 300 px, a child
      on its pipeline (1) and a link's label as long as the link (1); a use
      case boundary's title crossed by two links at 300 and 600 px (2, a
      matter of the layout); an author's box colour in a sequence (1). All
      were looked at again on 2026-12-25: 13.0.0 draws the same places, or at
      300 px the same crowd in smaller letters. Of generated sources (seeds
      23 to 32, 10,800, no pin yet) 920 have a fault only Diagramma has, 408
      without a width: gantt labels over grid lines in the dark themes and
      ZenUML labels over lines, both at 13.0.0's places; wardley labels over
      an inertia bar or a trend's arrow (31); block labels over routes (25);
      a long word past its box in C4 (14).
      Counted again with 40 a type: 910 on both sides of round three's
      first commits, 385 without a width. By type and fault (a source can
      stand in several rows): ZenUML labels over lines 224, 65 of them
      without a width, and gantt labels over the grid 156, both at
      13.0.0's places or rewrapped at 300 px; wardley labels over lines
      112 (1 without a width), of too little contrast 52, over each other
      38, wide 15; sequence labels over lines 87 (23 without a width);
      C4 over lines 31, over text 20, wide 15; treemap small 20, over a
      border 13; quadrant contrast 8, sankey contrast 7, packet over a
      border 7. Looked at beside 13.0.0: what is left without a width in
      wardley, quadrant, sankey and sequence is at its places too (the tool
      asks for the same words and a pixel decides), and Hebrew and emoji in
      C4, treemap and packet are wider in the machine's own font. Real and
      open: a C4 label over a boundary's description at a narrow width (2),
      a wardley map at 300 px with more names than room, a fragment's `par`
      tab under a created participant (13.0.0 draws the tab last), values
      of 6 px in a treemap at 300 px. Closed: wardley annotations and sankey
      labels cut at the canvas at a narrow width (6 and 3; 2 left, a link's
      long label), names over the axis name and inertia bars.
      Closed: xychart, where a point's label stands beside its bars, past
      their ends or on the page's colour (71 of 400 sources with a fault,
      9 now, 3 of them ours alone: an author's own faint line). The tool
      no longer takes a covered shape for a text's box.
      No seed set is pinned yet. Sizes: the 150 sources of `size-corpus.mjs`
      more than 5 % off are all ruled (nothing to draw, labels with room of
      their own, a title strip, legends of narrow packet fields, `layout:
      grid` in a mindmap). C4's long label on a relation to itself widened
      the page and goes under the row now (14 of 800 generated sources have
      13.0.0's size since, three more are near); 46 stay over 5 % larger, 18 % at most
      but for one of 46 %, mostly a short label's room beside the next line
      and boundaries that hold their loops (ruled). PNG time: the
      gradient bands of 5,000 sankey links fill 14M pixels in 1.2 s where it
      took 4.1 s, byte for byte the same; two hubs with 2,000 links take
      1.2 s in all (1.9 s). Open: 5,000 links near the pixel limit still
      take 3.1 s in all (6.0 s), 1.9 s of it the PNG encoder, most of
      that zlib at its default level, which can only get faster by writing
      other bytes. `size-corpus.mjs
      --theme dark` compares sizes and colours there (3,217 sources, 3,032
      the same size, 3,015 the same colours; pinned): gitgraph merge commits
      differ by a 1 px stroke in the fill's own colour (26), treemap (103)
      and xychart (21) by a ruling.
- [ ] Run it locally as one command producing one summary. CI later. Left:
      the corpora still run as separate scripts.

Real gaps found by the harness and to be fixed in phase 4 (fixed items are
checked; the harness baseline went from 258 to 116 differing cases):

- [x] Flowchart `click` links, tooltips and callbacks are kept on nodes, and
      gantt click links on tasks, with Mermaid 13's binding rules.
- [x] Front-matter `title:` is drawn for charts and is exposed as
      `PixelScene.Heading`, also when a pie or radar has no data.
- [x] `style X` draws node X. Every colour form of Mermaid 13, with its
      opacity, is drawn in every graph type. `font-size` in a `style`, `classDef` or
      `linkStyle` sizes the label and its box in every graph type, and a
      declaration Mermaid 13 drops warns (MD390, MD391; StyleValueTests).
- [x] Flowchart `@{ … }` pairs may be separated by newlines, and `|`/`>` block
      labels are read.
- [x] A subgraph listed inside a later subgraph is nested there.
- [x] Kanban `id(label)` and every other opener and closer are read as Mermaid
      reads them, and `@{ }` skips YAML comments.
- [x] Journey people lists end at the next colon. (A score followed by `%%` is
      NaN in Mermaid; that is a quirk to record, not copy.)
- [x] Class relations compose any start marker, `--` or `..`, and any end
      marker, so `Class1 o.. Class02` and `*..` parse.
- [x] ER attribute types and names written in backticks are drawn without them.
- [x] Sequence messages, notes, fragment labels and titles end at a `#` that
      starts no entity, as Mermaid's `[^#\n;]` text does. (`par_over` was
      already drawn with the `par` tab, as Mermaid 13 draws it.)
- [x] A state with several descriptions is titled by the first, without its id,
      as Mermaid 13 draws it (the harness projection was wrong).
- [x] Requirement risk and verify values are drawn in Mermaid's spelling
      whatever their case, and names decode entities.
- [x] Timeline periods end at a `#` comment, a bare `title` takes the next
      line, and a timeline without periods draws its heading.
- [x] C4Dynamic numbers every relation by its order (the written `RelIndex` is
      not drawn), a relation's description is not drawn, and `$=` is read as a
      named argument.
- [x] Radar labels take Langium's string escapes; axes with no curves are drawn.
- [x] Timeline sections without periods keep one empty column, as Mermaid 13
      draws them.
- [x] Quadrant axis arrows take any number of dashes, the last start and end
      labels written are drawn (a bare trailing `-->` adds `⟶`), and text that
      mixes strings and words drops the string delimiters.
- [x] Kanban columns that repeat an id share one column, single-quoted YAML
      values read `''` as a quote, and U+FEFF counts as indentation.
- [x] Mindmap indentation counts a tab as one column (Mermaid 13's rule, which
      makes a tab-indented node shallower than before) and U+FEFF as indentation.
- [x] Packet labels take Langium's string escapes, shared with radar
      (`\n`, `\r`, `\t`, `\v` and `\f` draw as a space, as in Mermaid's SVG text).
- [x] Sequence `box` colours follow Mermaid's rule: a CSS colour word (system
      colours included) or a well-formed `rgb()`/`hsl()` is the colour, else
      the whole text is the title. `#hex` stays a Diagramma extension.
- [x] State descriptions end at a `;` that closes no entity.
- [x] A radar with one or two axes is drawn, as Mermaid 13 draws it (the grid
      and spokes, and the curves as lines or points); the terminal canvas
      keeps its three-axis minimum. Acceptance no-scene went from 230 to 161.
- [x] Radar options and curves follow Mermaid 13: `ticks` from 0 to 32 (more
      is clamped, with a warning), `max` defaults to the largest value
      whatever `min` is, values are placed by Mermaid's `relativeRadius` (an
      empty range is the centre, `max` below `min` the outer ring), a keyed
      curve takes the first entry per axis and ignores unknown names, curves
      with no axes are left out, and there is no limit of eight curves.
      Acceptance no-scene went to 138; radar meaning matches on all 153 cases.
- [x] A requirement diagram with no requirement or element, and a journey
      with no task, are drawn as Mermaid 13 draws them (an empty canvas, the
      title and the activity line); the terminal still reports an empty diagram.
- [x] The acceptance harness renders each case Mermaid accepts, and records
      `rendered: false` for the 40 that Mermaid's own render refuses (a gantt
      task with no start, a packet over the SVG size limit). Drawing nothing
      for those agrees with Mermaid. Acceptance no-scene went to 70.
- [x] Empty block, ishikawa, kanban and mindmap diagrams are drawn as an
      empty canvas, and a gitgraph with no commit draws its branches, as in
      Mermaid 13. The header alone, with nothing after it, is a syntax error
      for kanban, mindmap and ishikawa, and block needs one statement, as in
      Mermaid 13.
- [x] Treemap sections with no item are kept (an empty section), and a
      `classDef` with no styles takes the next line as its styles, as
      Mermaid 13's lexer does (with a warning). Acceptance no-scene went to
      36, accepts-invalid to 761. Two treemap indentation quirks (a trailing
      blank or comment on an item nests the next line) are not copied.
- [x] A tab, vertical tab, form feed, carriage return or NEL in a label is a
      space, as in Mermaid's SVG text (`MermaidText.Decode`), and pie labels
      take `\0`. Other control characters (NUL, BEL, ESC …) are still refused,
      on purpose: Mermaid draws them as nothing, Diagramma keeps its
      hostile-input rule. Acceptance no-scene went to 28.
- [x] `class` and `style` lines take Mermaid's id lists: spaces around the
      commas (`class a, b c`, ER's `class a c1, c2`), a trailing comma and
      quoted ids (`style "a b" fill:red`). A declaration with no colon is
      skipped in pixel output, as a browser skips it. Acceptance no-scene
      went to 20.
- [x] A state note on a state nothing else names draws that state, and
      `END NOTE` closes a block note, as in Mermaid 13. HTML5 names for ASCII
      characters (`#semi;`, `&lpar;` …) are decoded in every label.
- [x] xychart splits statements at an unquoted `;`; block fits a block
      wider than its row into it and ignores class names no `classDef` can
      define; gantt reads tags only before the first field, takes Mermaid's
      `M` and `y` durations as calendar steps and rounds days half up, and
      draws an end it cannot read, or one before the start, with no width.
      Acceptance no-scene went to 12, rejects-valid to 558. Two gantt lines
      with `style x:` inside task data, which Mermaid's lexer refuses, are
      accepted (known accepts-invalid), and a `%%` in a block note's target
      line is not drawn as note text (known meaning difference).
- [x] Labels decode as Mermaid 13's own decoder does (`core/text/entities.ts`):
      its named set only (an unknown name such as `&alpha;` stays as
      written), numeric references and HTML's legacy names without a `;`,
      and NUL or an invalid code point as U+FFFD. Decoded control
      characters are dropped, as Mermaid's SVG text draws them as nothing,
      instead of refusing the diagram (decision: follow Mermaid 13's rules).
      One pass, one allocation, no `WebUtility.HtmlDecode`.
- [x] The `style…:…#…;` / `classDef…` rule Mermaid 13 keeps from v12's
      `encodeEntities`: the line's last `;` is dropped before lexing, for
      every type but agentflow (event modeling already did it). Parsers read
      a view with that `;` as a space; `MermaidDocument.Source` stays as
      written. Acceptance: rejects-valid 557, accepts-invalid 758, no-scene
      7; meaning differences 112 (a dropped `;` inside a label reads as a
      space, not as nothing: one sankey case).
- [x] gitGraph reads `gitGraph.mainBranchName` and skips an empty `tag:""`;
      kanban drops metadata whose YAML value is falsy in JavaScript (`''`,
      `0`, `false`, `null`, `~`), as Mermaid's `if (doc.label)` does.
- [x] class `cssClass` targets lose their generic part (`C1~T~` is `C1`);
      a block spacer past the 64-column cap is cut with a ValueOutOfRange
      warning, and a block wider than its row fills it in the terminal too.
      No-scene 1: sankey's `accDescr` row, a deliberate extension.
- [x] ER names follow Mermaid's `UNICODE_TEXT` (`([^\x00-\x7F]|\w|-|\*|\.)+`),
      so `Blo*rf`, `Blo.rf` and `Blo€rf` are entities; `erDiagram A` reads
      `A`; an attribute line may close its body (`string title}`); `:::a,b`
      assigns both classes. Rejects-valid 493.
- [x] Radar is parsed from tokens as Mermaid 13 does (v12's `radar.langium`):
      statements may share a line (`radar-beta title Hi`, `axis A curve c{1}`),
      `title` alone or before `%%` is a title, curve values may span lines,
      hidden YAML is skipped, keywords at the start of a longer name split as
      Mermaid's lexer splits them (`circles`, `trueish`), negative values are
      refused, and fractional `ticks` draw ⌈ticks⌉ rings with a warning.
- [x] An unclosed named directive takes the text after it with a warning, as
      Mermaid's preprocessing does (to the end of its argument's first word,
      else to the end), instead of being an error. Rejects-valid 441,
      accepts-invalid 728, no-scene 2 (sankey `accDescr`; a radar value too
      large for a double).
- [x] Requirement diagrams take `a:::b,c` statements and `:::` class lists on
      definitions, `direction` in any case (TB, BT, RL or LR only, as
      Mermaid), and `#`/`%` comments where Mermaid's lexer starts a token
      (after `{`, `}`, a quoted value or a keyword value). Rejects-valid 427.
- [x] Pie is parsed from tokens as Mermaid 13 does, through shared Langium
      terminals (`LangiumTokens`) that radar now uses too: slices may share
      the header line (`pie "a": 1`), labels may span lines and keep quoted
      tag attributes, `title` alone is a title, `accDescr {` may open on a
      later line, and the header is detected by prefix (`pie%%c`), as
      Mermaid's `/^\s*pie/`. Rejects-valid 404, accepts-invalid 726.
- [x] Treemap is parsed from tokens as Mermaid 13 does (v12's
      `treemap.langium`): line breaks end nothing, so rows may share a line
      (`"a":1,"b":2`) and a leaf may run over lines; every blank run is an
      indent, so the blank before an inline `%%` indents the next row and a
      trailing blank is an error; a row under a leaf joins the leaf's parent;
      names may be empty, span lines and keep quoted tag attributes; values
      read as `parseFloat` without commas (`1_000` is 1, `.` takes no area)
      with a warning; `classDef` names take two characters or more; a style
      CSS cannot read is a warning. Rejects-valid 374, accepts-invalid 697,
      no-scene 4 (two treemap values past a double's range).
- [x] Packet is parsed from tokens as Mermaid 13 does (v12's
      `packet.langium`), through the shared Langium terminals: fields may
      follow the header (`packet 0: "a"`, `packet-beta0: "a"`), blanks may
      sit anywhere between tokens (`+ 8 : "a"`), labels may span lines,
      hidden YAML is skipped, and the header is detected by prefix. Ranges
      are checked as Mermaid's `populate` does, counting on after a bad
      field, so the field after it starts where Mermaid expects. Bits past
      the renderer's 4095 are cut with a warning, as Mermaid cuts at its
      row cap. Rejects-valid 349, accepts-invalid 691.
- [x] Tree view is parsed from tokens as Mermaid 13 does, after Mermaid's
      box-drawing pass (branch glyphs become indents at the first branch's
      width; an empty branch or an indented line with no glyph is an error).
      Line breaks end nothing: names may share a line and an annotation may
      sit on the next one; the last class, icon and description win; text
      statements come before the first node; comment lines are removed
      before blanks are read; U+2028 is not a line break. An unclosed name
      or `icon(` says what is missing. A second treemap row or tree view
      node on a line is a warning, as in Mermaid, and a blank before a
      treemap `:::` is an error. Rejects-valid 340, accepts-invalid 641.
- [x] Git graph is parsed from tokens as Mermaid 13 does (v12's
      `gitGraph.langium`), and Mermaid's builder checks run at parse time:
      a branch that exists, a checkout or merge of an unknown branch, the
      seven merge checks and the five cherry-pick checks are errors, and the
      statement then changes nothing. A repeated commit id warns and replaces
      the commit. The header takes `LR`, `TB` or `BT` only with its `:`
      (`RL` is gone), the legacy `options` block is gone, a name is a word or
      a string, keywords cannot be names, option values are strings (with
      escapes), the last `id:` and `msg:` win, and each statement ends its
      line. Accepts-invalid 603.
- [x] Wardley maps are parsed from tokens as Mermaid 13 does: keywords
      without a word boundary (`notebook` is `note book`), names as
      Mermaid's NAME_WITH_SPACES, decimal-only coordinates (annotations take
      whole numbers too), a coordinate past 100 % an error, no range on a
      stage boundary, a statement on the header's line, quoted link names,
      an empty or unclosed pipeline an error, and a pipeline that names no
      anchor or component an error at parse time. Detection ignores case
      and the grammar does not. A `\` before U+2028 or U+2029 no longer
      escapes it in any Langium string. Rejects-valid 330, accepts-invalid
      578; wardley matches Mermaid on every case.
- [x] Architecture, cynefin and info are parsed from tokens as Mermaid 13
      does. Architecture replays Mermaid's registry checks in its order
      (duplicate ids, group parents, edge ends, `{group}` edges within one
      group, alignment members); the `("text")` icon form is gone, as in
      Mermaid. Cynefin domain names have no word boundary and items may
      span lines; info reads `showInfo` after line breaks and accessibility
      statements. Rejects-valid 312, accepts-invalid 554.
- [x] Architecture: a directive spliced into the header word
      (`archi%%{…}%%tecture-beta`) is accepted by Mermaid only. Done
      (f35d7477): `ArchitectureHeaderStatementTests.DirectiveInsideTheKeyword_IsCut`.
- [x] Treemap paints from Mermaid 13's treemap theme table (tinted fills
      with outlines, classic-family rects, slot order); all 67 config and
      theme rows verified against renders. Xychart applies its remaining
      theme variables (background, legend text, outside data labels, bar
      stroke, line width); 48 of 49 rows verified. Render checks 680 → 564.
- [x] Xychart: `plotReservedSpacePercent` near 80 % drops the legend,
      which Mermaid keeps; the legend sits above the plot, not at its right.
      Done (ac2ed0d5): the legend sits right of the plot and is dropped only
      when it does not fit beside the reserved share, as Mermaid's
      `allotSpace` (`CartesianTests.Mermaid13_LegendThatDoesNotFitBesideTheReservedPlotIsDropped`).
- [x] Theme variables without a named theme build on Mermaid 13's modern
      default (`ThemeVariables.ModernLight`), not the v12 classic one; the
      base theme's title follows its text colour. Packet reads its font
      sizes, stroke width and slot paints; all 35 packet rows verified.
      Render checks 529.
- [x] A named `theme: default` maps to the modern default too (decided:
      follow Mermaid 13). Gitgraph's modern default look, pie and radar.
      Done: `theme: default` draws the modern default (below); gitgraph,
      pie and radar follow Mermaid 13's theme families (below).
- [x] Meaning differences 108 → 61. Undrawn label tags show as text, as in
      Mermaid 13 (only b, strong, i, em, u, ins, s, strike, del, sub, sup, a
      and br draw). Gantt reads a task after a click on its line and draws
      one band per run of same-named sections. Mindmap and kanban read
      inline `%%` and `:::` as Mermaid's tree lexer does. Journey reads
      jison-style accessibility and keeps repeated people. Timeline reads
      comments, titles and sections as its lexer does, and draws sections
      without periods. Sankey reads names after Mermaid's source cleanup.
      Block ids, comments and `columns` follow Mermaid's block lexer, so
      `~~~`, `x--x`, `o--o` and `|x|` are blocks or text, as Mermaid draws
      them. Rejects-valid 303, accepts-invalid 553.
- [x] Meaning differences (meaning-1, 2026-12-21): 35 → 29 known, 23 of
      them ruled deliberate (`deliberate` list in the meaning baseline, shown
      in the support matrix). meaning-2: er/requirement names and attribute
      cells are markdown by default, as Mermaid 13 draws them; quadrant and
      xychart labels leave out what the lexer matched inside them without a
      token (`accDescr {}`, the dead markdown rule) (29 → 23). Earlier list: er 6, state 7, sequence 8, c4 5,
      flowchart 5 untriaged; architecture 5 and quadrant 2 for the parsers;
      xychart 6; U+2028 and CR comment edges in mindmap, kanban and
      timeline; block directive-in-string, shape-pipe and `#35;` in ids.
      Left on purpose: sankey NaN, Infinity, overflow and negative values
      and journey NaN scores (d3 and parser defects). Done: the 23 known
      differences left are all ruled deliberate (23 known, 35 acceptance);
      er generic types, attribute columns and bold/italic cells are drawn
      as Mermaid 13 draws them, and xychart needed no `~T~` change (Mermaid
      applies no generics there; a test pins it).
- [x] Usecase replays Mermaid 13's model checks after parsing (duplicates,
      unresolved references, relation kinds, metadata, notes, class and
      style targets); a quoted name is a reference, not an ellipse.
      Xychart and quadrant are token parsers over a shared `JisonText` view
      (v12's comment, directive and entity handling, with source ranges
      kept); a chart with no plot is an error, quadrant keywords ignore
      case and coordinates are `0`, `1` or `0.N`. Rejects-valid 261,
      accepts-invalid 378; usecase 1/0, xychart and quadrant 0/0.
- [x] Usecase: a directive inside a label (`entities-directive`). Done:
      the label is `&` as Mermaid's captured model has it
      (`UsecaseSyntaxTests.DirectiveInsideALabel_IsCutFromIt`).
- [x] Gantt is a token parser over `JisonText`, with Mermaid 13's lexer
      states (dates, `after`/`until`, `excludes`, `weekend`, `tickInterval`
      and click handling); a bad start is `GanttStartKind.Invalid`, not a
      default. `dateFormat X` stays seconds; with no `dateFormat`, end dates
      are read as YYYY-MM-DD. Gantt 0/0; rejects-valid 215, accepts-invalid
      366, meaning differences 62.
- [x] Gantt sections without tasks draw no band; a gantt with only empty
      sections draws an empty chart, and the projection counts only sections
      that hold tasks.
- [x] Block parses with Mermaid 13.0.0's lexer and grammar (0/0 over 245
      cases); ids decode `#name;`/`#35;` and drop cut directives.
      Rejects-valid 180, accepts-invalid 348; meaning differences 50.
- [x] `theme: default` draws Mermaid 13's modern default; kanban
      `sectionWidth` below 36 is raised to 36 with a warning; packet bit
      numbers sit on piece edges with Mermaid 13's crowding sweep; agentflow
      default, dark and unnamed themes use the modern palettes and shadow.
- [x] Xychart reversed ranges draw a downward axis in every output (no-scene
      6 → 4); repeated category names keep one slot per value (Mermaid
      stacks them on the first slot, which hides bars — not copied).
- [x] Gitgraph first-branch ink, label colours and slot-tinted label boxes.
- [x] Gitgraph is drawn by Mermaid 13's theme families (classic, redux,
      indigo, neo): classic themes get the classic geometry and label
      colours, default/dark the indigo look; no branch or tag shadows;
      untagged cherry-picks are tagged with their source. Render checks
      529 → 496.
- [x] Pie uses Mermaid 13's indigo palette and tints, reads `pieOpacity` and
      an authored `pie<n>`; a share label is dropped only where it would
      overlap the previous one (Mermaid overlaps them — not copied).
- [x] Radar reads its size and opacity theme variables over Mermaid 13's
      defaults, draws strokes at Mermaid's widths and uses the light `cScale`
      in dark; it matches the 13.0.0 render in default, dark and forest.
      Render checks 496 → 486.
- [x] `groupTitlePosition` for class namespaces, ER groups and state
      composites. Done (leftovers): `class.` / `er.` / `state.` key, then the
      top-level one, as Mermaid 13's `groupTitlePositions` reads them; class
      and ER take all six places, state the top three (a `bottom-…` value
      warns and is ignored); `auto` takes the first top place no route
      crosses and, for class and ER, lays the diagram out again with a
      crossed title at `bottom-center`, kept when fewer routes cross
      (`GroupTitlePositionTests`). No type has a `subGraphTitleMargin`
      besides flowchart and agentflow.
- [x] Gitgraph lane-shift and label-offset tokens; pie per-slot strokes; pie
      under `redux`/`neo`; label weight 600 (no semibold). Done (leftovers):
      TB/BT branch labels read `gitBranchLabelOffsetY` and
      `gitBranchLabelShiftX` (22 and 11 redux; `GitOptionsTests`); LR's
      `gitLaneShift` moves lanes, labels, commits and arrows together in
      Mermaid, so nothing drawn changes. Pie per-slot strokes were already
      Mermaid's (indigo slots and an authored `pieStroke<n>`); `redux`, `neo`
      and `redux-color` pies take the theme's series colours at 0.7 with
      black outlines (`PieTests`). Pie text is 400 in every family; git's
      600 is drawn bold, recorded in `deliberate-differences.json`. Left:
      `redux-dark`/`neo-dark` pies keep the classic dark palette (Mermaid
      derives theirs from the dark base colours), and the redux themes are
      otherwise still drawn as the nearest classic one, with a warning.
- [x] Gitgraph rows verified against 13.0.0 (verify-local): all 33 theme
      variables rendered alone on the default, dark and forest themes, LR
      and TB, and read by family as Mermaid reads them (fixed: seven label
      box slots that go round the branches, `gitPaletteColors` unread on
      the default and dark themes, `gitInk` unread by the classic family,
      blank runs in a `title`); `title`, `useMaxWidth` and seven audit rows
      verified. Parser 24/2/0/41 -> 67/0/0/0, pixels 52/8/0/7 -> 64/3/0/0.
      `gitNodeColors: false` on the default family, `gitPaletteColors`
      under redux and neo, and the label boxes: done in verify-20, below;
      a larger `gitCommitRadius` widens the lanes (deliberate).
- [x] Gitgraph colour switches and label boxes against 13.0.0 (verify-20):
      the paint follows `gitNodeColors` and `gitPaletteColors` as
      render/paint.ts does (the classic paint on the default and dark
      themes, plain and palette branches under redux, neo and
      redux-color, cherry-pick bodies, gitInv highlight squares); branch
      label boxes are the name plus 18 and the padding in every family.
      A larger `gitCommitRadius` keeps ids and tags off the bullet
      (deliberate). Pixels 64/3/0/0 -> 66/1/0/0. TB/BT commit ids
      and the vertical lane pitch: done in verify-22, below.
- [x] Sequence leftovers from sequence-3 against 13.0.0 (verify-20, and
      verify-b for quoted lengths, `%%{wrap}%%` and the gap a note widens): a
      line starts at the lifeline's 1 px half; a half head's line ends 4
      or 1 px short in the classic family (7 or 4 in redux); a box under
      mirrored participants ends `boxMargin` below the footer row and the
      drawing holds it at `diagramMarginY: 0` (344 px, from 335); a redux
      box without footers ends where a drawing without one does (270,
      from 290). The row pitch is ruled, not ported: 1.15 em as 13.0.0's
      font table measures it (deliberate-differences.json, Fonts); pixels
      118/2/0/0 -> 119/1/0/0.
- [x] Gitgraph TB/BT geometry against 13.0.0 (verify-22): ids turn -45
      degrees about their bullet, tags are flags turned 45 degrees, lanes
      stand 90 plus half the name apart (50 with level ids) and move out
      past an overlapping label box, commits run from 40 in steps of 50,
      the lines from 30 to maxPos, and the view is the drawn bounds plus 8
      (layout/place.ts, labels.ts, layout.ts drawnBounds). The forest
      probe matches lane positions and heights; a lane also moves out so
      its longest id clears the previous one (deliberate). Pixels
      `gitgraph/audit/geometry` partial -> implemented.
- [x] Verify-22 leftovers against 13.0.0: a soft hyphen advances nothing
      (core text/table.ts isZeroWidth); classic and neo commit ids are
      measured regular and neo branch names set in its 14 px (gitgraph
      layout/env.ts); class namespace titles are class text in the theme's
      fontSize, so `groupTitlePosition` right ends them the padding short
      of the frame; the stacked, lined and tagged documents already drew
      as 13.0.0 does and are pinned by a test (the lined rule ends at the
      wave: deliberate).
- [x] Flowchart label lines against 13.0.0 (verify-22): a blank line and
      the end breaks of a node or edge label go (core labelSource, via
      main's AgentflowLabelLines); agentflow unchanged. The text path is
      not changed.
- [ ] Agentflow rows against 13.0.0 (verify-b):
      `diagramPadding`, `nodeSpacing`, `wrappingWidth`, `minNodeWidth`,
      `useMaxWidth`, `titleTopMargin`, the five directions and
      `accTitle`/`accDescr` verified with 13.0.0's own view and node boxes
      (fixed: the title is 18 px regular with its baseline the margin above
      the drawing). Parser 11/36/0/0 -> 24/23/0/0, pixels 4/43/0/0 ->
      17/30/0/0. Then every agentflow fixture (1,386 sources) and 207 new
      ones were compared with 13.0.0's SVG: none is accepted by one and
      refused by the other, and 187 are pinned with view, boxes, paints,
      links and warnings (`Fixtures/Agentflow/mermaid13.json`). Fixed: the
      collapsed card, the refdoc width, blank label lines, palettes as a
      string, palette slots, `flowContainerStroke`, `URL_REFUSED`.
      Parser 41/6/0/0, pixels 40/7/0/0. Left: the four rank-placement gaps in
      `agentflow/audit/geometry` (label rank and head room, marked outer
      heads, track room under rankSpacing 36, port ranks inside a flow
      frame; about two days), with the room of a self-loop and the place of
      an empty flow beside unlinked nodes; `font-size` in a style and the
      dropped-property warnings (`T.Style`, `T.ClassDef`: shared, about half
      a day each); `T.Interpolate` (curves from the spread ports);
      `audit/configuration` and `audit/limits`, not probed.
      The ER, journey and pie rows follow below.
- [x] Event modeling rows verified against 13.0.0 (verify-local): the
      eight length and weight theme variables were not read and are now
      (box and lane radius, box and relation line width, name weight,
      lane label size, weight and letter spacing), each rendered with
      13.0.0 on the default and forest themes with valid and refused
      values. Parser 56/0/0/9 -> 65/0/0/0, pixels 59/6/0/2 -> 66/1/0/0.
      `emSwimlaneLabelLetterSpacing` spreads the letters too (verify-23):
      shared scene text carries letter spacing in SVG, PNG and measurement.
- [x] The redux and neo themes (verify-23): redux, redux-color, redux-dark,
      redux-dark-color, neo and neo-dark are drawn as 13.0.0 draws them
      under the Mermaid 13 host, without the NotRendered warning, checked
      in montages of 19 types each. Geometry they change: the mindmap look
      (rounded or square nodes, a 2 px root ring) and the xychart line
      width; the rest is colour and font. Neo's gradient outlines
      (`useGradient`, `gradientStart`, `gradientStop`, in any theme) are drawn
      in SVG, PNG and terminal images, with the timeline's neo geometry
      (verify-b). The redux-color palettes reach every type: class, ER, state
      composites, dark slot fills, timeline, mindmap labels and packet
      (verify-b). Gitgraph's branch labels in the gradient: done
      (lane/gitgraph-neo, below). Left: agentflow's own gradient strips on
      the shared stroke.
      Stroke widths are 13.0.0's pixels in every type (verify-b): 1 or
      2 px boxes and lines, 1 px frames, 3.5 px thick edges, authored
      widths as written, `strokeWidth` read. The `dark` notes, the dark
      themes' timeline titles and `redux-dark` mindmap labels take 13.0.0's
      colours.
- [x] c4-beta's default margin (10), card width (216) and card padding (20),
      and the state fork bar's square corners (verify-b): 78 of 79 c4-beta
      corpus views are closer to 13.0.0's. Its 80 and 60 px spacing and its
      legend (24 px below, 14 and 12 px text, 12 px swatches) too: 35 of 79
      corpus drawings now have 13.0.0's exact size (2 before).
- [ ] Drawn size and colours of the 25 types outside the layered engine
      against 13.0.0 (verify-b; `node size-corpus.mjs`, 9 s): every upstream
      corpus and docs source both sides draw. Before -> after this lane's fixes:

      | type | compared | same within 1 px | within 5 % | worse | colours equal |
      |---|---|---|---|---|---|
      | sequence | 232 | 206 -> 226 | 13 -> 1 | 13 -> 5 | 9 -> 231 |
      | zenuml | 16 | 0 -> 6 | 0 -> 1 | 16 -> 9 (no title strip) | 7 -> 8 |
      | gantt | 89 | 57 | 0 | 32 | 28 -> 81 |
      | pie | 121 | 117 -> 120 | 4 -> 1 | 0 | 121 |
      | quadrant | 101 | 101 | 0 | 0 | 100 -> 101 |
      | xychart | 105 | 98 | 7 | 0 | 68 |
      | radar | 190 | 126 -> 187 | 2 | 62 -> 1 | 128 -> 189 |
      | sankey | 81 | 72 | 5 | 4 | 81 |
      | treemap | 172 | 0 -> 139 | 130 -> 9 | 42 -> 24 | 68 |
      | venn | 136 | 122 -> 136 | 10 -> 0 | 4 -> 0 | 106 -> 134 |
      | packet | 104 | 86 -> 89 | 0 | 18 -> 15 | 104 |
      | kanban | 108 | 76 -> 106 | 1 -> 0 | 31 -> 2 | 95 -> 103 |
      | timeline | 105 | 86 -> 98 | 0 | 19 -> 7 | 83 -> 98 |
      | journey | 71 | 71 | 0 | 0 | 69 -> 70 |
      | mindmap | 91 | 73 -> 82 | 6 -> 4 | 12 -> 5 | 90 -> 91 |
      | architecture | 107 | 28 -> 106 | 23 -> 1 | 56 -> 0 | 56 -> 107 |
      | block | 188 | 91 -> 159 | 4 -> 0 | 93 -> 29 | 180 -> 188 |
      | treeview | 231 | 76 -> 220 | 129 -> 4 | 26 -> 7 | 202 -> 225 |
      | ishikawa | 74 | 65 -> 69 | 4 -> 0 | 5 | 74 |
      | cynefin | 105 | 105 | 0 | 0 | 105 |
      | wardley | 114 | 112 -> 114 | 2 -> 0 | 0 | 110 |
      | railroad | 197 | 172 -> 178 | 7 | 18 -> 12 | 36 -> 197 |
      | eventmodeling | 136 | 135 | 0 | 1 | 135 |
      | c4 | 285 | 202 -> 283 | 21 -> 0 | 62 -> 2 | 283 -> 285 |
      | info | 71 | 71 | 0 | 0 | 71 |
      | gitgraph | 116 | 77 -> 112 | 26 -> 3 | 13 -> 1 | 71 -> 72 (all) |
      | all | 3230 | 2348 -> 2639 | 368 -> 235 | 514 -> 356 | 2413 -> 2903 |

      Fixed: railroad's terminal text (161 drawings), gantt's tick labels at
      0.8 (59), a radar with no axes (62), c4 cylinders' padding and empty
      names (65), kanban columns without cards (27). Left, by cause, largest
      first: the outline of a treemap leaf beside the sections
      (100, deliberate); where an architecture's services without edges go
      (11, `PlaceChildren`: 13.0.0 wraps them into rows); block
      composites pad 16 where 13.0.0 has 8, spans grow the columns, and
      the shapes and arrows have their own sizes (about 80,
      `BlockLowering.Pixels` `Pad`, `Measure`); a diagram with nothing to
      draw keeps a small blank canvas (82, deliberate); a
      pale xychart line is drawn darker (18, deliberate); zenuml's sizes
      (done, see below); a sankey whose only values are NaN, infinite or zero keeps its
      600 x 400 canvas (4, on purpose: 13.0.0 crops it to 16 px). Done
      since: venn's title colour and room, `timeline TD` (13.0.0's column),
      the legend row of a radar's skipped curve, spaces in pie labels, and
      block gaps (an edge label widens its own gutter only). A
      requirement's edges and boxes were the same already. The c4
      documentation examples and empty boundaries have 13.0.0's size since;
      left are two drawings with nothing to draw (deliberate). A treeview's
      1 to 2 px are done (verify-c), box-drawing glyphs and `♥` too: the
      advance of a glyph the font lacks is 13.0.0's `other`. Left on purpose:
      a tab, U+0085 (one space, as drawn; 13.0.0 measures none or four) and
      U+2028/U+2029 (nothing, as drawn).
      Sequence (verify-c): created and destroyed participants, `rect` rows,
      empty frames and sections, blank names and runs of spaces follow
      13.0.0's rows and columns; left are five empty diagrams (deliberate)
      and the width of `♥` (3 px).
      Timeline (verify-c): a section without a period, breaks inside a word
      and authored `cScale<n>` in every theme follow 13.0.0; left are seven
      diagrams with nothing but a title (deliberate).
      Architecture (verify-c): pixels are placed by 13.0.0's own grid
      (`CompassPlacer`, a port of grid.ts): one grid for the whole drawing,
      groups as blocks of cells, unconnected parts in rows, titles beside
      the lines, and an edge's label under or beside its line as
      `render/edges.ts` puts it, which widens no gap. All 107 drawings of the
      corpus have 13.0.0's size within 1 px; left in crowded made drawings are
      lines led round services and spread ends (deliberate).
      By cause since
      (verify-b): radar left with 2 fractional `ticks` (deliberate); a kanban priority bar and
      a wardley inertia bar are filled where 13.0.0 strokes them (same look,
      9); two journey sections whose names differ only in a blank at an end
      are one here (deliberate); eventmodeling `layout: swimlane` (1, prototype); json and
      yaml boxes stand elsewhere (4 of 7, placement and routing); sankey's 9
      are its infinite values and the labels of crowded columns (deliberate).
      A wardley map with two pipelines whose child ids meet
      (`layout-pipeline-merged-child`) draws both children here; 13.0.0
      merges them into one (deliberate, meaning ruling). A run of blanks
      inside a label is one blank, as in 13.0.0, in every type but
      railroad strings, JSON data, git ids and tags and tree view names
      (`SyntaxReader.Folded`), and a blank line of the source inside a
      label is no line (left: an xychart title and a state name, a line
      more). A JSON row is outlined only where it has a `stroke`.
      Colours in the
      13 named themes, one source per type (20 types): equal but for the
      first treemap section's label in classic and neutral, which would not
      read (deliberate). With `darkMode`, `mainBkg`, `textColor`,
      `scaleLabelColor` or `primaryTextColor` authored over each of them
      (8 types, 520 drawings) 171 -> 106 differ: most are text kept readable
      here; the rest is a redux or neo theme's scale, which 13.0.0 derives
      again from `mainBkg` and darkens under `darkMode`, and `primaryTextColor`
      in the modern themes.
      `base` over the docs examples (129, up to 12 per type): 19 -> 4 differ,
      none by a derived colour (the `?` of a missing icon, a ground under a
      line label, an inertia bar). With 5 sets of authored variables over 18
      types (90 drawings) 4 still differ in text, all where 13.0.0's would
      not read (deliberate): `primaryColor` in state, json and treemap
      (#333333 at 2.3:1 and less) and `mainBkg` with `clusterBkg` in json;
      and treeview under `darkMode` (black on the dark page).
      Gitgraph (verify-b): commits step 50 and lanes 90 as in 13.0.0 and
      move apart only where two texts, or a text and a commit, would be
      drawn over each other (4 drawings, deliberate); a link past a commit
      takes 13.0.0's track between the lanes; colours go by the lane, so
      `order:` moves them; the title is 18 px over the first lane; tags
      take the callout colours. The 44 whose colours the script counts as
      different only lack the 1 px outline of a merge's inner circle, in
      its fill's own colour. Left: an authored `primaryTextColor` or
      `primaryBorderColor` in the redux and neo themes, which 13.0.0 also
      takes for the text and node border colours.
      Causes of the rest in five types (verify-b). Nothing or only a title
      to draw (deliberate): gantt 28 of 32, packet 12 of 15, railroad 11 of
      18, treemap 13 of 24 (the other 11 have no areas), block 13 of 29. Also deliberate: treemap
      without areas (11), a packet's legend (2), block edge labels that
      widen their gutter (8), and the labels of an xychart line's points,
      which stay in the canvas and clear of the line (7). Done: an empty treemap is a small canvas
      with its title; a block wider than its row, and the lines of a
      block's or packet's label; gantt's top axis, section names and
      `displayMode: compact`; nested railroad loops and strings on one
      line. Left: a front-matter title of a block diagram, mixed block
      arrows and `space:100001` (deliberate).
      ZenUML, done (verify-b): `ZenUmlPixelLowering` is laid out by
      13.0.0's rules (diagram-zenuml `layout/`), all of them together:
      columns from the texts between them (`ZenUmlColumnSpacing`), rows,
      occurrences and message ends, frames with their tab, icon, condition
      line and sections (the comment stands above the tab, inside the
      frame), groups, dividers and references, 14 px text in the modern
      themes. 0 -> 6 of the 16 documentation examples have 13.0.0's size.
      The other 10: 9 without a title are 54 px lower (no empty strip for
      it, deliberate; the width is the same), and one is 4 px wider
      because the blank in `(with, parameters)` is kept. A drawing too
      wide for its host wraps its messages, which 13.0.0 does not do.
      Fills and strokes are 13.0.0's in all 15 themes; the white fill of 8
      examples is the ground of a text over a lifeline (deliberate). A
      queue shows its open end. `base` mixes its borders and derives its
      other colours by 13.0.0's rules in every type.
      Theme geometry now comes from `ThemeTokens` in every type, not from
      the palette flag (`ReduxColorSlots`): 14 px text in the redux and neo
      themes. redux-color is wider than 13.0.0 in Node only through the
      ruled Recursive table. JSON text is the theme's 14 px too, and its
      rows with it. An authored `themeVariables.fontSize` is the token, so
      every type that follows it in 13.0.0 does (gantt, pie, quadrant,
      xychart, sankey, treemap, venn, packet, treeview, usecase, cynefin,
      wardley, c4 and info do not). Shadows, flowchart and gitgraph no
      longer ask for the flag either: circles, double circles and `>text]`
      have tokens of their own, and 324 one-node probes (36 shapes, 3
      themes, padding 5, 15 and 30) are within 1 px of 13.0.0's view.
      `ReduxColorSlots` picks only paint there now. The bang has
      13.0.0's 14 spikes now. Left in those probes: an embedded diagram
      ignores an init directive of its own. Sequence casts 13.0.0's
      `dropShadow` from boxes, frame tags, notes and participants (equal
      colours 9 -> 223 of 232).
      JSON, timeline and requirement cast it too; a treemap's view takes in
      half its outline and a title's band (same size 0 -> 139 of 172; left:
      sections without leaves); mindmap and state colours follow the named
      themes. JSON boxes have 13.0.0's paddings,
      columns, gaps, radius, outline and title header (json in
      size-corpus.mjs: 3 of 7 the same size, colours 7 of 7; the
      height of a rank and the boxes' common side came with step 9). Timeline boxes, rules and axis and JSON
      rules, ports and edges have 13.0.0's line widths (verify-b).
- [x] ER frames and self-loops (verify-23): frames pad 20 with a 16 px
      title band, and a self-relationship takes 42 + 6 + its label on the
      side it is drawn on, as 13.0.0's layered layout reserves it; the four
      probe views equal 13.0.0's. Left: a frame an edge leaves is 20 px
      shorter than 13.0.0's.
- [x] Pie's aliases, configuration, interaction and limits audits probed
      against 13.0.0 (verify-23, 28 audit probes): pixels 53/4 -> 56/1.
      Markdown and tagged slice labels draw their runs in the legend
      (verify-b).
- [x] Railroad rows verified against 13.0.0 (verify-local): 107 sources
      run through both (the accepted and malformed theories, headers,
      function names, repeated, self-naming and missing rules, sizing):
      every one is accepted or rejected alike and draws the same station
      texts; station sizes match to 0.02 px. No behaviour change.
      Parser 63/7/0/0 -> 70/0/0/0, pixels 63/7/0/0 -> 70/0/0/0.
- [x] Usecase rows verified against 13.0.0 (verify-local): 130 sources
      run through both (relations, malformed lines, wrong meanings,
      headers, keywords, names, repeated and late declarations). Fixed:
      a repeated `systemBoundary` is one boundary; `[rect]` use cases and
      notes take 13.0.0's sizes; outline widths are 2, 1 and 1.3 px.
      Left partial: geometry (a JSON table is still drawn as an ER table,
      about half a day).
- [x] Cynefin rows verified against 13.0.0 (verify-local): the six
      configuration rows. Fixed: a configured canvas is the canvas plus
      its padding, the title half the padding above it. Seeded waves
      match point for point. Kept on purpose: sizes above 10,000 are
      refused, a canvas too small for its labels grows, seed 0 does not
      hash an element id.
- [x] Wardley's last row (limits) verified against 13.0.0's
      limits.spec.ts (verify-local). Fixed: the limit error is at the
      first statement over the cap, statements counted in source order.
- [ ] ZenUML rows (verify-local): limits verified against 13.0.0's
      limits.spec.ts, no change needed. Header layout and title tab done:
      the icon beside the name in a 79 by 39 box, 20 px between columns,
      the title in the frame's tab (two rows implemented). First-error
      positions done: 229 malformed sources compared, 49 pinned as audit
      probes; a call, alias or arrow half written at the end of the text
      draws with a warning (`zenuml/audit/recovery` implemented).
- [ ] Requirement rows against 13.0.0 (verify-b): 12 partial -> 6
      implemented, 6 partial. Fixed: box order, the tag's place by the
      marker room, ranks on one line, the title band, markdown runs, and
      styling bound at the statement. Left, each with its cause in the row:
      bold text measured at 1.1 times regular instead of Arimo's bold table
      (every type, about half a day plus baselines); `font-size` in a style
      (no graph type reads it); rank order and tag rank with several
      relations, self-loops or long relations (one to two days). The
      three audits are closed since, the interaction one by label links, which
      every type has since `LabelMarkup`. The layered
      engine's head room and rank sides are on for requirement only; Mermaid
      13 applies both to every layered type.
- [x] XY chart rows verified against 13.0.0 (verify-19): size, orientation,
      plot reservation, both palettes, `accTitle`/`accDescr`, ranges and
      `useMaxWidth` rendered with both, and 20 parser probes recorded in
      `mermaid13-audit-probes.json` (`AuditProbeTests`). Fixed: the node
      limit counts data points only (limits.spec.ts). Parser 55/16/0/2 ->
      73/0/0/0, pixels 56/13/0/4 -> 73/0/0/0.
- [x] Treemap rows verified against 13.0.0 (verify-19): titles, repeated
      `classDef`, `:::` after a name or a value, useMaxWidth and 25 parser
      probes; geometry matches to a pixel at 1000 px. Fixed: the depth
      limit (a row may sit `maxDepth` deep, leaves checked too). Deliberate:
      a top-level leaf is outlined, a value that fits beside its label is
      kept, an empty treemap draws its title alone. Parser 70/5/0/7 ->
      82/0/0/0, pixels 70/2/0/10 -> 82/0/0/0.
- [x] Info rows verified against 13.0.0 (verify-19): `info`, `showInfo`,
      a title, `accTitle`/`accDescr`, dark and classic rendered with both
      (the same 400 by 100 canvas and line), and 14 parser probes. Parser
      2/8/0/3 -> 13/0/0/0, pixels 0/5/0/8 -> 13/0/0/0.
- [x] Ishikawa, treeview, venn and packet rows verified against 13.0.0
      (verify-19): renders in both families, each type's limits.spec.ts
      (`AuditProbeTests.Limits_AreMermaid13s`) and 73 parser probes. Fixed:
      the limits, the ishikawa head stroke, treeview highlight widths, venn
      scaling and dark colours, the untitled packet's bottom gap. Left: a
      venn title on an authored canvas. Parser/pixels: ishikawa 1/3/0/7 ->
      11/0/0/0 both; treeview 20/2/0/8 -> 29/0/0/1 both (defaultIconPack is
      the config lane's); venn 22/6/0/4 | 22/8/0/2 -> 32/0/0/0 | 31/1/0/0;
      packet 50/1/0/8 | 49/2/0/8 -> 59/0/0/0 both.
- [x] Timeline rows against 13.0.0 (verify-19, verify-21): headers, limits,
      useMaxWidth and 21 parser probes verified (fixed: no edge limit, an
      event reported at its colon). verify-21 reads the five timeline theme
      variables (radius, label offset, event shift, scaleColors,
      tintedBoxes) by 13.0.0's family rules, paints the cScale and plain box
      modes and sets labels at 13.0.0's offsets (25 probes; one deliberate
      difference: modern dark lines under cScale). Parser 36/11/0/0 ->
      47/0/0/0, pixels 36/11/0/0 -> 40/7/0/0 -> 47/0/0/0.
- [x] Venn title on an authored canvas (verify-21): 32 px in a 48 x scale
      row as 13.0.0, the drawing growing for a wider title. Pixels 31/1/0/0
      -> 32/0/0/0. Sankey text past about 4,000 nodes in a column: 13.0.0's
      ASCII renderer refuses those (maxLayoutWork), so nothing to match
      (`sankey/audit/limits`).
- [ ] ER rows against 13.0.0 (verify-b): 12 open -> 12 implemented, and the
      geometry audit reopened as partial with two measured causes. Fixed:
      the title band and a wide title's view, the dark fill, an unknown
      theme's fallback. Verified without a change: useMaxWidth, the
      paddings, nodeSpacing and rankSpacing (the earlier differences no
      longer reproduce), markdownAlwaysOn's warning, every lexer alias, no
      click statement, the caps. The frame's padding
      and the self-relationship's room are 13.0.0's since (0ab052dc). Left
      (verify-b): 13.0.0's layered layout keeps 20 px more for each frame a
      relationship crosses, in every framed graph type (half a day to a day
      in the layered engine). Two deliberate differences:
      an alias at a relationship's end is read; a negative titleTopMargin
      is warned of. An unknown theme name still draws the classic default
      in every other type, where 13.0.0 draws its default.
- [x] Gantt milestone corners. Done (leftovers): the square keeps the bar's
      `rx`/`ry` 3 under `rotate(45) scale(0.8)` (diagram-gantt
      layout/bars.ts:209), so the diamond's corners round by 2.4 px
      (`GanttTests`); the hit area stays the sharp diamond.
- [x] Block: open decisions on `na` shape pairs (drawn as rectangles), a
      `style` id list over a line break, and `UnterminatedShape` vs
      `UnterminatedString`. Left: owner decisions; block acceptance already
      matches Mermaid 13 (no block row in `mermaid13-mismatches.json`).
      Done (leftovers), each by Mermaid 13: an `na` pair stays a rectangle
      (diagram-block layout/kinds.ts draws `na` as flowchart's `rect`); a
      `style` id list over a line break styles every id, as it does; a text
      that ends inside reports the innermost opener (parser-base.ts
      `endsOpen`): an open string is `UnterminatedString` at its quote, an
      open shape or block arrow `UnterminatedShape` at its opener, so `a[x`
      and `a<["x"` are no longer `InvalidShapeLabel`/`InvalidDirection`
      (`BlockSyntaxTests.OpenDecisions_FollowMermaid13`,
      `MalformedShapes_AreRejected`).
- [x] The shared label reader shows tags Mermaid 13 does not draw as escaped
      text (`<script>` and `<style>` included) in flowchart, state, C4,
      architecture, agentflow and ZenUML; `<a>` and markdown `[text](url)`
      draw their link text; `u/ins/s/strike/del/sub/sup` are styled in
      portable labels. `HTML_DROPPED` is removed (code 319 retired; Mermaid
      13.0.0 renamed it, and label-warnings restored it as `HtmlNotRendered`).
- [x] Meaning differences 62 → 57: c4 labels over several lines and markdown
      strings, icon references, er entity names and undrawn sequence boxes
      are projected as drawn. Left on purpose: c4 `\"` (2) and a blank
      before a comma (1); flowchart directives inside a line (3) and `&#40;`.
- [x] Flowchart icon references are shown as written, with ICON_NOT_RENDERED,
      as core Mermaid 13.0.0 does (the terminal keeps a glyph).
- [x] Zero-allocation tests pass on Windows: digit searches use
      `SearchValues` instead of char range search (which allocates before
      tier-up there). Left in held files: flowchart, json, kanban, sequence,
      state, treeview, treemap and ThemeReader sites.
      Done (leftovers): kanban's three YAML number checks use
      `MermaidText.Digits` and an octal set; flowchart, json, sequence,
      state, tree view and treemap have no digit range search left. Left:
      ThemeReader's control-character ranges (not digits) and event
      modeling, git and agentflow's checks.
- [x] Class, mindmap (shared tree lexer), timeline and journey follow Mermaid
      13.0.0: 35/64 → 1/5. Kept on purpose: mindmap blank-line runs (past the header),
      `[[text]]`, accTitle/accDescr; journey score before `%%`. Totals
      146/289, meaning differences 52 over 3,774 cases.
- [x] Mindmap: a later `:::` replaces earlier classes, as Mermaid does.
- [x] Comment lines inside multi-line mindmap, timeline and journey labels
      are dropped. Meaning differences 64 → 60.
- [x] A written `\n` breaks the line in every label; markdown labels in
      sequence; `markdownAlwaysOn` default in er and requirement; markdown
      escapes in architecture. Done: see "Labels break at a written `\n`"
      below (d15d6bb9, 7eb1a5a4, `DefaultMarkdownTests`); git branch names
      too (plan-sweep, `GitOptionsTests.WrittenLineBreakInABranchName_BreaksTheLabel`).
- [x] Embedded diagrams (`mermaid id { … }`) in flowchart and state: a
      missing v13 feature. Done: parsed (4f12a379), drawn (d609c6c1),
      projected (669cf7f5) and tested (5ca54acc); limits in `docs/limits.md`.
- [x] Projection adapters for agentflow, zenuml, eventmodeling, json, venn,
      usecase, wardley, railroad, cynefin, ishikawa, treeview and info.
      Done (lane/projections): every type has one; 9,062 cases compared, 30
      known differences (5 new rulings over 6 cases), 14 acceptance. Five
      fixes found on the way (usecase, wardley, venn, cynefin, treeview).
      Left: facts not yet projected: event-model box data, and ZenUML
      fragments, references, dividers and groups.
- [x] Strip cut directives in `MermaidLabelText.Read` for the other types.
      Done (plan-sweep): `Read`, `ReadMarkdown`, `TextGaps.Text` and the
      architecture, C4, git, packet, pie, radar, tree view and venn readers cut
      them, as core `source-view.ts` does (`LabelDirectiveTests`, 12 types).
      Left: wardley and railroad reject a directive inside a name or string
      and cynefin keeps it (their lexers would need the cut view, as
      flowchart's `CutText.Blank`); ZenUML not checked. JSON keeps it, as
      Mermaid's JSON lexer does.
      Done (leftovers): wardley, railroad and cynefin lex the cut view
      (`CutText.Cut`, the directives recorded from the authored text after),
      as their Mermaid 13 lexers read `sourceView`: `component ab%%{…}%%cd`
      is `abcd`, `r%%{…}%%ule = …` is `rule` (`LabelDirectiveTests`, 17
      types). ZenUML still not checked.
- [x] C4, railroad (four notations) and ishikawa follow Mermaid 13's lexer
      rules: c4 16/17 → 0/0, railroad 5/21 → 0/0, ishikawa 6/31 → 4/0 (glued
      headers, kept by policy). Totals 123/220; meaning differences 63.
- [x] C4 rejects the PlantUML-only tag macros and the lower-case macros, as
      Mermaid 13 does (public API: four `C4StyleKind` members removed); an
      EBNF postfix after an exception covers the whole exception. Railroad
      keeps its 128-bracket guard.
- [x] Railroad (218 cases) and ishikawa (101) are in the meaning corpus; two
      deliberate differences (Mermaid turns `"` into `'` inside a terminal).
- [x] ZenUML: only hex colours are drawn (others warn); a written `\n` breaks
      titles, names, comments and messages. YAML collection keys are
      accepted only inside `{ }`, as Mermaid 13 does.
- [x] Requirement follows Mermaid 13's grammar (11/28 → 0/1); an unquoted
      `docRef` kept its dashes (reversed 2026-12-20: now an error that says
      to quote it, as Mermaid 13 rejects it). Totals 79/84, no-scene 3;
      meaning 49 differences over 5,250 cases.
- [x] Front matter closes only on a `---` at the opening fence's indent
      (UnclosedFrontMatter, or an InvalidFrontMatter warning).
- [x] Flowchart 18/11 → 0/0, sequence 20/5 → 0/0 (parser rewritten, reviewed
      against ~63k generated sources), state 12/1 → 1/0 (embedded diagrams).
      A header-word directive's config is applied for every type; state,
      kanban and mindmap labels are markdown by default; unclosed directives
      are cut as Mermaid does. Shared scanning is linear (64k blank lines:
      2 s → under 1 ms) with deadline tests. Totals 18/35, no-scene 3;
      meaning 35 differences over 5,308 cases.
- [x] Public API break for the CHANGELOG: `SequenceActivation.Participant`
      and `SequenceDestroy.Participant` → `TryGetParticipant(out …)`. Done
      (plan-sweep): listed under Breaking.
- [x] Parser hot spots linear (ghost-10): treemap, cynefin, architecture,
      requirement, venn, ishikawa, zenuml, sequence entities, wardley, unclosed
      `accDescr {` in 11 types, `MermaidDocument.Reparent`; 256k-char hostile
      inputs went from 0.1–2+ s to 1–48 ms. Output identical over 8,320 corpus
      and 18,840 hostile sources; `HostileTypeTests` (13 rows, 3 s deadline).
- [x] Labelled-edge drawing near-linear: `StrokeBezier` tests each split
      level only against the labels its parent touched (1,500 parallel
      labelled flowchart edges 6.9 s → 0.3 s; er 1,000 relations 5.7 s →
      0.3 s); output identical, deadline rows in `HostileInputTests`.
- [ ] Slow paths left: `AgentflowRichLabel` (ghost-9); a label grid if 4k+ parallel
      edges ever matter (1.35 s). Left: performance work, not in the plan
      sweep. Done (verify-b): runs of `<a b="` in cynefin, wardley,
      architecture and the three railroad grammars searched the rest of the
      line at every quote; the last search is kept (`LangiumTokens.TagEnd`),
      and HostileTypeTests counts the characters searched.
- [x] Hot paths at the caps (lane hot-paths, 2026-12-22): `tools/profiling`
      measures every type, typical and hostile at the caps (time, allocation,
      output hashes) and ranks methods from an EventPipe trace. Layered
      direct and clear route checks skip out-of-reach boxes (agentflow 5,000
      steps 302 → 111 ms, usecase 5,000 cases 169 → 83 ms); the grid lattice
      reuses its crossing table (grid flowchart at the caps 113 → 80 MB); the
      box router keeps step costs per search and stops at one shared run
      (architecture, 4,000 random edges under compass, 450 → 52 s, and since
      a render has 6,500,000 search steps, 1.0 to 1.8 s). Of the types that lay themselves out, at
      the default limits: gantt with 4,000 `vert` markers 15 → 0.1 s, block with
      1,000 blocks and 250 labelled edges 4.0 → 0.6 s, sankey with 5,000 flows
      4.2 → 1.8 s and radar with 50 curves over 1,000 axes 3.5 → 1.9 s (both
      PNG). Still 0.5 to 2 s: those two, block with 1,000 blocks and 250
      labelled edges (0.6 s), C4 with 2,000 relations among 50 systems (0.7 s,
      PNG), a 5,000-link sankey chain (0.6 s, PNG), cynefin with 4,000 links
      among its domains (1.2 s, PNG 1.9 s), venn with 490 unions of six sets
      (0.9 s) or 9,900 text nodes (1.4 s, PNG) and a pie of 5,000 slices
      (1.1 s, PNG); every other source tried takes under 0.5 s.
      Output byte-identical. No cap raised: C4 at 5,000 relations takes 0.9 to
      22.5 s (`C4SpatialGrid` queries in crowded cells), block stays at 1,000
      blocks (A* heap order fixes the output). Left: `PixelRouter.TryRoute`
      heap, `PixelSceneBuilder.Curve`/`LineHops` on swimlane at the caps (450 MB),
      PNG rasterising of tall drawings (1 to 2.4 s), the cell router search.
- [x] Swimlane hot paths and work budget (lane hot-paths-3, 2026-12-22): a
      turn's free stretch by one sweep (agentflow under swimlane at 4,000
      random edges 10 → 1.5 s), line hops walked in order per run (class under
      swimlane arrange 3.6 → 0.9 s), SVG numbers from their hundredths (SVG of
      large drawings 2 to 4 times faster, checked against `F2` for every float
      below 1e16), swimlane order keys once, and `LaneWork`: 500,000,000 steps
      for a layout in lanes, past which the render reports `TooManyEdges`
      (worst use 181 million: agentflow at 10,000/5,000 random). Output
      byte-identical. No cap raised: the swimlane engine at the shared defaults
      still peaks at 0.6 to 2.5 GB (line hops and the SVG of straight edges
      across each other), ER/requirement under swimlane at 2,000/2,000 random
      4.6 s/2.2 GB and 7.8 s/4.3 GB. Open: memory of straight-edge drawings in
      lanes; grid lattice, architecture compass, C4, block, ZenUML PNG (items
      2 to 6 of the lane brief); agentflow default at 5,000 edges and use case
      grid to re-measure on a quiet machine.
- [x] Drawing hot paths (lane hot-paths-2, 2026-12-22): curve hit lines sized
      once, line hops in flat buffers, swimlane edge order and ports worked out
      once (swimlane at the caps 455.7 → 248.1 MB, pixels 476 → 341 ms), a
      label grid for the curves that stop at labels (ER 112 → 64 ms, C4 584 →
      427 ms), architecture ends bundled once (150 → 71 ms), class crossings by
      cell (class cells 23 → 11 MB), C4 arrowheads in their own grid. Output
      byte-identical against 6a010098. No cap raised: on one core at Mermaid's
      caps ER and requirement fit under the default engine (0.6 s, 0.5 s) but
      not under `layout: grid` (5 s, 4 s) or `swimlane` (16 s, 20 s, over 2
      GB); C4 at 5,000 random relations 4.2 s with a 1.7 GB peak (label
      placement and `StrokeBezier` splits); architecture at 5,000 random edges
      86 s (`PixelRouter.TryRoute`); block at 5,000 edges 28 s. The pixel
      defaults stay: flowchart `grid` 2.0 s, swimlane 2.0 s with an 804 MB peak
      (SVG writing 1.4 s), ZenUML deep 2.5 s (PNG). The AnyAlong line index was
      not kept: the 4,000-edge random architecture now routes in 0.2 s and the
      index measured no gain.
- [x] Allocation tests flaked in full parallel runs (a different class each
      time): `Allocations.Measure` now takes the lowest of up to 4 batches and
      stops at the first clean one; a planted 24-byte allocation still fails
      all 28 reuse tests. Full suite 26,127 green, three runs.
- [ ] `SwimlaneNarrowLayoutTests.Arrangement_AllocatesTheSameWhileTheJitTiersUp`
      still fails now and then in a loaded full run (+88 B: 1,115,392 →
      1,115,480), not reproduced in about an hour (2026-12-24, main 6c6cf889).
      Tried: a copy of the test doing 3,000 `Measure` rounds beside a full
      Debug run, once plain and once beside 16 busy-loop processes (0/3,000
      both times; those two full runs and one Release run green, with the test
      itself passing). Ruled out: gen0 collections forced from another thread
      while a thread allocates (`GetAllocatedBytesForCurrentThread` exact over
      253 collections). Leading suspect, not proven: this class is not in
      `SerialAllocations`, and Arrange holds four pooled `int[16]` at once
      (`FlowchartPixelLowering.Swimlanes.cs` near line 842), so three come from
      the shared partitions; a parallel thread that takes one (a new thread
      filling its own slot, or code that rents and never returns on an
      exception) makes the next call allocate 88 B. The run showed 30+ pooled
      `int[16]`, so this needs a steady taker to hit all four batches. Next:
      log the pooled `int[16]`/`float[16]` count (reflection on
      `_buckets[0]._partitions[]._count`) before each batch inside the real
      test when it differs, and check for rents without `finally` on paths
      the hardening tests throw through; failing evidence, move the class
      into `SerialAllocations`.
- [x] State: a transition between a composite state and its own inner
      state is drawn through the composite's border port, as Mermaid 13 does;
      state notes render bold/italic (pixel output). Flowchart
      subgraph-to-own-member edges are still skipped.
- [x] Pie `pieStroke1..12`, `pieLegendStrokeWidth`, `pieEmptyStrokeColor`;
      event modeling default tints, 1.5 px strokes and radius 8; radar, packet
      and wardley labels break at a written `\n`. Git branch names at
      `\n`: done (plan-sweep, below). Left: authored `emBox*` sizes, the 0.9 px horizontal xychart top axis.
- [x] Er follows Mermaid 13's lexer rules for directions, mid-line
      directives, attribute words, style characters and several statements on
      one line (6/13 → 1/0); radar checks keyed entries against every axis
      and accepts glued `radar-beta:` headers (3/7 → 0/0). Totals 71/64;
      meaning 50 differences over 5,258 cases.
- [x] Er rulings recorded as deliberate differences: a relationship whose
      unquoted label holds `direction` is kept, two-word labels stay whole,
      U+2028 before a comment does not merge names.
- [x] Eventmodeling 0/0: title and accessibility statements follow Mermaid
      13's lexer (own-line forms are rejected); an unclosed directive takes
      what Mermaid 13 cuts (the word after its name, or the rest of the text).
      Usecase 0/0: a directive inside an unquoted label is cut. Totals 68/53.
- [x] Agentflow has its own lexer, parser and YAML reader (12/30 → 0/1);
      `FlowchartSyntaxParser` 2,097 → ~1,050 lines. Reviewed against ~76k
      documents, 188k YAML blocks and 98 hostile patterns (linear). Kept on
      purpose: `a,b:::k` and a class/click on an open flow are kept (Mermaid
      drops them silently); the last `@{label}` wins. Totals 6/6, no-scene 3;
      meaning 35 differences, 48 acceptance.
- [x] Er full token port (ghost-13): Mermaid 13's er lexer and parser;
      on ~62k generated sources only-we-accept 7, only-we-reject 7,
      different model 4 (was 1,184 / 722 / 179 of 50k). An unclosed `%%{`
      glued to the header is handled for every type. Now errors, as in
      Mermaid, with a hint: labels `: to`, `: one`, `: end`, `: 1`,
      `A 1 -- 1 B`, `{ int x, y }`, `{ int fk-id }`, an entity `1` in a
      relation, `style A fill:red,`, `A:::c:::d`. Totals 5/6, no-scene 3.
- [x] Er ruling (deliberate difference): an unquoted label like
      `: first class travel ticket` — Mermaid 13 silently draws `first`; we
      keep the whole label unless `class`/`style` names an entity or closed
      subgraph that exists, and warn (MD328, with a hint to quote) whenever a
      statement ends a label on the same line. Left: a no-effect statement
      followed by another relation on the same line; `class D c` before D
      exists colours D here, not in Mermaid.
- [x] Front matter: YAML escapes such as `\"` in a `title` are not read
      (a quoted title with one is drawn wrongly). Done: quoted scalars are
      decoded as Mermaid 13's YAML reader does; an unknown escape is an error.
- [x] `FlowchartNodeShape`: about 32 shapes (hourglass, bolt, datastore,
      brace, folder, …) reach the public enum as unnamed values cast from
      internal drawing numbers (`FlowchartShapes.cs`). Give every Mermaid
      shape a public name, numbered in order, mapped to `ShapeKind` by a
      table. Underlying type `ushort` (owner, 2026-12-20), so upstream can
      keep adding shapes without another breaking change.
- [ ] .NET 11 SDK: CA1517 fires on `OutlineFont.Rotate` (lines 189, 196),
      which write through their spans (`foreach (ref …)`), so it looks like
      an analyzer false positive; check with an 11.0 SDK before moving the
      `global.json` pin (10.0, rollForward latestFeature). Left: only a 10.0
      SDK is installed here.
- [x] Header leftovers: class accepts nameless directives and
      `classDiagram %%{a}%%%%{b c` (class lane); unclosed `ishikawa%%{`,
      `mindmap%%{` and odd header forms in packet, pie, eventmodeling,
      ishikawa and railroad; no meaning projection for agentflow, usecase,
      zenuml. Done for class, ishikawa and mindmap (text glued to the keyword
      is content, as in Mermaid). Deliberate: class statements joined by a
      mid-line `%%` are reported, not read as one name. Ruled to follow
      Mermaid (lane running): mindmap rejects a blank or directive after its
      header; eventmodeling rejects an unclosed `%%{`. Projections remain.
      Done (plan-sweep check): no header case is left in
      `mermaid13-mismatches.json` (conformance 1/0/3); glued suffixes such as
      `kanban-beta` are deliberate (`Accepted input`); the projections are
      the adapters item above.
- [x] Kanban, sankey and venn follow Mermaid 13's grammar exactly (0/0).
      Sankey values that are not finite and non-negative warn and count as 0;
      cycles are rejected. A directive inside the header word is cut as
      Mermaid 13 does for most types; architecture and cynefin strings may
      span lines with a new `MultilineString` warning (MD286).
- [x] Labels break at a written `\n` (28 types probed); er, requirement and
      architecture labels are markdown by default (er and requirement names,
      bare or quoted, and each attribute cell and field line too, as Mermaid
      13 draws them: `__proto__` is `proto`; math, and architecture's bare
      names, keep their marks); sequence reads quoted markdown and
      `markdownAlwaysOn`.
- [x] `\n` in ZenUML labels, radar labels, git branch names, wardley and
      packet; default `markdownAlwaysOn` for state, kanban and mindmap.
      Done: radar, packet and wardley (d15d6bb9), ZenUML (above), state,
      kanban and mindmap markdown (edee4a21); git branch names (plan-sweep,
      `GitOptionsTests.WrittenLineBreakInABranchName_BreaksTheLabel`).
- [x] ZenUML: 50 of the 71 fixture cases Mermaid 13 accepts now parse with
      its meaning; 21 stay rejected where Mermaid's reading loses meaning
      (unclosed `/*` or `%%{`, guarded blocks drawn unconditional).
      Totals 90/111, no-scene 3; meaning 47 differences over 4,920 cases.
- [x] Left as listed differences, because copying Mermaid hurts meaning: er
      line separators 1/6/7 and preprocessing 21, state `direction anywhere`
      and v12 spec #28, sequence line separators 6. Done: the er and state
      cases are ruled deliberate in `mermaid13-meaning-differences.json`;
      state #28 and sequence 6 no longer differ.
- [x] Decided (draw the reversed axis, keep duplicates and values Mermaid
      visibly draws, keep clamping quadrant coordinates): xychart reversed ranges (Mermaid draws a reversed axis;
      Diagramma draws nothing), duplicate categories and values past the
      category count (Mermaid keeps them), and quadrant `0x5`/`0b1`/`0a5`
      coordinates (Diagramma clamps them to the chart).
- [x] C4 reads `\"` inside a string as an escape, but Mermaid does not (the
      string ends there). Decide whether to copy this. Decided: not copied;
      ruled deliberate in `mermaid13-meaning-differences.json` (3 cases).

Most of the 118 remaining differences are lexer quirks that Diagramma does not
copy on purpose: `%%` and `%%{…}%%` inside a line or a string, comment and line
separator edge cases, block's `|x|` and `~~~` read as block ids, sankey values
of NaN, Infinity or below zero, and case-insensitive `accTitle` in timelines.

### Phase 4 — Close the gaps, tier A first (L)

The phase 2 matrix sets the exact list. These gaps are already known from the
inventory's `known-gap` rows, the todo and the audit:

| Type | Known gaps | Triage |
|---|---|---|
| Flowchart | Curves other than linear/basis/step (Mermaid: bumpX/Y, cardinal, catmullRom, monotoneX/Y, natural, stepAfter/Before); `[\|properties\|]`; stacked/lined/tagged document shapes are approximations; full CSS dash arrays (done, lane/dashes) Verified (verify-10): 22 syntax rows, subGraphTitleMargin, stepNumbers, inheritDir and the edge-label and symbol variables (`flowchartSymbolColor` fixed), parser and pixels 29/16/0/7. Verify-16: every config key, `default`, embed, `flowchartEmbedFrameBkg` and the audits probed in Edge (fixed: `classDef default` no longer fills subgraphs, `titleTopMargin` is below the title's baseline, redux nodes keep their padding under `flowchart.padding`, `flowchartEmbedFrameBkg` read; `stepDuration` animation not drawn, deliberate); parser 51/0/0/1, pixels 50/2/0/0. Verify-18: the d3 curve names are 13.0.0's one `curved` (route.ts D3_CURVES), drawn as it draws it: stepped ports and ranks, one S per gap (fixed: B-splines on two-point routes); left: known-gap/curves' remaining shapes and dash arrays | curves and shapes: should; properties: check meaning |
| Swimlane (B) | Verify-16: every syntax row, config key, theme variable and audit probed in Edge (fixed: lane colours by every subgraph's place, a lane for loose nodes, step badges, edge-label tags, click links, embedded diagrams, the flowchart title, `flowchartEmbedFrameBkg`); parser 0/38/0/14 to 51/0/0/1, pixels 0/16/0/36 to 43/9/0/0. Verify-18: the nine open rows closed, the lane layout's magnitudes and routes under the swimlane-beta lanes ruling and the curves as flowchart's (pixels 52/0/0/0) | lane membership/order: must; routing: should |
| Architecture / Block (verify-16) | Architecture: 4 config keys, 5 theme variables and the audits probed in Edge (fixed: `archEdgeWidth` and `archGroupBorderWidth` read, heads take `archEdgeColor`, the default theme's group border kept when other variables are written); parser 21/12/0/1 to 34/0/0/0, pixels 19/13/0/2 to 33/1/0/0, an edge 13.0.0 runs through a service is routed around it (verify-18: deliberate, architecture edges through a service: 13.0.0's compass detours only routes of two or more bends off a node). Block: `useMaxWidth` and 6 audits, 31/0/0/0 and 30/1/0/0; verify-18: plain edges keep 13.0.0's 8 px gutters (fixed: 186 by 113 against 158 by 98), pixels 31/0/0/0 | verify via probes |
| Sequence | Participant menus (`links`, `link`, `properties`, `details`). Verify-13: 16 theme variables verified. Verify-14: 28 of the 29 configuration rows verified against 13.0.0 (fixed: labels wrap only with `wrap`, a wrapped message between neighbours wraps inside its span, authored font families are named in the SVG, `boxMargin`/`boxTextMargin` spacing and box tops, the 15 px redux tab, `rightAngles` loops, captions wrapped to the fragment reach, and the vertical room: bottom margin, self advance 30, title band; 182/225 corpus heights equal in the default theme and 176/225 in classic, from 0 and 3), parser 92/28/0/0, pixels 90/30/0/0; self messages placed as 13.0.0 places them (label left of the loop, frame and gap), classic `diagramMarginY` without footers, half arrowheads turned with the line as 13.0.0 turns them, filled central circles. Sequence-2: parser 117/3/0/0, pixels 116/4/0/0; message labels baselined over their lines as 13.0.0 places them (about 10 px lower than before), the filled head 10 by 10 and 4 px short of a central circle, a self call's half-width bound past an activation (455 px), menus kept as `Setting` statements with 13.0.0's `SEQUENCE_MENU_DATA` warning (`InvalidMenuData`, MD374), malformed and recovery probes for the central and half arrows, `par_over` evidence, the alias, interaction, limits and wrapping audits closed; done in sequence-3. Sequence-3: parser 118/2/0/0, pixels 118/2/0/0; every participant kind in a 150 px column (the eight kinds 1650 px wide, from 1220), `actorGlyphBand` read (rows max(65, band + 12 + name), 0 draws classic symbols: 297/286/332 against 297/285/331), the filled, async and cross heads as v12's markers on 13.0.0's line ends (filled tip 4.9 px short, 1.9 classic, 4 more at a central circle), a classic boxed drawing without footers ending `boxMargin` below its rows; left: the row pitch, which is the shared text measurer (13.0.0 in a browser rounds the canvas font box: 16/17/22 px lines at 14/16/20 px against 1.15 em) | menus → metadata: done (`Setting`); symbol columns: done |
| Class / State / ER | ER (verify-15): every theme variable verified (fixed: classic `rowOdd`/`rowEven` and their inks, `erZeroOrMoreCircleOffset`, plain titles as in class and requirement diagrams), seven config keys 13.0.0 ignores read and ignored alike, parser 42/10/0/0, pixels 41/11/0/0; left: `nodeSpacing`/`rankSpacing` amounts and the base layout size (layered engine), the title band (37 against 46 px). Requirement (verify-15): the box and relation variables (fixed: read at all), parser and pixels 56/12/0/0; left: markdown bold in fields. State (verify-7, verify-8): every theme role verified, stateCompositePalette and stateEmbedFrameBkg fixed, the default/dark composite bodies fixed, layout (swimlane lanes partial), markdownAlwaysOn and six audit rows verified; verify-9: classic-family composites and wrap at 120 px fixed, outputs, configuration and four config keys verified, `state B:::hot {` a deliberate difference; left: swimlane lanes. Class (verify-8, verify-9): every theme role, the six marker variables, lollipop and `..` dash fixed; 27 syntax rows, padding fixed (boxes), hideEmptyMembersBox fixed, diagramPadding, hierarchicalNamespaces, theme and the six audits verified (parser and pixels 54/1/0/0); class.padding of notes and namespaces (verify-18, fixed: 16 and 6 when unset, plain notes, no caption lane widening a namespace), pixels 55/0/0/0 | mostly should |
| Classic C4 | Sprites, tags, links, some macros/arguments; shared layout config | tags/links/macros: must; sprites: should/host |
| c4-beta (B) | Full CommonMark, theme/config scoping, alpha painting | core subset only |
| Mindmap / Kanban | Icons and classes drawn only with a host resolver; Kanban ticket fields | verify; probably exception (host icon packs) |
| Gantt | Pixels 52/8/0/0 (verify-7: the 32 syntax rows, interaction and limits probed in Edge with now pinned to 2026-01-07 UTC and pinned by GanttSyntaxRowTests; fixes: a click with link and call keeps both, clicked labels bold; axis dates follow Mermaid's English names and typed separators on every machine, with `PixelLayoutOptions.Culture` as an opt-in, owner ruling 2026-12-23). 19 theme rows verified (verify-5). Verify-16 (pixel path): `useMaxWidth` and six audits probed in Edge, 4000 by 172 in both; pixels 59/1/0/0. Verify-18: sections and tasks count together against the node budget, as checkNodes counts them (fixed), pixels 60/0/0/0 | verify via probes |
| XY chart | 37 config + 14 theme rows unverified | verify; should |
| Sankey (verify-17) | Every configuration, syntax and audit row verified against 13.0.0 (fixed: the plot keeps its width and the view box grows over labels outside it, label baselines, 10,000 nodes and 5,000 links instead of 64 and 128; deliberate: a crowded column keeps a line per label), parser and pixels 20/0/0/0; left: the cell drawing stops at 512 rows | done |
| Radar (verify-17) | Every configuration, syntax and audit row verified against 13.0.0 (fixed: 13.0.0's layout on every canvas, with labels, legend and title where it puts them; factors past 10 and lengths past 16,384 px held with a warning; axes and curves up to the 10,000-node budget), parser and pixels 43/0/0/0 | done |
| Pie (verify-15) | Every theme variable and config key verified (fixed: text sizes, outline widths, outline opacity, an empty pie's circle), parser and pixels 53/4/0/0; verify-b: the view is the canvas and what is drawn; left: four audits | should |
| Packet / Venn | Fonts/theme contexts. Venn (verify-b): 13.0.0's solver, label placement and text-node grid, 136 of 136 corpus drawings its size and circles within 0.1 px; (verify-12): the 10 theme variables (fixed: `vennTitleTextColor`, `vennSetTextColor`), `style` and 5 audits verified, parser 22/6/0/4, pixels 22/8/0/2; left: configuration rows (partial), limits | should |
| Cynefin / Block / Quadrant (verify-12) | Cynefin: 15 theme variables (fixed: every role), 2 syntax rows, 2 config keys, 7 audits, parser and pixels 33/6/0/0; left: canvas width/height/padding (small canvases grow). Block: 18 syntax rows, 3 theme variables, padding, 2 audits, 24/7/0/0 (fixed: composite paint; deliberate difference: right-angle edges); fixed since: leaf, arrow and composite sizes, 157 of 188 corpus drawings the size of 13.0.0's, 91 before; left: audits, a lone CR or a trailing line break in a label. Quadrant: 15 theme variables (fixed: unset borders), classDef, 6 audits; verify-17: the 19 configuration rows and limits verified against 13.0.0 (fixed: the square and view box from chartWidth/chartHeight as 13.0.0 lays them out, hanging labels, large values, 10,000 points instead of 60; deliberate: a square with no room is held to 4 em), parser and pixels 54/0/0/0 | verify; should |
| Journey | Every row is closed against 13.0.0 (verify-15: config and theme rows; verify-b: `textPlacement`, the two font families and the eight audits, 78 sources). Fixed by verify-b: the view of a journey without a title or legend, or with a long legend, a journey with no task (the activity line), the warning for a score past 0 to 5, and `%%` in the people. Not ours to fix here: a title in Courier New or Verdana is 2 to 3 px off in height, and a bold title up to 2 px in width (face tables, fonts lane) | should |
| Railroad / Usecase / Wardley (B) | Railroad 63/70 implemented (verify-4: config, theme, interaction, limits; verify-5: classic terminal stroke and text in secondaryBorderColor / secondaryTextColor); `railroad.*` colour config keys are config-gaps-2's; usecase pixels 54/7/0/0 (verify-5: oval sizing, the ten `usecase*` theme rows, eight config rows and the eight agreement syntax rows; verify-6: the other 23 syntax rows probed in Edge and pinned by UsecaseSyntaxRowTests, interaction, limits, and `wrappingWidth`, `nodeSpacing` and `theme` as config-gaps-2 reads them; fixes: 10 px relation labels, palette include/extend lines, filled circle ends, the actor's stroke-width; left: `useMaxWidth` and six audit rows); wardley (verify-10): 22 syntax rows, 9 config rows, 13 theme variables and 7 audits verified (parser and pixels 51/0/0/1) with fixes to every role's colour, mark and note fonts, annotation box, link labels, dashes and stage-name size; left: the limits audit (Mermaid stops at the first excess statement) | core subset after probes |
| Agentflow (B) | Verify-15: the two edge-label variables, `default` and `linkStyle` verified (fixed: an authored tag alone inks its text by contrast; a styled fill keeps the node text where it reads, also in flowcharts), parser 11/36/0/0, pixels 4/43/0/0; left: smooth curves on two-point routes (13.0.0 routes from distributed ports), the configuration and syntax rows | core subset |
| ZenUML (B) | Remaining grammar intersections; font contexts. Verified (verify-11): the 23 `zenuml*` theme variables, 4 config keys and 7 audits, parser and pixels 31/3/0/1, with fixes to every role's colour (Mermaid 13's per-theme rules), the frame, dashed lifelines, outlined fragments and 3.5 px radius; left: the recovery audit (partial) | core subset; stop recovery edge-case work beyond it |
| Timeline / Treeview | Timeline (verify-11): the 24 `timelineSlotFill`/`timelineSlotBorder` variables (fixed: read in default and dark) and tinted labels under authored variables, parser and pixels 36/11/0/0; left partial: authored `timelineTintedBoxes`, the geometry tokens, `useMaxWidth`, five audits. Treeview (verify-11): 8 theme variables, 7 config keys and `:::class` rendered alike, 20/2/0/8; left: `defaultIconPack` (open key), `useMaxWidth`, audits | verify; should |
| JSON/YAML (B) | Group opacity, blur/context filters, variable font axes | exception candidates (appearance only) |

Working rules:
- Fix one type at a time, in tier order. Exit check: phase 3 passes for its
  corpus, and its row of the support matrix has no `must` items open.
- Keep the existing low-allocation checks for parser hot paths. They are part
  of the gate.

### Phase 5 — Readability policy for narrow hosts (S decision, M work)

59 of 894 stock configurations fit text below 8 px at 300 px (B2). Mermaid
itself shrinks text in the same cases, so this is not a meaning failure.

- [x] Decided (owner, 2026-12-20): for 1.0, the default (intrinsic) layout
      must meet the readability floor; narrow-host fitting is best effort and
      documented in `docs/limits.md`.
- [ ] Keep the existing per-type policies (mindmap, C4 grid, swimlane, packet,
      wardley). Further policies go after 1.0 unless a stock example fails at
      the default width. Left: layout lanes' item, not checked here.

### Phase 6 — Code health (M, runs alongside phases 3–4)

Mechanical first; the gate is the same test count passing plus the same
`Diagramma.AotCheck` hash.

- [ ] Split by `partial` files, moving code only:
      - `ThemeReader` (165 KB) → `.Found`, `.ConfigJson`, `.ConfigYaml`,
        `.Sequence`, `.C4`, `.ZenUml`, `.TreeView`, `.Charts`, `.Agentflow`
      - `PixelGraph` (120 KB) → `.C4Grid`, `.Drawing`, `.Nodes`
      - `FlowchartSyntaxParser` (89 KB) → `.Agentflow`, `.Shapes`, `.Links`
      - `SequencePixelLowering` (86 KB) → `.Placement`, `.Drawing`, nested
        types to their own files
      - `ZenUmlSyntaxParser` → `ZenUmlLexer`
      - `EventModelingParser.Reader` → its own file
      - `ChartContent` → one file per type
      Left: layout and code-health lanes' item, not checked here.
- [x] Move the CSS color parser out of `EventModelingLowering` (about 600
      lines; used by ThemeReader, ConfigurationNumbers, ZenUML and Agentflow)
      into shared rendering code. Then reconcile it with
      `SequencePixelLowering.TryColor` and `ThemeVariables.TryColor` behind
      tests that pin current behavior.
- [x] Move per-type configuration out of `Parsing/ThemeReader` into each
      `Diagrams/<Type>/` folder, so `Parsing` stops depending on diagram types
      (today: 27 parser-type checks, about 30 diagram namespaces). Done: see
      progress below.
- [x] Remove the cross-type dependencies, or make them explicit shared code:
      Flowchart→Agentflow, Block→Flowchart, Venn/EventModeling→Sequence,
      ZenUML/Agentflow→EventModeling. Done: see progress below.
- [ ] Deduplicate `FlowchartPixelLowering`/`PixelGraph` drawing (already
      noted in the todo). Left: layout lanes own these files.
- [x] Break up the longest methods last, with allocation checks:
      `PlaceC4Grid` (429 lines), ZenUML `Run` (306), EventModeling `Lower`
      (322), `AgentflowAttributes` (281), `PixelGraph.Draw` (292),
      `SequencePixelLowering.Draw` (236). Done: see progress below.

Progress:
- [x] Split by file: `ZenUmlSyntaxParser` → `.Lexer`, `EventModelingParser.Reader`
      → its own file, `ChartContent` → one file per type.
- [x] ZenUML `Run` (306 lines) broken into stages over a `RunState` struct
      passed by ref.
- [x] CSS colour parser moved to `Styling/CssColor` behind 52 pinning tests;
      ZenUML/Agentflow → EventModeling removed. AotCheck hash unchanged after
      each move (native AOT publish too, no warnings).
- [x] Colour readers reconciled: `Styling/CssColor` is the single reader.
      Named colours are a span-keyed table (`CssColor.Names`), theme
      variables read through `TryReadComponents` (khroma's lenient reading),
      Venn → Sequence removed. Sequence now accepts hsl, space and slash
      `rgb()`, 4/8-digit hex and `transparent`. AotCheck hash unchanged.
- [x] ThemeReader split into `.Found`, `.ConfigJson`, `.ConfigYaml`,
      `.Sequence`, `.C4`, `.ZenUml`, `.TreeView`, `.Charts`, `.Git`,
      `.Agentflow` partials (pure move).
- [x] `FillAt` and `Behind` shared through `Layout/Pixels/PixelClusters`.
- [x] Per-type configuration moved out of `Parsing/ThemeReader`: each type's
      readers are a `<Type>Configuration` class in `Diagrams/<Type>/` (29
      types), and the parsers implement the internal `IConfiguredDiagram`,
      returning a static `DiagramProfile` (sections, edge label variables,
      markdown switch, family, reader hooks). `Parsing` no longer references
      any diagram folder; `AgentflowRichLabel` became the shared
      `Parsing/RichLabel`. AotCheck hash unchanged.
- [x] Cross-type dependencies still open: Flowchart↔Agentflow (the flowchart
      parser reads Agentflow labels, connectors and collapse; Agentflow builds
      on the flowchart data types) and Block→Flowchart (the `@{ shape }`
      lookup, pixel and terminal shape maps). Venn/EventModeling→Sequence and
      ZenUML/Agentflow→EventModeling are gone.
- [x] `PixelGraph` partials (`.C4Grid`, `.Drawing`, `.Nodes`) and the `Draw`
      dedup with FlowchartPixelLowering: the cluster layers, node pass, label
      areas and obstacles, and Mermaid 13's framed edge label are one
      implementation in `Layout/Pixels/GraphDrawing`; `PixelGraph.Draw` (292
      lines) is stages over a `DrawState` struct passed by ref. AotCheck hash
      unchanged.
- [x] The last colour readers (`StyleRegistry` `rgb()`, `QuadrantLowering.Rgb`)
      read through `Styling/CssColor` (`TryStyleRgb`, `TryOpaqueHex`), their
      stricter grammar pinned by a table test beside what `TryRead` makes of
      each row.
- [x] Block → Flowchart: the `@{ shape }` lookup and the pixel and cell shape
      maps are the internal `Mermaid/Diagrams/NodeShapes`; Block no longer
      references the Flowchart namespace.
- [x] Remaining cross-type link: Flowchart → Agentflow (dialect types into
      `Flowchart/`). Agentflow is an explicit flowchart dialect: the internal
      settings, typography, shadow, neo paint, label diagnostics and
      interactions the flowchart pixel path draws it with moved to
      `Flowchart/`; the flowchart side asks `FlowchartDialect.IsAgentflow`
      (the parser's profile family) and keeps the label type in the internal
      `FlowchartLabelType`, whose values the public `AgentflowLabelType`
      mirrors. Flowchart names no Agentflow type; Agentflow still builds on
      the flowchart data types (dialect → base). Json now reads
      `AgentflowShadow` from `Flowchart/`. Public API unchanged.
- [x] `SequencePixelLowering.Draw` (236 lines) broken into stages over a
      `DrawState` struct passed by ref. Still long: `PlaceC4Grid` (429),
      EventModeling `Lower`, `AgentflowAttributes`.
- [x] `PlaceC4Grid` (429 lines) broken into stages (`C4Members`,
      `C4Arrange`, `C4Routers`, `C4Route`, `C4Labels`) over a `C4GridState`
      struct passed by ref; its local functions are private `C4*` methods.
      EventModeling `Lower` (322 lines) likewise: `MeasureBoxes`,
      `ShiftLanes`, `Relate`, `Frame`, `DrawLanes`, `Route`, `DrawBoxes` over
      a `LowerState` struct, the theme colour lookups a `Palette` struct.
      `AgentflowAttributes` no longer exists (the YAML reader replaced it).
      Same allocations; AotCheck hash unchanged.
- [ ] One path for SVG, PNG and sixel (owner, 2026-12-23: "We should reuse
      as much as possible between svg, png and sixel generation. It should be
      fairly similar atleast parts of it."). The large sharing was there: one
      `PixelScene` replays into struct sinks, one `RgbaRaster` feeds every
      raster encoder. Done in `lane/reuse`, output byte-identical (Exporter
      `--parts` 456, `--images` 110, `--text` 456 files the same; AotCheck
      6C3487B494B82A20604FC775 / 1B295192F242B1B45EA5650D unchanged):
      - `ImageRenderer.WriteTerminal`: the one protocol dispatch, for
        `ImageRenderer` (cell scene and pixel layout) and `FrameRenderer`;
        each caller keeps its rows rule. One `WritePng`.
      - `TerminalText`: numbers, literals and base64 for sixel, kitty, iTerm2
        and frames, generic on the writer.
      - `Scene.BorderCellsBeside`, `ArrowStep`, `DividersOf`: the cell
        rasterizer and the cell geometry decide in cells, each keeps its
        line call.
      - `GrowableBuffer<T>` under `ByteBuffer` and `SixelPayload`;
        `WriteOnlyStream` under the kitty and PNG streams; one kitty RGB
        strip loop.
      - `PixelSink.LabelBox`/`BlendLabel`, `Raster.InkOf`,
        `GeometryStroke.DashOf`/`GapOf`/`CellDash`, `GeometryText.FontSize`,
        `PixelScene.MaxRasterPixels` in place of the literals,
        `Between.Cubic`.
      Fixed on the way: the profile's raster cap on cell scenes and frames,
      the SVG shadow filter at scale ≠ 1, PNG corner radii over half a side
      (0 of 696 corpus PNGs changed), a cell scene's frame rows, and
      `ScenePath` rows with more than 256 crossings.
      Left:
      - `PixelScene`'s scaling helpers and `SvgWriter`'s element-tail helpers
        (other lanes had those files); the 16-megapixel literal in
        `PixelScene.Rasterize` with them.
      - The cell rasterizer decision: replace `Scene.Rasterize` (cells,
        Bresenham, indexed) with `Scene.Draw` into an indexed sink. About
        300 lines go and one drawer is left, but every cell sixel and cell
        PNG changes (0.5 px centers, capsule strokes, filled arrow heads,
        the width-based dash), and `Raster.ToSixel`'s documented byte
        identity with it. Measure with the allocation tests and a
        `taskset` before/after of `RenderToString` in `RasterMode.Cells` on
        the fixtures; an owner decision.
      - Sixel of a cell scene in `RasterMode.Cells`: a whole frame is not
        the bytes `ImageRenderer` writes (the frame quantizes its RGBA
        image in pieces; the image is the cell raster's sixel).
      - `SvgWriter.WholeTurn` keeps a private copy of
        `ArcSweep.ClosedGap` (0.02); a test holds the two together.
      Second pass (2026-12-23), SVG byte-identical (5566 corpus SVGs and
      Exporter `--parts` 456 files the same):
      - `StrokeDashes` (IGeometrySink.cs) is the one rule of a dashed
        stroke: lengths, cap and start. `SvgWriter.Stroke` writes it and
        `PixelPainter.DashWalk` draws it; `PixelSink` starts a rectangle's
        outline where `StrokeDashes.RectangleStart` says. This settles the
        dash DECISION below: PNG follows the SVG.
      - `ImageRenderer.WriteCellITerm2` for the image and the frame of a
        cell scene (the iTerm2 item that was left); `ArcSweep.IsWholeTurn`
        for the painter's sectors; zero-size outlines and tabs in labels
        drawn as the SVG shows them.
      Open DECISION items, none changed here:
      - DECIDED (2026-12-24, owner: leave them crisp): PNG and terminal images
        draw a shadow as the shape and its outline moved by the theme's own
        offset in its own ink, with a hard edge, where SVG writes Mermaid
        13's `drop-shadow` filter. Only neo and neo-dark differ from the SVG:
        their filter is blurred by 2 px, and PNG has no blur.
      - DECIDED (2026-12-23, owner: dashed outlines in PNG must match the
        SVG): dash phase and caps. PNG draws the SVG's `stroke-dasharray`
        from the SVG element's start, with round caps for the default
        pattern (`A -.-> B` at width 2 is `4 7` with round ends in both) and
        butt caps for an explicit one.
      - DECISION: text stretching. PNG fits a label's glyphs into its
        laid-out width (`OutlineFont.DrawLine` takes the width). SVG writes
        a pixel layout's `<text>` at the browser font's own width, and only a
        cell scene's text with `textLength` (`Start` on five 8 px cells is
        `textLength="40"`).

### Phase 7 — Following upstream (S to set up, then per release)

- [ ] On each Mermaid 13.x release, re-run phase 2 (inventory drift) and
      phase 3 (projection corpus). Record new or changed rows; tier B rows that
      change move back to `partial` automatically. Left: per release; no
      13.x release after 13.0.0 yet.
- [ ] Policy: a tier B feature is implemented once it has stayed unchanged
      across one upstream minor release, or once users ask for it. Until then,
      list it in the support matrix as "pending upstream". Left: per
      release, as above.

### Phase 7b — Verification before 1.0 (M; owner, 2026-12-20)

Full visual review:
- [x] Render every diagram in the corpus (Mermaid's docs examples, the
      conformance `.sample`/`.agree` sources, our fixtures) with Mermaid 13.0.0
      in the pre-installed headless Chromium, and with Diagramma (SVG and PNG).
      Output side-by-side contact sheets per type, one page per type, under a
      script in `tools/mermaid-comparison` (not committed images). Done:
      `visual-review.mjs` (Tooling, below).
- [x] An automatic first pass ranks pairs by difference (node and edge count,
      label text present, bounding-box aspect, perceptual image distance), so
      the human pass starts with the worst pairs. Not a pixel gate: the bar
      stays "a reader sees the same diagram". Done: `visual-metrics.mjs`
      `rank` (counts, text presence, aspect, perceptual distance), sheets
      worst first.
- [x] Tooling: `tools/mermaid-comparison/visual-review.mjs` (+ tested
      `visual-metrics.mjs`). First run: 790 cases, 785 pairs, 135 s; the
      upstream `e2e/diagrams` set (`--sources e2e-mmd`): 3,794 cases, 65
      Diagramma failures (42 embedded diagrams, 9 class label icons, 5 gantt
      dates, 4 wardley, 2 git labels, 2 venn sizes), 3 SVGs Chromium could not
      rasterise.
- [x] Visual fixes round 1: git ids follow Mermaid 13 (`0-9e3779b`, labels
      are ids), `showBranches`, `showCommitLabel`, `parallelCommits`; xychart
      value labels and rotated-label thinning; gantt top-level `displayMode`;
      mindmap `colorBy: depth`; `%%{init: {"config": …}}%%` read for every
      type; radar nested theme; sankey `labelStyle: outlined` placement
      (halo not drawn); railroad/treeview titles hidden as in Mermaid 13
      (kept as the scene heading). AotCheck hash now
      `9A243953982D2709F3F14E25` (fixture 16: merge no longer labelled).
      Eventmodeling `layout: swimlane` done (see "Swimlanes laid out as
      13.0.0 does"), after an upstream prototype.
- [x] Peer layouts (lane/layout-peers, 2026-12-22): `layout: swimlane` and
      `layout: compass` (Mermaid 13's PEER_LAYOUTS) lay every graph type out
      at the `GraphEngines.Arrange` seam: `SwimlaneEngine` (top-level groups
      as lanes, the flowchart swimlanes' ranks in `LaneRanks`, the swimlane
      router) and `CompassEngine` (architecture's grid, shared as
      `CompassGrid`, and router, shared as `CompassRoutes`; sides from the
      direction). Flowchart `layout: swimlane` draws its lanes. Output
      without a `layout` key, swimlane flowcharts and architecture unchanged
      byte for byte. Architecture's `layout: swimlane` is drawn by the
      swimlane engine with 13.0.0's `SWIMLANE_LANES_NOT_DRAWN` warning. Left:
      the text-output `ASCII_DROPPED` warning.
      Lines on one track or under 8 px apart are taken apart once all are
      routed (`CompassRoutes.Tangles`): 13.0.0's slide and moved end, but only
      for those lines and only where no more lines cross. 100 made flowcharts
      (`node layered-routes.mjs --compass 100`; 13.0.0 / before / now): shared
      tracks 16 / 23 / 2, cramped 27 / 35 / 2, crossings 292 / 227 / 208,
      bends 1138 / 1242 / 1236, lines through a box 44 / 0 / 0. A moved end
      stays in the middle two thirds of its side (a box under 48 px: all of
      it), and goes back to the middle where it is alone there and that costs
      no bend, crossing or pair. Pinned in
      `generated-graphs.test.mjs` and `CompassEngineTests`.
- [ ] Generated sources for the graph types (2026-12-25): the same tool with
      `--type flowchart,swimlane,agentflow,class,state,er,requirement,usecase`
      (`generated-graph-sources.mjs`) compares acceptance, meaning and, by
      `look.mjs`, each box's outline and paint, each group's, each line's paint
      and ends, links and every word's colour and font; places, sizes and
      routes are not compared. Ten seeds (13 to 22), 3,200 sources: none
      throws, none is refused by us alone, and on seed 13 all 295 both draw are
      equal in meaning, 262 look alike and two more differ by a ruling. As text
      one seed: none refused, no label cut, no letters lost. Open, worst first,
      as sources of 400 a type (368 to 399 both draw, class 277):
      - use case 99, agentflow 48, er 30, swimlane 29, flowchart 25, class 11
        (ends): the ten looked at draw the same marks as 13.0.0, and the tool
        gives one to the wrong line where lines end close together. In a use
        case, arrowheads that end on no table are 10 px and grow with the line,
        13.0.0's are 8 (the layered lane).
      - use case 74 (boxes): the hollow actor is another figure and filled
        (the layered lane).
      - 66 (words, all types): the front-matter title's colour in the neutral
        theme, `#333333` for 13.0.0's `#000000`, and the text colours of forest
        and neutral (the settings lane). A class with two annotations shows
        both, 13.0.0 the first.
      - An er attribute's comment with `<br/>`: 13.0.0 breaks it, ours writes it
        on one line, since every row of the table is as high.
      - Er 10 and class 8 (meaning): the tool takes the second line of a name
        for an attribute or a member; the drawings are equal. Er 7 (outlines):
        `stroke-dasharray:5 5`, a ruling.
      - state 5 (boxes): a class on a name with other letters than a to z in a
        composite, which 13.0.0 cannot be given another way (the ruling
        "a state's `:::class`").
      - Read by us alone: class 118, flowchart 29, swimlane 29 and use case 15
        by a ruling (`read` in the tool, which asks 13.0.0 for the plain form
        and compares the meaning). By none 8: an unknown YAML escape (4, the
        text lane's), and three classes and a swimlane that differ in meaning
        too (a name on two lines, two annotations).
      - A subgraph's frame in a lane may hold a box of the lane that is not its
        own, in 13.0.0 as here (about 20 of 400 swimlanes): a layout matter.
- [ ] What a style property does (2026-12-25): `style-effects.mjs` sets one
      declaration at a time on each kind of element of each type that takes
      styles and compares what it changes; a short list is pinned in
      `style-effects.test.mjs`. The tool counts rulings apart and says how
      many differences come with a notice. With the tool as it is now, before
      and after the third round: 20 and 2 of the 2,363 short sources differ,
      115 and 5 of 11,063 long ones; 697 long ones are rulings (534 before).
      Places and sizes are not compared. Open, worst first:
      - `<br/>` in an ER attribute's comment breaks the line in 13.0.0 and is a
        blank here. Every row of the pixel table has one height
        (`PixelGraph.Nodes`, `PixelGraph.Drawing`: size, dividers, row fills,
        cells); each needs its own, the tallest cell's.
      - JSON, YAML and c4-beta count every declaration against
        `MaxStyleEntries`, the other types each class and styled box: 1,000
        JSON classes of four declarations are refused (pinned in
        `JsonStyleTests`, `C4BetaPixelTests`). c4-beta reads every style for
        each element: 40,000 entries, past the default limit, take 4.5 s.
      - Three class styles and one swimlane that only we read and that differ in
        meaning (`generated-types.mjs`); an xychart Hebrew label and a long
        cynefin label past the canvas.
      - block 4: `fill-opacity` on a cylinder or hexagon shows a corner of its
        own in the tool; treemap 1: `font-size:larger` is 45.6 px, 45 there.
      - Outside the tool: a dark ZenUML group stays a tint, for 13.0.0
        repaints the words and lines on it (`group-ink.ts`). A wardley link
        `+<>` has a head at both ends in 13.0.0 as here.
- [ ] Generated sources for the types that are not graphs (2026-12-25):
      `generated-types.mjs` draws 40 sources a seed for each of 27 types and
      notations, as SVG and with `--text` in cells, and is pinned in
      `generated-types.test.mjs`. Ten seeds (13 to 22), 10,800 sources: none
      throws, none is refused by one side alone, 14 of the 10,568 both draw
      differ in meaning (ten write `$x$` math, three are box titles 13.0.0
      loses, one a blank in a tree view), and no shape or text of ours leaves
      the canvas or covers another where 13.0.0's does not, but for the few
      below. 1,743 sizes differ, 1,142 of them by a ruling alone (`rulings` in
      the tool). Open, worst first, as sources of 400 a type:
      - c4-beta 201: relations. The layered engine gives a relation between a
        group and its own child, and two relations side by side, another room
        and other ports than 13.0.0 (55 of 71 are equal without relations). A
        few: 13.0.0 breaks a URL at `?`, and a run of blanks is 7 px wider.
      - The types of this list that are not graphs, over ten new seeds (23 to
        32, 40 a type, 2026-12-25): none throws or is refused by one side.
        Looked at and ruled: tree view 22 (a tag or `\n` in a description),
        gantt 9 (marker names on rows of their own, sections of markers
        alone) and a ZenUML participant made twice. Open: ZenUML 3, C4 (a
        relation of an element to itself with a long label, 8 to 270 px
        wider), treemap (2 to 17 px high at rows of tiny leaves), railroad
        (3 to 8 px), sequence (3 px beside a fragment's long label, 100 px
        under a title wider than the chart), sankey (6 to 12 px, labels kept
        apart), a mindmap's sides (one branch on the other side, 1 of 400).
      - YAML 176 and JSON 107: 13.0.0 lines a box up with the row that leads
        to it (`diagram-json/layout/layout.ts`, `ports.source.offset`). Ours
        ranks boxes by their middles, but for a plain chain; the layered
        engine needs a row's offset for an edge's end.
      - block 49: all with edges or loops round a block (ruling "block
        edges"; the tool cannot take the edges out, for the blocks they name
        go too).
      - ZenUML 4 (8 before the ruling for a participant made twice). A return behind a call with an empty body stands
        4 px lower. By hand: a group's own colour fills it whole in 13.0.0 and
        faintly here.
      - xychart 12: a label past the plot (ruling "long xychart category and
        axis labels", which takes more than one label out). Tree view:
        none left, a ruling names them.
      - treemap 9 (1 to 5 px at tiny leaves), gitgraph 7 (tags side by side,
        a ruling), C4 4 (a long label over a boundary), railroad 4,
        wardley 2, sequence 3 (2 to 3 px beside a fragment's long label),
        sankey 1.
      - Text over text of ours 6, 13.0.0 584: five where 13.0.0's stands over
        another text of the same drawing, and a cynefin transition's label.
        Outside the canvas 2, 13.0.0 7: a right-to-left label at an xychart's
        edge, 1 px more than 13.0.0's in a font that draws it wider than it is
        measured, and a long cynefin transition label.
      - Text, ten seeds: none throws, no label is lost, none is cut (13.0.0
        cuts labels in 157). Refused by us alone 103, for the size limit of
        text alone (240 columns; 13.0.0's drawings are 230 to 3,488 wide):
        block 94, xychart 6, c4-beta 2, railroad 1. The same words in 8,895
        of 10,465, by a ruling in 1,467; in the others 13.0.0 loses letters
        (C4 relation labels written over each other, packet and kanban
        labels), or, in the 48 the tool lists as missing, prints a tag's
        name, a field's bits or a list's numbers that ours writes another way.
      - Text sizes: equal in 5,955. Never equal, for ours has its own
        drawing: sequence and ZenUML (rows between messages), pie, kanban,
        packet and treemap (`treemap text`), C4 and c4-beta (boxes as wide as
        their text, where 13.0.0's are at least 27 columns), JSON and YAML.
        block 17 equal: most labels of 13.0.0 are cut, and its loops and
        frames take other rows. Timeline 62 and journey 52: a name that
        starts with a written break has no empty line. Eventmodeling 43: a
        blank row under the title. Sankey 52: a front-matter title, or such a
        break. Mindmap 28: a URL is broken at the width, where 13.0.0 breaks
        at `?`. Xychart 14: character codes read in the key. Ten new seeds
        (23 to 32) give the same: timeline 63, journey 46, sankey 39,
        eventmodeling 39, mindmap 38, xychart 13, gantt 9; none is cut, and
        ours refuses 5 for the size limit and a journey with a section and
        no task, for which 13.0.0 writes nothing.
- [x] Sankey at the caps (2026-12-25, counted steps and Release, one core of a busy machine): 5,000 links in a chain 6.4 s → 0.5 s, out
      of a hub 1.4 → 0.35, into one 1.3 → 0.4, side by side 1.4 → 0.15, chain and hub 2.2 → 0.65; 1,166 networks up to 650 links are
      byte for byte the same. Three passes grew faster than the links: a neighbour's whole link list was sorted for every node moved
      (now only the node's own links move in it), nodes and labels were sorted by insertion alone (a merge takes over), and the labels
      of a chain, all in each other's way, tried to part again and again (20 million steps at most, reached past 600 nodes). Left: a
      node with d links adds 6 d² widths, 150 million at 5,000 links (0.2 s).
      Six to nine shapes each of gantt, timeline, journey, xychart, pie, quadrant, radar, treemap, packet, kanban, event modeling, tree
      view, venn, git graph and sequence at their caps: SVG and text at most 0.5 s, PNG at most 1 s or refused for its size. Only a
      sankey's PNG near the 16 million pixel limit takes longer: 5,000 random links, 600 by 24,248 px, 4.3 s, half of it for 5,000
      gradient bands and half to compress 26 MB of gradients.
- [x] Visual fixes round 2 and ghost-12 (2026-12-20): venn unions and huge
      sizes, four wardley maps, gantt time-only formats, git multi-line branch
      names, mindmap classic root fill; flowchart `bolt`/`datastore`/
      `hourglass` and 15 other stand-in shapes drawn; one lollipop interface
      per relation; block group titles and equal row heights; usecase
      arrowheads next to a json node (PixelGraph); ZenUML numbering by default,
      `«create»`, fragment headers; C4 column packing, new router and label
      placement (labels on nodes 43 → 3 over 425 cases); requirement `docRef`
      dash now an error as in Mermaid (fixture #10 quoted). Terminal layouts
      rank cycles along the flow (goldens 99 → 115 of 142). AotCheck hash
      `90000796E3E26DF973CAC9BA`. Visual tool: no more background-page
      timeouts; metrics fixed for sankey, packet and page backgrounds.
- [x] C4 router review fixed: boundary → own-content relations avoid
      siblings and the title; `Settle` keeps corners out of the end boxes;
      separate, honestly counted routing (12M) and label (4M) budgets with an
      L-corner/lane fallback (10×10 grid, 128 relations: ~0.3 s, no labels on
      elements); no per-candidate allocations; dark-theme C4 ink follows
      Mermaid 13's C4 table. Left: light relations keep v12 `#444444`
      (Mermaid 13 uses page text; done, visual-4 for c4-beta and visual-5
      for C4, arrowheads in page text too); `LargestDiagram` ~2 s (budget cost); the
      exhausted-budget detour can still cross elements in dense grids;
      `BigGrid(128)` timed out once under heavy load.
- [x] Class (lane class-1): dotted names, one generic per name, `:::` only
      after `class`, strings and backtick names over lines, multiplicities
      with colons, note `<a href>` links, header comments rejected; the 9
      class e2e failures fixed. Unconnected parts packed side by side as
      dagre does; wide class diagrams keep their direction (11 of 1,141
      flowchart/state drawings changed, none worse).
- [x] All flowchart stand-in shapes drawn as in Mermaid 13 (ghost-14):
      brace, brace-r, braces, curv-trap, bow-rect, flag, bucket, docs,
      st-rect, console, browser, person; triangles, cloud, cylinders, lean
      shapes and trapezoids use Mermaid's size formulas;
      `zenumlSequenceColor` colours message numbers. Deliberate: a bucket
      widens for a tall label; brace/`text` labels take a readable ink on a
      dark background unless the author set a colour.
- [ ] Left from the visual rounds: treemap squarify and sort, kanban tinted
      columns, pie highlight scaling (done, visual-3: d3's golden-ratio
      squarify largest first, tinted and outlined columns, the highlighted
      slice scaled; visual-4 outlines kanban cards 1 px); ZenUML guard keywords and
      number badges (done, ghost-15); subgraph titles stay dark on a dark
      author fill (done, ghost-15: theme ink at contrast >= 4.5, else black or
      white; also blocks, er entities, requirement boxes; class boxes next;
      done for class boxes too, leftovers check: `style A fill:#000` draws
      the name and members white, 29465d93);
      class rejects
      `A --> N.bar` (accepts); class label icons and newlines in titles;
      requirement markdown text; dark-theme C4 lines and labels too dark
      (done, C4 router review and visual-4);
      ZenUML has no terminal output; usecase and zenuml
      have no meaning projection; terminal back-edge labels and `<-->` routes.
      Left (plan-sweep check): `A --> N.bar` is read (class-1 dotted names);
      `bar:::x` and `bar~List~int~~` in a class body are members, as in
      13.0.0 (checked: it draws `bar:::x` and `bar<List<int>>`), and
      `A : bar:::x` is refused at the `:::` by both; ZenUML terminal output, the
      usecase and zenuml projections and the terminal routes remain.
- [x] Line metric (charts-15): labels are 1.15 em a line, Mermaid 13's
      measured line, in `LabelFont`/`PixelText`; the `* 1.15f` overrides
      are gone outside `PixelGraph` (the routing lane's, now equal to the
      default). Kept where Mermaid uses its own pitch: gantt section names
      1 em, wardley annotation lines 16, radar legend rows 20. Charts-14
      leftovers done: gantt title on `titleTopMargin`, slot 4+ bars in the
      text colour, indigo bands, `vertLineColor` markers; packets in px
      whatever the host font; quadrant point labels hung as Mermaid hangs
      them; sankey labels pushed back up from the foot (energy 400, was
      456; Mermaid 407).
- [x] One layout in every theme for the non-layered types (theme-geom-1):
      done for tree view, Ishikawa, mindmap, kanban, JSON, git graph, C4
      beta, block, treemap, ZenUML, event modeling and architecture; the
      theme keeps only colour, paint and theme-table metrics. Gantt `vert`
      markers run 2 × barHeight past the rows with centred labels; vertical
      git commit-label backdrops pad 2. Sequence and classic C4 followed
      (theme-geom-1b): every `ReduxStyle` gate gone, the redux family
      keeping only its theme-table lengths (`actorRadius`,
      `actorGlyphBand`, `actorFooterPadding`); classic C4 relations in
      textColor. Classic blocks take their theme's 16 px font and
      `nodePaddingX/Y` (median badness default .075 → .065, forest .081 →
      .070, neutral .063 → .056, dark .167 → .151); classic architecture
      groups take Mermaid's callout border. The visual review draws
      Mermaid on its theme's page, which took the dark treemap from .273 to
      .045 (the rects were already Mermaid's). Sequence medians: default
      .072 → .037, forest .071 → .041, neutral .069 → .040, dark .229 →
      .222.
- [x] One layout in every theme for the layered types (theme-geom-2):
      flowchart, swimlane, agentflow, class, state, ER, requirement and use
      case. `DiagramTheme` carries the theme's geometry tokens (internal
      `ThemeTokens`: font size, stroke, radius, shadow, the node padding
      tokens of `geometry.ts`/`classic-geometry.ts`, ER's circle offset);
      state notes sized on the 1.15 em line. The rest followed
      (theme-geom-3): the class CLASSIC marker tokens, requirement's 1.3
      border and unit chevron, ER's classic row fills, `diamondRadius` and
      `stateChoiceRadius` (indigo only; a redux or neo source keeps that
      family's type-table tokens under any host), the 120 px least width on
      agentflow tool and flowchart subroutine nodes (agentflow.md#10 .111 →
      .004), and Mermaid's swimlane label anchoring with room between
      side-by-side tasks. `ReduxStyle` is gone (`ThemeTokens.Family`,
      byte-identical). Medians, default/forest/neutral/dark: agentflow
      .021 → .015, .034 → .021, .018 → .013, .157 → .157; flowchart .0180 →
      .0178, .024 → .023, .022 → .021, .095 → .095; ER and requirement up
      by under .001 (row fills and borders over rows and text Mermaid sizes
      differently). Still to do: neo's 3 px radius for a neo source on a
      type without its own neo path, and requirement's redux border 2.
- [x] Requirement redux border 2: Mermaid takes the outline width from a CSS
      variable that needs checking. A trial moved 102 of 214 requirement
      pairs, mostly worse.
      Done (leftovers): requirement's border is `requirementBorderSize`,
      which the redux, indigo and neo families resolve to `strokeWidth` (2,
      or the author's) and classic keeps at 1.3; an authored
      `requirementBorderSize` wins, an authored `stroke-width` over all
      (`RequirementSyntaxTests.BorderSize_FollowsTheFamilyAndTheAuthor`).
- [x] Coverage verification (verify-1), C4 and kanban theme rows: legacy C4
      draws Mermaid 13's indigo palette under its default and dark themes
      and reads the 18 legacy element variables and `c4TitleColor`; kanban
      reads its column, stroke, label, outline and low-priority variables in
      every family. 75 C4 and 39 kanban rows are implemented, each checked
      against Mermaid 13 in Edge. Review medians, mermaid13/mermaid13-dark:
      C4 .154 → .054 and .102 → .055 (17 of 20 pairs better, one beta pair
      .008 worse); kanban unchanged (the corpora set no kanban variable).
      One deliberate difference: unset classic C4 element text reads on its
      fill. Still to do: c4-beta card and boundary fills (Mermaid draws the
      page under a card and no boundary fill) and the dashed deployment node;
      C4 and kanban syntax, config and audit rows; JSON and mindmap.
- [x] Coverage verification (verify-1), JSON and mindmap: JSON and YAML
      tables take every unset colour from Mermaid 13's theme table in all
      seven themes (checked colour by colour in Edge), values start at their
      column and a folded YAML block draws on one line; all 69 JSON rows are
      implemented. Mindmap reads its 28 theme variables (section tints, root
      ring and weight, the four look flags), clamps `maxNodeWidth` to
      120–1200 and pads only the shapes Mermaid pads by `mindmap.padding`;
      33 more mindmap rows are implemented. Review medians: JSON default
      .066 → .051 (7 of 7 better), mermaid13 .116 unchanged; mindmap
      unchanged (no corpus case sets a mindmap variable, so the rows were
      probed against Mermaid 13 directly). Two deliberate differences: JSON
      strings with edge spaces are quoted, and an authored JSON text colour
      below 4.5:1 reads in black or white. c4-beta cards now fill the
      page and boundaries are unfilled and dashed 7 7, a deployment
      node's too, as Mermaid 13 draws them. Still to do: mindmap
      `layoutAlgorithm`, icon/class syntax and interaction rows; C4 and
      kanban syntax, config and audit rows; classic C4 text rows.
- [x] Swimlane router, second part (routing-7): Mermaid 13's steps 6.2b and
      6.2c (diamond and hexagon faces), the centered straight-line fast path
      and the shared-track nudge (`LaneNudging`). Flowchart review over
      the default corpora and e2e-mmd: crossings 494 and straight edges 1,994
      unchanged (Mermaid 422 and 1,952), median .0541 unchanged, six swimlane
      pairs moved; the nudge finds no safe move on the corpora yet. Still to
      do: the other `direction/` clean-up passes (materializedGeometry,
      detourSimplification, terminal legs, crossing resolution). The pixel
      router no longer rebuilds its grid per route (byte-identical over the
      flowchart, block and architecture corpora): far-edge blocks 1,000/250
      0.63 → 0.30 s, 2,000/1,000 4.5 → 2.9 s, grouped architecture 2,000
      items/600 edges 24 → 11 s. The block and architecture caps stay: far
      edges through 9,000 blocks take 1.2 s at 250 edges and 3.3 s at 500,
      nested blocks 3.5 s already at 1,000, so neither reaches Mermaid's
      limits under 2 s.
- [x] Meaning findings from the first triage, still to fix:
      - flowchart/state embedded diagrams (42 e2e cases). Done (4f12a379,
        d609c6c1).
      - class disconnected components stacked with a large gap (done:
        class-1 packs unconnected parts side by side; visual-4 seats a part
        beside a namespace on its inner ranks).
- [x] Second triage: the e2e-mmd sheets by eye and the types not viewed
      (agentflow, er, cynefin, ishikawa, journey, kanban, pie, quadrant,
      requirement, treemap, venn, wardley). Done (triage-2, 2026-12-21):
      one run over docs, grammar, fixtures, e2e-specs, e2e-rendering and
      e2e-mmd, 4,637 cases, 4,628 pairs, 18 Diagramma failures, 717 s
      (`--jobs 1`: more pages stall 180 s a case in this container). Worst
      pairs viewed per type, dark-theme pairs set aside (page background
      only): 6 meaning differences (a) fixed — use case notes drawn inside a
      boundary (e2e-rendering `usecase.spec.ts#1`, `#8`), kanban repeated
      column label (`kanban/pr-check/columns-only-multiple-sections`),
      wardley last `evolution` (`wardley/nightly-check/parser-evolution-last-wins`),
      ishikawa front-matter title (`ishikawa/nightly-check/front-matter-title`),
      top-level flowchart `direction` (`flowchart/visual-check/68-…`, `69-…`);
      none deliberate (b); the rest styling (c): dark page backgrounds,
      wrapping widths, kanban `"` drawn as written where Mermaid shows `'`,
      `quadrant1Fill` alone recolouring all four quadrants, pie labels of
      tiny slices, the sequence `destroy` end drawn as a cross, not a box.
- [x] Meaning findings from the second triage, still to fix:
      - flowchart chains continued on the next line (`A --> B` then
        `  --> C`): 10 e2e-mmd failures (`flowchart/…/76-…html-labels-true`
        twice, `swimlanes/pr-check/issue-7802-1`…`-6`, `12-disagree-exits-b-c`,
        `13-disagree-exits-b-c-d`). Done (flow-parse): a link opens with `\s*`, line
        breaks included, so the line continues the chain above.
      - flowchart `.->` and `<.->` links: 4 failures (`4-length-of-edges`,
        `4-dagre-length-of-edges`, both `should-honor-minimum-edge-length…`). Done
        (flow-parse): the dotted link is `[xo<]?-?\.+-[xo>]?`, its dash optional.
      - flowchart `class C* teal` (wildcard class targets): 1 failure
        (`swimlanes/pr-check/sales-process`). Done (flow-parse): no wildcard in
        Mermaid 13 either; `C*` is one id (`*` is a node-string character), so
        the statement styles a node named `C*`, and no longer fails our render.
      - block span over 1,000 columns: Mermaid cuts it with a warning, we
        fail (`block/nightly-check/span-over-the-cap-is-cut`). Done (flow-parse):
        cut at 1,000 (a `space` at 100,000) with one `BlockTruncated` (MD332)
        warning at the first; the layouts cut spans over 64 with a warning.
      - treemap: labels of small leaves dropped where Mermaid draws them small
        (`treemap/pr-check/19-should-render-labels-in-complex-treemap…`). Done
        (visual-review): Mermaid's `complex` leaf profile past 20 leaves (16 to
        4 px, cut with `...`) and its `simple` one below.
      - wardley: a pipeline component whose `<pipeline>_<name>` id collides
        with a declared component draws both (`wardley/nightly-check/parser-pipeline-id-collision`);
        an empty annotation is listed as `3.` (`render-annotations`). Done
        (plan-sweep): one merged node, and only annotations with text are
        listed (`WardleySyntaxTests.PipelineChildOverAComponentOfItsId_IsOneNode`,
        `AnnotationWithoutText_HasNoLineInTheBox`). The pipeline box still
        counts the merged child, where Mermaid leaves it out.
- [x] Third triage: every flagged e2e-mmd pair (visual-review, 2026-12-21).
      One `--sources e2e-mmd --jobs 1` run, 3,794 cases, all drawn, 703 s. A
      pair is flagged when Mermaid draws words we do not or the node or edge
      counts differ (`visual-metrics.mjs` `flagged`): 244 pairs, each
      recorded with its verdict in `tools/mermaid-comparison/visual-reviewed.json`,
      which visual-review.mjs now reads (cards show the verdict, the summary
      counts the flagged pairs not reviewed). 38 meaning differences fixed
      (a): flowchart edges between a subgraph and its own member (13), edge
      metadata on a generated id `L_A_B_0` (2), gantt `gantt.axisFormat` and
      `%d` for `dateFormat D` (1), gitGraph title and text as written (5),
      state shape at its first mention (14), requirement names without
      `markdownAlwaysOn` (1), treemap leaf label profiles (3), JSON box
      headers by key (1). 52 deliberate (c): 18 `info` versions, 26 crowded
      gantt and xychart ticks, and, newly recorded, the packet legend (1) and
      crowded pie shares (7). 145 styling or counting (b): sub/superscript
      words split by the text extraction, wrapping and hyphenation, agentflow
      and embedded-diagram counts, invisible edges, collapsed subgraphs,
      treemaps narrowed to the page. 9 meaning differences left, below.
- [x] Meaning findings from the third triage, still to fix (all done below):
      - C4 alpha colours (`#rgba`, `rgba()`) are reported NotRendered: the C4
        text paint has no alpha (`c4beta/pr-check/style-colour-alpha`, `-forms`).
        Done (meaning-left): a style colour with alpha is drawn composited as
        the browser draws Mermaid's paint attributes (beta/paint.ts
        `coloursOf`, render/paint.ts `inkOn`): the fill over the page or its
        boundary's fill, the outline and the text over the fill.
      - xychart 60 px tall: our chart drops its axes where Mermaid keeps the x
        ticks, labels and y title (`xychart/…/should-drop-the-title-when-the-chart-is-too-short`);
        needs Mermaid's `allotSpace`/`calculateSpace` in ChartView.Drawing.
        Done (meaning-left): Mermaid's default `plotReservedSpacePercent` (50)
        now reserves the plot share when none is written, so the axis parts
        are given up in `calculateSpace` order and the title is dropped when its
        one-line height does not fit (layout.ts `allotSpace`, `Title`, axis.ts
        `calculateSpace`). A y title too long for a short chart breaks between
        words; it is drawn small to stay on the canvas, where Mermaid's viewBox
        grows past it.
      - flowchart edge `@{ step }` badges (D948, #9384) not drawn
        (`flowchart/…/step-animation-badges`).
        Done (meaning-left): with `flowchart.stepNumbers`, each `@{ step: n }`
        edge draws n in a 9 px badge (a pill when n is wider) of its stroke or
        the line colour, placed by render/step.ts `chooseBadgePosition` among
        nodes, edge labels, arrowheads and earlier badges. Mermaid's ASCII
        output drops step animation with a warning (ascii/warnings.ts), so the
        cell path draws none. Mermaid widens the viewBox for a badge past the
        drawing; ours stays the layout's size.
      - treemap labels read no markdown or tags (`markdownAlwaysOn`, `<b>`,
        `<sub>`, `<br>`): `treemap/nightly-check/label-syntax*`; needs styled
        runs in TreeContent leaves.
        Done (meaning-left): pixel labels are read by `MermaidLabelText.Read`
        (tags, `\n`, `"`…`"` and `markdownAlwaysOn`, as layout/text.ts
        `readTreemapLabel`) and drawn in styled runs: the title, a leaf as one
        block fitted from the profile's start size (`fitBlockLeaf`), a section
        header as its first line with `...` (`sectionLabel`). A section's
        colour is keyed by its name as written (`sectionOf` `colorKey`).
      - gantt section names styled by Mermaid (`section **bold** _ital_`):
        `gantt/nightly-check/label-syntax*`, not yet looked into.
        Done (meaning-left): pixel labels are read by
        `MermaidLabelText.ReadWritten` as layout/env.ts `readLabel` reads
        them: `"`…`"` (or every label under `markdownAlwaysOn`) is markdown,
        bare backticks are drawn as written, tags draw. Section names and the
        title are drawn in styled runs, each section statement keeps its own
        band, and task, milestone and vert texts read the same way (their
        emphasis is still drawn plain).
      - gantt `dateFormat ss` with a tick interval: Mermaid's ticks depend on
        the clock (`…seconds-only-format-with-tickinterval-issue-5496`).
        Done (meaning-left): recorded as deliberate (deliberate-differences
        `Gantt schedule`, one-field date formats). Mermaid's strict read
        rejects `0` under `ss`, the `Date` constructor reads it as 2000-01-01
        and the end is the drawing day, so its axis runs over 26 years with
        clock-dependent ticks; Diagramma draws the 20-second bar.
- [ ] Human pass over every type: each finding becomes a meaning difference
      (fix), a deliberate difference (record in the support matrix), or
      accepted styling. Left: not started.
- [x] Mermaid's own visual suite: `e2e/rendering/*` (Playwright specs with
      inline diagrams; baselines not shipped) — extract the diagram sources
      into the same contact sheets. Done: `--sources e2e-rendering`
      (`e2e-rendering.mjs`, tested): the graph argument of 111
      `imgSnapshotTest`, 12 `renderGraph` and 3 `renderForDom` calls; 95
      sources (45 built at run time, counted not guessed), 64 unique
      diagrams, 59 pairs, 5 Mermaid rejects (error fixtures). Findings: the
      two use case note cases above; the rest styling.
- [x] Terminal output against Mermaid 13's ASCII backend:
      `packages/conformance/ascii` holds 142 flowchart goldens
      (mermaid-ascii, MIT) plus `ascii-divergences.json`. Compare structure
      (boxes, labels, edges and their ends), not characters. Done: stage 6b
      and `Mermaid13AsciiMeaningTests`, which reads Mermaid 13's own 140
      drawings in both charsets; any meaning difference fails.
- [x] Review of the ASCII / Unicode path (owner, 2026-12-20). Mermaid 13
      renders ASCII for every diagram type (`supportsFormat(id, "ascii")`);
      our terminal `Scene` covers some types, with Unicode box drawing.
      Survey: which types upstream draws as ASCII and how (layout reuse or
      its own grid layout, edge routing, label wrapping, the character sets
      it uses, `ascii-divergences.json`); which types our cell path draws,
      and where it reuses the pixel layout. Then write a design for both
      character sets for every type: a shared grid router, an ASCII-only
      fallback for the Unicode glyphs, what "same meaning" means on a grid,
      allocation budget (one cell buffer, no per-cell strings), and tests
      against the 142 goldens plus upstream ASCII output for the other types.
      Review written: [terminal-review.md](../reviews/terminal-review.md) (ghost,
      2026-12-20): 0/140 goldens exact, 72 same meaning, 68 differ (54 router
      or label placement, 14 edge style); recommends phases 1–2 plus the
      width part of phase 3 if the terminal is in 1.0.
      Decided (owner, 2026-12-21): terminal text is in 1.0, as phases 1 and
      2 plus the width part of phase 3:
      - [x] Phase 1: one glyph table with an ASCII charset, edge ends and
            strokes (`--o`, `--x`, thick, dotted), word wrap, a pooled cell
            buffer, and a meaning check against Mermaid 13's 140 drawings
            (done: `CellGlyphs`, `CellCharset`, pooled `CellSlot` buffer).
      - [x] Phase 2: a grid router that keeps sibling edges apart and edge
            labels on their lines (done: one shared A* router, ranks centred
            under their parents, staggered sibling turns).
      - [x] Phase 3 (width): never fail for width; fold LR to TB or warn, as
            Mermaid 13 does (`ASCII_TOO_WIDE`) (done: LR folds to TB under 80
            columns, else drawn wider with `CellsTooWide`, MD329).
      Result: 0 of 140 goldens differ in meaning (50 before the router), and
      the test is exact: any difference fails.
      The 12 types without terminal output stay pixel-only for 1.0.

Test-suite review (26k tests: about 2,000 `[Fact]`, 2,460 `[Theory]` with
about 9,300 `InlineData` rows, and corpus-driven rows from the 8,022
conformance and 5,308 meaning cases):
- [x] Inventory per area: tests, rows, run time, and what each pins (parser
      tree, diagnostics, layout geometry, SVG text, allocations, hostile input).
      Done: Inventory (2026-12-20), below.
- [x] Find duplicates: `InlineData` rows that exercise the same code path as
      a conformance or meaning corpus case, tests repeated per type that a
      shared theory could cover, and snapshot-like assertions on exact
      coordinates that pin pixels rather than meaning. Done: stages 1–5
      below.
- [x] Find wrong targets: tests asserting old v12 or alpha behaviour, tests
      asserting a value Mermaid 13 does not produce, tests that pass whatever
      the code does (no assert on the output that matters). Done: the
      inventory's spot-checks found no v12 or alpha targets.
- [ ] Prefer Mermaid's suites as the source of truth where they cover a case:
      the conformance corpus (`packages/conformance`: cases, v12 specs,
      recovery, `divergences`, `captured`), each package's `*.spec.ts` parser
      tests, and the ASCII goldens. Keep our own tests for what upstream does
      not test: allocations, hostile input, rendering backends, public API.
      Left: stages 6a, 6b and 6c done.
- [ ] Gaps: types or features with no meaning-corpus case, and code with
      no test. `dotnet-coverage` over the .NET suite (2026-12-25): 95.6 %
      of lines; methods over 20 lines without a caller are gone. Left, live but
      reached by no test, all layout: `ClearBeyond` and `PlaceHostEmpty`
      (TidyTree), `PastRoutes` (LaneFinish), `Same` (GridLayout).
- [x] Inventory (2026-12-20): the 8,022 conformance cases run as 33 xUnit
      rows and the meaning corpus runs in node, so the 26k is ~11.3k Facts and
      inline rows plus ~14.8k fixture-driven rows (Completion, Agentflow,
      ZenUml), doubled by the classic/modern theme flag (789 theories).
      Spot-checks against 13.0.0 all matched; no v12 or alpha targets found.
- [x] Stage 1: 58 accept/reject-only rows whose exact source and verdict are
      in the corpus removed (diagnostic-code rows kept); the 3 dump tests
      replaced by the exporter's `--images` mode.
- [x] Stage 2: colour parsing in one `CssColorTests` table (exact alpha);
      `ConfigurationNumbersTests` (150 direct rows) replaced 59 per-type rows.
      Types with their own readers (kanban, ishikawa, cynefin, sequence,
      agentflow, zenuml) keep theirs. Suite 26,173, same run time.
- [x] Stage 3: 133 theories run once (modern) instead of twice; 215
      classic rows removed (26,173 → 25,958). About 650 of the 791 theme pairs
      assert colour, font, geometry or SVG output and keep both themes.
- [x] Stage 4 dropped: the per-type copies differ in parser, sample and
      checks; folding them would remove no test.
- [x] Stage 5: ~390 exact-pixel asserts to relative checks (order,
      containment, no overlap) or to upstream `*-layout-literals` constants.
      Done: graph, C4, sequence, xychart, flowchart, tree view, mindmap,
      block, kanban, label and event-model tests check layout meaning, with
      Mermaid's own constants in place of measured sizes.
- [x] Stage 6a: upstream `treemap-value-format.json` imported (122 formats ×
      52 values); 8 formatter bugs fixed (sign before `$`, NaN, zero-padded
      grouping, unknown types, JS number printing, `r`/`p` zero, half-up
      rounding, `X` infinity): 6,344/6,344 agree. 6 hand rows retired.
- [x] Stage 6b: the 142 mermaid-ascii flowchart goldens (MIT, notice added)
      compared by structure with the terminal `Scene`: 99/142 agree, 43
      recorded (labels agree everywhere). 23 are rank choices (accepted), 10
      reader limits, 3 upstream-listed divergences.
- [x] Stage 6c: record Mermaid 13's error code/line/column for rejected
      corpus cases (514 upstream entries already state them) and gate our
      diagnostics per type on lines, then columns. Done: the corpus gate
      (2,564/2,564) now has a sibling over the 1,074 rejected docs and
      fixture sources, recorded per type with Mermaid's [code, line, column]
      in `mermaid13-source-error-positions.json` and gated by
      `ErrorPositionTests`: 1,058 on Mermaid's line, 1,019 on line and
      column (998 before the ZenUML and agentflow fixes). Then (verify-3,
      88596cef): headers report after the keyword as each type's grammar
      does, unclosed blocks at their opener, and flowchart links, class
      labels and namespaces, shape data and ZenUML at Mermaid's token, so
      1,070 are on Mermaid's line and 1,068 on line and column. Left: 4
      line and 2 column misses, all ZenUML recovery lines (stereotypes,
      an unclosed fragment, argument frames). Then (verify-4): a missing
      `try`/`catch`/`finally` block and lists left open before a `(` line
      report where Mermaid does, so 1,074 are on its line and 1,072 on line
      and column; the 2 left are refused at the statement after an `if`
      header on its line (deliberate difference).
      Codes are recorded, not compared: Mermaid's and ours do not map 1:1.
- [x] Stage 7 declined (owner, 2026-12-20): keep one reported test per case.
- [ ] Remove or merge in small, reviewed steps; the gate stays the same
      conformance and meaning numbers and the same AotCheck hash. Target:
      fewer, clearer tests and a faster suite, without losing coverage.
      Left: ongoing; stages 1–5 done.

### Swimlanes laid out as 13.0.0 does (lane/gitgraph-neo, 2026-12-24)

`swimlane-beta` and a flowchart under `layout: swimlane` use a port of
13.0.0's layout and routing (`LaneLayout`, `LanePlacer`, `LaneRanks`,
`LaneOrdering`, `LaneRouter`, `LaneRoutes`, `LaneFinish`), exact to the last
digit on 712 recordings of 13's own (43 of them in the tests). Ties go by
name in UTF-16 code units, as 13's `byCodeUnit`: the same in every culture
and on every machine.

Mermaid's own swimlane drawings, counted by `lane-routes.mjs`, without
`nightly-check/parallel-edges` and without the 14 of event modeling, which
came to the lanes later (below) and have 13.0.0's figures: 141 drawings.

| | crossings | bends | over titles | through a box | shared tracks | cramped |
| --- | --- | --- | --- | --- | --- | --- |
| Mermaid 13.0.0 | 175 | 634 | 0 | 0 | 7 | 45 |
| Diagramma | 171 | 617 | 0 (2) | 0 | 5 | 53 |
| Before | 245 | 869 | 0 (4) | 17 | 111 | 81 |

No drawing of the 141 has more
crossings than 13's. 122 of the 141 have 13's figures in every
column. The rest:

- "Over titles" is the counter: the title "Warehouse" is also a box's text in
  `14-messy-layout`. No line runs over a title.
- Four fewer crossings where links on one line were moved apart:
  `random-edges-across-lanes` 86 for 88, `edge-end-crop` none for one (two
  copies).
- 17 fewer bends: four in `edge-end-crop`, straight now; six in
  `14-messy-layout` and `issue-7802-4` (two copies each), whose texts measure a
  little differently (Mermaid in Node measures with Arimo), so the boxes do
  too; the other seven are the same routes, counted differently where a last
  run is under 6 px or ends in a loop or a hop.
- `15-border-hugging` has its outer lines above where 13 has them below, and
  the other way round: in the example's font (Recursive) one text takes five
  lines, not four. In Arimo all boxes and lines are as in 13.
- No line passes closer than 6 px to a box or to a label where 13's does not
  (2 and 213 places in both). The closest change is `15-border-hugging`, 11.6
  px for 13.5, again from the text's size.
- More crossings than before, as in 13: `4-car-fun-sales-tb`,
  `7-car-sales-constr`, `line-hops-gap`, `line-hops-off`,
  `same-lane-detour-tb`, one each.

Shared tracks that remain: `random-edges-across-lanes` five pairs (links 1/18,
22/33, 21/38, 18/38, 1/38), as in 13, where no way apart is free of another
crossing, turn, box or link; event modeling `5-fan-out` 4/5 and `7-checkout`
10/15, in its own layout. A step of our own after 13's cleanup
(`LaneRoutes.PartTracks`) moved the others apart: `random-edges-across-lanes`
8/26 and 29/30, and `edge-end-crop`, where two links met end to end between n8
and n9. It changes no other of the 156 drawings.

`parallel-edges`, 40 labelled links between two boxes, has 242 crossings in 13
and 268 here, and 35 labels on the line of another link for 7. Accepted: 29 of
13's labels stand loose, up to some 500 px from their links, so they lie on no
line but belong to none either. Here each stands on its link, and the links are
less than 1 px apart, so no place on one is clear of the others.

Links at a lane or a nested group (`A --> Work`), of which Mermaid's own
drawings have none, count in the ranks as in 13: 148 sources (to, from, between,
to a box of its own, nested, in a circle, invisible, with a length, two-way,
loops; TB, LR, BT, RL; labelled and not) have 13's boxes on 13's ranks, 46 of
which had not. 56 of the recordings and six of those in the tests are such links.

Departures from 13, each a row in deliberate-differences.json: links at a lane
keep off its title and reach a lane with nothing in it, labels that
would cover each other move apart, the labels of many links between two boxes
stand on their links, frames of nested groups keep 8 px between them. Where
`AvailableWidth` is less than the drawing needs, the gaps along the width close
up (50 to 20 px between boxes downward, 50 to 40 px between ranks sideways),
and then the texts wrap.

Time and memory of the arrangement, Release, before and after in turns in one
process, lowest of 3 to 7 runs. Provisional: the machine was 60 to 90 % busy
with other work; to be repeated on a quiet one. "Plain" is the links on a plain
route, "untidied" a drawing whose tidying stopped; in brackets under a
`SecurityProfile` with a deadline.

| Links / boxes | Before | After | Budget spent |
| --- | --- | --- | --- |
| 100, sparse | 18 ms, 0.5 MB | 145 ms, 2.2 MB | |
| 200, sparse | 66 ms, 1.1 MB | 214 ms, 7.3 MB | (untidied) |
| 400, sparse | 20 ms, 2.9 MB | 654 ms, 15.3 MB | (untidied) |
| 800, sparse | 25 ms, 8.8 MB | 1,114 ms, 15.3 MB | untidied (137 plain) |
| 1,600, sparse | 70 ms, 20.6 MB | 1,102 ms, 31.8 MB | 306 plain (499) |
| 2,000, sparse | 118 ms, 32.0 MB | 1,063 ms, 48.2 MB | 527 plain (814) |
| 4,000, sparse | 383 ms, 85.8 MB | 1,508 ms, 118.9 MB | 1,878 plain (2,239) |
| 800 / 42 | 268 ms, 7.0 MB | 883 ms, 18.8 MB | untidied (52 plain) |
| 2,000, dense | 1,684 ms, 18.4 MB | 2,012 ms, 50.2 MB | 155 plain (201) |
| 4,000 / 93 | 6,546 ms, 47.3 MB | 2,701 ms, 95.7 MB | 495 plain (583) |
| `parallel-edges` | 1 ms, 0.2 MB | 19 ms, 0.2 MB | |
| `random-edges-across-lanes` | 4 ms, 0.2 MB | 23 ms, 0.2 MB | |
| 50 labelled between two boxes | 3 ms, 0.2 MB | 34 ms, 0.2 MB | (untidied) |
| 200 labelled between two boxes | 14 ms, 0.6 MB | 182 ms, 0.7 MB | untidied (same) |
| 1,000 labelled between two boxes | 87 ms, 2.6 MB | 687 ms, 10.7 MB | untidied (same) |
| 1,000 labelled, boxes in two lanes | 200 ms, 3.4 MB | 1,534 ms, 32.7 MB | untidied (same) |

Labels that cover each other between two boxes, of 50, 200 and 1,000 links:
none, none and 35 in one lane; none, none and 193 in two (TB). In LR over two
lanes none of 200, 11 of 300 and 120 of 500. The room is reserved for up to
about 200; past that there are more links between the boxes than it holds.
Between two lanes it is between the boxes only: the first and the last lane are
trimmed to what is in them (50 links TB 1,142 px wide, not 1,783; 200 links
2,670, not 3,906). Under `AvailableWidth` it shrinks as long as no label covers
another: at 800, 30 links take 775 to 808 and 50 take 799 to 851, by how wide
their labels are ("l1" or "L1"); 80 take 1,212, where the
step budget leaves no further layout. Taller lanes do not help: a third of the
links run straight from face to face, 1 to 3 px apart as in 13, and their labels
can only stand side by side.

800 / 42 takes 3.3 times as long; ruled fine (parked, under Later). An allowance of 14,000 steps a
link instead of 55,000 brings it to 1.8 times (261 and 470 ms), with 36 links
plain instead of none; Mermaid's own drawings take a sixth of their allowance
at most, so none of them would change.

Mermaid's 156 drawings (measured at the switch): median 0.27 to 0.42 ms and 40
to 41 kB, nine of ten under 0.7 and 3.1 ms. None is laid out twice:
`parallel-edges` was, until the room for labels far too many for their boxes was
worked out before the first layout. A drawing is still laid out twice where the
first layout shows a label that does not touch its own line. Before, more than 160 boxes were not routed at
all: their links went straight through the boxes, which is why the sparse
drawings were so fast.

Class, state, ER, requirement and use case, 1,441 sources of the corpus under
`layout: swimlane`: 1,249 draw something in both; 1,205 of those have every box
where 13 has it, 1,181 every frame and line too. Of the 44 others, 38 have a
box of another size, as in the layered engine, and six another number of
boxes, as they are read differently (deliberate rows). Counted by
`lane-routes.mjs` in the 320 whose links it can tell apart in all three (13 /
now / before):

| | drawings | crossings | bends | over titles | through a box | shared tracks | cramped |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Class | 49 | 0 / 0 / 0 | 26 / 25 / 36 | 0 / 0 / 2 | 1 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| State | 75 | 20 / 14 / 17 | 209 / 220 / 154 | 10 / 0 / 0 | 13 / 0 / 0 | 4 / 0 / 7 | 19 / 13 / 12 |
| ER | 99 | 0 / 0 / 0 | 42 / 41 / 48 | 0 / 0 / 0 | 3 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 |
| Requirement | 9 | 0 / 0 / 0 | 19 / 17 / 25 | 0 / 0 / 0 | 0 / 0 / 0 | 0 / 0 / 0 | 1 / 1 / 0 |
| Use case | 82 | 4 / 2 / 25 | curves | 0 / 0 / 1 | 6 / 1 / 32 | 3 / 1 / 6 | 8 / 6 / 11 |

No drawing has more crossings than 13's. The 11 more bends in the states are
hops over other lines and lines that end beside a title, not on it. Links
through a box, close beside another or far round are led anew (`LaneDetours`),
in drawings where links times links and boxes are at most 4,000,000; the one
line left at a box is `usecase.ts-3`'s, as in 13.

Large drawings of these types, random links, the arrangement alone, Release,
best of three, provisional (the machine was 58 % busy with other work), in ms:
the engine before / at the switch / now.

| Boxes | 500 | 1,000 | 2,000 |
| --- | --- | --- | --- |
| Class, 2 links a box | 155 / 1,112 / 1,133 | 171 / 1,494 / 977 | 669 / 3,672 / 1,806 |
| State, 2 links a box | 116 / 750 / 736 | 109 / 1,078 / 924 | 413 / 2,646 / 1,711 |
| Use case, 2 links a box | 42 / 1,137 / 953 | 94 / 1,128 / 777 | 119 / 2,398 / 1,385 |
| ER, 1 link a box | 103 / 1,312 / 943 | 238 / 1,263 / 856 | 1,084 / 2,344 / 1,697 |
| Requirement, 1 link a box | 105 / 1,282 / 890 | 372 / 1,031 / 776 | 1,929 / 1,800 / 1,139 |

The flowchart of 2,000 nested groups with 4,000 links: 2,780 / 2,658 / 1,992.
The last step does less for the same drawing: line hops are not worked out for
the trial drawing that only measures end labels, runs and boxes are sorted so
that a line meets only what may be in its way, and links whose runs beside a
shared line all lie the same way are not tried for a crossing. What the search
may spend is as it was (about 120 million steps from 500 boxes on), which is
most of the time at 500.

Before, drawings of more than 160 boxes were not routed: their links went
straight through the boxes.

- [x] Class, state, ER, requirement and use case under `layout: swimlane` on
      the new engine (table above).
- [x] 2,000 boxes with 4,000 links in about 2 s for each type, and the
      flowchart of 2,000 nested groups with 4,000 links, by less repeated work;
      no drawing changed (table above; to be timed again on a quiet machine).
- [x] Concurrent regions of a state kept together, with dividers
      (`LaneRegions`): 200 generated diagrams draw all of their 942 dividers
      (188 before), and no link runs along one (in 8 before).
- [x] Agentflow, mindmap, JSON and architecture on it too; `SwimlaneEngine`,
      `LaneNudging`, `SwimlaneLabels` and the lane mode of `PixelRouter` are gone.
- [x] Event modeling under `layout: swimlane` (`EventModelingLowering.Swimlanes.cs`), after 13.0.0's prototype (`swimlane.ts`, #1426):
      the frames' columns are given to the lane layout. 13's 64 event models, all drawn in lanes, 13.0.0 / here: crossings
      36 / 36, through a box 1 / 0; none crosses more. At 360 px 39. Two differences on purpose
      (deliberate-differences.json, "event model in a swimlane").
- [x] Speed: `parallel-edges` under 20 ms (19).
- [ ] Decide later: passes of 13 that change generated swimlanes only.

### Layered engine against 13.0.0 (lane/layered, 2026-12-24)

Diagramma's `LayeredGraph` (src/Diagramma/Layout/Pixels/LayeredGraph*.cs,
LayeredLayout.cs) step by step against 13.0.0's core/src/layout/layered
(`L` = layered.ts, `I` = index.ts). Same, differs (how), or missing.

| Step | State | Diagramma | 13.0.0 |
| --- | --- | --- | --- |
| Input normalisation | differs: no `check`; loops and own edges split off in `BuildLevels` | LayeredGraph.cs:311 | I:121, I:469 |
| Cycle breaking | differs: sources first only for state (`OrientFromSources`), every box in order elsewhere | LayeredLayout.cs:155, PixelGraph.cs:264 | L:1126 (`orient`, every type, D717) |
| Rank assignment | differs: longest path, then one pass moving boxes with more edges below down to their children; 13 balances both ways, up to 8 passes | LayeredGraph.cs:446-460 | L:1224-1251 |
| Rank step | same since step 6: 1 unless a label or a twin edge needs the middle rank | LayeredGraph.cs `Rank` | L:378-392 |
| Label rank | differs: always a between rank near the middle; 13 puts a label of an edge 4+ ranks long in a node rank beside the nodes (no height of its own), the one nearer the start, the lower one when reversed | Placement.cs:150 | L:470-480 |
| Head room (label rank shift) | same, but on for requirement only; 13 passes `headRoom` 7 for flowchart, state, class, ER, agentflow, requirement, C4 | Placement.cs:1060, PixelGraph.Nodes.cs:21 | L:789-796; diagram-*/prepare.ts |
| Rank sides (stand on / hang from a line) | same rule, on for requirement only; 13 applies it wherever nodes have a span (every type) | Placement.cs:1096, :1204 | L:889-910 |
| Dummy and long edges | same (a bend per rank); past `MaxVertices` as 13's `MAX_DUMMIES` and `MAX_PORTS` (LayeredGraph.Budget.cs) | Placement.cs:118-166 | L:397-414 |
| Compound and group nesting | same design (a level per cluster, ports on the borders, flat-layout keys, `hintPorts`, `refinePortOrder`); port-only ranks take no rank gap where 13 keeps `portSep` 20 | LayeredGraph.cs:390-511, Flat.cs | compound*.ts, L:759-780 |
| Ordering and crossings | same (`reduceCrossings`, group arranger, held port ranks) | Placement.cs:290-560 | L:2284-2700 |
| Position assignment | same since step 6: Brandes-Köpf, `pullToHeld`, `alignLabels`, `alignPorts` | LayeredGraph.Position.cs | L:2810, L:2736, L:1590 |
| Self-loops | differs: room on both sides (one side for ER only), all loops nested on one side, reach 24 plus 12 per loop, a 5-point route; 13 reserves one side per loop (groups and the grid both), alternates sides, reach `loop` 26 (ER 42, requirement 36+), a 4-point route | LayeredGraph.cs:807-837, Placement.cs:136, :196 | I:269-288, I:466-478, I:680-724 |
| Port distribution | same for stepped (`spread`, `sideEnds`, `settle`, `snap`); curved spreads without `settle` | Steps.cs:128-370, Placement.cs:585 | L:1282-1840 |
| Track room | differs: `TrackRoom` keeps no head room; 13 adds `headRoom` beside an outer track that ends at a marked end (`markOuterHeads`) | Placement.cs:1156 | L:811-841, L:1064 |
| Curved routing | same since step 6 but for agentflow's links to the own frame: pieces with levels, gaps grown for slope 1/8, `straighten`, `pastLabels` | LayeredGraph.Curved.cs, OrthogonalRoutes.cs `Levels` | L:707-757, L:779-787, L:2131, L:2207 |
| Edge ports (JSON rows) | same: `HoldEnds`, `AlignRanks`; an end held past the bottom of its box in place of 13's relay | LayeredGraph.Straight.cs, LayeredGraph.Align.cs | ports.ts (D794), diagram-json align.ts |
| End labels and markers | differs: placed in the drawing per type; 13 places them in the engine past the markers | PixelGraph.Drawing.cs:442 | I:547-645, end-markers.ts |

- [x] Self-loops (item 1): `reserveLoop` and `selfLoop` in the shared engine
      (LayeredGraph.cs `Loop`, Placement.cs `LoopExtents`), so every
      layered type takes a loop's room on its side, alternates sides and
      draws 13.0.0's 26 px loop with the 6 px label gap; `SideLoops` (ER's
      gate) is gone, 13.0.0 gates only clusters (both sides). Corpus (2,469
      layered sources): 11 moved, view distance to 13.0.0 9,661 -> 9,221,
      node distance 28,659 -> 28,216 (inflated by class, see step 5a), crossings 36 -> 36, bends +10 (a loop
      is two corners, as 13.0.0 draws it). Probes: seven loop cases now have
      13.0.0's view width (pinned in `LayeredSelfLoopTests`).
- [x] Sources-first cycle breaking (step 2, 15671360): `orient` for every
      layered type and the flat layout, not state alone
      (`OrientFromSources` is gone). Corpus: 0 moved. Probes: a cycle
      written before its source ranks X, B, C, A as 13.0.0 does in
      flowchart, class and ER (`LayeredOrientTests`).
- [x] Rank balancing (step 3, fa99c38b): 13.0.0's `rank` (longest path,
      eight balancing passes) shared by the levels and the flat layout,
      with the border ports taking part. Corpus: 0 moved, crossings and
      bends unchanged. Probes: a box in a group reached from outside stays
      on the group's first rank (`LayeredRankTests`). These probes are
      still 19 to 39 px shorter than 13.0.0's; the cause is the room a
      port-only rank takes (`portSep`, step 5).
- [x] Rank step and label rank (step 4): an edge that passes a rank of
      boxes has its label in that rank, beside the boxes (`labelRank`,
      `LabelRank`), and a level with no labels and no parallel edges
      (13.0.0's step 1) runs its bends straight through the ranks between
      (`SingleStep`, `RunStraight`; not for stepped routes, whose tracks
      use those ranks). Corpus against the merged base: 7 moved (flowchart 2,
      state 4, use case 1; straightening moves 2 more use-case routes), view
      9,197 -> 9,010, nodes 28,202 -> 28,119 (inflated by class), crossings 35 -> 35, bends
      856 -> 861 (state +4 towards 13.0.0's 4 each; use case +1 where 13.0.0
      draws 0). The flat layout's ordering keys keep the label between ranks:
      13.0.0's rank there added a crossing 13.0.0 does not draw (flowchart
      docs 7 and 8). Probes pinned in `LayeredLabelRankTests`;
      `Components_ArePackedAtTheNodeSpacing` now allows 13.0.0's 139.4 px gap.
      The flat ordering keys are a deliberate difference (Layout engines).
- [ ] Bug, open for step 8 (curved routing): use-case docs 23's "places
      order" curve gained a bend in step 4 where 13.0.0 draws none. If the
      bend is still there after step 8 it is a needless bend to fix, not a
      baseline.
- [x] Port-only ranks (step 5a): a rank of a group's border ports alone
      keeps 13.0.0's `portSep` (20 px) from the boxes (Placement.cs
      `Finish`, `PortSep`), and use case's frames pad 20 (`groupPad`)
      where 30 stood in for that room. Corpus (merged base f8d02c94; node
      distance now matches 13.0.0's class boxes by their centres, which the
      measure took from their corners before: class 22,722 -> 3,035): 59
      moved, view 9,010 -> 7,873, nodes 8,438 -> 8,017, crossings 35 -> 35,
      bends 861 -> 861. Worse: flowchart docs 101 (+6.5 px), whose groups
      13.0.0 ranks in another order (three above one), and one use-case
      spec (+2.1). Probes pinned in `LayeredPortRankTests`.
- [x] Group order and stubs (flowchart docs 101, before step 5b): a
      level's items take 13.0.0's `seq` order (compound-levels.ts
      `levelsOf`: boxes as added, then groups, each by its first member),
      so docs 101's cycle of groups starts at three, as 13.0.0's does; it
      falls out of that order, with no special case. A group's own edge
      ends now spread as a box's do, and a free end keeps its gap from a
      held (port) end running the other way, so an edge into a group and
      one out of it never share a stub; ends that read the same way still
      may. A title a route runs through moves along its band (13.0.0
      `clearTitles`, titles.ts) in the shared frame drawing. Corpus
      (merged base d69bae6a, main c48ae9f7): 18 moved, view 7,873 ->
      7,808, nodes 8,017 -> 6,596, crossings 35 -> 35, bends 861 -> 867
      (state docs 3 and 4 and docs 101 gain a bend each side of the
      separated stubs; 13.0.0 draws 4, 4 and 6 there). Pinned in
      `LayeredGroupOrderTests`.
- [x] Group titles, one pass (`TitleSpans`): the pass above moved 30
      titles of 18 state and 2 ER drawings that no line crosses. It counted
      an edge that ends on a frame as crossing the frame's title (its route
      goes on to the frame's middle) and compared a shifted title with
      unshifted routes. Routes now end at the frame they end on, and
      flowcharts use the same pass, which ran for agentflow alone. Titles off
      13.0.0's place: 19 -> 4 of 247; the 4 (flowchart docs 99, subgraph
      specs 20 to 22) follow their group's position (step 6). Pinned in
      `GroupTitleCorpusTests`, which holds the whole corpus to the rule.
- [x] Held ends (item A): an edge to a group and one to a box in it merged
      into one line with a head in the middle (subgraph spec 20). 13.0.0's
      `settle` keeps every free end `portPitch` (16 px) from the lines that
      pass through a group's border, whichever way they run, and slides a
      group's own ends as it does a box's; ours kept the distance only from
      an end of the other direction, and did not slide group ends. A run
      with no room for that is centred between them, as in 13.0.0. Corpus
      (main 8ca3718d): 15 moved, wrong merges 9 -> 6 (13) with flowchart
      3 -> 0, bends 867 -> 841 (731) with state at 13.0.0's 296, nodes
      6,596 -> 6,563, crossings 35 (26) unchanged. View 7,808 -> 7,844:
      state specs 17 and 20 need a track less, as in 13.0.0, and miss the
      `headRoom` 13.0.0 adds (step 5b); ER docs 19 is 2 px narrower.
      Pinned in `LayeredGroupOrderTests`.
- [x] Straight where the ends can meet (owner's coordinator, 2026-12-24;
      `LayeredGraph.Straight.cs`, a deliberate difference): a stepped edge
      that turns aside once and back takes the line of one of its ends where
      the other side has room there and nothing is in the way. 13.0.0 keeps
      the bends. For every type, not agentflow alone. Corpus: 8 of 2,469
      moved (ER 5, class, requirement and state 1 each; 4 more state drawings
      move a note's link only), bends 813 -> 799 (731): ER 54 -> 44 (56),
      requirement 11 -> 9 (12), state 296 -> 294 (296). Nothing else changed.
      Pinned in `LayeredStraightTests`.
- [x] Agentflow on the shared engine (`LayeredGraph.Stepped`): the separate
      pass (`OrthogonalRoutes.Arrange`) is deleted. Agentflow alone turns on
      `AlignsLabels` (13.0.0's `alignLabels`; it also drops the points a route
      runs straight through); step 6 turns it on for every type. Corpus: 11
      of 362 moved, crossings 4 -> 0 (1), bends 75 -> 74 (78), view
      1,103 -> 1,028, nodes 854 -> 797; no drawing has more bends, crossings
      or lines over titles than before. An edge between a flow and its own
      member keeps our lanes and curve: 13.0.0's rule (`ends.ts`
      `memberToFrame`) detaches a label from its line and lays two opposite
      edges on each other. Pinned in `AgentflowEdgeRouteTests`.
- [x] Must before release: a labelled link stays off the shared part of a
      trunk, in every type and engine (owner, 2026-12-24; `LinkLabels`, a
      deliberate difference). 13.0.0's compass and its tidy-tree plugin set
      the label where the trunk turns; swimlane's opposite links on one line
      were our own fault. The trunk splits past the marks at the shared box,
      links back and forth run side by side, and lanes and trees keep room
      for both labels. Layered never shared a label, and no corpus drawing
      changes in its own layout. The labelled corpus drawings and our probes
      with each engine forced, labels on a shared line, before -> now
      (13.0.0): compass 103 -> 6 (81), tidy-tree 19 -> 5 (38), swimlane
      36 -> 0 (2), grid 2 -> 2 (not compared). Why the rest cannot move:
      compass ER docs 19 (3), three frames in a column, each link runs the
      whole gap under the next; use case docs 2 and 3 (2) and tidy-tree
      own_group LR and RL (2), a straight link that another one passes under a
      box in line, so all of it is shared; use case L558 (1), the label is
      wider than the link's own part; tidy-tree use case docs 2, 3 and L558
      (3), the same. Labels that cover each other, drawings before -> now
      (13.0.0): compass 17 -> 2 (18), swimlane 25 -> 11 (11), tidy-tree 0;
      listed in `LinkLabelCorpusTests`: seven links between two boxes, links
      boxed in by the next region or a frame, and swimlane boxes without room
      between them, which is the swimlane lane's. Finding a place looks only
      at what is near (`RectTree`): links doubled five times cost 1.1 to 1.3
      times as much a link each time, not twice. Pinned in `LinkLabelsTests`.
- [x] Under `layout: swimlane` a link from a box to itself had no line
      (state, class, ER, requirement, and a frame's own link). Drawn as
      13.0.0's `swimlane/selfLoops.ts`: `selfLoopReach`, `legOffset`,
      `STACK_GAP`. Left out: its search over all four sides and the check
      against every other box and label; ours takes the right side, or the left
      where only the right is taken. Flowchart swimlanes have their own path
      and draw the loop into the box's lower side, where 13.0.0 draws it
      beside the box.
- [x] Under `layout: compass`, `tidy-tree` and `grid` no link from a box or
      a frame to itself had a line: the line ends on the outline there, and
      the cut at the outline (`PixelEdges.ClipStep`) took it for the far
      end. Compass leads it round the right side as 13.0.0's
      `compass/route.ts` does, each further one 12 px out, its label off
      the box. Left out: 13.0.0's search for a label place along each run
      (`clearSpot`). The default layout always drew them.
- [x] Loops under `tidy-tree`: 13.0.0's plugin (`routes.ts` `routeNonTreeEdge`, `selfLoopCandidates`) lays all
      loops of a box on one line at its right, over an LR tree's own links, and keeps no room, so a label
      covers its line beside another box. Not copied: the places are those of 13.0.0's layered engine
      (`selfLoop`), with their room in the box's breadth (`TidyTree.PlaceLoops`); a deliberate row. The ends meet
      the outline as in 13.0.0. The room is as wide on both sides, so that the box stays in line with
      its parent. A frame's loop gets no room yet.
- [x] Loop labels under `compass` follow `compass.ts` `placeLabel` (`longestRuns`): the longest level run where
      it holds the label, not the longest run. Not copied: 13.0.0 puts two labels of one box on each other;
      ours looks on the side and past the line (`PlaceLoopLabels`). Two loops of one box nest 12 px apart there and
      here; the pass for labels on shared lines used to push the inner one across the outer one.
- [x] Links that turned twice into a diamond: with step 6 flowchart docs 95
      and 96 (a diamond), 7 and 8 (a cylinder) and the use case docs are drawn
      as 13.0.0 draws them.
- [x] Two fans in a row were wider than 13.0.0: the second row slides back
      under the first now (1,457 px both, pinned in `LayeredPlacementTests`).
- [x] Track room (step 5b): `headRoom` beside an outer track that ends at
      a marked end, and half of it for a rank of labels, in every stepped
      type. Follows `layered.ts` (`markOuterHeads`, `gapUnder`, `trackAt`,
      the label ranks' shift, D682), the heads as each type's layout names
      them: ER both ends, agentflow the target alone. Left out: the curved
      types (use case and agentflow's label ranks), step 6, and the grid of
      text output. The heights of fans of two and two match in flowchart,
      class, state and ER.
- [x] ER cardinality marks beside a bend were shrunk to the straight run
      (15 marks in 9 drawings, ER docs 3, 4, 7, 8, 9, 12, 23, 24 and spec
      573); drawn whole now, as in diagram-er `render/edges.ts`, and a
      drawing grows for a mark at its edge. Left out: `fitEnds`, which
      narrows marks less than 22 px apart; ours are never under 20, so none
      touch. Under `grid` a box's link to itself keeps the small mark: the
      label stands right behind it.
- [x] Lines from one group to several boxes of the next crossed (Users to SQL and
      Cache): the ports a hint had not been found for kept 0 for one, which held
      the next group's near side in the written order; 13.0.0 leaves it free
      (compound-place.ts `hintLevel`, compound-layer.ts `layerPorts`).
- [x] Ends with a mark that do not fit in 13.0.0's span on a side that narrows
      (layered.ts `spread`, `sideEnds`; diagram-usecase prepare.ts): they take
      0.88 of the side, 11 px apart at most and 5 at least, two ends without a
      mark by half (`OrthogonalRoutes.PartMarks`). Not 13.0.0's, which draws them
      into one point. Rectangles keep 13.0.0's rule: seven mixed marks on a box
      39 px high still meet. Changed in the corpus: use case operators-labelled
      and docs 5; shared tracks 2 to 0, trunks in use cases 5 to 0.
- [x] A block with a border's port in it moves too in `snap`, as in 13.0.0
      (layered.ts `shiftBlock`): over the 400 generated graphs bends 12,031 to
      11,839, drawings with more than 13.0.0 74 to 58, crossings 1,086 to 1,081.
- [x] The first order visits a vertex's links as written, as 13.0.0 does
      (layered.ts `layOut`, `succE`), not by offset. With the row above: bends
      11,837, drawings with more than 13.0.0 55, crossings 1,084 (23 drawings
      cross more), shared tracks 2, cramped 202 (13.0.0: 253). No corpus drawing
      changes. This is the measure to hold: no batch may raise crossings, shared
      tracks or lines through boxes over the 400.
- [x] Nested groups: repeated work out, no drawing changed (byte for byte over the
      1,124 corpus and engine exports, the 400 and 60 large sources).
      `RouteCrossings` compared every pair of route pieces, `ByOffset` sorted by
      insertion, `Snap` walked each block to its end and `TitleSpans.Clear` tried
      every span against every other. 150 boxes 904 to 108 ms, 250 boxes 6,758 to
      469 ms, 38 deep with 5,000 links 3,097 to 632 ms. Between 150 and 250 boxes
      the time still grows with about the square; accepted, since past 500 links
      nothing is ordered across groups, which stops it at about half a second.
- [x] Many groups and notes: each group's title looks only at the routes near its
      frame (`RouteIndex`, over `RectTree`; `TitleSpans.Reach`), and a note finds
      its box by id instead of a search through all. Only past 8 groups and 64
      links, so small graphs do as before. No drawing changed (byte for byte: 1,124
      corpus and engine exports, the 400, 60 large sources, 160 with 10 to 39 titled
      groups of every layered type). Best of 2, ms: class 3,300 namespaces with notes
      2,473 to 360, flowchart 5,000 groups and 5,000 links 1,151 to 144, ER 1,262 to
      417, tidy-tree 1,777 to 750.
- [x] `MaxNodes` and `MaxEdges` count what 13.0.0 counts, probed at run time
      (`limits: { maxNodes, maxEdges }` through `initialize`): flowchart and
      agentflow nodes, classes, states with composites, entities; no note as an
      edge in class and state. Groups, namespaces, regions and notes have the
      same number again, each kind apart; 13.0.0 bounds them by the source's
      50,000 characters only. Layout time at both limits, best of 2: 10,000
      flowchart groups and 5,000 links 0.24 s, 10,000 classes, namespaces and
      notes 0.37 s (1.1 s with 5,000 links), ER 0.8 s, tidy-tree 0.5 s, compass
      0.13 s, swimlane at its 2,000 and 4,000 3.0 s (2.8 s for what it took before).
- [x] An ER line turns past its cardinality mark (`LayeredGraph.WholeMarks`,
      `RoomForMarks`), a deliberate difference: 13.0.0 keeps 25 px before a turn
      for every mark (layered.ts `trackAt`, `headRoom`), and its circle hangs beside
      the bend. Zero-or-one and zero-or-more circles off their line: corpus 13 of 78
      to 0, the 400 138 of 820 to 0. 11 corpus drawings
      change and grow by 17 px on average (34 at most, the one with CAR and PERSON); 79 of the
      100 ER graphs grow along the flow, 38 in height and the 41 left to right in
      width, by 26 px on average, 68 px or 6.5 % at most; crossings, bends and tracks stay.
      Class and requirement marks shorten with the run before the turn, so they
      stay on their line as they are. A line of another edge that crosses close to
      the box goes past the mark too (`Past` in `RoomForMarks`): it ran through 4 of the
      820 circles (er 55, 115, 235, 267), now none; 7 of the 400 change by a few pixels
      along the flow, no corpus drawing.
- [x] A group whose lines go on outside it turns round as in 13.0.0 (layered.ts
      `reduceCrossings`, its last step), kept only if the whole drawing then crosses
      no more (`ArrangeOrdered`), a deliberate difference. One more placement of the
      drawing, not one per group, and only where a group turned. The 400: 63 turn, 3
      of them without a crossing, 27 keep it, 33 stay (7 cross less turned, 20 as
      often); crossings 1,084 to 1,074, bends 11,836 to 11,779, cramped 201 to 203
      (class 254 and flowchart 16, as many as in 13.0.0), tracks and lines through boxes
      the same; no drawing crosses more than before. No corpus drawing turns one.
      Time: the 400 together 15 % more, a graph that turns up to twice its own
      (5.2 to 8.1 ms the slowest; a dense one of 80 boxes and 150 links 19 to 29 ms,
      accepted); none of the 60 large sources turns, as only
      levels of a limited size do (`SmallOrder`). Choosing at the first placement
      only was a third cheaper but crossed more (1,085), so it is not used.
      er 319 stays: turned it crosses 21 times, as in 13.0.0, and 16 times as it is,
      with 100 bends to 62. It is no case of boxes beside groups.
- [x] The part of a side ends spread along is 13.0.0's for every shape
      (shared/src/shapes/basic.ts and extended.ts `span`, `OrthogonalRoutes.SideSpans`).
      Cylinders, three of the four slanted shapes, stacks, a bucket, a person, a bang, a
      cloud and the small symbols took all of a side but its corners, so two lines onto a
      cylinder ended 40 px apart, not 16. Left out: a line that can run straight to a
      cylinder's rim still does (`StraightSpan`, the row on straight lines). The 400: 39
      flowcharts change, bends 11,779 to 11,798 (13.0.0 12,491), cramped 203 to 202,
      crossings, tracks and lines through boxes the same. No corpus drawing changes.
- [x] A bend or label with exactly the room it needs is in line (`LineUp`, layered.ts
      `choose`, `alignEdge`): by rounding it could count as having none and take one
      more turn, or the edge's other end. 13.0.0 compares without a tolerance and has the
      same accident now and then, in other drawings; not copied. The 400: 2 states
      change, no figure does. With edge spacing 20 two drawings lose a bend each.
- [x] Found by tracing both engines (positions after `position`, `pullToHeld`,
      `alignLabels`, `settle` and `snap`, level by level), with item A's five
      differences and edge spacing 20 tried on top: 269 of the 300 flowchart, class and
      state graphs stand as in 13.0.0 at every stage before the rounding fix, 274 after it.
      What is left stays as it is where it is 13.0.0's own rounding (10 of the 14 graphs
      looked at) or two places equally far away (3). In 8 graphs a group is in another
      order; four looked at: flowchart 272 and class 214 by our own rule for turned groups
      (they cross less), class 238 by a tie in the last digits, state 157 by the order of
      a nested group's ports (item A: 13.0.0 adds them edge by edge, `assignEdges`; we go
      level by level). 22 of the 47 graphs with more bends than 13.0.0 have no more with
      edge spacing 20 alone.
- [x] ER box sizes. The name of an entity without attributes wraps at `er.wrappingWidth`,
      120 px unless set (diagram-er `name-wrap.ts`, `prepare.ts` `entityView`): 13 of 579
      corpus drawings change, all nearer to 13.0.0's page, 543 to 554 stand exactly as in it.
      An entity has 13.0.0's size, and a side too short for its marks grows until they
      stand 2 px clear (`MakeRoomForMarks`, a deliberate row: 13.0.0 draws them over each
      other). Every relation counted before, on whichever side. The order across groups and
      the choice between orders are made at 13.0.0's sizes, the growth comes after, with one
      more placement of the drawings that need it: with the grown sizes from the start er 15,
      99 and 271 crossed more than in 13.0.0. Grid and swimlane keep the reserve
      (`ReserveMarkerRoom`): without it overlapping marks go from 77 to 138 under grid and from
      99 to 132 under swimlane, over the 100 ER graphs. Under compass (834 to 835) and tidy-tree
      (558 to 559) it did nothing but make pages larger: dropped, and pages take 11 and 5 % less area.
      The 400: 81 ER graphs change, crossings 1,070 to 1,072, bends 12,201 to 12,210, quarter
      turns 12,560 to 12,564, cramped 194 to 198, shared tracks 1, ER page 1201x790 to
      1199x774 (1192x762). None crosses more than in 13.0.0 any more (3 before). More than
      before cross er 55 (12, was 10, 13.0.0 20), 71, 167, 275 and 351 (13.0.0's own count).
- [x] Box sizes of described states, use case packages and use case actors: `descGap` 8 px
      (diagram-state `layout/metrics.ts`), a package's tab on top of its frame, 26.1 px, in every
      engine (diagram-usecase `boundaryView`, `render/boundaries.ts`), actors 56 by 72 px with
      the names wrapped at 120 (`actorView`, `render/glyphs.ts`), a use case without a label 40 px
      high, and nodes in 13.0.0's order: actors, use cases, tables, boundaries. Nothing left
      out. Corpus: 95 use cases and 8 states move, states the same as 13.0.0 115 to 123.
- [x] Three lines in one gap that each need to go over the next: no order of the tracks keeps
      them apart. The last leg of one slides 10 px along its box (`PartEnds`, ours; 13.0.0 has no
      such step). er 115 alone changes: shared tracks over the 400 are 0 (13.0.0 1).
      Left out: `MeetStraight` counts the ends on both sides of a box as neighbours. Telling the
      sides apart takes 238 bends (12,210 to 11,972) and 248 turns away with the same crossings,
      but 41 of the 205 drawings that stand exactly as in 13.0.0 no longer do. Decided against: ours
      already bends less than 13.0.0, and a drawing that equals its own is worth more.
- [x] Use case notes before JSON tables whichever is written first, as 13.0.0 lists its nodes
      (diagram-usecase `layout/prepare.ts`; `LayeredGraph.PutLast`), and a table's outline 1 px
      (`render/metrics.ts` `jsonStroke`). Nine use cases of the corpus change, none with more
      crossings, bends or turns; spec 51 and usecase.agree now have 13.0.0's page and order.
- [x] A class's annotation is measured in the regular weight (main's) and a lollipop's interface is its
      name with 8 by 4 px round it (diagram-class `layout/prepare.ts`, core `labelPatch`): eleven
      class drawings now have 13.0.0's page, 371 of 403 stand as there (362 before).
- [x] Self-loops have rounded corners whatever the curve, in every type (13.0.0's `drawEdgeRoute` in
      shared `svg/route.ts`, and the render of class, state, use case and requirement; its reason is
      that the legs are short). Left out: C4, which has its own router, and the flowchart's swimlane
      drawing (the swimlane lane's), whose loops are still arches under `basis`. Pinned for
      layered, compass and tidy-tree in `TypeCurveTests`. Seen and not changed: `tidy-tree` lays
      two loops of one box on each other, and leaves a label beside the wrong loop and the ends of a
      diamond's loop off its outline.
- [x] Hubs at the caps (ER, 2,000 entities, up to 4,000 relations), best of 15, in ms at dfb1052e,
      b3f27770 and after the box sizes: one hub 16, 16, 16 (LR 16, 12, 15); one in and out 29,
      34, 30; two hubs 35, 34, 43 (LR 37, 38, 40); random graphs 36 to 238, 37 to 228, 41 to
      235. Far below two seconds, so left as they are.
- [x] Two lines that meet end to end between two ranks, less than 1 px apart: 13.0.0's
      `assignTracks` leaves a tie to the plain order, which can lay one on the other between
      their tracks. The order that parts them wins the tie (`Alongside`, a deliberate row).
      Class 94 and er 307 lose a shared track, er 115 kept one of 12 px; class 94 no longer stands exactly as in 13.0.0,
      which has it. The same rule for ends within 8 px would take 15 more cramped pairs away,
      but 10 more graphs from 13.0.0's exact drawing: not done.
- [x] Marks that still overlap on a very small oval or circle stay: shapes do not
      grow for them (none in the corpus).
- [x] Order across a group's border, and edge spacing 20. Six differences, all from
      layered.ts and compound*.ts, each its own commit: the flat layout has a rank between
      ranks only where 13.0.0 has one (`step`); a label's rank there is the drawing's
      (`labelRank`; the deliberate row on it is gone); a group's ports stand a full step from
      its boxes (`usual`); an end's offset counts in full in the barycenter; a nested
      group's ports come edge by edge (`assignEdges`); of orders that cross as often the one
      closest to the source counts places in the level (`outOfOrder`). And edges that run into
      a box on one line no longer count as crossing (crossings.ts, `endRuns`, `onRun`), which
      had dropped 13.0.0's order in state 185. Ours stays where the whole drawing then
      crosses less, as with turned groups: 36 of the 400, 168 crossings fewer; with 13.0.0's
      order always it is 1,238 to its 1,241, so the port is exact.
      The 400, crossings / bends / cramped (13.0.0 1,241 / 12,491 / 253; before 1,074 /
      11,798 / 202):

      | Change | Alone, spacing 10 | End state without it |
      | --- | ---: | ---: |
      | Edge spacing 20 | 1,081 / 12,225 / 197 | 1,068 / 11,816 / 201 |
      | Rank step | 1,074 / 11,793 / 203 | 1,070 / 12,208 / 194 |
      | Label rank | 1,075 / 11,818 / 198 | 1,070 / 12,213 / 195 |
      | Port ranks | 1,071 / 11,799 / 204 | 1,083 / 12,190 / 194 |
      | Offset in full | 1,074 / 11,798 / 202 | 1,070 / 12,203 / 194 |
      | Ports edge by edge | 1,075 / 11,802 / 204 | 1,069 / 12,213 / 195 |
      | Order by place | 1,073 / 11,796 / 203 | 1,071 / 12,204 / 194 |
      | Ends on one line | 1,071 / 11,802 / 202 | 1,073 / 12,215 / 195 |
      | All | - | 1,070 / 12,201 / 194 |

      Shared tracks 2 to 1 (1), lines through boxes 0. Quarter turns 12,172 to 12,560
      (12,916). Three graphs cross more than in 13.0.0 (18 before): er 99 6 (5), er 287 7 (6) and er 363 6 (4).
      Corpus: 59 of 2,469 move; crossings 23 (25), bends 1,016 to 1,023 (784, use cases'
      curves), quarter turns 793 to 805 (839). JSON and YAML do not move: their lanes are
      13.0.0's tracks (`trackPitch` 10), not its edge spacing. Further from it than before is
      requirement docs 5 alone (510 px wide, 500 before, 504 in 13.0.0).
- [x] er 99 of the generated graphs has 13.0.0's 5 crossings (6 before): seven of its 22
      entities were taller than 13.0.0's (Stock 135 px, not 46). Done with the box sizes.
- [x] "Same as 13.0.0" is a permanent measure, beside crossings: drawings whose boxes stand
      within 1 px and lines within 1.5 px of its (`layered-routes.mjs`, column "same"). No
      batch may lower it. So is "turns": the bends miss a corner in front of a run under
      3 px, on 13.0.0's side more often than on ours, and count a curve as several.

      | The 400 | Same, before | Same, now | Turns 13.0.0 | Turns, before | Turns, now |
      | --- | ---: | ---: | ---: | ---: | ---: |
      | flowchart (100) | 4 | 61 | 3,343 | 3,139 | 3,251 |
      | state (100) | 6 | 67 | 2,999 | 2,844 | 2,921 |
      | class (100) | 7 | 68 | 3,286 | 3,099 | 3,208 |
      | er (100) | 1 | 9 | 3,288 | 3,090 | 3,184 |
      | all | 18 | 205 | 12,916 | 12,172 | 12,564 |

      | Corpus | Drawings | Same, before | Same, now | Turns 13.0.0 | Turns, before | Turns, now |
      | --- | ---: | ---: | ---: | ---: | ---: | ---: |
      | agentflow | 362 | 339 | 341 | 78 | 80 | 80 |
      | c4 | 285 | 280 | 281 | 23 | 22 | 22 |
      | class | 403 | 361 | 362 | 49 | 45 | 45 |
      | er | 579 | 542 | 543 | 56 | 44 | 49 |
      | flowchart | 377 | 344 | 354 | 196 | 176 | 176 |
      | json | 4 | 0 | 0 | 16 | 17 | 17 |
      | requirement | 162 | 116 | 116 | 12 | 8 | 9 |
      | state | 142 | 95 | 115 | 308 | 302 | 302 |
      | usecase | 155 | 54 | 54 | 101 | 99 | 105 |
      | all | 2,469 | 2,131 | 2,166 | 839 | 793 | 805 |
- [ ] Page width (not in any step yet): with `AvailableWidth` set, 13.0.0
      lays every layered type out tightly (node gap 0.5, rank gap 0.75,
      padding 0.6). Ours does so for flowchart, class and use case; state
      and requirement keep their full size (three regions at 380 px: 546 px
      wide in 13.0.0, ours 644), as `docs/limits.md` says. The regions
      themselves match at full width.
- [ ] What still differs from 13.0.0 after the box sizes of states, use cases and classes: 77 of 2,469
      drawings (page 2 px or more, boxes 1 px or more, more or fewer crossings or turns), each
      counted once under its main cause; 235 after the rank sides. Measured with
      `layered-routes.mjs --json`.

      | Cause | Drawings | What is left to do |
      | --- | ---: | --- |
      | We turn or cross less (agentflow edge-forms, global 6, flowchart subgraph specs 20 to 22, docs 109, class spec 380, state parser spec 15, specs 25 (two files), use case operators-labelled, specs 6, 21) | 13 | nothing, kept |
      | ER marks drawn whole: pages 7 or 17 px taller (spec 573, docs 1, 3, 4, 7, 8, 9, 12, 23 to 25) | 11 | nothing, a deliberate row |
      | Agentflow links to the own frame (containment-cycle, -triangle, flow-self-member, diagnostics 3, self-reference 1, 4 to 6) | 8 | rest of step 8 |
      | Flowchart shapes and icons (edges 8, 9, text 52, docs 22, 62, 63, 69, 70) | 8 | shape sizes; up to 108 px on a box |
      | Line separators inside a label (class 1, 7, 9, er 1, 6, 7, 9) | 7 | nothing unless met in practice |
      | Labels at the ends of class relations (specs 290, 352, docs 2, 3, 23, 28) | 6 | 5 to 12 px of page |
      | Agentflow boxes with an icon that 13.0.0 leaves out | 5 | nothing, ours shows the icon |
      | Use cases with one to four turns more (L558, docs 5, 12) | 3 | rest of step 8 |
      | Text widths of use cases (docs 19, 20: the redux font, which 13.0.0 measures as Arimo; docs 8: bold words on a relation) | 3 | 2 to 11 px |
      | Blank class notes (specs 100, 202): 13.0.0 one line, ours two | 2 | small |
      | ER sources read otherwise (preprocessing 21, 22) | 2 | a parser question |
      | A C4 title alone | 2 | C4 items |
      | One each: ER name of 80 characters (spec 523), empty ER subgraph (subgraph spec 7), requirement docs 5 (6 px), state "direction anywhere", state "note odd text" | 5 | spec 523 and subgraph 7 worth a look |

      In all but these a drawing has 13.0.0's page, boxes, crossings and turns.
- [x] Brandes-Köpf placement (step 6). Follows `layered.ts`: `position` (four
      runs, the median of their places), `pullToHeld`, `alignLabels`,
      `alignPorts`, and `step` 1 (a level whose links all run one rank on needs
      no rank between). `sideEnds` takes a side as each type gives it: a start,
      an end and a choice take every line at the middle (diagram-state
      `prepare.ts`), a group keeps its padding clear (`compound-layer.ts`
      `layerNodes`), and a choice is 28 px across. Kept of our own: a link into
      a group's member runs dead straight where both sides have room, 13.0.0
      turns it twice (flowchart subgraph specs 20 and 22, agentflow global 6).
      Corpus against cc8f6331, 13.0.0 in brackets: view 7,177 -> 6,569, nodes
      5,025 -> 4,278, order 98.97 -> 99.55 (state 100), crossings 15 -> 16 (26),
      no drawing with more than 13.0.0, bends 800 -> 699 (731), lines through
      boxes 0. Three use cases count one or two bends more than 13.0.0
      (docs 12, spec 13, `usecase.agree`): the same lines, whose last few px are
      cut elsewhere. The two bends on "Aborted" in state spec 20 are gone.
- [x] Curved and linear routing (the core of step 8, moved into step 6 since
      use case docs 5 and 12 need it). Follows `layered.ts`: `straighten`
      (`LeaveOutBends`), `pastLabels` (`PassLabels`), the levels of a gap that
      wide curves cross, `MIN_SLOPE` with `MAX_GAP`, `curveRouting`, and the
      `curved` pen. For use cases, and for every type whose curve is a d3 name.
      Left out: 13.0.0's own frame links of agentflow (rest of step 8).
- [x] JSON lines: with the new placement a box may stand right below its
      parent; a row with linked rows after it then leaves on the left, and an
      alias comes in on the side it left from, in a lane of its own.
      `yaml.agree` has 13.0.0's 1 crossing (4 without the rule).
- [x] The pin `title3=119` in `GroupTitleCorpusTests` is back: it needed step 6's
      placement and edge spacing 20.
- [x] JSON and YAML ranks (step 9). Follows diagram-json `layout/layout.ts` (`sides`, `facingSide`, `lead`,
      ends held at their rows, placed again up to 4 times where a box landed on the other side),
      `layout/align.ts` (`AlignRanks`), `layout/alias-ports.ts` (`Entries`) and the lane order and costs of
      `layout/alias-route.ts`, with `core/src/layout/layered/ports.ts` (`HoldEnds`) and `assignTracks`' half track
      between held pieces. All MIT, Mermaid's own. In `JsonLowering.Rows.cs`, `LayeredGraph.Align.cs`.
      Left out: 13.0.0's own search for references, for which `PixelRouter` has the same costs (`Apart`: 60 a
      crossing, 400 along another line); its relays, ours holds the end past the bottom of the box. Of our own:
      a reference that still crosses once all have their place is routed again at five distances, and with
      over 48 of them crossings cost nothing. A drawing's searches share one `SearchWork`; past it a reference
      keeps the engine's route.
      Generated (`generated-types.mjs`, seeds 1 and 2, 80 each): 77 and 75 the same size as 13.0.0 (52 and 55 before),
      YAML all 80. The rest is text, not layout: a long key that ours wraps, an empty document or title, `""`.
      80 trees in four directions: 79 with 13.0.0's every line (4 before). 80 with one to four aliases a box, crossings
      431 (13.0.0 709, before 353 on straight slanted lines), bends 2,322 (2,362), shared tracks 0 (10; 600 before);
      one crosses more than 13.0.0 (10 for 8). `json.agree` and `yaml.agree` have 13.0.0's pages.
      Time: trees 1.1 times, 80 sources with aliases 29 to 85 ms, 396 aliases between 100 boxes 0.2 s.
      The other engines keep their way: they know no held ends.
      4,700 references between 60 boxes took 5 to 7 s, now 1.3 to 2.2 s under load, with the same drawings: the references
      share one index of the lines, a box's sides are checked before a line is routed (13's `misfits`), the places on a box
      and the lines beside a reference are found without going through all. What is left is 13's own algorithm, up to five
      placements of up to 200,000 points, and the search, which stops at 6.5 million steps (`SearchWork`). So past 50,000 points
      (`JsonLowering.ManyPoints`, a count) the boxes are placed at most twice, and the one with fewer rows on the wrong side
      stays. 13 refuses such sources for their length (50,000 characters) and did not finish 396 references in 55 s. The
      corpus, the generated sources and the 180 test sources have at most 73 points. References were
      refused among more than 110 boxes, for a dense grid that `PixelRouter` has not needed since it keeps only the
      states it reaches; now the search steps alone are the limit. Past them a reference keeps the engine's route (under
      another engine a plain one), and MD331 names it. 13 takes every box into every reference's grid as well.
      Under tidy-tree, compass and grid the links took the end of the box's rank for the gap to turn in, but those engines
      set no ranks, so that was the far side of the drawing. `ThroughGap` now turns beside the box itself, or beside the
      next one, each row on its lane; what has no room there goes through `PixelRouter`, and `ChooseAgain` takes the
      engine's own route where it is right-angled, clear and meets fewer lines. Over 48 generated trees an engine, lines
      through boxes: tidy-tree 852 to 0, compass 1,335 to 0, grid 1,617 to 1. 13 draws the engine's route from the middle
      of the box, whichever row the value is in; left out on purpose (deliberate-differences.json).
      Boxes and lines are looked up in an index (`SpanIndex`, `RunIndex`), for each link was tested against all of them: an
      object of 600, 1,200 and 2,400 objects under tidy-tree went from 228, 531 and 1,915 ms to 62, 256 and 352 ms on a
      busy machine, with the same drawings.
      Grid puts two thirds of the boxes beside or behind their parent, and the line went over such a box and in at its top;
      it now enters at the side that faces the row (`Way`), level from the row where that is as high as the box (`Level`,
      under compass too). Over the 48 trees: grid 4,751 to 3,162 bends and 1,361 to 1,207 crossings, compass 3,398 to 3,166
      bends. Without the BT trees, whose boxes 13's plugin draws over each other, grid has 2,466 bends and 942 crossings,
      13 4,361 and 682: its lines share the middle of the box, ours leave each row. A box that a reference enters too keeps
      its link at the key's height along the flow, else the two cross on their way in; nor does a link enter level at a row's mark.
- [x] The c4-beta page is framed on what is drawn (`beta/scene.ts` `extent`, `placeC4Beta`;
      `LayeredGraph.FrameDrawn`): of 122 (seeds 1, 2 and 13 and the corpus) 75 have 13.0.0's size,
      71 before; the five drawings with a loop on a boundary were up to 365 px too wide.
- [ ] c4-beta, 201 of 400 generated sources (ten seeds, before edge spacing 20) differ by
      relation routes: from a group to its own child, and two relations beside each other.
      Measure again with edge spacing 20; what is left joins step 9. First look at 120 (seeds 1 to
      3): 66 differ. Relations beside each other run straighter here than there.
- [x] Label alignment (`alignLabels`) and `alignPorts`: in, on top of
      13.0.0's placement, see there.
- [x] Item A's order agreement: state is back at 100 with step 6.
- [x] Edge spacing 20: `PixelLayoutOptions.EdgeSpacing` has 13.0.0's default, with the order
      across groups' borders (above). Breaking in the CHANGELOG.
- [x] C4 directions: `Rel_U`, `Rel_D`, `Rel_L` and `Rel_R` (and the long
      names) no longer force a line onto the sides they name; 13.0.0 reads
      a relation's kind for its arrowheads only. Corpus: 2 of 285 moved,
      crossings 27 -> 10 (11), bends 50 -> 22 (22), opposite 3 -> 0 (0),
      merged 6 -> 0 (0). C4 every-rel, eleven relations between two boxes,
      has 13.0.0's 638 x 279 (verify-c). Pinned in `C4PixelTests` and
      `C4AutomaticPortTests`.
- [x] C4 relations between the same two boxes, as 13.0.0 (verify-c): one above
      the other their lines stand 14 px apart with the labels beside them,
      side by side the ends are packed and the labels alternate where the
      lines are closer than a label; the boxes no longer grow. Labels are
      searched for as 13.0.0 does (`C4RelationLabels`): 62 of 70 label boxes
      in the corpus are at its place (12 before), docs 6 included. Two of
      our own: labels touch in 13.0.0 and stand 4 px apart here where the
      line has room, and a moved label stays nearest its own line.
      A queue shows its open end, `c4-beta` relations are stepped as 13.0.0's
      (its small zigzag beside a label is not copied) and another `layout`
      gives `C4BetaLayoutIgnored` (MD358, `C4BETA_LAYOUT_IGNORED`).
- [x] Rank sides (step 6, first part): a rank whose boxes only send links
      stands on its bottom edge, one whose boxes only receive them hangs from
      its top (`layered.ts`, `arrives` and `leaves`, before the routes are
      written), groups counted as boxes. For every type, curved ones too; the
      switch, on for requirement alone, and the older rule for a box beside
      a group are gone. Nothing left out. Corpus: 51 of 2,469 moved, nodes
      5,325 -> 5,025, order 98.11 -> 98.97; view, crossings and bends as
      before. ER docs 23 and 24, flowchart docs 99, agentflow mappings 2 and
      the lone box beside a nested group stand as in 13.0.0. Pinned in
      `RankSideTests`.
- [x] Notes: class notes had 16 px text about the middle and lost a markdown
      string's styles; they have the theme's text size, lines from one edge
      and their styles now (diagram-class `render/render.ts` `drawNote`,
      `layout/prepare.ts` `noteViews`). A state note's text stood 5 px left of
      the middle. Use case notes matched already; flowchart, ER and requirement
      have none. Corpus, class: view 3,852 -> 200, nodes 2,452 -> 1,524; the
      drawings that differ from 13.0.0 go from 455 to 254. Pinned in
      `NoteTextTests`.
- [x] State composites as 13.0.0 (diagram-state layout/prepare.ts
      `groupPadding`, layout/layout.ts `seatTitles` and `stretchRegions`,
      render/render.ts `drawComposite`): corners round at the top alone, in
      the theme's `radius`; the title 8 px down, the body 4 px below it; 20 px
      round the content; regions fill the body unless plain states stand
      beside them. Corpus: 42 of 142 moved, view 1,324 -> 740, nodes 448 ->
      278, bends 294 -> 296 (296): `state.agree`'s "start" bends as in
      13.0.0. Pinned in `StateCompositeGeometryTests`. Left for step 6: the
      width of state docs 1, 16 and 17 and specs 15 to 17, 19 and 22 (10 to
      38 px), and the room between links out of a composite (docs 13).
- [x] Frames under compass are as wide as their links back and those links'
      labels need, up to three between two boxes (`CompassEngine.Beside`).
      13.0.0 runs all of them 12 px beside the boxes and out of the frame,
      which is not followed. State docs 17 and specs 15 to 17, 19, 20 and 22.
      Pinned in `LinkLabelsTests.CompassLinksBack_StayInsideTheirState`.
- [x] Flowchart frame titles stood 5 px higher than 13.0.0's, a quarter of
      the padding down instead of half of the band (core/src/layout/layered/
      index.ts `groupModels`); a frame narrowed to the width takes 13.0.0's
      `TIGHT_PAD` of its padding, the title and its margin whole. 50
      flowcharts moved their titles alone. Two agentflow links from a member
      to its own frame now pass under the frame between them, off its title;
      13.0.0 draws a short line to the border there (step 8). Pinned in
      `FlowchartFrameTitleTests`.
- [x] Use case spec 51 under compass, where a note's link ran over the frame
      title and the actor: a note that lands away from its target is laid out
      again after it, and the layout with fewer such notes is kept
      (`UsecaseNotes`, after diagram-usecase layout/notes.ts
      `placeNotes`; nothing left out). It also mends L558 under tidy-tree;
      no default drawing changed. Still apart from 13.0.0 in spec 51: its
      unlinked table stands below, and the note's link is straight where ours
      steps past the self-loop's end. Pinned in `UsecaseNotePlaceTests`.
- [x] Links from a box or a group to itself under `layout: grid` are checked
      against 13.0.0: its engine (`packages/layout-grid/src`) runs in Node 26 with
      only `MermaidError` supplied. 3,000 random graphs with nested groups, titles
      and labels at both ends (61,050 links, 23,479 of them to itself, 4,956 of those
      on a group) have every route and label where 13's engine puts them, to six decimals.

Permanent measures beside crossings and bends, ours (13.0.0), per type; a
batch may not raise one except where 13.0.0 draws the same. "Opposite"
counts pairs of edges sharing a stub (collinear overlap of 3 px or more,
running opposite ways); "titles" counts lines through a group's title box.
"Merged" counts pairs of edges drawn as one line where they neither start
nor end at the same thing (a group and its member are different ends).
"Moved titles" are titles off the middle of their frame, and "uncrossed"
those of them that no route crosses there, which must be 0.

| Type | Moved titles, before | Moved titles, now | Uncrossed, before | Uncrossed, now |
| --- | ---: | ---: | ---: | ---: |
| agentflow | 5 (6) | 5 (6) | 0 (0) | 0 (0) |
| c4 | 1 (1) | 1 (1) | 0 (0) | 0 (0) |
| class | 4 (4) | 4 (4) | 0 (0) | 0 (0) |
| er | 5 (2) | 2 (2) | 3 (0) | 0 (0) |
| flowchart | 0 (3) | 3 (3) | 0 (0) | 0 (0) |
| state | 28 (1) | 1 (1) | 27 (0) | 0 (0) |
| all | 43 (17) | 16 (17) | 30 (0) | 0 (0) |

| Type | Opposite, 5a | Opposite, now | Titles, 5a | Titles, now |
| --- | ---: | ---: | ---: | ---: |
| agentflow | 0 (0) | 0 (0) | 0 (1) | 0 (1) |
| c4 | 3 (0) | 0 (0) | 0 (0) | 1 (0) |
| class | 0 (0) | 0 (0) | 3 (4) | 3 (4) |
| er | 0 (0) | 0 (0) | 2 (0) | 0 (0) |
| flowchart | 2 (0) | 0 (0) | 3 (0) | 0 (0) |
| state | 2 (0) | 0 (0) | 1 (1) | 0 (1) |
| others | 0 (0) | 0 (0) | 0 (0) | 0 (0) |
| all | 7 (0) | 0 (0) | 9 (6) | 4 (6) |

The C4 title was there at 5a too; the measure read 5 of 48 C4 titles then.

Crossings, bends and crowded lines, ours (13.0.0), from
`tools/mermaid-comparison/layered-routes.mjs` (bends by the older measure).
It fails when an edge isn't read, or when the two sides differ in number. A
crossing is where a line gets from one side of another to the other side, at
a point or along a shared stretch. "Shared" is a pair on one track for more
than 10 px, "cramped" a pair side by side for more than 10 px and less than
8 px apart; neither counts a trunk drawn on purpose, from the one point two
links start at or to the one they end at. No line runs through another
node's box or behind its own, on either side.

| Type | Crossings | Shared | Cramped | Trunks | Bends |
| --- | ---: | ---: | ---: | ---: | ---: |
| agentflow | 1 (1) | 0 (0) | 0 (0) | 0 (0) | 74 (78) |
| c4 | 11 (11) | 0 (0) | 1 (1) | 0 (0) | 22 (22) |
| class | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 43 (45) |
| er | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 44 (56) |
| flowchart | 9 (9) | 0 (0) | 0 (0) | 0 (0) | 206 (183) |
| json | 0 (1) | 0 (0) | 0 (1) | 0 (0) | 17 (16) |
| requirement | 0 (0) | 0 (0) | 0 (0) | 0 (0) | 9 (12) |
| state | 0 (0) | 0 (0) | 2 (0) | 2 (5) | 294 (296) |
| usecase | 1 (3) | 0 (6) | 8 (8) | 0 (0) | 89 (23) |
| all | 22 (25) | 0 (6) | 11 (10) | 2 (5) | 798 (731) |

The crossings in the steps above are by the older `edgeRoutes`, which skips
one along a shared stretch or in the gap of a label: ours were too low, by 8
at the last count, and their differences are not to be relied on. Ours has
no lead in crossings that is worth keeping, so steps 5b to 9 follow 13.0.0
everywhere. Two drawings test that:

- Use case operators-labelled (step 8): seven links between two boxes. In
  13.0.0 they meet at one point of the second box, which makes its 2
  crossings and 6 shared pairs; ours take most of the side, each with its own
  end.
- JSON yaml.agree (steps 6 and 9, done): 13.0.0's page and boxes, 1 crossing (1) and
  10 bends (12): its reference runs straight on and turns down once.

State's 2 cramped pairs (docs 11 and 22) are two links out of a start that
13.0.0 draws as one trunk (step 6).

View and node distance to 13.0.0, summed over the drawings of a type (view:
width and height apart, in px; nodes: the mean distance of the centres):

| Type | View | Nodes | Order agreement |
| --- | ---: | ---: | ---: |
| agentflow | 1,028 | 797 | 98.21 |
| c4 | 725 | 287 | 100.00 |
| class | 3,867 | 2,459 | 99.49 |
| er | 2,279 | 534 | 99.56 |
| flowchart | 1,621 | 1,038 | 96.80 |
| json | 335 | not measured | - |
| requirement | 4 | 65 | 99.42 |
| state | 1,324 | 448 | 97.29 |
| usecase | 1,197 | 1,166 | 95.75 |
| all | 12,380 | 6,793 | 98.11 |

The view now counts every drawing; the figures in the steps above left out
those with no node to match: all of C4 and JSON, 121 class, 52 requirement,
16 ER and 15 state drawings. On the old count this table's view is 7,769 and
its nodes 6,506. C4's largest are c4beta.agree (1034 x 539 against 1196 x 575)
and every-rel.

Merged: state 0 (6), usecase 0 (7), others 0 (0). 13.0.0's own
merges are ends it lets share a stub.

Route baseline at f1dbbc2d, which every later batch compares against
(2,469 accepted corpus sources of the layered types, Exporter with
`--parts`, crossings as visual-metrics.mjs `edgeRoutes` counts them, bends
as corners of 30 degrees or more):

| Type | Sources | Crossings | Bends |
| --- | ---: | ---: | ---: |
| agentflow | 362 | 4 | 75 |
| c4 | 285 | 28 | 51 |
| class | 403 | 0 | 43 |
| er | 579 | 0 | 56 |
| flowchart | 377 | 3 | 208 |
| json | 4 | 0 | 17 |
| requirement | 162 | 0 | 11 |
| state | 142 | 0 | 308 |
| usecase | 155 | 1 | 88 |
| all | 2,469 | 36 | 857 |

Items, in this lane's order: (1) one-sided self-loop room in every type;
(2) the ER frame an edge leaves; (3) agentflow rank placement (label rank,
`markOuterHeads`, track room, compound port ranks); (4) requirement
geometry; (5) agentflow curves.

### Phase 8 — Release preparation (M)

- [x] Final name: Diagramma (owner, 2026-12-20); placeholder wording removed.
- [x] License: MIT (`LICENSE`). Package metadata: 1.0.0-preview.1, license
      expression, RepositoryUrl, authors, tags; Source Link from the SDK,
      deterministic builds, snupkg; all four `LICENSE.*.txt` notices packed.
      `Diagramma.Fonts.Windows` is not packed at 1.0 (owner).
- [x] Verify before publishing: where the Unicode 17.0.0 tables in
      `LICENSE.Unicode.txt` come from (a Unicode License v3 notice may be
      needed; the bare Microsoft line is unexplained). `LayeredLayout.cs:22` cites a missing
      `LICENSE.Fullscreen.txt`. Done 2026-12-21: the tables are generated
      from the UCD XML by Statusline's port of Windows Terminal's
      GraphemeTableGen, so `LICENSE.Unicode.txt` now has the Unicode License
      v3 beside the Statusline and Windows Terminal MIT notices (the bare
      line was Windows Terminal's copyright). fullscreen is MIT with the same
      copyright holder, so `LICENSE` covers it and the citation now says so.
      `LICENSE.SvgLinks.txt` stays: `SvgWriter` and `MermaidLinkTarget` use
      `SvgLinks`. All four notices are packed and cited in SOURCES.md.
- [~] Public API: PublicApiAnalyzers added, whole surface in Unshipped
      (5,427 entries). Naming review applied: rule 5 exempts rule-7 `Text`
      members and enum members, rule 13 allows `None` for an absent modifier,
      `JsonValue`/`TextDecoration` became `JsonDatum`/`LabelDecoration`,
      `MermaidDiagram.Parse` throws beside a new `TryParse`.
- [x] Docs: README, CHANGELOG and `docs/limits.md` written; samples
      reviewed 2026-12-21. README rewritten around the current API (`Parse`/
      `TryParse`, `ToText` charsets, builder outputs, output-format table);
      `docs/limits.md` orders MD329–MD331 and explains the cell-width
      warnings; every sample compiles and runs, and `TerminalDemo` shows
      `ToText` in both charsets and `ToTerminal(protocol:)`.
- [x] Project license; package metadata (`Version`, license, `RepositoryUrl`,
      authors, tags, SourceLink, deterministic build); include
      `LICENSE.Unicode.txt` in the package. Done: see License above.
- [x] Public API review. Add `Microsoft.CodeAnalysis.PublicApiAnalyzers` to
      freeze the surface, and review names against STRUCTURE.md rules.
      Done: see Public API above (analyzers added, naming review applied).
- [x] Docs review: README, the generated support matrix, a CHANGELOG, a
      limits page (input size, budgets, host-only behavior), samples.
      README, limits and samples done 2026-12-21 (see Docs above). CHANGELOG
      and support matrix reviewed 2026-12-21: the CHANGELOG is one
      1.0.0-preview.1 entry in Added, Changed, Fixed, Removed, Breaking and
      Internal, claims checked against the code; the matrix drops plan-phase
      wording, names all its inputs and says how terminal text is checked.
- [ ] The guide's install section (`docs/guide/getting-started.md`, marked "To complete at release"): the command that adds the
      package once it is out. The part on a reference to the source goes then, or earlier if the pages go online while the
      source is not public.
- [ ] Building from source with the .NET 11 SDK fails with CA1517 (analyzer rules) when the project that refers to Diagramma
      is outside this repository, where `global.json` does not pin the SDK. The guide says ".NET 10 SDK" until then.
- [ ] Turn on CI at publish time: build, tests, AOT check, and the projection
      corpus on a schedule. Left: at publish time (repository private).

## v13 migration audit (2026-12-22)

The Mermaid 13 migration guide (`docs/config/migration.md`) and the v13
demo page (`docs/v13`, the `V13*.vue` components), checked against
Diagramma: 77 items, 28 supported, 20 partial, 12 missing, 17 not
applicable (browser-only: ESM, CDN, `startOnLoad`, DOM mount,
`bindFunctions`). Open items, by value:

- [x] **SVG output.** `SvgOptions.IdPrefix`, because the fixed
      `diagramma-labels` mask id breaks two inlined SVGs on one page.
      Fluent API drift: `MermaidCurve.Rounded`, the "basis default" doc,
      and `MermaidTheme` gaining classic, classic-dark, auto, redux and neo.
      `theme: auto` follows the host theme. `data-ast` attributes. Then,
      as an option, `--mermaid-*` CSS variables and Mermaid's kept class
      names.
      Done (svg-output): `SvgOptions.IdPrefix` (root id, hashed prefix as
      Mermaid's `styleScope`); the fluent themes and `MermaidCurve.Rounded`;
      `theme: auto` dark on a dark host; `SvgOptions.DataAst` (opt-in, a
      deliberate difference); `SvgOptions.CssVariables` (opt-in: theme
      colours as `var(--mermaid-<name>,#hex)`, root `mermaid mermaid-<type>`
      classes, part classes on the part regions). Still open: colours are
      matched to variables by value and paint, not by role, and Mermaid's
      derived `color-mix` colours stay computed; part classes cover
      flowchart, state, class, ER, sequence and mindmap only, sit on the
      transparent part regions rather than drawn elements, and leave out
      user `classDef` classes and per-element classes (`edge-pattern-*`,
      `state-start`, `messageLine1`, …).
- [x] **Limits.** Pixel defaults (2,000 nodes, 4,000 edges, depth 32)
      differ from Mermaid 13 (10,000, 5,000, 100). Owner ruling (2026-12-22):
      raise them per type once its worst case fits 2 s / 512 MB. Done
      (limits-raise): an unset `MaxNodes`/`MaxEdges`/`MaxDepth` takes the
      type's own default for its resolved engine (`MermaidLimits.Defaults`),
      Mermaid's limits where random sources at them fit 1.6 s / 410 MB on one
      core; ER, requirement and architecture caps per engine. Still lower:
      C4 (label placement, 4.2 s), block (routing, 28 s), ZenUML (deep PNG,
      2.5 s), the swimlane type and `swimlane` engine (8 to 25 s and 2 to 4 GB
      at the shared defaults: lane layout, a work budget belongs in
      `SwimlaneEngine`), `grid` on graph types (lattice routes, 1.8 to 6 s;
      ER and requirement under grid 2.0 to 2.2 s even at their 2,000 caps),
      architecture under compass (`PixelRouter.TryRoute`); agentflow, ER and
      requirement edges at 4,000. The graph types under compass share one
      budget of search steps per render (`CompassWork`) and take Mermaid's
      own limits: under 2 s for 50,000 characters of any shape tried. Open: a
      `maxSourceLength` and `maxOutputLength` analogue on the pixel path; an
      empty ER or requirement diagram under grid, tidy-tree, compass or
      swimlane arranges to a -Infinity height and SVG throws
      `OverflowException` (engine lane).
- [x] **Label warnings.** Restore `HTML_NOT_RENDERED`: 13.0.0 renamed the
      alpha's `HTML_DROPPED`, it did not remove it
      (`core/src/text/markdown-warning.ts`). Add `MARKDOWN_NOT_READ`, and
      the callback-ignored warning outside agentflow. Then `<img>` labels
      behind an integrator-only `ImageLabels` option with a host resolver.
      Done (label-warnings): `HtmlNotRendered` (MD348) and `MarkdownNotRead`
      (MD349) port `readLabel`'s rules (once per render, first label's span;
      no HTML warning in text output) through `LabelWarnings`, called by the
      shared readers and each type whose labels Mermaid reads;
      `CallbackIgnored` (MD350) at parse for flowchart, class and gantt with
      Mermaid's messages; `PixelLayoutOptions.ImageLabels` (off) with the
      off path as Mermaid's. Open: drawing `<img>` and `![alt](url)` with
      `ImageLabels` on (SVG `<image href>` sized by `width`/`height`, else
      5 em square, at most 4000; PNG through `ImageResolver`; text shows the
      alt text, `ASCII_DROPPED`); a `data:` URI's payload drawn as `…` when
      off (#9282); wardley's texts (its names reject `<`, but markdown
      pairs do not warn yet); agentflow still warns MD259, not MD350.
      Done (img-labels): `LabelImages` ports `image-label.ts` for every
      reader that goes through `RichLabel` (flowchart, class, state,
      mindmap, sequence messages and notes, and the rest of the portable
      labels) and `WithoutMarkup` (text output): `<img>` and markdown
      images as inline boxes (5 em square default, at most 4000, lines
      grow), SVG `<image href>`, PNG through `ImageResolver` fitted
      `meet`, text output alt text with one `ASCII_DROPPED`; URLs through
      `SvgLinks.CheckImage` (`checkImageUrl`) at lowering and again in the
      SVG sink, `UrlRefused` (MD360); off, the `data:` payload is `…` and a
      markdown image is shown as written; wardley texts warn MD349;
      agentflow gives MD350 once and MD259 is retired. Open: ZenUML shows
      the alt text; chart labels drawn as deferred text (`AppendStyledLabels`)
      and table cells (class members, ER attributes) draw no image; the
      `INLINE_LIMIT` cap of 32 boxes per label is not ported; the
      resolver gets no source span for a label image.
- [x] **Diagnostics API.** A code-frame formatter (`message` and
      `shortMessage`), and a map from our codes to Mermaid's code names
      (`UNSUPPORTED_DIAGRAM`, `LIMIT`, the `GRID_*` and `ASCII_*` codes).
      Done (diagnostics-api): `DiagnosticFormatter` ports `formatDiagnostic`
      byte for byte (19 synthetic frames and 9 Mermaid errors in
      mermaid13-code-frames.json); `MermaidDiagram.Parse` throws
      `MermaidException` { Code, Message (the frame), ShortMessage, Line,
      Column, Diagnostics }; `ToMermaidCode` maps 73 of 152 codes to 70 of
      Mermaid's 338 (generated by `diagnostic-codes.mjs`); every limit has
      the error code `LIMIT`. Open: 79 of our codes have no Mermaid name
      (mostly the generic `Invalid*` syntax codes, where Mermaid's parsers
      say `UNEXPECTED` or a per-type code), and our diagnostics carry no
      `expected` list.
- [x] **Config keys from diagram text.** `CONFIG_UNKNOWN_KEY`,
      `CONFIG_REMOVED_KEY`, `CONFIG_SECURE_KEY` (integrator-only keys) and
      `LOOK_REMOVED`, from Mermaid 13's key schema.
      Done (config-keys): MD351-354 with Mermaid's messages, at the key, from
      a table generated from core's `keys.ts` and `secure.ts` plus the grid
      and tidy-tree fragments (`ConfigKeySchema.Generated.cs`, 42 branches,
      802 keys, 13 integrator-only, 7 removed); matched with Mermaid on 26
      probes and the 250 corpus cases that set config
      (`mermaid13-config-key-warnings.json`). `zenuml.theme`, which Mermaid
      drops, is no longer read. Left: `CONFIG_UNSAFE_VALUE` and
      `THEME_VARIABLE_DROPPED`; per-section `layout` and `theme` for the types
      that do not read them yet.
- [x] **Fonts.** Arimo first in the sans stack. Recursive metrics for the
      redux themes; Trebuchet and Verdana tables.
      Done (fonts): `LabelFont.SansFamily` is Mermaid's
      `Arimo, Arial, "Liberation Sans", Helvetica, sans-serif`; the redux
      themes draw with `"Recursive Variable", Recursive, …` and measure with
      Recursive (neo keeps the default stack, as in Mermaid's specs/neo.ts);
      Trebuchet MS, Verdana and Recursive tables generated from
      `mermaid/fonts/*.json` by `font-tables.mjs`, picked from a family list
      as Mermaid's table measurer does (first family with a table). Widths
      match Mermaid's measurer exactly on 20 strings × 2 weights per face;
      redux class and ER samples match Mermaid with `recursive.json` to the
      pixel. Left: Arimo bold is still 1.1 × regular rather than Arimo's
      bold table, and past Latin-1 the sans face uses Liberation's glyph
      advances where Mermaid uses its mean; flowcharts do not read
      `fontFamily` yet.
- [x] **Text output.** ZenUML; meaning parity beyond flowchart and ER.
      Done: ZenUML draws text through the sequence cell layout (Mermaid 13
      has its own ZenUML cell layout: a deliberate difference, same meaning
      in 671 of 749 corpus cases); `text-meaning.mjs` compares the text of
      all 23 types both draw (4,890 cases) by letters and digits, and order
      for sequence and ZenUML. Every type's differences are reviewed, with
      the reason in `mermaid13-text-meaning.json`. Fixed: requirement
      headers, fields and relations labelled as Mermaid 13 labels them
      (0 → 164 of 164), C4 element captions `[Software System]` and
      `[Component: Technology]` (105 → 187 of 257).
- [x] **Text output: the 11 types without a text drawing.** Mermaid 13 has
      an `ascii` renderer for each (`formats: ['svg', 'ascii']` in its
      plugin, `src/ascii.ts`): agentflow, cynefin, event modeling, info
      (one line, `v<version>`), ishikawa, JSON, railroad, treeview, use case,
      venn, wardley. Done: agentflow (its own model, a collapsed flow as
      one card marked `+`), event modeling (frames stacked, relations on
      rails), info (`v<version>`, Diagramma's own), JSON and YAML (the
      SVG's boxes as tables), treeview (the tree(1) outline with the
      description column and highlight gutter), use case (the graph
      with each actor as its three-line figure), cynefin, ishikawa,
      railroad, venn and wardley (the last five the same as Mermaid 13's
      text in every corpus case).
- [ ] **Text output: open parity items** (reasons in
      `mermaid13-text-meaning.json`). Done on `lane/text-parity`: sequence
      sections headed `[cond]` (325 of 330 the same; the five left read in
      another order only, from a wrapped participant header and an actor
      drawn as a figure), radar as Mermaid 13's table (182 of 182) and gantt
      as Mermaid 13's drawing: tick dates on the axis, status tags after
      the label, scheduled dates beside the bar (55 of 57; the two left set
      no date and read the day from each side's clock) and xychart as
      Mermaid 13's drawing: d3 ticks, a mark per cell in the series colour,
      the legend and the overlap notes (145 of 145), and quadrant as
      Mermaid 13's drawing: Q1–Q4 names in the frame, the axis ends
      outside it, numbered points with a key (95 of 95), and gitgraph as
      Mermaid 13's drawing: numbered commits on lanes, rails on tracks,
      a key of lanes and ids (140 of 140, each the same character for
      character; branch colours kept on names and marks). Gantt and radar
      bars are coloured marks the cell rasters draw. The comparison now
      draws both sides at 160 columns (Mermaid's `ascii.maxWidth`).
      Open, each a port of that type's `src/ascii.ts` that the lane did not
      reach: gantt statements the cell path still refuses where Mermaid 13
      draws them (`click`, `tickInterval`, `weekday`, a styled
      `todayMarker`, a task that ends before it starts) and a clock option
      for the cell path's today;
      xychart text past eight plots or 64
      points (kept caps, in `deliberate-differences.json`); quadrant points
      with a style or a class on the cell path (refused as `NotRendered`
      where Mermaid 13 numbers them); ZenUML's last 31 of 749 (groups are boxed
      and created participants headed at their creation row now: 23 are
      shortcodes and assignment labels, 8 a guard written on two lines, which
      Mermaid 13 starts above its frame); C4's last 2 of 327 (named
      arguments and boundary types are read by role now: the two are a
      description Mermaid 13 loses after `"A" ,` and at an escaped quote); emoji
      shortcodes (both outputs).
      Read against the words of Mermaid 13's SVG (2026-12-25, 24 types that are not graphs, 80 generated sources each at 160, 100, 80, 60 and
      50 columns, and 4,000 corpus sources at 80): no word is lost but by a ruling or a label the SVG itself cuts. Fixed: a sankey drawn as
      bands had no flows (its values were gone), a ZenUML result had no type, and sequence headers were all as wide as the longest name.
      Left: block text over 240 columns is refused where Mermaid 13 draws 180 to 3,846 columns (35 of 120 generated), as is an xychart of 11
      long categories (1 of 120), both by the size limit; C4 boundaries without relations stand in one row, so some drawings are wider than
      Mermaid 13's (17 of 80 at 100 columns) and break a long word (`back\slas`/`h`), a matter of the graph cell layout; ZenUML is wider than
      Mermaid 13's text (38 of 80 at 100 columns), whose frames hold only their own participants.
- [ ] **Text output: triage of the 466 known differences** (main 9d770140,
      `lane/text-parity-10`; 8,396 compared). By cause, largest first. *Loses*:
      our text loses or changes meaning or refuses what Mermaid 13 draws.

      | Cause | Cases | Types | Example | Loses? | Fix size | Where |
      |---|---|---|---|---|---|---|
      | Treemap drawn as filled leaves with `name: value` listed below; Mermaid 13 outlines leaves and numbers the ones too small | 162 | treemap | `docs/syntax/treemap.md#1` | no: every name and value written | (ruling) | deliberate `treemap, sankey text` |
      | Sankey lists nodes with totals, never a flow's value; totals unrounded (`245.31900000000002`); `prefix`/`suffix` not written | 114 | sankey | `fixtures/Completion/sankey.json#basic` | yes: flow values lost (the ruling says flows are listed) | small, ~60 lines, cell path only | `SankeyLowering.Draw` |
      | `info` writes Diagramma's version | 74 | info | `info` | no | (ruling) | deliberate `info text` |
      | Packet: `bitsPerRow`, `bitOrder`, `showBits` not read by the text, so a field is not split over rows; Mermaid 13 writes `…` for a name that does not fit where Diagramma letters it and lists it; title from front matter and `title` both written | 42 (17 config, 25 names/title) | packet | `packet-configuration.json#geometry` | config: changes the row layout, not the fields; names: Mermaid 13 loses them | medium, ~120 lines | `PacketLowering` |
      | Kanban card metadata written as `key: value` (Mermaid 13: values, priority as the card's edge); front-matter title written | 21 | kanban | `kanban-cases/shape-data-one-line` | no: Diagramma writes more | small-medium | `KanbanLowering` |
      | ZenUML: 8 two-line guards (deliberate), 6 assignment/creation labels | 14 | zenuml | `typed-assignment-trivia.json#assignment-2-3-4` | 6 open | medium | ZenUML cells |
      | State: a state with several descriptions keeps only the last | 7 | state | `state.json#descriptions` | yes | small | state cell lowering |
      | Sequence order: wrapped header, actor figure | 5 | sequence | `sequence.agree.mmd` | no | — | reasoned |
      | Treeview names with inline HTML | 4 | treeview | `bare-html` | no (reads as the SVG) | — | reasoned |
      | Class namespace declared twice (relabel, reopen) drawn as two groups; Mermaid 13 merges | 3 | class | `namespace-identity.json#relabel` | yes | small | `ClassLowering.Namespace` |
      | Mermaid 13's text drops the label of label-less shapes (hourglass, bolt, cross-circ) | 3 | flowchart | `flowchart.md#44` | no: Mermaid 13 loses it | — | check v12, then deliberate |
      | Mermaid 13's text draws nothing when an edge label reads `direction …` | 3 | er 2, state 1 | `er-cases/preprocessing 21` | no: Mermaid 13 broken | — | deliberate |
      | `markdownAlwaysOn` not applied to flowchart text labels | 2 | flowchart | `common-label-handling.md#9` | yes: `**`, link syntax written | small | flowchart cell labels |
      | C4 arguments (deliberate), gantt ticks (deliberate) | 3 | c4, gantt | — | no | — | rulings |
      | YAML reader (json 2), usecase entity (1), architecture placement (1) | 4 | json, usecase, architecture | — | reasoned | — | reasoned |
      | Single cases: block/packet front-matter title written; journey `5 %% c` score; pie HTML tags written as text; class generic after relation; ER crow's foot in nested groups | 5 | block, journey, pie, class, er | `pie-cases/quirk 3` | pie: yes; rest open | small each | per type |

      Outside the 466 (not compared, our text refuses where Mermaid 13 draws):
      688 uncompared; 271 of them Mermaid 13 draws as nothing either. Of the
      rest: class floating `note "…"` (105, `ClassLowering.Note`), sequence
      async, cross, bidirectional and central arrows, `rect`, `box`,
      `create`/`destroy`, links (≈54, `SequenceLowering`, `NotRendered`),
      DrawingTooLarge (56), InvalidStyle (30), UnsupportedAttribute (27),
      class dotted namespaces (13), C4 `Update*Style` (13), kanban (8).

      Done (batch 1): sankey as Mermaid 13's network (114 → 7; the band chart
      stays past 240 columns), state descriptions (7), class namespaces written
      twice (3) and dotted (13 refusals now drawn, all the same), flowchart
      `markdownAlwaysOn` (2), pie tags (1); `direction` inside a label recorded
      deliberate (3, the SVG meaning rulings). 8,424 compared, 346 known.

      Done (`lane/text-parity-12`): the 383 cases our text refused where
      Mermaid 13's text has a drawing are 310. Drawn now (73): c4-beta, small
      diagrams reported as `DrawingTooLarge` (parallel edges, multi-line
      sequence names, side notes), titles over nothing, pies and treemaps of
      zeros, half message heads, any class end label, ZenUML tabs. No source is
      refused without a diagnostic. Of the 310, Mermaid 13 writes nothing or
      blanks for 289 (`EmptyDiagram`, kept); 12 are glued headers
      (`ExpectedHeader`), 1 a gantt cycle and 1 an open ZenUML call, all
      deliberate; 7 are wider than 240 columns in Mermaid 13 too.

      Done (`lane/text-parity-13`): sequence and ZenUML heads. The comparison
      reads letters only, so a wrong head passed it: `->` and `-->` were drawn
      with a `▷` where Mermaid 13 draws none, ZenUML's async head was `▷` for
      `)`, a left async head `)` for `(`, a central circle hid the arrow into
      it, and a self message lost its second head and its circles. All 26
      arrows are drawn as Mermaid 13's text draws them, right, left and to
      the sender, in both charsets. `text-meaning.mjs` now reads every edge's
      and message's heads and line too (`text-marks.mjs`), from Mermaid 13's
      own cell ownership and from the characters along each link of ours, in
      both charsets, and fails on a new difference: before the fixes it finds
      148 sequence and 169 ZenUML heads, 85 dotted C4 relations, 8 containment
      marks, 6 generalizations and a block circle. All fixed; the cases left
      are listed with their reason in `mermaid13-text-meaning.json` (`marks`).
      A drawing whose letters differ is explained case by case, never by type
      (`text-causes.mjs` takes what a ruling is about out of both texts, and
      the rest must be equal; else a reason by hand). That found treemap text
      without `valueFormat` and two titles in six types. 20 fixed of 337,
      the last 4 with `sequence.wrap` drawn in text. None is open.
      Looked at by hand: the 59 edges the marks check cannot pair (27 drawings)
      and the 7 refused drawings wider than 240 columns hide no wrong head,
      line or end. Four of the 7 are block spans of 1,000 columns and more.
      `text-meaning.mjs` also reads where every edge's and message's label
      stands (`text-places.mjs`): away from its line, over a lifeline, border,
      label or line that is not its own, or against another label, ours and
      Mermaid 13's, and fails on a new one. Before the fix 258 of 792 sequence
      labels and 339 of 1,566 ZenUML labels were over a lifeline (25 and 481 of
      Mermaid 13's); now none is. Of the 26 drawings of other types with one (15 state, 3 c4
      among them) one is left, a C4 container diagram where two labels meet
      and Mermaid 13 has four such. An architecture's numbers are read too:
      two are not on their line, where the line has no cell for it, in
      Mermaid 13's text as well. All three are listed with their reason under
      `places`.
      `GeneratedTextTests` draws seeded sequence, ZenUML, state, flowchart and
      architecture diagrams larger than the corpus has: none may be refused or
      lose a letter. Run it after every change of a text layout. The label fix
      had refused 9 of its 40 sequences and 11 of its 40 ZenUML diagrams, which
      no corpus drawing showed; now all are drawn.
      Every line now reaches the figure it joins: 224 of 485 ends at a state's
      start or end, an actor, a circle or a parallelogram stopped 1 to 12 cells
      short. Block arrows, packet fields and notes beside a participant are
      drawn as Mermaid 13 draws them.
      A sequence or ZenUML drawing has up to 2,048 rows and 262,144 cells
      (`MermaidLimits.FitsLongText`), four times the other types: they grow with
      each message, and their layout has no search. `LongTextLimitTests` holds the
      largest drawing within it and the message that is one too many.
      A graph that does not fit 240 columns, 512 rows or 65,536 cells is laid out
      again within 512 columns, 2,048 rows and 262,144 cells
      (`MermaidLimits.MaxGraphColumns`), unless a profile's `Deadline` keeps the
      first limit. Both are asked of the drawing, which is smaller than the canvas
      it is planned on. `node refusals.mjs` in tools/mermaid-comparison finds the
      smallest generated graph of each type and shape that is refused, and
      `GraphTextLimitTests` holds those the first limit refused.
      `GraphLimitTests` does the same for flowchart, class, state and ER graphs
      right at the text size limit: drawn or refused, never an exception. The
      limit is one constant (`MermaidLimits.MaxTextRows`, `MaxTextCells`) for the
      graph layout's checks and its margin; a router grid sized from another
      number would put boxes outside its arrays.
      Time is bounded by steps, not seconds: one render has 13,000,000 search
      steps for all its layouts (`Router.RenderSteps`; 4,000,000 under a
      `SecurityProfile` with a deadline), and `GraphStepTests`
      asserts them for nested groups with crossing links at 38 to 240 columns.
- [x] **RELEASE-BLOCKING: a security profile for `MermaidDiagram.Render`.** The
      text calls (`Render`, `Parse`, `TryParse`, `MermaidBuilder.ToText`) take a
      `SecurityProfile`, and a scene carries it to whatever writes it.
      `ProfileCoverageTests` reads the table of drawing calls in docs/limits.md
      against the public API, and `ProfileMemberTests` sets each member of the
      profile alone: neither needs a new call or member to be added by hand.
- [x] A layout past a host's budget names it: `MaxVertices` is
      `TooManyVertices` (MD359), and a use case past `MaxNodes` or `MaxEdges`
      `TooManyNodes` or `TooManyEdges`; all were `LayoutFailed` with a message
      about the width. `LayoutBudgetTests` holds it, and
      `DiagnosticFormatterTests.Numbers_AreEachUsedOnce` that no two codes share
      a number. A multiplicity's place is looked for among what is near it
      (`EndObstacles`): it took nearly all the time of the slowest class diagrams.
- [x] Text of the graph types as compact as Mermaid 13's (verify-b;
      `node text-size.mjs` in tools/mermaid-comparison): over 3,948 drawings at 80
      columns and as many at 160, the columns are 17% fewer (class) to 8% more
      (use case) and the rows 6% fewer (state) to 6% more (use case). For another
      120 at each width Mermaid's text writes something and ours nothing: those
      looked at are a source with no box in it, or one ours rejects. 70 drawings of 39 sources are over 1.5 times Mermaid's rows or columns.
      The causes, one for each source: a circle drawn as a circle where Mermaid
      draws a plain box (9); a subgraph linked to itself, to one round it or
      empty, whose frame keeps more rows clear (7); a note or a long name wrapped
      where Mermaid writes one line (5); a drawing from left to right turned or
      squeezed to keep to the columns asked for (4); a label Mermaid's text leaves
      out of a small mark (3) or a drawing it leaves empty (3); a name on one line
      where Mermaid wraps it (3); an entity it loses beside a comment (2); an
      invisible link, below (2); a link that takes a way round (1).
- [x] YAML escapes in `@{ … }` (`YamlQuoted.TryEscape`, one table for front
      matter, flowchart, swimlane, agentflow and kanban): decoded, or refused
      where YAML has none, at Mermaid's position. Two rare cases still differ:
      an unknown escape inside a list value (`label: ["x\qy"]`) draws, where
      Mermaid refuses it, and an entity built with an escape
      (`"\x23quot;"`) is decoded, where Mermaid shows it.
- [x] An invisible link (`~~~`) places its boxes in text as any other link does, as
      in Mermaid 13: `A ~~~ B` from left to right draws them side by side, where
      they were one under the other. It draws nothing and no longer reports
      `NotRendered`. With a label it is routed, and a plain route shows the label
      alone and is not counted by MD331.
- [x] **Text graphs past their search steps.** No link fails a drawing any
      more: when every layout failed at one, or the 13,000,000 steps are gone,
      the graph is laid out once more (`SceneParser.LowerPlain`) with the 4 % of
      the steps held back for it (`Router.PlainSteps`), where a link without a way takes a plain route behind
      the boxes and labels it crosses (`Router.TryPlain`, MD331). Before that, a
      box has a port for each link across a frame, where the drawing still fits
      its width. A lane title without room in its top border goes in the bottom
      one or on a free row, and the routes stay: `swimlane skip` at 144 boxes
      draws with all its links routed.
      A search that takes long looks back from its goals too
      (`Router.LookBack`), so a link shut in ends early; a link takes at most eight
      times its even share (`LinkShare`); once the steps are gone no layout but the
      plain one is tried; and that one gets as many steps as the longest failed
      layout took (`Hold`), searches only while it pays (`Searches`), and is not
      repeated for its titles or its width (`OneTry`). The width asked for takes at
      most three quarters of the steps (`StartNarrow`), as a wider drawing with
      every link routed is better than one that fits with plain ones; with half,
      three graphs of 74 boxes that fit 160 columns lost theirs. Of 411 renders of
      growing graphs over 4 million steps, 35 more have every link routed, 202 have
      fewer plain links and none has more. The corpus draws the same.
- [x] **Text differences without a ruling.** Of the 20, architecture's was a fault:
      its text placed each group as one block, where 13.0.0 and our SVG have one
      grid for the whole drawing. Both use `CompassPlacer` now: of 400 random
      diagrams with groups and junctions 92 were 13.0.0's drawing to the
      character, now all are, and 132 of the corpus' 133 (the last is over 240
      columns). A `\"` in a quoted C4 argument loses its backslash in every
      output, and a treemap item with neither a name nor a value has no row. The
      others are kept, each under a ruling's name.
- [x] **Text steps of deep, dense and swimlane graphs.** All end within the
      13,000,000 steps and about two seconds. Deep and dense graphs take at most
      1,730,000. A swimlane takes them all from about 100 boxes with links back
      or 25 with every rank linked to the next: one layout costs 3,600 to 17,000
      steps a link, but six to ten are tried, each failing at a link shut in at
      its box. A width one column too narrow costs three quarters of the steps
      in the same way.
- [ ] **Fewer tries for the text of large swimlanes** (after 1.0; tried, not
      built: today's 2 seconds at 100 boxes stay). Over 268 traced renders,
      once a try has failed after 100,000 steps or more, every full drawing
      came from a placed layout or the first pass of `LayoutVariable`, but for
      one from its second pass with `EdgeRoom`. Leaving the other tries out
      keeps all 274 corpus drawings with subgraphs, but changes dense ones of
      17 to 50 boxes. Kept to more than 50 boxes with at most 2.5 links each,
      35 swimlanes of 55 to 200 boxes at three widths go from 775 to 609
      million steps (a fifth), and three with random links get 1 to 12 more plain
      links; a cap of 8 million steps before plain links
      leaves one (150 boxes, by 1 or 2), a cap of 4 million saves 37% and draws
      up to 205 more plain links. So no variant is free of losses: a try that
      stops early leaves other steps to the plain layout. Looking ahead for
      links shut in, on two drawings, saw few, one link before the search did.
- [x] **Labels on boxes under `layout: grid`.** Its work budget (60 million steps)
      ran out within our own limits, and every place then counted as free: with
      2,000 boxes and 4,000 labelled links up to 1,717 labels lay on a box, and no
      route moved off a label any more. Boxes, labels and taken ports are now looked
      up by place (`GridLayout.Walls`), with the same answers: 2 to 10 million steps
      where the walk took up to 933 million, and 30 drawings at the limits (six types,
      five shapes) are byte for byte those without a budget. At the limits 13's own
      engine gives the same routes and labels for the same graphs (random, dense, a
      hub, links to itself), labels on each other and on other links included.
      Past the budget a label or a loop stays where it is first tried, with MD340.
- [x] **The default limits under `layout: grid` stay**: 2,000 boxes and 4,000 links,
      ER and requirement 2,000 and 2,000. Two seconds is the line for a warm render.
      CPU time to arrange (the SVG text apart) with a label on every link, on a busy machine
      (first render in a new process, then the range of four warm ones):

      | Type | First | Warm, random | Warm, dense | Warm, hub |
      |---|--:|--:|--:|--:|
      | flowchart | 2.4 to 3.5 s | 0.9 to 1.5 s | 1.4 to 2.2 s | 1.6 to 2.7 s |
      | class | 2.6 to 3.4 s | 0.9 to 1.8 s | 1.3 to 2.2 s | 1.6 to 2.6 s |
      | state | 1.9 to 2.8 s | 0.8 to 1.5 s | 0.8 to 1.4 s | 1.4 to 2.2 s |
      | agentflow | 2.6 to 3.3 s | 0.8 to 1.6 s | 1.3 to 2.1 s | 1.8 to 2.8 s |
      | ER | 1.7 to 2.3 s | 0.9 to 1.7 s | 1.1 to 1.9 s | 0.6 to 1.2 s |

      More than half of a first render is code the runtime has not optimised yet; that
      is start-up, and left alone. Mermaid's own 10,000 and 5,000 took 1.6 to 3.6 s warm
      before this, so the limits are not raised. An ER diagram at its limits peaks at
      228 MB after the layout and 397 MB with its 61 million characters of SVG.
- [x] **4,000 labelled links between the same two boxes** under `layout: grid` took
      4.4 to 8 s warm, now 1.2 to 1.6, with the same bytes. Two causes, each links
      times labels or lines: a link was cut against each of 4,000 labels in one
      place, where a label within another changes nothing and is now left out
      (`LabelGrid.Within`; tidy-tree goes from about 3 to 0.5 s by it, layered spreads its
      labels and gains nothing), and a route search followed each run to
      the end of the drawing, 169 million crossings, where 6 million do as no turn or
      goal lies further on. Mermaid's two million route states are the same ones.
- [x] **The grid's route search** (class diagrams of generated-types 50 and 358):
      0.7 and 0.75 to 0.8 s of CPU, under the two seconds, so it stays as it is.
      It expands the same states as Mermaid 13's; states kept together and a flatter heap
      gave the same bytes and no measurable gain.
      Tried and left out: a more direct search past part of the
      steps (saves some, loses others); an estimate that counts the turns still to
      make (the state diagram of `many-steps-state.txt` is then refused at 120
      columns). Worth another look: after 2,048 steps, looking back
      from a goal that is shut in ends most failing searches early (a requirement
      diagram from 5.0 to 0.3 million steps, a state diagram from 11.7 to 1.5),
      but a class diagram with seven labelled links between each pair is then
      refused at four of five widths: a label finds no room on its route, where
      the straight route had some.
- [ ] **After 1.0: math and the hand-drawn look** (owner, 2026-12-24: "leave
      math and handdrawn out of 1.0 ... focus on what we do support for now
      and lets get that up to matching mermaid13"). In 1.0 a formula is shown
      as written with `MathNotRendered`, and `look: handDrawn` draws the plain
      diagram with `LookRemoved`, as Mermaid 13 does without the two plugins.
      - Math: `lane/math` (kept, at 6c89a2e3) has the design,
        docs/math-design.md: our own TeX parser and box layout, no package
        reference. The MathJax TeX font's outlines are cubic, not quadratic
        as the design says (about 152,500 points, 1,999 distinct paths); the
        packed size is not measured, stop at 1 MB. They are SIL OFL 1.1
        (build script and name table; package.json says Apache-2.0), and
        anything from `@mathjax/src` is Apache-2.0: `LICENSE.MathJax.txt`
        carries both, and the owner confirms before glyph data lands.
      - Hand-drawn: `@mermaid-js/plugin-hand-drawn` over roughjs (MIT):
        `handDrawn`, `handDrawnSeed`, `look: handDrawn`. After the dash
        arrays, which change the same code.
- [x] Full CSS dash arrays (`stroke-dasharray` with more than two lengths):
      done on `lane/dashes`. One `StrokePattern` (any even number of lengths
      and `stroke-dashoffset`) from the parser to the SVG writer, the PNG
      painter and sixel; a longer list is kept beside the scene's points, so
      `PixelCommand` stays 44 bytes. 13.0.0's rules (core/src/svg/
      declarations.ts `dash`): spaces or commas, at most 32 lengths in its
      units, an odd list repeated, all zeros or a negative length solid; a
      flowchart classDef's `\,` is a comma, a backslash elsewhere drops the
      value; ER and requirement styles keep their lengths apart, where
      13.0.0 joins them (`10 3` is 103): deliberate.
      Drawn in flowchart, swimlane, state, class, ER, requirement, block,
      JSON, treemap and use case. `%` is of the drawing's diagonal over the
      root of 2, as in SVG; `vw` and `vh` are of the drawing itself
      (deliberate). An offset alone moves the dashes a line has of its own.
- [x] Gitgraph inks (lane/gitgraph-neo): a branch name keeps 13's ink from 3
      to 1 (black or white in classic-dark 2, 3, 6, 7 and forest 0, 3), and
      commit ids, their boxes and the highlights' outer squares have 13's
      colours. Left: `ThemeVariables.Adjust` rounds to bytes at every step
      where 13 carries HSL to the end, so a colour made in two or more steps
      can be 1 to 3 per channel off. No one helper is at fault (about 130
      calls); `VennAdjust` and `InverseOf` do whole chains where it was
      measured.
- [x] Requirement and element of one name (lane/gitgraph-neo): statements
      reach the requirement, with 13's warning. The same question checked
      against 13.0.0 and alike: flowchart, swimlane and agentflow (a node
      named as a subgraph, lane or flow), class (namespace), state
      (composite), block (composite), C4 (element, boundary), ER, kanban
      and sequence (box); architecture and use case refuse it in both.
- [x] Dash caps (lane/gitgraph-neo): a pattern carries its cap
      (StrokePattern.Cap, two free PixelCommand flag bits, so the command
      stays 44 B); SVG writes it, the painter draws round, square and butt
      from the same data. Flowchart and agentflow edges with a pattern end
      as 13.0.0's render/render.ts edgeLine caps them (round in the edges'
      group, butt on a dotted edge) and `stroke-linecap` in a linkStyle is
      read (butt, round, square; it was reported).
- [x] Animated edges (lane/gitgraph-neo): flowchart and agentflow edges
      with `animate: true` or `animation: fast|slow` draw 13.0.0's 9 5
      with round caps (shared/src/svg/document.ts ANIMATED_DASH) in place
      of their own, a dotted arrow's or a linkStyle's pattern; SVG moves it
      with 13.0.0's SMIL `<animate>` of stroke-dashoffset 900 to 0 (20 s,
      50 s slow; no script or keyframes), PNG, sixel and text draw it still.
      The seconds ride in the pattern (StrokePattern.AnimationSeconds, the
      last free PixelCommand flag bit and one float after its lengths).
- [x] Frame shadows (lane/gitgraph-neo). 13.0.0 probe (gitneo frames,
      nested two deep, themes default, dark, forest, redux, neo, neo-dark,
      classic). The frame's rect carries var(--_ds) at every depth:

      | Type | Frame shadow | Themes |
      | --- | --- | --- |
      | flowchart subgraph | yes, every depth | all but forest and classic |
      | state composite (outer rect) | yes, every depth | same |
      | class namespace | yes | same |
      | ER subgraph | yes, every depth | same |
      | block composite | yes, every depth | same |
      | agentflow flow | yes, every depth (fill none: the stroke's shadow) | same |
      | use case boundary, C4 boundary, architecture group, swimlane lane | no | none |

      --_ds is 4px 4px 0 at 0.06 (black; white in dark),
      0 1px 2px black 0.25 in neo, 1px 2px 2px #b9b9b9 0.2 in neo dark; none
      in forest and classic, or under dropShadow: none. Drawn through the
      shared shadow path (GraphDrawing), in SVG as the filter and in PNG
      and sixel as the offset shape. Every shadow decision reads the
      theme's token (CastsShadow), not ReduxColorSlots: class and ER boxes,
      class notes and mindmap nodes now cast it in redux and neo as 13.0.0
      does; agentflow frames (fill none) cast their stroke's shadow in every
      theme with one, and agentflow neo nodes take the theme's filter in
      place of their own four-polygon shadow.
- [x] Dashes per type (lane/gitgraph-neo). 13.0.0 probe (gitneo dt, 12
      themes: no dash depends on the theme), and what Diagramma drew
      (modern/classic themes):

      | Line | 13.0.0 | Before |
      | --- | --- | --- |
      | flowchart, dotted | 2 2 butt | 4 7 / 2 3.5 round |
      | flowchart, an author's pattern | round, butt on a dotted edge, or the author's cap | same |
      | agentflow, dotted | 2 2 butt | same |
      | block, dotted | 2 2 butt | 4 7 / 2 3.5 round |
      | class `..` | 3 3 butt | same |
      | class note line | 2 2 butt | 3 3 butt |
      | ER, non-identifying | 8 8 butt | 4 7 / 2 3.5 round |
      | state note line | 5 5 butt | 4 7 / 2 3.5 round |
      | state regions' divider | 10 10 butt | 8 6 butt |
      | requirement | 10 7 butt | same |
      | architecture, C4, gitgraph, journey, sequence, timeline, wardley, zenuml | | same |

      At scale 1 and 2 the PNG's 2 2 dashes are the pixels Edge draws from
      13.0.0's SVG, not grey.
- [x] Agentflow widths and edge ends (lane/gitgraph-neo): agentflow
      recorded its widths as CSS pixels, which came out 1.25 times too
      wide; it now records them as the flowchart does (LinePixel). Its
      heads, a swimlane's and a block's take the theme's arrowhead
      variables, and `o` and `x` ends the circle and cross ones
      (HeadTokens). Lines, outlines, heads and gaps equal 13.0.0's in
      classic and default (gitneo hd, ed.mjs); state and class heads were
      equal already.
- [x] Flowchart shapes against 13.0.0 (lane/gitgraph-neo): all 55 shapes in
      default and classic with a short and a long label have 13.0.0's view,
      and the solid symbols its radii, inks and outlines in 12 themes
      (gitneo shp, sym). Fixed: the bang's spikes, the radius of `( )`, and
      `f-circ`, `fr-circ` and `fork`.
- [x] Mindmap's bangs and clouds (lane/gitgraph-neo): 13.0.0's arcs, sizes
      and label places (diagram-mindmap layout/outline.ts and prepare.ts,
      shared/src/shapes/outline.ts), with an icon and at `mindmap.padding`
      0, 1, 2 and 10 (gitneo mb). Lines still run to our point on the
      outline, up to 7 px into 13.0.0's box where it is not the middle.
- [x] Swimlane and use case dashes (lane/gitgraph-neo): swimlane edges take
      the flowchart's pattern (EdgePattern), use case relations theirs from
      their style and metadata (UsecaseLowering.Relation), both with the
      author's dashes, offset and cap and 13.0.0's animation. Dotted swimlane
      edges are 2 2 butt, a use case's include, extend and note lines 3 3
      butt (render/metrics.ts dash). Probes: gitneo ucd and dt.
- [x] Gitgraph neo colours and LR view sizes (lane/gitgraph-neo): the
      redux and neo themes have their own git palettes (develop #9b9bbf
      under neo), a plain branch's name is in nodeBorder (render/paint.ts
      laneOf), and LR follows layout/labels.ts and layout.ts drawnBounds
      (neo 203x136 -> 220x146, default 222x143 -> 223x152, forest
      210x137 -> 226x147, the theme probe 767x790), pinned in GitTests.
      The neo label boxes are outlined in the theme's gradient
      (render/paint.ts boxOutline), and label boxes (and tags, with the node
      colours) cast the theme's drop shadow outside the classic family
      (boxFilter, tag.filter), as SVG filters and drawn in PNG.
      An authored `strokeWidth` sets the branch lines, and outside the
      classic family the label boxes and the reverse cross. The classic
      family's branch names are in 13.0.0's gitBranchLabel where it reads
      (4.5 to 1), else black or white (one deliberate row), and a
      highlight's square is its gitInv, each authored slot read.
- [ ] Parked (large or outside the library): the ELK and TALA layout
      plugins (they warn and draw the default layout, as Mermaid does without
      them), the language service.

## Benchmarks against Mermaid 13 and .NET alternatives (owner, 2026-12-22)

Done on `lane/benchmarks`: `tools/benchmarks` (recipe in its README) and the first report,
`docs/internal/benchmarks/benchmarks-2026-12-22.md` (Diagramma at `192af70f`, feat `5964be41`; competitors from the same quiet-machine
run). Naiad is excluded: its 2.4.1 build requires a SponsorCheck licence, sponsor or exemption declaration (SC021).
`browser-wasm` AOT is not measured, because the wasm-tools workload needs a machine-wide, elevated install; the
interpreted `browser-wasm` build and NetWasm 0.17.1 are measured instead.

- [x] A committed, repeatable benchmark comparing Diagramma with Mermaid 13
      (Node, and a headless browser where the work is browser-only) and with
      the .NET libraries that render or parse Mermaid. Three axes:
      **support**, meaning which types and features each one parses and
      draws, scored on the same corpus; **speed**, meaning parse, layout and
      SVG/PNG time, cold and warm; and **memory**, meaning allocated bytes
      and peak working set. Typical inputs come from the docs corpus and
      worst cases from the profiling generators at each tool's caps.
- [x] One recipe and script under `tools/`, reusing the profiling kit
      (`tools/profiling`) and the owner's local benchmark setup.
      Pinned versions, a quiet-machine rule, best of N, and a results table
      in `docs/` with each tool's version and licence.
- [x] Confirmed list (owner, 2026-12-22), each pinned at its latest version
      when the run starts and kept out of `src/Diagramma` (no external
      dependencies in the library): Mermaider, ChartForgeX.Mermaid and
      Naiad (.NET); Mermaid 13.0.0 in Node and in headless Chrome
      (reference); mermaid-cli (wrapper); merman and mmdr (Rust), go-mermaid
      (Go), plus every native .NET renderer the survey found:
      Meziantou.Framework.Mermaid and DemaConsulting.CanvasNet.Mermaid too.
      Optional: pele, beautiful-mermaid. Each .NET competitor runs the same
      way Diagramma does: JIT, Native AOT where it trims cleanly, and
      `browser-wasm` where it builds, so every .NET row is like for like.
- [ ] Diagramma itself in three builds: JIT, Native AOT, and .NET WASM
      (`browser-wasm`, AOT and interpreted) run in the same headless Chrome
      as Mermaid, so the in-browser comparison is like for like. Include
      payload size (download, compressed) and start-up time beside
      per-render speed and memory; compare with merman's WASM build where it
      has one. Doubles as groundwork for the parked live editor. Done except
      `browser-wasm` AOT (wasm-tools workload not installed); NetWasm 0.17.1
      added as a second wasm build.
- [ ] FrankenMermaid (owner, 2026-12-24: "bench against" it, "in the future
      as well"): https://github.com/Dicklesworthstone/frankenmermaid, Rust
      with a WASM build, 0.7.0 on that date; its README names 32 diagram
      types, SVG, PNG and terminal output, and a command line. Agents must not
      clone or run it (one copy was fetched to read the README and licence,
      then deleted): its licence is MIT with a rider that grants no
      rights to OpenAI, Anthropic or anyone acting for them, and counts
      benchmarking, testing and analysing as use. So either its author gives
      written permission first, or the owner runs it by hand, after reading
      the licence, on the same sources and machine as the other tools, and
      the results table takes the measured numbers alone. Never copy or port
      from it.
- [x] Survey which .NET alternatives exist (builders that only emit text,
      wrappers that shell out to Node or a browser, native renderers) and
      compare each only on what it claims to do.

## Security and hardening (owner, 2026-12-22)

Audit: `tools/security/audit-2026-12-22.md` (14 findings, each with its
status). Done on `lane/security-1`: the 3 crashes the audit found and 2 more the
fuzzing found, `TryRenderPng`/`CanRasterize` with `RasterTooLarge` (MD370),
per-key ranges for configuration numbers, `SceneLink.TryGetSafeUrl`, format
characters percent-encoded in kept links, one cell-text gate for C0, DEL and C1,
and at most 1,000 diagnostics (`TooManyDiagnostics`, MD371).

- [x] Threat model and audit of every path from diagram text and host
      input to output: XML/attribute escaping in SVG, link and `href`
      schemes per security level, CSS through `style`/`classDef`/theme
      variables, entity and escape decoding, image and icon resolvers,
      front matter and `%%{init}%%`, regex and backtracking costs, resource
      limits (time, memory, raster size, output size), terminal escape
      sequences in text output, and exceptions on hostile input.
- [x] Always on, whatever the cost: output that cannot break out of its
      context (escaped text and attributes, no script, no event handlers,
      no external references unless the host allows them) and no crash or
      hang on any input.
- [x] An optional hardening mode for untrusted input, off by default when
      it costs time: for example an allowlist of CSS properties and values,
      no links, tighter limits, and stripped control characters. Measure its
      cost against the default path. Built on `lane/security-2`:
      `SecurityProfile` (Standard, Strict, Stricter) on
      `PixelLayoutOptions.Security` and `ImageOptions.Security`, documented in
      `docs/limits.md`; Standard is the default and draws the same bytes. Its
      measured cost is in the audit's section 3.
- [x] Fuzzing of parsers and lowerings (SharpFuzz or a corpus-mutation
      harness) with crash, hang and escaping oracles, run as a long
      campaign beside the other lanes. The in-process harness is
      `CorpusMutationFuzzTests` (`Category=Fuzz`, 300 cases in the default
      run, `DIAGRAMMA_FUZZ_SECONDS` for a campaign). `tools/fuzz` holds the
      SharpFuzz entry point; `tools/fuzz/README.md` has the driver's
      provenance and the commands. Its first campaign (lane/security-2, image
      labels on, 2 workers, 65 min, 1,074,628 inputs) found nothing.

## Config keys Mermaid 13 reads that we ignore (config-keys, 2026-12-22)

- [x] Triage `tools/mermaid-comparison/config-key-gaps.txt` (config-gaps,
      2026-12-22): each key rendered by Mermaid 13 with and without it and
      its package searched for a read. 172 inert, 59 read, 4 irrelevant
      (JS-only), 10 per-section `layout` already done by engine-gaps.
- [x] Per-section `theme` for the twenty types that lacked it (c4-beta
      chains through `c4`), pinned by ScopedDiagramThemeTests.
- [x] Fifteen of them (config-gaps-2, 2026-12-22), pinned against Mermaid's
      measured change by ConfigGapKeyTests: timeline
      `leftMargin`/`padding`/`disableMulticolor`; class, state, ER and
      gitGraph `titleTopMargin`; class `nodeSpacing`/`rankSpacing`; ER
      `wrappingWidth`; gitGraph `diagramPadding`; usecase
      `wrappingWidth`/`nodeSpacing`/font families.
- [ ] The read keys still OPEN in the table, each with its read site
      and probe. Done (config-3, 2026-12-23): railroad's eleven colour keys
      (RailroadThemeTests); agentflow `curve` (linkStyle, `agentflow.curve`,
      `curve`, never `flowchart.curve`; step and rounded keep the right-angle
      route) and eventmodeling `curve` (Mermaid's `routePath`, path-identical
      for six curves); railroad `fontSize`/`fontFamily`; `markdownAutoWrap`
      (flowchart pixel and text); all pinned by ConfigGapKeyTests.
      `flowchart.stepDuration` is inert in a still drawing (only the
      animation's `dur`). `treeView.defaultIconPack` names the pack the
      host icon resolver is asked for (`pack:name`). `venn.useDebugLayout` draws the text
      areas' inner circles and cells. Still OPEN, 2: `ascii.padding`/`ascii.maxWidth` (not
      shared-layer keys: every type's text layout reads them, so they belong
      to the cell lowerings). `swimlane.ignoreCrossLaneEdges` and
      `automaticLaneOrdering` are read (SwimlaneSyntaxRowTests), and
      `optimizeRanksByCrossings` is inert in 13.0.0. With an eventmodeling curve set, line hops are not drawn on
      the curved relations.
- [x] `CONFIG_UNSAFE_VALUE` (MD355), `THEME_VARIABLE_DROPPED` (MD356), keys
      under list items (`flowchart.0.bogus`, MD351/MD352), and
      `ARCHITECTURE_SETTINGS_IGNORED` (MD357) on the inert fcose keys,
      `fontSize` and `useWidth` (config-3, 2026-12-23), compared with Mermaid
      13 by ConfigKeyWarningTests over 22 new probes. Unsafe values and dropped
      colour functions are no longer applied; a valid `treemap.valueFormat`
      keeps its `<`/`>` alignment by owner ruling (deliberate-differences.json,
      "Accepted input"). Keys under YAML block list items (`- key: value`,
      also in an item's deeper lines) are checked as `flowchart.0.key`, and no
      longer read as options of the list's own section. Left: the theme
      layer's own `THEME_VARIABLE_DROPPED` (core/src/theme/theme.ts, a known
      variable whose value its kind refuses, such as `ff0000`); and theme
      variables Mermaid blanks without a warning (any character outside
      letters, digits, blanks and `"#%(),.;`, such as a hyphen in a font name).

- [x] **Generated settings** (`generated-config.mjs`; `--each` draws every key alone, 23,612 sources in about three minutes: 22,987
      show no difference, 625 a ruled one and none an open one, from 2,604 open at first). Both sides measure text with the same
      tables, and "effect" is what is drawn, not what is written. A ruling is matched by type, key, value and kind of finding
      (`rulings` in the tool), so another difference in the same key shows. The largest group ruled is sizes of 0 to 3 px, below 0
      or empty, where Mermaid 13 draws labels over each other or outside the frame ("sizes with no room for their own parts").
      Several settings at once (2026-12-25): with `--places` the settings stand in front matter and a directive, or in two
      directives, one in three in both with two values. A setting that a ruling explains is taken out and the rest judged again.
      Ten seeds before the fixes (32 to 41, 14,800 sources) showed 317 findings, and ten after them (42 to 51) 43: 18 in one place
      and 25 in two. A second count of the same ten seeds gave 56, and
      51 after the use case's palette was taken away from themes that have none. Left, worst first: `rowOdd`, `rowEven` and
      `primaryTextColor` under a dark or classic theme (er, ZenUML), an outline of journey faces (`journey.height: 25`, 2 px), `fontWeight` in a git graph,
      an ink or a stroke that is `none`, the xychart palette written twice (Mermaid 13 keeps the first), and single cases.
- [ ] **Theme variables under a named theme** (2026-12-25): `generated-config.mjs --themes` sets each colour variable a type reads to
      `#336699` under each of 13 themes and compares with the same diagram in that theme: 10,751 sources (the 636 of 20,000 that stood
      here came from a list that is gone). 421 differed at first and 48 do now; 434 are ruled. Closed: gantt bars, outlines and
      bands from `primaryColor`, `primaryBorderColor` and `guideLineColor`, entity rows in the dark, neo and redux themes, a use case's
      actor, a participant's fill, border and lifeline from `mainBkg`, `nodeBorder` and `actorBorder`, the ink of notes and class
      text, the title strip of a composite state, C4's `c4ElementAltTextColor`. 154 were a ruling the tool did not know there (JSON's
      slots, venn circles). Left, worst first: gantt 11 (`primaryColor` in neo-dark and redux-dark, a band from `textColor` in the dark
      themes), c4 10 (the ink of a relation's label), state 4 (a line in
      neo and neo-dark, one the tool cannot tell from the ruling because white stands in a note already, and the title band of the classic theme, which `mainBkg` leaves alone in Mermaid 13; the text on an author's dark
      box or band turns light in the classic themes and is ruled), git graph 4 (the commit label of classic-dark, `textColor` in neo), timeline 4, sequence 3, two each in flowchart,
      journey, requirement and treemap, one each in er, class, swimlane and venn.

- [ ] **PNG beside SVG (owner, 2026-12-23: "We should not only compare svg but also png perf and correctness
      and memory and time etc like we do svg").** Exists now, on `lane/png-bench`: `tools/benchmarks/png.mjs`
      (`perf`, `guard`), `Compare bench-png` (`PngBenchmark` per engine with a PNG path, `PngSplitBenchmark` for
      Diagramma's arrange / rasterise / encode split), `Compare outputs`, `probe-<engine> --png`, the PNG tables in
      `report.mjs`, and the engine list with its evidence in `tools/benchmarks/README.md` (PNG: Diagramma,
      ChartForgeX, CanvasNet, mermaid-cli, mmdr, merman, go-mermaid, and Mermaid 13 through a browser screenshot;
      none: Mermaider, Meziantou). Every PNG row carries its pixel size, file size and a "draws the diagram" guard
      (drawn pixels for PNG, label words for SVG). A first indicative run is in `docs/internal/benchmarks/benchmarks-2026-12-22.md`
      ("PNG: indicative, shared Linux container"). Left: the dated run on the quiet Windows machine with the
      Native AOT probes and the three native CLIs (their releases cannot be downloaded in the cloud container);
      the Windows paths of `png.mjs` (`Compare exec`, the CIM memory read) have not run anywhere yet; the SVG label
      guard runs over the perf inputs only, not the support corpus.

## Fastest and most correct (owner, 2026-12-22)

Goal: the fastest and most correct Mermaid implementation available. Every
benchmark row another renderer wins is proof it can be done faster, and is a
perf task; output stays byte-identical and Mermaid 13's meaning wins over
speed.

- [ ] **PNG correctness and PNG speed (owner, 2026-12-23).** Correctness: `tools/mermaid-comparison/png-check.mjs`
      compares each PNG with its own SVG as Chromium draws it (5566 cases, about a minute; 48 known in
      `png-check-baseline.json` at first). It found no SVG writer bug and three PNG painter gaps. (1) is fixed
      (`StrokeDashes`, the reuse item above: 31 cases left the known list); (2) and (3) are fixed by `lane/png-perf`
      (invisible characters draw nothing, box drawing is stroked from `BoxGlyph`), which removed three more:
      (1) a dashed rectangle outline starts its dash pattern at another point than the SVG `<rect>` does (29 c4
      cases, one flowchart, one json); the SVG writes one `<rect stroke-dasharray>` and lets the browser walk it,
      the painter builds its own outline polyline, so this is two code paths for one shape and a reuse candidate
      under "reuse as much as possible between svg, png and sixel generation" (owner, 2026-12-23); (2) U+2028 and
      U+2029 are drawn as the missing-glyph box where a browser draws nothing (journey, radar, packet, requirement,
      timeline, treemap, treeview titles and labels); (3) box-drawing characters (U+2500) have no glyph in the
      embedded font and draw as a box, like emoji, which is the documented gap. (2) and (3) are fixed on
      `lane/png-perf`: spaces, controls, format characters and the two separators draw nothing, and the whole Box
      Drawing block is drawn from `BoxGlyph`, the arms table `CellCanvas.GlyphStrokes` reads too. What is left of
      (2) is layout: our text measure gives U+2028/U+2029 a width a browser does not, so text after one sits
      further right (journey, timeline, treemap, treeview cases stay known for it). Speed: the indicative PNG table
      lists the leads (tall narrow rasters, the encoder's share, allocation per PNG); see
      `docs/internal/benchmarks/benchmarks-2026-12-22.md`. Left: the dash phase (1); the separators' measured width; PNG speed (parked, below); `png-check` at scale 2 and on the dark theme. Its 9 known differences were looked at again on 2026-12-25 and none is the painter's: 6 are characters the embedded font lacks (5 emoji, 1 emoji and Chinese), 1 is U+2028, which this Chromium gives a blank's room, and 2 are the soft edges of a large title.
- [ ] `state-large`: Mermaider 5.67 ms against our 54.1 ms (10×). Ghost,
      hot-paths-4. Done in the lane, not yet on feat: the drop-shadow filter below,
      the arc cache and pooled SVG chunks bring it to 32.3–33.0 ms against
      Mermaider's 6.0–6.7 ms (about 5×), 73.8 → 48.7 MB allocated (BenchmarkDotNet
      in process, interleaved, load 17–44%). AotCheck: drawn D33F924A96BDC0733D26F229
      (unchanged: the fixtures draw on the classic host, which has no shadow), built
      8DECE1286DD22BB1964DFCA2 (was FDF81E4D4E2F1A4B65B24D1A: the builders' `ToSvg`
      draws on the Mermaid 13 host, whose shadow is now a filter).
      The gap is mostly output size: each state's shadow is a 36-point offset polygon
      plus separate fill and stroke rects (7.95 MB SVG). Owner ruling 2026-12-22:
      follow Mermaid 13 and write the shadow as its `drop-shadow(…)` filter on the
      shape in SVG, merge fill and stroke, and keep the drawn shadow for PNG, text and
      `IGeometrySink`. SVG bytes change for shadowed types; PNG stays identical.
      Lane hot-paths-5: most of what was left was garbage collection: the scene
      builder's lists doubled as 8,515 states drew and were then copied, every
      array on the large-object heap, so each render ran a gen2 collection. The
      builder now reserves its room and the scene keeps its arrays: 48.6 → 23.5 MB,
      BenchmarkDotNet 35.6–36.6 → 25.2–29.9 ms against Mermaider 5.7–7.7 ms
      (gen2 1,250–2,125 → 500–562 per 1,000 renders; load 11–100%). Byte-identical.
      Left (about 4×): parsing (~3 ms, a keyword check per word of each line), the
      per-state `Box`, `PixelText` and outline arrays (~10 MB), the rounded
      outlines' arcs (~3 ms), and the 2.8 MB SVG string.
      Lane hot-paths-6: the parser's keyword checks go by the token's first letter
      (parse 2.8–3.0 → 2.4–2.5 ms, best of 40 on one core). What is left is mostly
      garbage collection: about 0.57 gen2 collections a render, from the large-object
      arrays the scene keeps (commands 3.0 MB, points 2.4 MB) and the 5.6 MB SVG
      string; best-of wall is 17–18 ms against a 50–57 ms mean.
- [x] No LINQ where it draws (lane hot-paths-7): hot-paths-6's swimlane flake
      came from LINQ boxing a list enumerator that tier-1 code sometimes kept off
      the heap. The library has no implicit `System.Linq` using; layout, rendering,
      charts and the flowchart, class, sequence, block, architecture and C4
      lowerings loop (Layout's `Folds` keeps Enumerable's results), and
      `SourceConventionTests.Source_UsesNoLinqWhereItDraws` bans LINQ and
      `IEnumerable<` there, 8 files excepted (theme palettes, a parser's character
      set and agentflow's palette and diagnostics, built once; two enumerable
      lists; a schedule's tick iterator). `JitTieringAllocationTests`: flowchart,
      class, state and sequence arrange and SVG allocate the same over 96 rounds.
      Left with LINQ, once a document: 35 files (theme and config readers, the
      builders, the other types' lowerings). Byte-identical.
- [x] Block edges on one track (`BlockLowering.Pixels.cs` `Outside`, `Shorten`). A link that finds no way between the blocks runs
      outside them all, and every such link took the same track; those of the same block now start further along its side and
      run further out, a link that already comes round its block goes straight on to its track, and a block's loops take its four
      corners in turn. Over 150 generated sources and 60 with parallel links: identical lines 16 to 0 and 169 to 36,
      shared tracks 299 to 194 and 1,675 to 836, bends 1,901 to 1,829 and 3,222 to 2,936, crossings 424 to 425 and 941 to 945
      (lines that lay on each other now cross where they part). 13's own 124 sources are drawn as
      before. 13 draws parallel links on one line, on purpose (`layout.spec.ts` "overlaps parallel edges, as v12");
      not copied (deliberate-differences.json, "block edges"). Left: links in an 8 px gutter
      cross their arrowheads, for the gutter has 13's width.
- [x] A block drawing holds the heads of its links (`PixelRouter.HeadBounds`): its size counted the lines and not their heads, so
      the head of a loop, or of a link round the outside, left the canvas in 52 of 334 sources (one of 13's 124). Only those
      drawings change. 13 counts the points alone too (`layout.ts` `boundsOf`), but its loops stand far enough out.
- [x] Block drawings past 2^23 px are refused with their size (`MermaidLimits.Oversized`), before their links are routed; event
      modeling and JSON tests want larger ones drawn, so other types have no such limit. 32 nested
      blocks with 20 links hung: `PixelRouter`'s 8 px buckets ran past `int.MaxValue` inside one counted step, so the search
      budget could not end it. Loops that step by pixels now end whatever the numbers are (`Bucket`, `Near`, a block's tag and
      outside track, `PushAlong`); the others in Layout count turns, powers of ten or a clamped grid. Only block doubles its
      width per level: state, flowchart, compass, C4, architecture, treemap and JSON grow in step with depth
      (at most 52,000 px at 100 levels). `HugeDrawingTests`.
- [x] Links between a group and its own member as in 13 (`compound-state.ts` `addPort`, `compound-place.ts` `fitLevel`,
      `compound-own.ts` `underTopTitle`, `placeOwnEdges`): one out to the group goes on with the ranks to its last side, where it
      ran back round the content to the first; one that meets the top has 20 px to start in, below the title only when it would run
      through it. Their ports do not count for ordering across groups (`budgetPorts`). Of 200 random diagrams with such links 34 were
      13's and 178 are now, none crosses more, bends more or runs closer than 13's; the corpus and the 400 have none. Left ours: labelled ones (13 stacks all labels beside the
      last line, whichever they belong to, and turns every line to the top) and a state's line, which touches the header's rule.
- [x] A refused diagram is told its limit (`Cap` in `Mermaid/Diagrams`): the cap in force, the option where a host can raise it, and the
      diagram's own number where it is known without counting on. Only texts change: 4,809 diagnostics of 388 sources under nine sets of
      limits, and of a source per type past its fixed caps, have the same code, place and severity as before. The text is made when the
      diagnostic is added, and kept for the next draw of the same document. Left with their own text: JSON's two (they say more),
      `StyleLimitExceeded` (the style table knows its cap, the 25 places that report it do not) and a stack that runs out.
- [x] A block's link to itself has room for its head (`Loop` in `BlockLowering.Pixels`): its track ran 4 px from the block and the
      line turned back behind a 10.5 px head. 13 draws a curve over the top right corner whose head covers the neighbour
      (`layout.ts` `loopGeometry`); not followed. In 13's 8 px gutter and in a tight group it stays as near as before. A fifth
      loop takes a used corner again. Of 334 sources 140 change, all with a loop; crossings 181 to 186, shared runs 129 to 105.
- [x] Nested blocks, JSON and YAML ask for stack before they go a level deeper, in the parsers, the layout and the drawing, as the
      other types do (`DeepNestingTests`, now also with a source that is read on a large stack and drawn on a small one, under each
      layout engine). A level of blocks takes less stack than before, so 256 KB draw 40 of them.
- [x] Block at Mermaid's caps: 10,000 blocks, 5,000 edges, 100 levels (were 1,000, 250 and 32). The time went into tests of each
      line and tag against every block (`Covers`, `Crosses`: now `Collect` and `Reaching`, blocks sorted from the top) and of each
      gutter against every child (`GuttersOf`, kept per composite); 1,000 blocks with 5,000 labelled edges took 21.6 s. What is
      left is the counted search (`SearchWork`), whose share is the usual one past 250 edges. Best of 3, warm, Release, on a
      machine busy with other work: 10,000 blocks and 5,000 edges take 1.0 s at most (labelled; chain 0.1, parallel 0.5, hub, random
      and far 0.6), 1,000 blocks with 5,000 labelled edges 1.1. The slowest is 1,000 blocks 12 levels deep with 250 edges, 2.0 s
      with twice the share. A level with two members or more doubles the width or the height, as in 13, so about 15 such levels are
      refused by size; 100 levels of one block each take 0.5 s with 9,800 blocks. Drawings under the old caps are unchanged.
- [ ] Generated worst cases at Mermaid's caps (lane hot-paths-7, in part): block
      and architecture route search with a heap that keeps PriorityQueue's order
      (`gen/block/nested` arrange 784 → 712 ms, best of 7 on one core). Left:
      the A* search still explores most of the grid for each of block/nested's
      250 edges (its states, not their cost, are the time, and fewer states would
      change which of two equal routes wins); its PNG strokes each route row by
      row (about 250 ms); the grid engine's lattice, C4 labels, ZenUML and
      sequence `deep`.
- [ ] `state-large` against Mermaider (lane hot-paths-8): a graph box drawn as a
      rectangle or ellipse keeps its outline, its hit area and its drop shadow as
      the shape (`ShapeOutline`, `FillShadowShape`) until an edge, a hit test or
      a raster needs the points (arrange 19.0 → 14.5 MB, 29.4 → 21.4 ms best of
      9 on one core). Byte-identical. Left: `GraphLayout.Node` and the box per
      state (lowering-owned), the recorded commands (72 bytes now, four a
      state), the parser's text buffers and the 5.6 MB SVG string itself.
- [ ] Generated worst cases at Mermaid's caps (lane hot-paths-8, in part): a
      filled outline's row that each sample crosses twice blends its shared whole
      pixels as one run outside the coverage buffer (`gen/zenuml/deep` PNG 1,915
      → 1,183 ms best of 3 on one core). Left: `gen/sequence/deep` PNG (a long
      Bézier stroked row by row, about 1 s), the grid lattice, C4 labels and
      architecture compass `TryRoute`. A pie reserves its commands and ring
      points, and a recorded command is 72 bytes, not 88.
- [ ] Generated worst cases at Mermaid's caps (lane hot-paths-9, in part): the
      grid engine lays a diagram out once where the wide-diagram retry gives it
      the same input (10,000 random classes with 5,000 relations: arrange 1,967
      → 1,343 ms, 169 → 109 MB; flowchart 10,000 / 5,000 random 1,231 → 626 ms,
      best of 3 on one core), and its route search reads a direction's arrays
      once per run and the goals only on a goal crossing (1,144 → 710 ms a pass).
      C4's label placer reads its grids' cells as runs (5,000 random relations
      among 10,000 elements, cap raised to measure: 11,498 → 2,855 ms).
      Architecture's compass routes test each stretch against the obstacles in its
      cells only (10,000 services, 5,000 random edges, cap raised: 2,275 → 910 ms).
      Byte-identical.
- [x] `themeVariables.dropShadow` (lane hot-paths-5): a document's `none` takes
      the shadow away from flowchart, state, class, ER, mindmap and block. Probed
      on mermaid 13.0.0: a document's own `drop-shadow(…)` (init or front matter,
      valid or not) leaves the SVG byte-identical to the theme default; only the
      site configuration reaches `--_ds`. Diagramma keeps the default too, so PNG
      and cells need no custom offset. Sequence, timeline, requirement and
      JSON too since.
- [ ] Meziantou's wins (warm JIT, ms): `pie-medium` 0.02 vs 0.09,
      `bench-pie-10` 0.03 vs 0.06, `sequence-medium` 0.04 vs 0.20,
      `mindmap-medium` 0.03 vs 0.04, `gantt-medium` 0.07 vs 0.08; and
      allocations on pie (65 vs 108 KiB). Local lane perf-small.
      Lane perf-small (Linux re-measure, µs, Diagramma vs Meziantou):
      sequence 27 vs 39, mindmap 24 vs 26, gantt 25 vs 35 now win;
      `pie-medium` 39 vs 18 (we draw the donut as polygon rings) and
      `bench-pie-10` 36 vs 32 still lose. Done: configuration read once
      per parse, derived themes kept, one sincos per ring angle, the
      donut's hit area taken from its ring, SVG numbers without a
      formatter, the SVG buffer reused. Left: the pie's hit areas,
      `PixelSceneBuilder` list growth, the first YAML read.
      Lane perf-small-2 (same machine, shared, min of 4 runs, µs and
      bytes a render, Diagramma vs Meziantou): `bench-pie-10` 42 → 20.5
      vs 31 (53.2 → 41.4 KB) now wins; `pie-medium` 34 → 29.3 vs 27.0
      (54.8 → 48.3 KB) still loses by about 2 µs; `sequence-medium` 27.8
      vs 41 and `er-medium` 27.4 vs 49 win. Done: a slice's hit area kept
      as its ring until asked for, the pie's lists and labels sized once,
      a point's two SVG numbers in one reservation, escapes found with
      SearchValues, no boxed comparer in the track sort. Left for
      `pie-medium` and `sequence-medium`: clearing the configuration
      scratch (`Setting[Key.Count]` in `ThemeReader.ReadSource`, about a
      fifth of a render with front matter), then the donut's 780 polygon
      points in the SVG (about 10 µs; an arc path would be a tenth of the
      text but changes the output), and `RecordBuffer` growth from four.
      Owner ruling 2026-12-23: "Yes use arc paths". Lane svg-arcs: a
      ring's slice is one `FillRing` command (centre, radii, its turn
      kept exactly), which SVG writes as `M … A … L … A … Z`, d3's arc
      as Mermaid's pie has it, and PNG and cells flatten where they
      draw, point for point as before (PNG, text, parts and diagnostics
      byte-identical over the corpus). `pie-medium` (taskset -c 3,
      shared machine at load 4, so about 3.5× the times above; best of
      6 × 20,000 renders): SVG 12,573 → 2,389 characters, 48,392 →
      17,136 bytes a render, 101 → 51 µs. `bench-pie-10` has no hole and
      already wrote arcs: 8,718 characters, 41,488 bytes, 101 µs, all
      unchanged. Then the cylinder (flowchart, block, sequence database,
      C4 `SystemDb` and queue) and the Venn set circle: their polygon
      commands carry the arcs they were flattened from (`ArcRuns`: radii
      and two run lengths in the command's unused `A` and `B`, so
      `PixelCommand` stayed 72 bytes; 44 since lane state-model-2), SVG writes `M … A … L … A … Z` or
      two half turns, and every other sink draws the same points (PNG,
      text, parts and diagnostics byte-identical over the corpus). SVG
      characters over the conformance corpus: C4 883,987 → 486,285,
      sequence 816,700 → 699,782, Venn 335,283 → 113,464. One render to
      SVG (taskset -c 3, shared machine at load 4): C4 `every-macro`
      63,101 → 12,841 characters, 690 → 372 µs, 288,248 → 187,728
      bytes; a two-set Venn 3,431 → 1,008 characters, 438 → 405 µs,
      18,624 → 13,776 bytes. A whole turn's outline (a one-slice pie)
      was an arc back to its start, which no browser draws: now two half
      turns. Left: Meziantou re-measured on a quiet machine; a styled
      Venn overlap (a lens of two or three arcs, none in the corpus),
      still a polygon; Sankey, radar and Ishikawa hold the largest
      polygons left in the corpus's SVG.
- [x] Ties (`er-medium`, `xychart-medium`): win them outright. perf-small:
      er 31 vs 53 µs, xychart 26 vs 43 µs (Linux re-measure).
- [ ] JIT time to first SVG: Meziantou is 50–80 ms sooner on most inputs,
      Mermaider on pie, gantt, mindmap, ER and sequence (start-up: static
      tables, first-call JIT, type loading).
- [ ] Re-run the benchmark after each round and refresh
      `docs/benchmarks-*.md`.
- Lane state-model-2 (2026-12-23). The owner parked perf work for Mermaid 13
  features and correctness, so the lane landed what was finished, gated and
  byte-identical (SVG, PNG and cells over 608 sources, both themes), and lists
  the rest here.
  - [x] `PixelCommand` 72 → 44 bytes: slots shared by kind, flags in a byte,
        `ArcRuns` kept. `state-large` holds 34,060 of them.
  - [x] `GraphLayout.Edge` 144 → 112 bytes: relation, cardinalities,
        multiplicities and the pixel font in a copy-on-write side object; the
        booleans in a flags byte. Member names and types unchanged.
  - [x] Edge clipping reads a rounded box's outline into a stack buffer
        instead of keeping the flattened array per box.
  - [x] `TrackScratch.Lay`: the bounds once per call, a stamped array for
        the taken tracks, and a Vector256 clash scan. `gen/state/random`
        pixels 199 → 92 ms; Lay went from 51% of the time to 4%.
  - [x] Swimlane arrangement allocates the same from the first call (the
        `Arrangement_AllocatesTheSameWhileTheJitTiersUp` shortfall when run
        alone in Release): no capturing sort lambda, and `AddRange` takes a
        span instead of a collection expression.
  - [ ] Labelled links with a place of their own (2026-12-24), time on
        drawings of the corpus size against none, three interleaved rounds
        on a busy machine, so the noise is not known: compass +7 to 30%
        (ER 30, class 24, state 10), swimlane -4 to 33% (requirement 33,
        state 31), tidy-tree -9 to 24% (flowchart 24); memory at most
        +12%. Large compass drawings cost the same or less: 1,000 links from
        one state 168 -> 5.5 MB, 2,000 to and fro 275 -> 34 MB. The engines
        themselves are quadratic, as before. Tidy-tree with 4,000
        links to and fro takes 439 -> 702 MB (level at 2,000): the scene has
        a third more pieces of line, 863,000 -> 1,163,000, so its lists of
        commands, points and pairs double once more. The lead there is the
        300 pieces a link is cut into, not the label pass.
  - [ ] Clip rounded boxes analytically (arc against segment) rather than
        against the flattened outline. Only worth it if the outline buffer
        shows up again.
  - [ ] Fold PixelScene's repeated stroke and point scaling and the ring and
        shadow point code (`PixelScene.cs` replay, `SceneSnapshot.cs`) into
        shared helpers, byte-identical. Not started; lane reuse owns the
        neighbouring sink files.
  - [ ] `gen/state/random` after Lay: `SortTotal`, `AlignLayer`, `Count`
        and `Sweep` lead. `state-large`: the SVG string and the parse.
  - [ ] Searches with a lambda that captures, in code that draws: the
        delegate is on the heap until the JIT has inlined the search. No
        test of a type trips over them today. `QuadrantContent.cs` 205,
        `ScheduleContent.cs` 516, `ChartView.Radial.cs` 70 and
        `ChartView.Shapes.cs` 73 (`Charts`); `GridLayout.Lattice.cs` 362
        and 363, `LaneLayout.Peer.cs` 50 and `TidyTree.Groups.cs` 220
        (`Layout/Pixels`); `EventModelingCells.cs` 91,
        `FlowchartPixelLowering.ContainerEdges.cs` 70, `VennLowering.cs` 129,
        159, 187 and 541, and `WardleyKey.cs` 109 and 141
        (`Mermaid/Diagrams`).
  - [ ] `AddRange([...])` with a collection expression still allocates an
        array and a wrapper in Railroad, EventModeling and Wardley (other
        lanes' files); `(ReadOnlySpan<T>)[...]` avoids both.
  - [ ] Proposal, not done: `ScenePart` (public, about 96–104 bytes) could
        keep `Link`, `Callbacks`, `Tooltip` and `TooltipSourceSpan` in a
        lazily created interaction object behind the same properties,
        about 64 bytes a part. It is a public record, so equality and
        `with` must keep working.

## Definition of done for 1.0

1. Every tier A type passes the phase 3 harness on the upstream docs corpus
   and the stock corpus, with no open `must` rows in the support matrix.
2. Every tier B type passes it for its written core subset. Everything else is
   listed as preview, pending upstream or an exception.
3. Accept/reject parity with Mermaid 13.0.x on all corpora, apart from listed
   exceptions.
4. The readability floor holds at default width for all stock examples.
5. Phase 6 file splits and shared-code moves are done; tests and AOT hash are
   unchanged.
6. Phase 8 is complete.

## Later (owner, 2026-12-20; parked)

- [ ] After 1.0: an overload each of `Render` and `Arrange` with an `out`
      for that call's diagnostics. `MermaidDocument.Diagnostics` is the list
      of the call that ended last, on any thread, so a thread that shares a
      document and needs its own list parses its own today.

- [ ] Swimlane speed on dense drawings: 800 links in 42 boxes take 883 ms
      where they took 268 (lowest of 7 runs in turns, 2026-12-24, the machine
      60 to 90 % busy with other work). 55,000 steps a link stay: 14,000 took
      470 ms and left 36 links on a plain route.
- [ ] Swimlane hubs of 500 boxes, above 13.0.0 in two ways, accepted for 1.0:
      more links through boxes in a flowchart (89 to 73 into the hub, 77 to
      68 out of it; one line may still run through up to 443 boxes),
      and more crossings into the hub (flowchart 161,918 to
      109,544, class 163,881 to 121,374). At 150 all but the crossings into a
      flowchart's or swimlane's hub (12,619 to 10,011) are at or below 13's.
- [ ] A WASM Mermaid live editor, designer and viewer built on Diagramma,
      with plenty of examples, possibly modelled on the fullscreen WASM app.
      Deployed on x64.se (repository trackd/web) with setup docs and possibly
      recordings. Export, for portability: every output format (SVG, PNG,
      terminal text and the other image protocols), the Mermaid source, and
      the C# fluent-API code that builds the same diagram with the library.
      The last needs a Mermaid → fluent-code generator (from the parsed
      document) kept in step with the fluent API.

- [ ] **Docs split (owner, 2026-12-23).** Separate the public, user-facing
      docs from the internal implementation docs, together with preparing the
      docs to publish on trackd/web. Starts once the open verification and
      text lanes have landed: moving `docs/` earlier conflicts with each of
      them. Proposed split:
      - Public, in `docs/`: `fluent-api.md`, `limits.md`, `support-matrix.md`,
        a benchmark summary, and new short pages for getting started (SVG,
        PNG, text and sixel, `PixelLayoutOptions`, `SecurityProfile`),
        configuration and themes, and the deliberate differences from Mermaid
        13, generated from `deliberate-differences.json`.
      - Internal, in `docs/internal/`: this plan, `mermaid-coverage.json`,
        `history/`, the source, AST, visual and terminal reviews, the full
        benchmark reports and the security audits; perhaps `STRUCTURE.md` and
        `SOURCES.md`.
      - Done 2026-12-28: `docs/guide` (eight pages, their examples run by the tests in `tests/Diagramma.Tests/Guide`) and
        the reviews, the audit, the old todo, the benchmarks and the builders' design note in `docs/internal`. Left:
        `mermaid-coverage.json` and `support-matrix.md`, this plan, `limits.md` as a page of the guide, and a benchmark
        summary if one is wanted.
      - The move also touches the generators and tests in
        `tools/mermaid-comparison`, the doc links in `PixelLayoutOptions.cs`
        and `SecurityProfile.cs`, and README, STRUCTURE and CHANGELOG.
      - Public pages are plain Markdown with relative links and no internal
        references. Nothing changes in trackd/web in this lane: that
        repository is public and this one is not, so publishing there waits
        for the owner's go-ahead at release.

- [x] **Control characters in what a program prints.** 25 ways to write one, put into every corpus source (52,535 renders): text and
      terminal images had none; code frames, messages, exceptions and accessible titles did. Fixed where text is made for people
      (`ControlText`); `ControlCharacterTests` keeps it over every type. ZWNJ, ZWJ, variation selectors and tag characters stay,
      since scripts and emoji are written with them.
- [x] **BiDi controls in text.** A label that holds one is isolated by default (`BidiPolicy.Default`), so it cannot reorder its row:
      26,745 corpus drawings with a control put in, 12,597 of them drawn with it, had no row left open and the shape they have under
      `Keep`. `BidiTextTests` holds 25 diagrams in both charsets to the drawing without the control.

- [ ] **Memory of deeply nested text (parked with the rest of performance).** One render of composite states with
      regions in a new process, allocated in all and the process's peak: 17 levels 25 and 60 MB at 80 columns, 328
      and 246 at 2,000, 509 and 258 at `int.MaxValue`; 24 levels, refused, 689 and 386 at `int.MaxValue`. One
      layout may keep 67 million cells of scope drawings (`MostKeptCells`), a copy for each width of a scope;
      sharing equal ones is untried.
- [ ] **Layered layout since step 6 (parked with the rest of performance).** The corpus
      from before Brandes-Köpf to the nested-groups commit, main's work included: use case
      median 13.5 to 16.3 ms (+21 %, best +10 %), class median 27.6 to 28.9 ms (+5 %,
      best +15 %); allocations +1 to +3 %. It is 13.0.0's layout doing more; not profiled.
- [ ] **PNG speed (owner, 2026-12-23: parked behind Mermaid 13 features and correctness).** The leads from the PNG
      benchmark (`docs/internal/benchmarks/benchmarks-2026-12-22.md`, "PNG"), for whoever picks this up. The encoder's pixels must not
      change: decode every PNG of the corpus before and after and compare RGBA; the compressed bytes, and with them
      the AOT hashes, may move.
      - Where the time goes (indicative split): the encoder is 75–86% of source → PNG, 15–21 ns per pixel; Flow10
        3.2 ms (0.49 ms rasterise), Flow200 60 ms (9.75 ms rasterise, about 50 ms encode). Allocation is 3–4.5× the
        file. Profile before changing anything; the split benchmark (`Compare bench-png`, `PngSplitBenchmark`) is the
        harness.
      - Deflate: `ImageRenderer` passes `PngCompression.Optimal` (`ZLibStream`, zlib-ng level 6) by default. Measure
        `Fastest` (zlib-ng's quick deflate) against it for size and time on the six bench inputs; diagram rows are
        long flat runs, which favour RLE-like matching.
      - Filters: `PngFilters.Choose` already tries only None, Sub and Up (vectorised, with an equal-row shortcut to
        Up). Compare a cheaper choice (Up when the row repeats, else Sub) against all five, for size and time.
      - Checksums: CRC-32 (PCLMULQDQ) and Adler-32 (SSSE3) are vectorised already, but only the stored path uses
        Adler; on the compressed path zlib computes its own. Not a lead.
      - Indexed PNG: `ImageOptions.IndexedPng` goes through `ColorQuantizer`, which drops partial alpha, so it is not
        lossless and not the default. A lossless path would write colour type 3 with a per-entry tRNS when the raster
        has ≤256 distinct RGBA values (most flat diagrams with an opaque background), deflating 1 byte per pixel
        instead of 4. Count the distinct RGBA values over the corpus first: anti-aliased edges on a transparent
        background add many alphas.
      - Allocation: `RenderPng` grows a `ByteBuffer(4096)` and copies it with `ToArray`. Size the buffer from an
        estimate (or render into the caller's `IBufferWriter<byte>`) so there is no final copy.
      - Rasteriser on tall, narrow rasters (17–175× the arrange): skip rows nothing touches and fill row runs.
      - From reading XenoAtom.Drawing (owner's tip, 2026-12-25; https://github.com/XenoAtom/XenoAtom.Drawing, BSD-2-Clause,
        a Vulkan drawing stack for net11.0 without a package yet; ideas only, nothing copied. A port needs its notice and
        a SOURCES.md row, and it is no dependency). Worst first by what they give:
        - Colour type 2 (RGB) when every pixel is opaque. Measured on the 22 fixture drawings at scale 2, all opaque:
          files 7 % smaller, filter and deflate 13 % faster than RGBA. `ZLibCompressionStrategy.Filtered` made RGBA files
          5 % larger at the same speed: not a lead. None of the 22 has 256 colours or fewer, so a lossless palette would
          rarely apply at that scale.
        - ARM64 checksums: our CRC-32 needs PCLMULQDQ and our Adler-32 SSSE3, so ARM64 takes the tables and the scalar
          loop. `Arm.Crc32.Arm64.ComputeCrc32` has PNG's polynomial, and Adler-32 can be written with portable
          `Vector128`. The same bytes; measure on an ARM64 machine.
        - `FillEdges` goes through all edges for each row. Theirs goes through each edge once and adds its share to the
          rows it crosses, then sums along the row: edges plus pixels instead of edges times rows. The rounding order
          may move a value, so compare pixels. `FillPolygon` could take the same exact coverage in place of its four
          samples a row, but that changes every slanted edge.
        - Tests of machine code: a child process with `DOTNET_JitDisasm` and `DOTNET_JitStdOutFile`, whose listing shows
          whether a hot method spills to the stack or calls in its loop. Fits the painter's and the encoder's loops.
      - Goal when resumed: faster and lighter than every PNG-producing engine on every row of the PNG tables.

## Not in 1.0

Terminal types beyond the 22 drawn today, non-Mermaid charts, TextMate/fullscreen
integration, pixel-identical output, copying reference defects, executing
callbacks, loading external icon packs or CSS (host resolvers remain the
extension point).
