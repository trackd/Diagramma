# Architecture source-change review

This reconciles thirteen historical syntax review flags against the beta.6 tagged
parser, lexer, converters and normalization consumers. It closes those source-change
reviews, not Architecture specification coverage. Recovery, semantic edge cases,
geometry and output audit gates remain open.

Current comparison runs checked Mermaid 12.4.1 and 13.0.0-beta.6. Source inspection
used tag commit `732e564fa5e802f1e48cc90874e30a63326051ea`; the package version
agrees with that tag. This does not claim that the published binary was reproduced
from the tag. Future comparisons continue checking latest versions on every run.

| Historical syntax row | Reviewed behavior and evidence |
|---|---|
| `T.ArchitectureBeta` | Both header aliases, same-line first statements, comments, directives and metadata use the original source cursor. `ArchitectureHeaderStatementTests` covers valid and recovery cases. |
| `T.Junction` | A junction is an invisible shared point with optional group membership. Existing nested-container and port tests preserve that identity; junction self-loop presentation is checked separately. |
| `T.Service` | Optional built-in/host/text icons and labels retain original spans. Quoted and multiline tokens, escaped quotes and measured line height have direct controls in `ArchitectureQuotedTextTests`, `ArchitectureLabelFormTests` and `ArchitectureHostIconTests`. |
| `T.Group` | Groups retain nested membership, empty containers and heading geometry. Parent groups must precede child groups; services may name a group declared later, matching normalization's groups-first pass. |
| `T.Column` | `align column` retains the authored axis, ordered members and original ranges. `ArchitectureWhitespaceTests` covers tabs/repeated separators and visible positions. |
| `T.Align` | At least two distinct service/junction members are required. Unknown/group/duplicate references remain diagnostics. `ArchitectureAlignmentAllocationTests` covers ranges and stack/pooled membership reuse. |
| `T.Row` | `align row` shares the column validation/storage policy while retaining its own axis. Whitespace, source order and rendered positions have direct controls. |
| `T.DashDash` | Plain relationships preserve both ports and head flags. Operator lookup begins after the left port, so repeated-hyphen IDs remain complete. `ArchitectureHyphenatedIdTests` and the full port-pair matrix cover this. |
| `T.In` | Membership resolves against the complete group pass; self-parent, forward group-parent and non-group parent cases remain invalid. Nested group and declaration separator controls retain authored parent spans. |
| `T.Dash` | Labeled relationships preserve quoted delimiters and decoded text without copied operator tokens. Quoted-text and port-whitespace controls exercise both labeled and plain forms. |
| `T.Direction` | All sixteen `L/R/T/B` pairs retain outward/inward geometry in both appearances. Service loops, parallel attachments and grouped-heading egress have separate measured controls. |
| `T.ArrowGroup` | `{group}` projects a service/junction connection onto its containing boundary. Same-group crossings are invalid; an ungrouped modifier retains the ordinary endpoint. Nested boundary-port controls and the reference matrix cover the accepted forms. |
| `T.ArrowInto` | Neither, left, right and both heads retain their authored flags. Scene navigation follows a lone left arrow; undirected and bidirectional metadata follow the shared scene contract. `ArchitectureEdgeDirectionTests` covers source spans and logical endpoints. |

The earlier three metadata flags (`T.Title`, `T.AccTitle`, `T.AccDescr`) retain their
separate completed review. Body YAML is hidden trivia, not executable diagram
content; fenced-body controls preserve source ranges and following statements.

## Explicit compatibility policy

Diagramma keeps useful broader identifiers: keyword IDs, capital `L/R/T/B` prefixes,
Unicode and leading/trailing hyphens. The native lexer rejects these forms through
its token ordering or ASCII identifier rule. A 57-case audit found fifteen shared
acceptances and forty-two local extensions. These are documented extensions rather
than unknown implementation bugs; they must not be removed merely to equalize
acceptance counts.

Unquoted icon names use letters, digits, underscores, colons and hyphens. Empty
names, whitespace and stray structural punctuation are malformed, with diagnostics
retaining the original icon range and following-line recovery. Unicode custom-icon
keys remain an extension, consistent with the broader identifier policy. Bare
quoted text icons follow native syntax; parenthesized quoted text remains an
explicit Diagramma extension. These acceptance differences are classified
separately from parser defects.

Pixel labels normalize literal and decoded tabs to readable spaces while retaining
the original syntax and scene-part ranges. Styled runs retain their decorations
and monospace context; quoted title backslash escapes remain literal. HTML-style
tab entities retain Diagramma's decoded semantics rather than reproducing the
references' extra ampersand. These display rules do not change cell lowering.

Unquoted labels stop at an opening bracket. Literal bracket text must be quoted,
as in `["API [literal]"]`, or entity-encoded. This applies to service/group titles
and relationship captions; quoted escapes and Markdown keep their source ranges.

Body YAML may have an indented opening fence, but its closing fence starts at
column zero; trailing whitespace is allowed. An indented `---` inside the body
remains data, including inside YAML block scalars. An indented marker without a
later column-zero closer leaves the block open and reports its original EOF range.
Hidden declarations and metadata are never executed. The shared Info reader has
the same boundary controls. Both policies agree with current v12/v13 comparisons.

Local line-atomic malformed recovery and raw quoted-content preservation remain
separate policies. LF, CRLF and lone CR now delimit statements consistently, while
quoted multiline content retains its raw ranges. A bare CR cannot attach a later
line's label to the preceding service. Source-map line numbers count CRLF once and
retain the original offsets. Native preprocessing can remove comment-looking lines from a
quoted multiline token; Diagramma retains the authored literal content. Reference
version limitations also stay separate: v12 rejects parallel edge IDs during
rendering even when parsing succeeded.

## Verification limits and remaining work

A frozen two-service matrix covered 9,216 sources in 36,864 reference contexts:
sixteen port pairs, four head combinations, group/boundary combinations, caption
forms and alignment axes. All three engines rendered every context without
diagnostics or missing-label hints. Current local geometry screening reports no
candidates. A separate dense matrix covers 480 contexts, and focused tests inspect
actual routes, body bounds, headings and source-backed scene parts.

These are bounded checks. They do not close arbitrary mixed topology, all malformed
intersections, custom fonts/assets, configuration interactions or resource limits.
The four historical `architecture/audit/{recovery,semantics,geometry,outputs}`
source-change reviews remain open. No Architecture family-completion claim follows
from closing the thirteen syntax reviews.

Detailed source hashes, input manifests and results are retained under
`artifacts/evaluation/six-hour-20261215`, especially `architecture-quotes/upstream`,
`architecture-matrix`, `architecture-frames` and `architecture-structure`.
