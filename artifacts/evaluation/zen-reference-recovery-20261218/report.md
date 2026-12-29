# ZenUML reference ambiguity and malformed-list recovery

References now follow ref(title, participants...). The ambiguous trailing-caption
extension is removed. A bare name following a statement is a self-call; aliases,
colors and widths still select explicit declarations. Root declaration headers
and explicit starter boundaries retain their native context. Statement context
uses two finite parser flags; failed speculative frames restore the header state.

Reference titles are held directly as source spans. Participant references enter
the identity table only after a closing delimiter commits the frame. Invalid
lists discard all pending names, including the title, instead of creating phantom
lifelines. Physical-line checkpoints preserve recognizable following calls and
enclosing caller/brace scope after missing delimiters, with LF/CRLF/CR coverage.
Unfinished comments stay opaque. Malformed adjacent quote fragments remain strict
errors and do not produce partial method calls. Warmed valid/invalid recovery
parses allocate zero managed bytes.

## Evidence

- All 7,084 focused ZenUML/diagnostic/shared-typography/theme checks pass.
  verification.json contains the final counters, complete TRX fingerprint and
  selected new/reference conformance outcomes.
- Current native observations cover bare declarations/calls, explicit aliases,
  quoted trailing text, comments and malformed lists. Eighty-five historical
  expectations were reconciled using exact original sources and independent
  native semantics or explicit valid structural controls. Nine existing strict
  expectations remain unchanged. Historical snapshots were not rewritten.
- Presentation/style/budget tests now use equivalent valid title-first source.
  Missing-opener, incomplete-title and list tests retain source diagnostics and
  following-call checks. Invalid literals remain strict exceptions to lossy
  native partial recovery; input repair is used only for independent controls,
  never as the actual Diagramma parser input.
- Every comparison refreshed references: Mermaid 12.4.1 and 13.0.0.
  Twelve sources at modern/classic and 300/600 widths produced 48 completed
  fixture contexts: 32 valid local renders and 16 expected local rejections.
- JIT runtime verifies 32 scenes, 160 outputs across SVG/CPU PNG/Sixel/Kitty/iTerm2,
  156 source parts, valid endpoint indices and source ranges. The selected SVG
  font/host-fit check has a 16px minimum. Output fingerprint:
  B508E5391ABD628A2A3C2C3A408F7456F901013D545691A9A28D7E08342251EE.
  This check does not establish general text-overlap or arbitrary-density closure.
- Three-way pictures for a root bare self-call and a scoped local example were
  inspected. The call stays separate from the reference heading. v12's legacy
  adapter has a no-op parser and may paint raw reference source text.
- No new AOT or broad performance timing claim is made.

## Remaining scope

This closes the named trailing-caption decision and pending-list lifeline leak.
Bare lines inside an unfinished list remain ambiguous recovery input; recovery
preserves recognizable statements and known scope boundaries. Continue grammar
checks for implied-sender async Target: text, which still has strict local
diagnostics, followed by bounded dense/narrow and theme/font review. Literal
shortcode presentation remains the existing fallback.

## Compact retention

comparison.zip retains one complete review gallery (modern-300), the other three
run manifests/metadata, source observations and reproduction helpers. Extract it
to a temporary directory to view modern-300/comparison.html. Reproduction scripts
accept the exact installed native parser.js path; native reference package caches
must be freshly prepared. The runtime probe's project reference points at this
workspace; its valid sources are included.

Full galleries, raw TRX, build trees, browser installations and npm execution
caches are temporary. Only this report, compressed comparisons and a small
verification summary are retained. Cleanup completion is recorded below.
Task scratch removed: 1184011565 logical bytes. No task build/browser trees remain on C: and no task bin/obj trees were created on D:. Retained evidence: 667999 bytes across three files.
