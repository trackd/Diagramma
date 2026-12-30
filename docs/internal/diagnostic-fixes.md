# Which mistakes have a fix

`MermaidDiagram.GetFixes` looks at each error and warning of a document and guesses a correction by its code. The corrected text is read
again (and drawn again, when only the drawing says the mistake), and offered only when

- that mistake is gone and no other error or warning has come,
- every other line that was read is still read as what it was.

So a guess can be bold: a wrong one costs time and is never seen. What limits it is that a right-looking text can still mean something else
than its author wanted. A word is therefore only taken from the names that the parsers know, one or two letters away or as the start of one,
and never in place of a word that is a keyword already. A mistake that disappears with the fix of an earlier one gets none of its own.
At most 50 mistakes are looked at, and 4,000,000 characters read again; a drawing counts as ten readings.

*one*: a single correction, as in the example. *several*: a choice, the likeliest first. *none*: with the reason.
`DiagnosticFixTableTests` reads this table: every code has its row, every example gives the fix that stands beside it, and no code with *none*
ever gets one. A new code needs a row here.

| Code | Name | Fix | What it does, or why there is none | Example |
|---:|---|---|---|---|
| 100 | ControlCharacter | one | Remove the control character | `flowchart LR\nA --> B\u0007` |
| 101 | UnterminatedString | one | Add the missing " | `flowchart LR\nA["Alpha] --> B` |
| 102 | UnbalancedBracket | one | Add the missing ] | `flowchart LR\nA[Alpha --> B[Beta]` |
| 200 | ExpectedHeader | one | Change to 'flowchart' | `flowchrt LR\nA --> B` |
| 201 | InvalidDirection | one | Change to 'LR' | `flowchart LRR\nA --> B` |
| 202 | InvalidIdentifier | one | Change to '-->' | `classDiagram\nA -> B` |
| 203 | ReservedIdentifier | one | Change to 'End' | `flowchart LR\nA --> end` |
| 204 | UnexpectedToken | one | Change to 'bar' | `xychart-beta\nx-axis [a, b]\nbr [1, 2]` |
| 205 | InvalidEdge | several | Change to '\|\|--o{', one to many | `erDiagram\nA --> B : has` |
| 206 | InvalidEdgeLabel | one | Add ':' | `erDiagram\nA \|\|--o{ B has` |
| 207 | UnterminatedShape | one | Add the missing ] | `architecture-beta\ngroup a(cloud)[A\nservice b(server)[B]` |
| 208 | InvalidShapeLabel | one | Put the text in quotes | `flowchart LR\nA[Pay (later)] --> B` |
| 209 | InvalidAttributes | none | Only the author knows what is meant; the message has the form. | |
| 210 | UnknownShape | several | Change to 'doc' | `flowchart LR\nA@{ shape: dc }` |
| 211 | InvalidSubgraph | none | Only the author knows what is meant; the message has the form. | |
| 212 | UnmatchedEnd | one | Remove this 'end' | `flowchart LR\nA --> B\nend` |
| 213 | UnclosedSubgraph | one | Add 'end' | `flowchart LR\nsubgraph Shop\nA --> B` |
| 214 | DirectionOutsideSubgraph | none | The line may stand in the wrong place or miss its opener; a look decides. | |
| 215 | InvalidStyle | none | Only the author knows what is meant; the message has the form. | |
| 216 | InvalidLinkStyle | none | Only the author knows what is meant; the message has the form. | |
| 217 | InvalidClick | none | Only the author knows what is meant; the message has the form. | |
| 219 | InvalidMessage | one | Change to 'participant' | `sequenceDiagram\nparticpant A\nA->>B: hi` |
| 220 | InvalidNote | one | Add ':' | `sequenceDiagram\nNote over A x\nA->>B: hi` |
| 221 | InvalidParticipant | none | Only the author knows what is meant; the message has the form. | |
| 222 | MisplacedBranch | none | The line may stand in the wrong place or miss its opener; a look decides. | |
| 223 | UnclosedBlock | one | Add '}' | `classDiagram\nclass A {\n  int x` |
| 224 | InvalidAutonumber | none | Only the author knows what is meant; the message has the form. | |
| 225 | InvalidBox | none | Only the author knows what is meant; the message has the form. | |
| 226 | InvalidState | none | Only the author knows what is meant; the message has the form. | |
| 227 | InvalidRegion | one | Change to '-->' | `stateDiagram-v2\n[*] ----> Idle\nIdle --> [*]: finish` |
| 228 | InvalidAttribute | one | Add ':' | `requirementDiagram\nrequirement a {\nid 1\n}` |
| 229 | InvalidTask | one | Change to 'title' | `journey\ntitl Working day\nsection Work\nMake tea: 5: Me` |
| 230 | InvalidValue | one | Change to 'high' | `requirementDiagram\nrequirement a {\nrisk: hihg\n}` |
| 231 | InvalidSection | none | Only the author knows what is meant; the message has the form. | |
| 232 | InvalidEvent | none | Only the author knows what is meant; the message has the form. | |
| 233 | InvalidField | one | Add ':' | `packet-beta\n0-15 "a"` |
| 234 | InvalidRange | none | Only the author knows what is meant; the message has the form. | |
| 235 | InvalidSlice | one | Put the text in quotes | `pie\nCats : 10\n"Dogs" : 5` |
| 236 | InvalidPoint | several | Change to 'quadrant-1' | `quadrantChart\nquadrant-5 x\nA: [0.1, 0.2]` |
| 237 | InvalidAxis | one | Add the missing ] | `xychart-beta\nx-axis [a, b\nbar [1, 2]` |
| 238 | InvalidLink | one | Change to '-->' | `usecase\nactor A\nusecase B\nA -> B` |
| 239 | InvalidItem | one | Add ':' | `treemap-beta\n"a"\n  "b" 3` |
| 240 | DuplicateIdentifier | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 241 | InvalidCurve | one | Add the missing } | `radar-beta\naxis a, b, c\ncurve x{1,2,3` |
| 242 | InvalidDate | none | Only the author knows what is meant; the message has the form. | |
| 243 | InvalidSetting | none | Only the author knows what is meant; the message has the form. | |
| 244 | InvalidSeries | one | Add the missing ] | `xychart-beta\nx-axis [a, b]\nbar [1, 2` |
| 245 | InvalidArguments | none | Only the author knows what is meant; the message has the form. | |
| 246 | InvalidOperation | none | Only the author knows what is meant; the message has the form. | |
| 247 | InvalidFrontMatter | none | Only the author knows what is meant; the message has the form. | |
| 248 | UnclosedFrontMatter | one | Add '---' | `---\ntitle: Shop\nflowchart LR\nA --> B` |
| 249 | InvalidDirective | one | Add the missing } | `%%{init: {"theme": "dark"}%%\nflowchart LR\nA --> B` |
| 250 | UnclosedDescription | one | Add '}' | `flowchart LR\naccDescr {\nTwo boxes\nA --> B` |
| 251 | EventModelingUnknownSource | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 252 | EventModelingUnknownData | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 253 | EventModelingUnknownFrame | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 254 | EventModelingInvalidSource | none | Only the author knows what is meant; the message has the form. | |
| 255 | AgentflowConnectorReplaced | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 256 | AgentflowMetadataDropped | none | Only the author knows what is meant; the message has the form. | |
| 257 | AgentflowContainmentViolation | none | Only the author knows what is meant; the message has the form. | |
| 258 | AgentflowViewIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 260 | AgentflowShapeRemoved | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 261 | AgentflowShapeUnsupported | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 262 | AgentflowNodeDataCoerced | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 263 | AgentflowReservedId | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 264 | CompositeStateDescriptions | none | Only the author knows what is meant; the message has the form. | |
| 265 | EmptyStateLabel | none | Only the author knows what is meant; the message has the form. | |
| 266 | InvalidJson | one | Remove this ',' | `json-beta\n{"a": 1, }` |
| 267 | DuplicateDataKey | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 268 | InvalidDataPath | none | Only the author knows what is meant; the message has the form. | |
| 269 | InvalidYaml | none | Only the author knows what is meant; the message has the form. | |
| 270 | UnsupportedYaml | one | Add the missing ] | `yaml-beta\na: [1, 2` |
| 271 | C4BetaFieldIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 272 | C4BetaStyleIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 273 | C4BetaStepIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 274 | SankeyInvalidValue | none | Only the author knows what is meant; the message has the form. | |
| 275 | SankeyValueTrailingText | none | Only the author knows what is meant; the message has the form. | |
| 276 | GitCommitReplaced | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 277 | GanttUnknownReference | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 278 | ZenUmlDuplicateStarter | none | Only the author knows what is meant; the message has the form. | |
| 279 | ZenUmlInvalidWidth | none | Only the author knows what is meant; the message has the form. | |
| 280 | ZenUmlUnclosedBlock | one | Add '}' | `zenuml\nif(x) {\nA->B: hi` |
| 281 | ZenUmlNestingLimit | none | A limit: only a smaller or simpler diagram helps. | |
| 282 | ZenUmlParticipantLimit | none | A limit: only a smaller or simpler diagram helps. | |
| 283 | ZenUmlUnterminatedComment | none | Only the author knows what is meant; the message has the form. | |
| 284 | ZenUmlIncompleteFragment | none | Only the author knows what is meant; the message has the form. | |
| 285 | ZenUmlIncompleteSection | none | Only the author knows what is meant; the message has the form. | |
| 286 | MultilineString | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 287 | ZenUmlNestedGroup | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 288 | InvalidEmbeddedDiagram | none | Only the author knows what is meant; the message has the form. | |
| 289 | UnclosedEmbeddedDiagram | one | Add '}' | `flowchart LR\n  mermaid x {\n    flowchart\n      a --> b\n` |
| 290 | EmbeddedDiagramWithoutType | none | Only the author knows what is meant; the message has the form. | |
| 291 | EmbeddedDiagramTooDeep | none | A limit: only a smaller or simpler diagram helps. | |
| 292 | DuplicateEmbeddedDiagram | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 293 | InvalidStateData | none | Only the author knows what is meant; the message has the form. | |
| 294 | EmbeddedConfigurationIgnored | none | Refused on purpose: a way around it is not offered. | |
| 295 | TooManyEmbeddedDiagrams | none | A limit: only a smaller or simpler diagram helps. | |
| 300 | UnsupportedAttribute | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 301 | InvalidLabelText | none | Only the author knows what is meant; the message has the form. | |
| 302 | TooManyEdges | none | A limit: only a smaller or simpler diagram helps. | |
| 304 | SubgraphTooDeep | none | A limit: only a smaller or simpler diagram helps. | |
| 305 | EmptyDiagram | none | Only the author knows what is meant; the message has the form. | |
| 306 | LayoutFailed | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 307 | NotRendered | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 308 | SourceTooLarge | none | A limit: only a smaller or simpler diagram helps. | |
| 309 | TooManyNodes | none | A limit: only a smaller or simpler diagram helps. | |
| 310 | TooManyStatements | none | A limit: only a smaller or simpler diagram helps. | |
| 311 | NestingTooDeep | none | A limit: only a smaller or simpler diagram helps. | |
| 312 | InactiveParticipant | none | The line may stand in the wrong place or miss its opener; a look decides. | |
| 313 | MetadataTooLong | none | A limit: only a smaller or simpler diagram helps. | |
| 314 | IdentifierTooLong | none | A limit: only a smaller or simpler diagram helps. | |
| 315 | TextTooLong | none | A limit: only a smaller or simpler diagram helps. | |
| 316 | ValueOutOfRange | none | A limit: only a smaller or simpler diagram helps. | |
| 317 | TooManyArguments | none | A limit: only a smaller or simpler diagram helps. | |
| 318 | AgentflowConfigInvalid | none | Only the author knows what is meant; the message has the form. | |
| 320 | MathNotRendered | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 321 | IconNotRendered | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 322 | StyleLimitExceeded | none | A limit: only a smaller or simpler diagram helps. | |
| 323 | CyclicContainment | none | Only the author knows what is meant; the message has the form. | |
| 324 | MissingSeriesValues | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 325 | PlotBeforeAxis | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 326 | GanttDependencyCycle | none | Only the author knows what is meant; the message has the form. | |
| 327 | GanttScheduleUnresolved | none | Only the author knows what is meant; the message has the form. | |
| 328 | StatementsOnOneLine | none | Only the author knows what is meant; the message has the form. | |
| 329 | CellsTooWide | none | A limit: only a smaller or simpler diagram helps. | |
| 330 | DrawingTooLarge | none | A limit: only a smaller or simpler diagram helps. | |
| 331 | StraightRoutes | none | A limit: only a smaller or simpler diagram helps. | |
| 332 | BlockTruncated | none | A limit: only a smaller or simpler diagram helps. | |
| 333 | LayoutUnknown | one | Change to 'tidy-tree' | `---\nconfig:\n  layout: tidy-tre\n---\nflowchart LR\nA --> B` |
| 334 | ElkNotInstalled | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 336 | TidyTreeConfigIgnored | none | Only the author knows what is meant; the message has the form. | |
| 337 | GridInvalidCoordinate | none | Only the author knows what is meant; the message has the form. | |
| 338 | GridCellAlignmentConflict | none | Only the author knows what is meant; the message has the form. | |
| 339 | GridRouteNotFound | none | The boxes stand too close: more room (`grid.rowGap`, `grid.columnGap`) is a matter of taste. | |
| 340 | GridRouteBudgetExhausted | none | The boxes stand too close: more room (`grid.rowGap`, `grid.columnGap`) is a matter of taste. | |
| 341 | GridRouteThroughLabel | none | The boxes stand too close: more room (`grid.rowGap`, `grid.columnGap`) is a matter of taste. | |
| 342 | GridPlacementUnknownId | none | The name may be new as well as misspelt, so any other would be a guess. | |
| 343 | GridPlacementExtra | none | Only the author knows what is meant; the message has the form. | |
| 344 | CurveUnknown | one | Change to 'basis' | `---\nconfig:\n  layout: grid\n  grid:\n    curve: bass\n---\nflowchart LR\nA --> B` |
| 345 | AsciiDropped | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 346 | ArchitecturePlacementIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 347 | SwimlaneLanesNotDrawn | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 348 | HtmlNotRendered | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 349 | MarkdownNotRead | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 350 | CallbackIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 351 | ConfigUnknownKey | one | Change to 'nodeSpacing' | `---\nconfig:\n  flowchart:\n    nodeSpacng: 80\n---\nflowchart LR\nA --> B` |
| 352 | ConfigRemovedKey | one | Remove this setting | `---\nconfig:\n  flowchart:\n    htmlLabels: true\n---\nflowchart LR\nA --> B` |
| 353 | ConfigSecureKey | none | Refused on purpose: a way around it is not offered. | |
| 354 | LookRemoved | one | Remove this setting | `---\nconfig:\n  look: classic\n---\nflowchart LR\nA --> B` |
| 355 | ConfigUnsafeValue | none | Refused on purpose: a way around it is not offered. | |
| 356 | ThemeVariableDropped | none | Refused on purpose: a way around it is not offered. | |
| 357 | ArchitectureSettingsIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 360 | UrlRefused | none | Refused on purpose: a way around it is not offered. | |
| 358 | C4BetaLayoutIgnored | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 359 | TooManyVertices | none | A limit: only a smaller or simpler diagram helps. | |
| 361 | LabelTooLong | none | A limit: only a smaller or simpler diagram helps. | |
| 370 | RasterTooLarge | none | A limit: only a smaller or simpler diagram helps. | |
| 371 | TooManyDiagnostics | none | A limit: only a smaller or simpler diagram helps. | |
| 372 | SourceOverSecurityLimit | none | A limit: only a smaller or simpler diagram helps. | |
| 373 | DeadlineExceeded | none | A limit: only a smaller or simpler diagram helps. | |
| 374 | InvalidMenuData | none | Only the author knows what is meant; the message has the form. | |
| 375 | NestedLink | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 376 | LinkTargetDropped | none | Only the author knows what is meant; the message has the form. | |
| 377 | NotInMermaid | none | Nothing is wrong in the text: the drawing leaves something out, and the message says what. | |
| 378 | DiagramTypeNotAllowed | none | Refused on purpose: a way around it is not offered. | |
| 390 | StylePropertyDropped | none | Only the author knows what is meant; the message has the form. | |
| 391 | StyleValueDropped | none | Only the author knows what is meant; the message has the form. | |
