# Editor architecture

The Mermaid source is the document. The drawing, selection model and C# view are derived from that text. A drag previews a change and commits one source edit when the pointer is released. Undo, saving and sharing all operate on the same text.

## Ownership

| Layer | Responsibility |
| --- | --- |
| [Diagramma.Editor](../../src/Diagramma.Editor) | Read the model, apply edits and generate C#. Keep browser dependencies out of this project. |
| [EditorEngine.cs](../../src/Diagramma.Editor.Web/EditorEngine.cs) | Translate calls between the host and the libraries. Apply the strict security profile and serialize results. |
| [Program.cs](../../src/Diagramma.Editor.Web/Program.cs) | Export the WebAssembly calls and choose which ones load on demand. |
| [Custom element](../../src/Diagramma.Editor.Web/wwwroot/element/diagramma-editor.mjs) | Own the code pane, drawing, menus and pointer interactions. Release workers and listeners on disconnect. See the [embedding guide](../guide/editor.md). |
| [Browser host](../../src/Diagramma.Editor.Web/wwwroot/app.mjs) | Read the address, manage local drafts and versions, and follow the site theme. Embedded instances leave these decisions to their host. |
| [VS Code extension](../../src/Diagramma.VSCode) | Own the document, diagnostics, undo stack and webview messaging. |

## Loading the engine

The [web project](../../src/Diagramma.Editor.Web/Diagramma.Editor.Web.csproj) builds the same engine for the page and the VS Code extension. The initial module handles rendering and model queries. The first edit, completion, fix, C# generation or non-SVG export loads `Editor.later.lazy.wasm`. Ship both files. A failed lazy load should leave drawing available and allow a retry.

Keep the lazy work in a single module unless a build measurement justifies splitting it. More partitions increase peak compiler memory. Compare compressed download size and first-render time when changing compiler switches. The original size comparison saved about 310 KB of Brotli output by disabling known-argument specialization. Merging similar functions saved 6% of raw bytes but only 0.2% compressed and required typed function references.

The publish step rewrites the adapter import to load a sibling file under the page's script policy. When upgrading NetWasm, check `PublishPageModule` and test both the worker and the main-thread fallback.

## Calls between the page and C#

Positions and lengths count UTF-16 code units. [answer.mjs](../../src/Diagramma.Editor.Web/wwwroot/element/answer.mjs) handles immediate and asynchronous results, decodes UTF-8 and copies image bytes out of module memory. The table shows the fields the hosts use most often.

| Call | Gives |
|---|---|
| `render(source, optionsJson)` | the SVG as it is (nothing when there is no drawing), and on the last line the JSON: `{type, width, height, ms, diagnostics: [{severity, code, id, start, length, line, column, message}], parts: [{id, kind, start, length, x, y, w, h}]}` |
| `model(source)` | `{type, editable, direction, groups, elements: [{id, label, kind, group, span, labelSpan}], links: [{index, from, to, label, kind, span}], kinds, linkKinds}` |
| `edit(source, editJson)` | `{source, select: {start, length}}`, or `{error}` when the edit cannot be made |
| `text(source, width, ascii)` | the terminal text |
| `terminal(source, protocol)` | Image escape sequence for `sixel`, `kitty` or `iterm2`. |
| `png(source, scale, background, includeSource)` | PNG bytes. The background accepts `theme`, `transparent` or `#rrggbb`. |
| `readSource(bytes)` | `{source}`, the Mermaid text inside an SVG or PNG file, or `{}` |
| `fixes(source)` | `{fixes: [{code, start, length, title, changes: [{start, length, text}]}]}`: the corrections for the mistakes of `render`; several with the same `code` and `start` are a choice |
| `complete(source, position)` | `{start, length, choice, items: [{kind, text, name?, insert?}]}`: what may be written there in place of the word before the caret, the likeliest first. `choice`: one of a few has to stand there, so the list helps before a letter is typed |
| `findId(source, position)` | `{id, start, length, uses: [{start, length}]}`, or `{}` where there is no id |
| `settings(source)` | `{settings: [{key, type, values?, minimum?, maximum?, usual?, value?}]}`: the settings that change a diagram of this type. `type` is `choice`, `boolean`, `number` or `text`; `usual` the default, `value` what the source says. None for a source without a type |
| `csharp(source)` | `{code, notes}`. A file-based C# program and any export limitations. Invalid source produces an empty program. |

## Applying edits

An edit carries an `op` and the fields for that operation. Keep text outside the edited ranges intact. Reject edits that introduce new errors. Refresh the model before reusing position-based IDs after an edit.

| `op` | Fields |
|---|---|
| `add` | `label?`, `kind?` (one of `kinds`, or `group`), `group?`, `id?`, `from?` (connects it from there too), `after?` |
| `connect` | `from`, `to`, `kind?` (one of `linkKinds`), `label?`, `after?` |
| `rename` | `id`, `label` |
| `kind` | `id`, `kind` |
| `linkLabel`, `linkKind` | `index` and the new `label` or `kind` |
| `reverse`, `deleteLink` | `index` |
| `group` | `id`, `group` (null or empty: out of every group), `label?` (makes the group when there is none of that id) |
| `color` | `id`, `fill?`, `stroke?`, `color?`: `#rrggbb` or a name; an empty text takes the colour out |
| `delete` | `id`. Deleting a group keeps its boxes. Deleting a state removes its start and end markers. |
| `addAfter` | `id`, `label` |
| `moveUp`, `moveDown` | `id` |
| `moveInto` | `id`, `group?`, `before?` |
| `direction` | `direction`: TB, LR, RL or BT |
| `setting` | `key`, `value`. Validate against the settings available for this diagram. |
| `config` | `key`, `value`. Bypass the settings list. Use dots for nested keys and null or empty to remove a key. |
| `renameId` | `index`, `id`. Rename the identifier at the offset and its references, preserving comments and quoted text. |
| `settings` | `settings`. Merge imported settings and report skipped keys in `leftOut`. |
| `values` | `id`, `values`. Convert ISO dates and durations back to the source format. |

- A sequence message's `after` field identifies its predecessor in the block. Use `-1` for the first position. A sequence box uses a source-position ID.
- State diagrams use `[*]` for both endpoints. The model distinguishes `[*]start` from `[*]end`, adds `@G` for a containing state and appends `#2` for its second region.
- Architecture connections can specify `sides`. For example, `RL` leaves the right side and enters the left.
- For models with `items: true`, use the statement's `actions` flags to enable rename (1), delete (2), add after (4), move up (8), move down (16) and connect (32). Check `Items.cs` and `Offers.cs` when adding actions.
- For draggable values, `Grips.cs` supplies the edge and scale. The page uses the initial scale when the axis follows the value. In a treemap, Venn or Sankey diagram the layout can shift under the pointer, so the page searches for a value that places the edge there.
- Completion names come from `MermaidNames`. Keep parser vocabulary and `MermaidNamesTests` together. The C# view uses the [export fallback rules](csharp-fallbacks.md).

## VS Code

The extension runs a Node-targeted build in a worker in the extension host. Panels send messages to that shared engine. Diagnostics can run even when the preview is closed. `diagrams.cjs` maps offsets between fenced blocks and the Markdown document.

The preview uses a read-only element. The designer sends a versioned `WorkspaceEdit` and lets VS Code manage undo. Reject stale edits and reload the current document. Preview themes can follow the workbench, while exported files use the diagram's theme.

## On x64.se

The browser and VS Code share links of the form `https://x64.se/lib/diagramma/editor/#d=<payload>`. The payload is UTF-8 Mermaid source compressed with raw DEFLATE and encoded as base64url. Anyone with the link can read the entire source, including comments. Keep [the encoder](../../src/Diagramma.Editor.Web/wwwroot/element/live.mjs) and [the page decoder](../../src/Diagramma.Editor.Web/wwwroot/share.mjs) compatible. Also test imported Mermaid Live fragments (`#pako:` and `#base64:`).

The website integration in `trackd/web` takes the guide, XML-based API generator and published editor from one checkout. Its `DIAGRAMMA_REF` setting can pin a commit or follow stable releases with `latest`. Add new guide pages to `content/libraries/diagramma.json` there. Verify the hosting response permits the same-origin editor frame. See the [release runbook](releasing.md).

## Testing a change

1. Run `dotnet test tests/Diagramma.Editor.Tests -c Release` for the model, edits, exports and engine.
2. Run `node --test src/Diagramma.Editor.Web/tests/*.test.mjs` for the development server and browser integration.
3. Run `dotnet publish src/Diagramma.Editor.Web -c Release`. Serve `src/Diagramma.Editor.Web/bin/Release/net10.0-netwasm/publish/wwwroot` with WebAssembly and JavaScript MIME types. Set `EDITOR_WASM=1` and `EDITOR_URL` to the server address, then repeat the browser tests.
4. For extension changes, build with [Build-Vsix.ps1](../../src/Diagramma.VSCode/Build-Vsix.ps1) and run `node --test src/Diagramma.VSCode/tests/*.test.mjs`. [Run-ExtensionTest.ps1](../../src/Diagramma.VSCode/tests/Run-ExtensionTest.ps1) exercises the installed extension in an isolated profile.
