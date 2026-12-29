# ZenUML implied-sender async messages

Target: text now enters the existing async-message path with the active caller
as sender. Root messages register the implicit starter; named/explicit starters,
nested invocation callers, self messages and following calls retain their scope.
The existing opaque caption reader handles colons, semicolons, comments-as-text,
balanced payload braces and original physical-line boundaries.

The change uses a local typed predicate and existing syntax rows. It introduces
no parser buffers or copied label strings. Invalid assignment/await forms are
rejected before registering an implied target. Existing explicit-arrow recovery
behavior remains unchanged.

## Independent verification

- All 7,253 focused ZenUML, diagnostic, shared-typography and theme checks pass.
  verification.json retains final counters, a complete TRX fingerprint and
  selected new grammar/source-span/allocation outcomes.
- The initial native corpus check demonstrated 19 accepted implied-message cases
  missing from the old parser. Current fixtures retain 23 source-matched native
  models, covering accepted forms and four malformed forms.
- Four historical anonymous-section cases now use native expectations directly
  at their exact original source. Their earlier strict unsupported-grammar
  controls are retired; original corpus snapshots are unchanged.
- Dedicated tests preserve caption UTF-16 spans, quoted target identity, source
  text, nested caller and following-call ownership across LF, CRLF and CR.
  Three warmed parse checks allocate zero managed bytes.
- Every comparison refreshed references: Mermaid 12.4.1 and 13.0.0. Twelve sources
  at modern/classic and 300/600 widths produced 48 completed fixture contexts:
  32 valid local renders and 16 expected malformed-input rejections.
- JIT verifies 32 scenes and 160 outputs across SVG/CPU PNG/Sixel/Kitty/iTerm2,
  160 source parts, valid endpoint indices and source ranges. The selected SVG
  font/host-fit check has a 13.296399px minimum. Output fingerprint:
  628E454B5A72B21BE179D881F1B3FC58DF4E9B11590C82479D1B0093A3BAA4A4.
  This does not establish arbitrary-density or general text-overlap closure.
- Root-message pictures were inspected across all three engines, plus the scoped
  local message. Captions, caller/target order and clear straight connections are
  retained. v12's legacy extension adapter parser remains a no-op; its successful
  rendering is supporting visual evidence rather than a strict grammar oracle.
- No new AOT claim or broad performance timing estimate is made.

## Remaining work

The named implied-sender grammar gap is closed. Continue bounded grammar/recovery,
dense/narrow and theme/font review. Literal shortcode glyph substitution remains
a separate presentation follow-up; this checkpoint is not full-family closure.

## Compact retention

comparison.zip retains modern-300 as a complete review gallery, the other three
run manifests/metadata, source observations and small reproduction helpers.
Extract it to temporary storage to view modern-300/comparison.html. Native
scripts accept the exact installed parser.js path and require freshly prepared
reference packages. The included runtime project references this workspace.

Raw TRX, build trees, browser downloads, package execution caches and duplicate
galleries are temporary. Only this report, compressed comparisons and a small
verification summary are retained. Cleanup completion is recorded below.
Task scratch removed: 1156838009 logical bytes. No task build/browser trees remain on C: and no task bin/obj trees were created on D:. Retained evidence: 669296 bytes across three files.
