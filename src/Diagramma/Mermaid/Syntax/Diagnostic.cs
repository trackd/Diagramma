namespace Diagramma.Mermaid;

/// <summary>How serious a diagnostic is.</summary>
public enum DiagnosticSeverity : byte {
    /// <summary>Info.</summary>
    Info,
    /// <summary>Warning.</summary>
    Warning,
    /// <summary>Error.</summary>
    Error,
}

/// <summary>Stable diagnostic identifiers shared by every diagram family; append new codes, never renumber.</summary>
public enum DiagnosticCode : ushort {
    /// <summary>none.</summary>
    None = 0,
    // Lexical and structural (1xx)
    /// <summary>Control characters are not allowed in diagram source.</summary>
    ControlCharacter = 100,
    /// <summary>Unterminated quoted string (Mermaid 13's <c>UNCLOSED_STRING</c>).</summary>
    UnterminatedString = 101,
    /// <summary>Unbalanced bracket.</summary>
    UnbalancedBracket = 102,
    // Statements (2xx)
    /// <summary>Expected a diagram header such as 'flowchart TD' (Mermaid 13's <c>UNSUPPORTED_DIAGRAM</c>).</summary>
    ExpectedHeader = 200,
    /// <summary>Direction must be TD, TB, BT, LR or RL (Mermaid 13's <c>UNKNOWN_DIRECTION</c>).</summary>
    InvalidDirection = 201,
    /// <summary>Expected an identifier of 1-512 letters, digits, '_' or '-'.</summary>
    InvalidIdentifier = 202,
    /// <summary>A keyword cannot be used as an identifier here.</summary>
    ReservedIdentifier = 203,
    /// <summary>Unexpected text (Mermaid 13's <c>UNEXPECTED</c>).</summary>
    UnexpectedToken = 204,
    /// <summary>Expected an edge such as '--&gt;', '---', '-.-&gt;', '==&gt;' or '-- text --&gt;'.</summary>
    InvalidEdge = 205,
    /// <summary>Malformed edge label.</summary>
    InvalidEdgeLabel = 206,
    /// <summary>Unterminated node shape.</summary>
    UnterminatedShape = 207,
    /// <summary>Unquoted node labels cannot contain brackets.</summary>
    InvalidShapeLabel = 208,
    /// <summary>Malformed '@{ }' attribute block.</summary>
    InvalidAttributes = 209,
    /// <summary>Unknown shape name (Mermaid 13's <c>UNKNOWN_SHAPE</c>).</summary>
    UnknownShape = 210,
    /// <summary>Malformed subgraph header.</summary>
    InvalidSubgraph = 211,
    /// <summary>'end' or '}' without an open subgraph, block or composite.</summary>
    UnmatchedEnd = 212,
    /// <summary>Subgraph is not closed with 'end' (Mermaid 13's <c>UNCLOSED_SUBGRAPH</c>).</summary>
    UnclosedSubgraph = 213,
    /// <summary>'direction' is only valid inside a subgraph.</summary>
    DirectionOutsideSubgraph = 214,
    /// <summary>Malformed or unsupported style statement.</summary>
    InvalidStyle = 215,
    /// <summary>Malformed linkStyle statement.</summary>
    InvalidLinkStyle = 216,
    /// <summary>Malformed click statement.</summary>
    InvalidClick = 217,
    /// <summary>Expected a message such as 'A-&gt;&gt;B: text' (arrows: -&gt;, --&gt;, -&gt;&gt;, --&gt;&gt;, -x, --x, -), --), &lt;&lt;-&gt;&gt;, &lt;&lt;--&gt;&gt;).</summary>
    InvalidMessage = 219,
    /// <summary>Expected a note such as 'Note left of A: text', 'Note right of A: text' or 'Note over A[,B]: text' (state notes: left of or right of, optionally a block ending in 'end note').</summary>
    InvalidNote = 220,
    /// <summary>Expected 'participant Id [as Label]', 'actor Id [as Label]' or 'create participant|actor Id'.</summary>
    InvalidParticipant = 221,
    /// <summary>'else' belongs to alt, 'and' to par and 'option' to critical.</summary>
    MisplacedBranch = 222,
    /// <summary>Block is not closed with 'end' (Mermaid 13's <c>UNCLOSED_BLOCK</c>).</summary>
    UnclosedBlock = 223,
    /// <summary>Expected 'autonumber', 'autonumber off' or 'autonumber start [step]'.</summary>
    InvalidAutonumber = 224,
    /// <summary>A box holds only participant declarations and cannot nest or appear inside a block.</summary>
    InvalidBox = 225,
    /// <summary>Malformed state declaration, or a state redeclared as a composite outside its scope.</summary>
    InvalidState = 226,
    /// <summary>'--' separates concurrent regions only inside a composite state.</summary>
    InvalidRegion = 227,
    /// <summary>Expected an attribute such as 'type name [PK|FK|UK] ["comment"]'.</summary>
    InvalidAttribute = 228,
    /// <summary>Expected a task such as 'name: score[: actors]' (journey) or 'name : [tags,] [id,] start, end|duration' (gantt).</summary>
    InvalidTask = 229,
    /// <summary>Expected a finite number.</summary>
    InvalidValue = 230,
    /// <summary>Expected a name after the keyword.</summary>
    InvalidSection = 231,
    /// <summary>Expected 'period : event[ : event …]', or ': event' continuing the previous period.</summary>
    InvalidEvent = 232,
    /// <summary>Expected a field such as 'start[-end]: "label"' or '+count: "label"'.</summary>
    InvalidField = 233,
    /// <summary>Bit ranges must ascend without overlapping.</summary>
    InvalidRange = 234,
    /// <summary>Expected a slice such as '"label" : value' with a value of zero or more.</summary>
    InvalidSlice = 235,
    /// <summary>Expected a point such as 'name[:::class]: [x, y] [radius: r, color: c, stroke-color: c, stroke-width: w]'.</summary>
    InvalidPoint = 236,
    /// <summary>Expected 'x-axis [title] ["a", "b", …]' or '[title] min --&gt; max' (categories on the x axis only).</summary>
    InvalidAxis = 237,
    /// <summary>Expected 'source,target,value' with two different names (quote a name with commas, doubling any quote inside).</summary>
    InvalidLink = 238,
    /// <summary>Expected '"label"' (a section) or '"label": value' (a leaf), optionally followed by ':::class'; only sections hold items.</summary>
    InvalidItem = 239,
    /// <summary>This identifier is already declared.</summary>
    DuplicateIdentifier = 240,
    /// <summary>Expected 'curve id["label"]{v, …}' or '{axis: v, …}', giving every axis exactly once.</summary>
    InvalidCurve = 241,
    /// <summary>Expected a date in the diagram's dateFormat, 'after id …', 'until id' or a duration such as '3d'.</summary>
    InvalidDate = 242,
    /// <summary>Unknown setting value, or 'dateFormat' after the first task.</summary>
    InvalidSetting = 243,
    /// <summary>Expected 'bar|line [name] [v, …]'; every series needs as many values as the others and as the x-axis categories.</summary>
    InvalidSeries = 244,
    /// <summary>Expected 'Macro(arg, …)' with balanced quotes and at least as many as the macro needs.</summary>
    InvalidArguments = 245,
    /// <summary>Operation is not possible here, such as merging a branch into itself or with nothing new, or cherry-picking from the current branch.</summary>
    InvalidOperation = 246,
    /// <summary>Front matter lines must be 'key: value', an indented continuation of the key above, or a '#' comment; keys appear once.</summary>
    InvalidFrontMatter = 247,
    /// <summary>Front matter is not closed with '---' (Mermaid 13's <c>UNCLOSED_FRONT_MATTER</c>).</summary>
    UnclosedFrontMatter = 248,
    /// <summary>Expected a directive such as '%%{init: { … }}%%' or '%%{wrap}%%', closed with '}%%'.</summary>
    InvalidDirective = 249,
    /// <summary>'accDescr {' is not closed with '}' (Mermaid 13's <c>UNCLOSED_DESCRIPTION</c>).</summary>
    UnclosedDescription = 250,
    /// <summary>An event modeling frame source is missing or appears later (Mermaid 13's <c>EVENTMODELING_UNKNOWN_SOURCE</c>).</summary>
    EventModelingUnknownSource = 251,
    /// <summary>An event modeling data reference is not declared (Mermaid 13's <c>EVENTMODELING_UNKNOWN_DATA</c>).</summary>
    EventModelingUnknownData = 252,
    /// <summary>An event modeling note or scenario refers to an unknown frame (Mermaid 13's <c>EVENTMODELING_UNKNOWN_FRAME</c>).</summary>
    EventModelingUnknownFrame = 253,
    /// <summary>An event modeling frame source has an incompatible kind (Mermaid 13's <c>EVENTMODELING_INVALID_SOURCE</c>).</summary>
    EventModelingInvalidSource = 254,
    /// <summary>An Agentflow connector replaces a previously mentioned vertex (Mermaid 13's <c>AGENTFLOW_CONNECTOR_REPLACED</c>).</summary>
    AgentflowConnectorReplaced = 255,
    /// <summary>Metadata on a vertex is discarded when a later flow declaration replaces it (Mermaid 13's <c>AGENTFLOW_METADATA_DROPPED</c>).</summary>
    AgentflowMetadataDropped = 256,
    /// <summary>A flow containment assignment would close a cycle and is dropped (Mermaid 13's <c>CONTAINMENT_VIOLATION</c>).</summary>
    AgentflowContainmentViolation = 257,
    /// <summary>A vertex's view metadata is ignored; only flows can be collapsed (Mermaid 13's <c>AGENTFLOW_VIEW_IGNORED</c>).</summary>
    AgentflowViewIgnored = 258,
    // 259 was AgentflowCallbackIgnored; agentflow gives CallbackIgnored (350) at its first callback, as Mermaid 13 does.
    /// <summary>A removed Agentflow shape is drawn as the rounded task default.</summary>
    AgentflowShapeRemoved = 260,
    /// <summary>A valid flow shape is unsupported by Agentflow and drawn as the rounded task default.</summary>
    AgentflowShapeUnsupported = 261,
    /// <summary>An Agentflow label or label type is converted to a supported display value (Mermaid 13's <c>NODE_DATA_COERCED</c>).</summary>
    AgentflowNodeDataCoerced = 262,
    /// <summary>The reserved connectors id has no declared connector or flow and is omitted (Mermaid 13's <c>AGENTFLOW_RESERVED_ID</c>).</summary>
    AgentflowReservedId = 263,
    /// <summary>A composite state has more than one authored description or alias label (Mermaid 13's <c>COMPOSITE_DESCRIPTION</c>).</summary>
    CompositeStateDescriptions = 264,
    /// <summary>A state description or quoted label is empty.</summary>
    EmptyStateLabel = 265,
    /// <summary>A JSON document or data-diagram statement is malformed (Mermaid 13's <c>JSON_PARSE</c>).</summary>
    InvalidJson = 266,
    /// <summary>An object repeats a decoded key; every member is retained in source order.</summary>
    DuplicateDataKey = 267,
    /// <summary>A data path names no eligible value, or attempts to collapse the document root (Mermaid 13's <c>JSON_PATH_UNKNOWN</c>).</summary>
    InvalidDataPath = 268,
    /// <summary>A YAML data document is malformed.</summary>
    InvalidYaml = 269,
    /// <summary>A YAML construct is recognized but not yet represented by the data reader.</summary>
    UnsupportedYaml = 270,
    /// <summary>A C4 beta field does not apply to its element kind and is retained without effect.</summary>
    C4BetaFieldIgnored = 271,
    /// <summary>A C4 beta style entry or unreadable style line is retained without effect (Mermaid 13's <c>C4BETA_STYLE_IGNORED</c>).</summary>
    C4BetaStyleIgnored = 272,
    /// <summary>A numbered C4 beta relation is outside a dynamic view; its number is not drawn (Mermaid 13's <c>C4BETA_STEP_IGNORED</c>).</summary>
    C4BetaStepIgnored = 273,
    /// <summary>A Sankey value is retained but contributes zero because it is negative or not finite (Mermaid 13's <c>SANKEY_INVALID_VALUE</c>).</summary>
    SankeyInvalidValue = 274,
    /// <summary>A Sankey value uses its numeric prefix and ignores trailing text (Mermaid 13's <c>SANKEY_VALUE_TRAILING_TEXT</c>).</summary>
    SankeyValueTrailingText = 275,
    /// <summary>A Git commit replaces an earlier commit with the same explicit id (Mermaid 13's <c>GIT_DUPLICATE_ID</c>).</summary>
    GitCommitReplaced = 276,
    /// <summary>An unknown Gantt reference is ignored; a list with no known references uses the current Gantt date (Mermaid 13's <c>GANTT_UNKNOWN_TASK</c>).</summary>
    GanttUnknownReference = 277,
    /// <summary>A later ZenUML starter replaces an earlier starter (Mermaid 13's <c>ZENUML_DUPLICATE_STARTER</c>).</summary>
    ZenUmlDuplicateStarter = 278,
    /// <summary>A ZenUML participant width is not finite and positive (Mermaid 13's <c>ZENUML_INVALID_WIDTH</c>).</summary>
    ZenUmlInvalidWidth = 279,
    /// <summary>A ZenUML block is missing its closing brace (Mermaid 13's <c>ZENUML_UNCLOSED_BLOCK</c>).</summary>
    ZenUmlUnclosedBlock = 280,
    /// <summary>ZenUML syntax exceeds the parser's nesting safety limit.</summary>
    ZenUmlNestingLimit = 281,
    /// <summary>ZenUML syntax exceeds the parser's participant safety limit.</summary>
    ZenUmlParticipantLimit = 282,
    /// <summary>A ZenUML block comment consumes the rest of the source without a closing marker.</summary>
    ZenUmlUnterminatedComment = 283,
    /// <summary>A ZenUML fragment header without a body is drawn as an empty frame (Mermaid 13's <c>ZENUML_INCOMPLETE</c>).</summary>
    ZenUmlIncompleteFragment = 284,
    /// <summary>A ZenUML alternative header without a body is drawn as an empty section (Mermaid 13's <c>ZENUML_INCOMPLETE</c>).</summary>
    ZenUmlIncompleteSection = 285,
    /// <summary>A quoted string runs over a line break, which Mermaid 13 keeps in its text; reported at the opening quote.</summary>
    MultilineString = 286,
    /// <summary>A ZenUML group inside another group is shown beside it.</summary>
    ZenUmlNestedGroup = 287,
    /// <summary>Malformed <c>mermaid id["Title"] {</c> block.</summary>
    InvalidEmbeddedDiagram = 288,
    /// <summary>A <c>mermaid id {</c> block has no closing <c>}</c>.</summary>
    UnclosedEmbeddedDiagram = 289,
    /// <summary>An embedded diagram does not start with a diagram type (Mermaid 13's <c>EMBED_NO_TYPE</c>).</summary>
    EmbeddedDiagramWithoutType = 290,
    /// <summary>Embedded diagrams nest more than four deep (Mermaid 13's <c>EMBED_DEPTH</c>).</summary>
    EmbeddedDiagramTooDeep = 291,
    /// <summary>The id of an embedded diagram also names another block, a subgraph, or a node or state with its own label (Mermaid 13's <c>EMBED_DUPLICATE_ID</c>).</summary>
    DuplicateEmbeddedDiagram = 292,
    /// <summary>A state's <c>@{ … }</c> is not the <c>view: collapsed</c> of an embedded diagram (Mermaid 13's <c>STATE_DATA</c>).</summary>
    InvalidStateData = 293,
    /// <summary>An embedded diagram's configuration sets something other than diagram sections; its host's value is used (Mermaid 13's <c>EMBED_CONFIG_IGNORED</c>).</summary>
    EmbeddedConfigurationIgnored = 294,
    /// <summary>The source embeds more diagrams, or more of them under a long configuration, than are read.</summary>
    TooManyEmbeddedDiagrams = 295,
    // 3xx: Diagramma renderer limits. These describe what Diagramma's own layout and cell renderer can draw, not
    // Mermaid syntax: the tree is complete when only 3xx codes are reported, and a host that draws the tree itself can
    // ignore them. Layout reports them on the document it arranges.
    /// <summary>An attribute that Diagramma does not draw.</summary>
    UnsupportedAttribute = 300,
    /// <summary>A label has characters that are not allowed.</summary>
    InvalidLabelText = 301,
    /// <summary>Too many edges for layout (Mermaid 13's <c>EDGE_LIMIT</c>).</summary>
    TooManyEdges = 302,
    // 303 is retired.
    /// <summary>Subgraphs nest too deeply for layout (Mermaid 13's <c>DEPTH_LIMIT</c>).</summary>
    SubgraphTooDeep = 304,
    /// <summary>The diagram has no nodes.</summary>
    EmptyDiagram = 305,
    /// <summary>
    /// The diagram could not be laid out: a link finds no way, or the drawing has a size no image can have. No limit can be raised for it;
    /// a limit has a code of its own (<see cref="TooManyVertices"/>, <see cref="DrawingTooLarge"/>).
    /// </summary>
    LayoutFailed = 306,
    /// <summary>Statement is parsed but not rendered.</summary>
    NotRendered = 307,
    /// <summary>Source is too large to render (Mermaid 13's <c>SOURCE_LIMIT</c>).</summary>
    SourceTooLarge = 308,
    /// <summary>Too many nodes for layout (Mermaid 13's <c>NODE_LIMIT</c>).</summary>
    TooManyNodes = 309,
    /// <summary>Too many statements for layout.</summary>
    TooManyStatements = 310,
    /// <summary>Blocks nest too deeply for layout (Mermaid 13's <c>DEPTH_LIMIT</c>).</summary>
    NestingTooDeep = 311,
    /// <summary>Cannot deactivate a participant that is not active (Mermaid 13's <c>SEQUENCE_INACTIVE</c>).</summary>
    InactiveParticipant = 312,
    /// <summary>Front matter over 64 lines, or accessibility text over 4096 characters, is too long to render.</summary>
    MetadataTooLong = 313,
    /// <summary>An identifier has more than 512 characters.</summary>
    IdentifierTooLong = 314,
    /// <summary>A label has more characters than <see cref="PixelLayoutOptions.MaxLabelLength"/>, or a limit of its own, allows.</summary>
    TextTooLong = 315,
    /// <summary>Value is outside the range the renderer draws (block columns and widths 1-64, radar ticks 1-16, packet bits 0-4095, quadrant points 0-1, configuration lengths ±16,384 and font sizes ±1,024).</summary>
    ValueOutOfRange = 316,
    /// <summary>A macro call has more than 12 arguments.</summary>
    TooManyArguments = 317,
    /// <summary>An Agentflow configuration value cannot be honored; its default is used (Mermaid 13's <c>AGENTFLOW_CONFIG_INVALID</c>).</summary>
    AgentflowConfigInvalid = 318,
    // 319 was HtmlDropped, per label; Mermaid 13.0.0 renamed it HTML_NOT_RENDERED, given once per render (HtmlNotRendered, 348).
    /// <summary>Math syntax is shown as literal text (Mermaid 13's <c>MATH_NOT_RENDERED</c>).</summary>
    MathNotRendered = 320,
    /// <summary>Icon syntax is shown as literal text (Mermaid 13's <c>ICON_NOT_RENDERED</c>).</summary>
    IconNotRendered = 321,
    /// <summary>The source sets more styles, or gives more classes, than <see cref="PixelLayoutOptions.MaxStyleEntries"/> allows.</summary>
    StyleLimitExceeded = 322,
    /// <summary>Final group membership contains a cycle that cannot be laid out.</summary>
    CyclicContainment = 323,
    /// <summary>A categorical plot has fewer values than categories; absent points are not drawn.</summary>
    MissingSeriesValues = 324,
    /// <summary>A later x-axis changes the displayed scale; earlier plots retain their original coordinates.</summary>
    PlotBeforeAxis = 325,
    /// <summary>A Gantt start/end dependency cycle has no schedulable date.</summary>
    GanttDependencyCycle = 326,
    /// <summary>A parsed Gantt task cannot be resolved to a valid nondecreasing interval.</summary>
    GanttScheduleUnresolved = 327,
    /// <summary>A second treemap row or tree view node starts on the line of the one before it.</summary>
    StatementsOnOneLine = 328,
    /// <summary>A warning: the cell drawing is wider than the columns asked for. It is drawn anyway, never cropped (Mermaid 13's <c>ASCII_TOO_WIDE</c>).</summary>
    CellsTooWide = 329,
    /// <summary>
    /// The drawing would be larger than a limit allows: one in text at any width, or a picture over a limit of the raster options or the
    /// security profile (Mermaid 13's <c>OUTPUT_LIMIT</c>).
    /// </summary>
    DrawingTooLarge = 330,
    /// <summary>
    /// A warning: the cell router found no route for some edges within its search budget, and they are drawn on a plain straight
    /// route that may cross boxes or other lines (Mermaid 13's <c>ASCII_ROUTE</c>). Or a layout in lanes spent its work budget: the
    /// message says how many links got a plain route, or were not tidied to the end.
    /// Also reported for a graph in pixels past its
    /// <see cref="PixelLayoutOptions.MaxVertices"/>, whose longest edges are drawn straight.
    /// </summary>
    StraightRoutes = 331,
    /// <summary>
    /// A warning: a block span over 1,000 columns, or a <c>space</c> over 100,000 cells, is cut to that, as Mermaid 13 cuts it
    /// (Mermaid 13's <c>BLOCK_TRUNCATED</c>). Reported once per diagram, at the first one.
    /// </summary>
    BlockTruncated = 332,
    /// <summary>
    /// A warning: no layout engine has the <c>layout</c> name, so the diagram's own engine draws it (Mermaid 13's
    /// <c>LAYOUT_UNKNOWN</c>). SVG and PNG only: text output always lays out with the layered engine.
    /// </summary>
    LayoutUnknown = 333,
    /// <summary>
    /// A warning: <c>elk</c> and <c>elk.*</c> need Mermaid's ELK layout plugin, which this library does not have, so the
    /// diagram's own engine draws it (Mermaid 13's <c>ELK_NOT_INSTALLED</c>).
    /// </summary>
    ElkNotInstalled = 334,
    // 335 was GridNotInstalled: the grid layout plugin is built in now.
    /// <summary>
    /// A warning: <c>tidyTree.orientation</c> is not <c>auto</c>, <c>two-sided</c>, <c>TB</c>, <c>BT</c>, <c>LR</c> or <c>RL</c>,
    /// so the tidy-tree engine uses <c>auto</c> (Mermaid 13's <c>TIDY_TREE_CONFIG_IGNORED</c>).
    /// </summary>
    TidyTreeConfigIgnored = 336,
    /// <summary>
    /// An error: a <c>grid.placements</c> row, column, span or offset is not a safe integer, so the <c>grid</c> engine lays
    /// nothing out (Mermaid 13's <c>GRID_INVALID_COORDINATE</c>).
    /// </summary>
    GridInvalidCoordinate = 337,
    /// <summary>
    /// An error: items in one cell of the <c>grid</c> engine ask for different vertical alignments (Mermaid 13's
    /// <c>GRID_CELL_ALIGNMENT_CONFLICT</c>).
    /// </summary>
    GridCellAlignmentConflict = 338,
    /// <summary>
    /// An error: the <c>grid</c> engine finds no route for an edge between the boxes around it (Mermaid 13's
    /// <c>GRID_ROUTE_NOT_FOUND</c>).
    /// </summary>
    GridRouteNotFound = 339,
    /// <summary>
    /// A warning: the <c>grid</c> engine spent its routing budget, and some edges are drawn straight between their boxes
    /// or some labels stand where they were first tried (Mermaid 13's <c>GRID_ROUTE_BUDGET_EXHAUSTED</c>).
    /// </summary>
    GridRouteBudgetExhausted = 340,
    /// <summary>
    /// A warning: the <c>grid</c> engine found no way around a label, and an edge runs through another edge's label
    /// (Mermaid 13's <c>GRID_ROUTE_THROUGH_LABEL</c>).
    /// </summary>
    GridRouteThroughLabel = 341,
    /// <summary>
    /// A warning: <c>grid.placements</c> names an id that is no node or group of the diagram, and it is ignored (Mermaid
    /// 13's <c>GRID_PLACEMENT_UNKNOWN_ID</c>).
    /// </summary>
    GridPlacementUnknownId = 342,
    /// <summary>
    /// A warning: <c>grid.placements</c> has more entries for an id than the id occurs, and the extra ones are ignored
    /// (Mermaid 13's <c>GRID_PLACEMENT_EXTRA</c>).
    /// </summary>
    GridPlacementExtra = 343,
    /// <summary>
    /// A warning: <c>grid.curve</c> names no curve, and edges are drawn with the default <c>rounded</c> curve (Mermaid 13's
    /// <c>CURVE_UNKNOWN</c>).
    /// </summary>
    CurveUnknown = 344,
    /// <summary>
    /// A warning: text output cannot show something the source asks for, such as a <c>layout</c> other than the layered
    /// engine, and draws without it (Mermaid 13's <c>ASCII_DROPPED</c>).
    /// </summary>
    AsciiDropped = 345,
    /// <summary>
    /// A warning: an architecture diagram's <c>layout</c> names an engine that places services by its own rules, such as
    /// <c>layered</c>, <c>tidy-tree</c> or <c>grid</c>; it does not place services on the sides their edges name, and the
    /// warning says what else it ignores (Mermaid 13's <c>ARCHITECTURE_PLACEMENT_IGNORED</c>).
    /// </summary>
    ArchitecturePlacementIgnored = 346,
    /// <summary>
    /// A warning: <c>layout: swimlane</c> draws lanes only for a flowchart; another diagram's groups are placed side by side
    /// as plain groups (Mermaid 13's <c>SWIMLANE_LANES_NOT_DRAWN</c>).
    /// </summary>
    SwimlaneLanesNotDrawn = 347,
    /// <summary>
    /// A warning, once per diagram: a label holds an HTML tag that SVG and PNG output do not draw, such as <c>&lt;div&gt;</c> or
    /// <c>&lt;table&gt;</c>, and the tag is shown as written (Mermaid 13's <c>HTML_NOT_RENDERED</c>). Text output does not warn.
    /// </summary>
    HtmlNotRendered = 348,
    /// <summary>
    /// A warning, once per diagram: a label that is no markdown string holds markdown, such as <c>**bold**</c>, <c>_it_</c> or a
    /// link to a URL, and its marks are drawn as written (Mermaid 13's <c>MARKDOWN_NOT_READ</c>). Markdown is read only in
    /// <c>"`…`"</c>, or in every label of a type under <c>markdownAlwaysOn</c>.
    /// </summary>
    MarkdownNotRead = 349,
    /// <summary>
    /// A warning, once per diagram: a flowchart, class or gantt diagram binds a callback (<c>click A callback</c>,
    /// <c>call f()</c>, class <c>callback</c>), which rendering never runs; it is kept as a <see cref="Diagramma.Rendering.SceneCallback"/>
    /// for the host to dispatch (Mermaid 13's <c>CALLBACK_IGNORED</c>, given without the interactions plugin).
    /// </summary>
    CallbackIgnored = 350,
    /// <summary>
    /// A warning: front matter <c>config</c> or an <c>init</c> directive sets a key that Mermaid 13's config schema does not have,
    /// and the key is ignored (Mermaid 13's <c>CONFIG_UNKNOWN_KEY</c>). Theme variables are free and never warn.
    /// </summary>
    ConfigUnknownKey = 351,
    /// <summary>
    /// A warning: diagram text sets a config key that Mermaid 13 removed, such as <c>themeCSS</c>, <c>htmlLabels</c> or
    /// <c>dompurifyConfig</c>, and it has no effect (Mermaid 13's <c>CONFIG_REMOVED_KEY</c>).
    /// </summary>
    ConfigRemovedKey = 352,
    /// <summary>
    /// A warning: diagram text sets a key only the integrator may set, such as <c>securityLevel</c>, <c>maxEdges</c> or
    /// <c>maxTextSize</c>, and it is ignored (Mermaid 13's <c>CONFIG_SECURE_KEY</c>). The host sets these through
    /// the layout and SVG options.
    /// </summary>
    ConfigSecureKey = 353,
    /// <summary>
    /// A warning, once per diagram: diagram text sets <c>look</c>, at the top level or in a diagram section, which Mermaid 13
    /// removed; the diagram is drawn plain (Mermaid 13's <c>LOOK_REMOVED</c>, given without the hand-drawn plugin).
    /// </summary>
    LookRemoved = 354,
    /// <summary>
    /// A warning: diagram text gives a config key a string that holds <c>&lt;</c>, <c>&gt;</c> or <c>url(data:</c>, and the value
    /// is ignored (Mermaid 13's <c>CONFIG_UNSAFE_VALUE</c>). The path counts list items by index, as in <c>flowchart.0.curve</c>.
    /// </summary>
    ConfigUnsafeValue = 355,
    /// <summary>
    /// A warning: diagram text sets a theme variable to a CSS colour function outside the characters diagram text may hold,
    /// such as <c>color-mix(…)</c>, <c>light-dark(…)</c> or <c>rgb(255 0 0 / 50%)</c>, and the variable keeps its theme's value
    /// (Mermaid 13's <c>THEME_VARIABLE_DROPPED</c>).
    /// </summary>
    ThemeVariableDropped = 356,
    /// <summary>
    /// A warning, once per diagram: an architecture diagram's <c>architecture</c> section sets a key Mermaid 13 reads nowhere:
    /// the six fcose settings (<c>randomize</c>, <c>nodeSeparation</c>, <c>idealEdgeLengthMultiplier</c>, <c>edgeElasticity</c>,
    /// <c>numIter</c>, <c>seed</c>), <c>fontSize</c> or <c>useWidth</c> (Mermaid 13's <c>ARCHITECTURE_SETTINGS_IGNORED</c>).
    /// </summary>
    ArchitectureSettingsIgnored = 357,
    /// <summary>
    /// A warning: with <see cref="PixelLayoutOptions.ImageLabels"/> on, a label's image names a URL that is not http, https,
    /// relative or a <c>data:image</c> png, jpeg, gif or webp, and its alt text is drawn instead; or a link in a label, or a click
    /// statement's, names one that is not http, https, mailto or relative, and is dropped (Mermaid 13's <c>URL_REFUSED</c>).
    /// </summary>
    UrlRefused = 360,
    /// <summary>
    /// A warning: a <c>c4-beta</c> diagram's <c>layout</c> names an engine other than <c>layered</c>, which always lays it out
    /// (Mermaid 13's <c>C4BETA_LAYOUT_IGNORED</c>).
    /// </summary>
    C4BetaLayoutIgnored = 358,
    /// <summary>
    /// The pixel layout needs more boxes, border crossings and edge bends than <see cref="PixelLayoutOptions.MaxVertices"/> allows. A
    /// host that raises it draws the diagram. The layered layout draws its longest edges straight first (<see cref="StraightRoutes"/>).
    /// </summary>
    TooManyVertices = 359,
    /// <summary>A label or a note is too long for layout.</summary>
    LabelTooLong = 361,
    /// <summary>
    /// A warning: the arranged diagram is drawn as SVG, but its raster at scale 1 is over 16 megapixels, or its shapes, as those
    /// with very wide lines, would paint too many pixels, so a PNG or other raster is not made (<c>PixelScene.CanRasterize</c>, <c>ImageRenderer.TryRenderPng</c>).
    /// </summary>
    RasterTooLarge = 370,
    /// <summary>
    /// A warning at the end of the text: the document reported more than 1,000 diagnostics and the rest were dropped. A
    /// dropped error still counts, so the diagram is not drawn.
    /// </summary>
    TooManyDiagnostics = 371,
    /// <summary>
    /// An error at the start of the text: the source is longer than the host's <c>SecurityProfile.MaxSourceLength</c>, so it is not
    /// arranged. Mermaid 13 refuses a source over its <c>maxTextSize</c> the same way ("Maximum text size in diagram exceeded").
    /// </summary>
    SourceOverSecurityLimit = 372,
    /// <summary>An error at the start of the text: arrange took longer than the host's <c>SecurityProfile.Deadline</c>, so nothing is drawn.</summary>
    DeadlineExceeded = 373,
    /// <summary>
    /// A warning: the text of a sequence <c>links</c> or <c>properties</c> statement is not a JSON value, so the participant's menu
    /// ignores it (Mermaid 13's <c>SEQUENCE_MENU_DATA</c>).
    /// </summary>
    InvalidMenuData = 374,
    /// <summary>
    /// A warning: a label inside a linked node or edge has a link of its own, which is drawn as plain text, as one link cannot
    /// hold another (Mermaid 13's <c>NESTED_LINK</c>).
    /// </summary>
    NestedLink = 375,
    /// <summary>
    /// A warning: the <c>target</c> of a link in a label is not <c>_self</c>, <c>_blank</c>, <c>_parent</c> or <c>_top</c>, so the
    /// link opens as one without a target does (Mermaid 13's <c>LINK_TARGET_DROPPED</c>).
    /// </summary>
    LinkTargetDropped = 376,
    /// <summary>
    /// A warning: Mermaid 13 refuses this, though its meaning is plain, so the diagram is drawn here and other Mermaid tools refuse it,
    /// such as <c>Flowchart</c> for <c>flowchart</c>, or a sankey name with a letter outside English.
    /// </summary>
    NotInMermaid = 377,
    /// <summary>
    /// An error where the type is named: the host's <c>SecurityProfile.AllowedTypes</c> does not have this type of diagram, so it is not drawn.
    /// </summary>
    DiagramTypeNotAllowed = 378,
    // 379-389 stay reserved.
    /// <summary>
    /// A warning: a <c>style</c>, <c>classDef</c> or <c>linkStyle</c> names a property that is not supported, so the declaration is
    /// ignored; the rest of the statement is drawn (Mermaid 13's <c>STYLE_PROPERTY_DROPPED</c>).
    /// </summary>
    StylePropertyDropped = 390,
    /// <summary>
    /// A warning: a <c>style</c>, <c>classDef</c> or <c>linkStyle</c> gives a property a value it does not take, so the declaration is
    /// ignored; the rest of the statement is drawn (Mermaid 13's <c>STYLE_VALUE_DROPPED</c>).
    /// </summary>
    StyleValueDropped = 391,
}

/// <summary>Additional information associated with a diagnostic.</summary>
public readonly record struct DiagnosticRelatedInformation {
    internal DiagnosticRelatedInformation(SourceSpan span, string message) => (Span, Message) = (span, message);

    /// <summary>The place in the source.</summary>
    public SourceSpan Span { get; internal init; }

    /// <summary>What the place has to do with it. Control characters quoted from the source are visible ones, as in <see cref="Diagnostic.Message"/>.</summary>
    public string Message => ControlText.Visible(field);
}

/// <summary>An error or a warning about a Mermaid source: what is wrong, how bad it is, and where it stands.</summary>
/// <example><code>
/// string source = "flowchart LR\nCart[Cart --&gt; Pay";
/// using MermaidDocument document = MermaidDocument.Parse(source);
/// foreach (Diagnostic mistake in document.Diagnostics) {
///     string where = source.Substring(mistake.Span.Start, mistake.Span.Length);
///     Console.WriteLine($"{mistake.Severity} {mistake.Code} at \"{where}\": {mistake.Message}");
/// }
/// </code></example>
public readonly record struct Diagnostic {
    internal Diagnostic(DiagnosticSeverity severity, SourceSpan span, DiagnosticCode code) => (Severity, Span, Code) = (severity, span, code);

    /// <summary>Whether it stops the drawing.</summary>
    public DiagnosticSeverity Severity { get; }
    /// <summary>The place in the source; empty at the start for one that is about the whole diagram.</summary>
    public SourceSpan Span { get; internal init; }
    /// <summary>What kind of problem it is.</summary>
    public DiagnosticCode Code { get; }
    /// <summary>The message when it is not the code's own, as written: what it quotes from the source is untrusted text (<see cref="Message"/>).</summary>
    internal string? SpecificMessage { get; init; }
    /// <summary>Other source locations and descriptions associated with this diagnostic.</summary>
    public IReadOnlyList<DiagnosticRelatedInformation> Related { get => field ?? []; internal init => field = value.Count == 0 ? null! : value; }
    /// <summary>
    /// An English description of the problem. A name or value it quotes comes from the source; control characters, line breaks and BiDi
    /// controls in it are written as visible characters, so that a terminal or a log can print it.
    /// </summary>
    public string Message => SpecificMessage is { } message ? ControlText.Visible(message) : DiagnosticMessages.Get(Code);
    /// <summary>Mermaid 13's code for the same problem, such as <c>UNCLOSED_STRING</c> or <c>EDGE_LIMIT</c>; null when it has none.</summary>
    public string? MermaidCode => Code.ToMermaidCode();

    /// <summary>A one-line description for logs.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Severity} DGM{(int)Code} {Span}: {Message}");
}

internal static class DiagnosticMessages {
    internal const string EventModelingInvalidXmlText =
        "Data contains characters that cannot be represented in XML and may be replaced in SVG output.";
    internal const string EventModelingUnclosedDataStart = "Unclosed data: the `{` at line ";
    internal const string EventModelingUnclosedDataEnd =
        " is not closed. Inline data ends with `}` on its line; a data block starts a new line after `{` and ends with `}` on a line of its own.";
    internal const string EventModelingUnclosedQuoteStart = "Unclosed quote: the `";
    internal const string EventModelingUnclosedQuoteLine = "` at line ";
    internal const string EventModelingUnclosedQuoteClose = " has no closing `";
    internal const string EventModelingUnclosedQuoteEnd = "` on its line. Inline data in quotes ends on the line it starts.";
    internal const string EventModelingUnexpectedCharactersStart = "Unexpected character `";
    internal const string EventModelingUnexpectedCharactersEnd =
        "`; names are ASCII letters, digits and `_`, and start with a letter or `_`.";
    internal const string EventModelingExpectedFrameIdAtEnd =
        "Expected a frame id such as `01`, got the end of the text.";
    internal const string EventModelingExpectedKindAtEnd =
        "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), got the end of the text.";
    internal const string EventModelingExpectedNameAtEnd =
        "Expected a name, got the end of the text.";
    internal const string EventModelingExpectedNameAfterDotAtEnd =
        "Expected a name, got the end of the text; a name goes after each `.`.";
    internal const string EventModelingExpectedBlockAtEnd =
        "Expected a data block: `{`, its lines, then `}` on a line of its own, got the end of the text.";
    internal const string EventModelingExpectedInlineDataAtEnd =
        "Expected inline data such as `{ … }` or `\"…\"`, got the end of the text.";
    internal const string EventModelingExpectedDataTypeAtEnd =
        "Expected a data type such as `json`, got the end of the text.";
    internal const string EventModelingExpectedBacktickAtEnd =
        "Expected `` ` ``, got the end of the text.";
    internal const string EventModelingExpectedCloseReferenceAtEnd =
        "Expected `]]`, got the end of the text.";
    internal const string EventModelingExpectedGivenAtEnd =
        "Expected `given`, got the end of the text.";
    internal const string EventModelingExpectedWhenOrThenAtEnd =
        "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`), `when` or `then`, got the end of the text.";
    internal const string EventModelingExpectedThenAtEnd =
        "Expected a kind (`ui`, `pcr`, `cmd`, `rmo` or `evt`) or `then`, got the end of the text.";
    internal const string EventModelingExpectedStatementAtEnd =
        "Expected a statement such as `tf 01 evt Name` or the end of the text, got the end of the text.";
    internal const string EventModelingAfterDotHint = "; a name goes after each `.`";
    internal const string EventModelingNameStartHint = "; a name starts with a letter or `_`";
    internal const string EventModelingKeywordNameEnd = "` is a keyword and cannot be a name";
    internal const string EventModelingFrameIdHint = "; a frame id has one to three digits";
    internal const string EventModelingInlineBlockHint = "; a block starts a new line after `{`, and its `}` stands on a line of its own";
    internal const string EventModelingBlockInlineHint =
        "; inline data stays on one line; write a multi-line block as `data Name { … }` and refer to it with `[[Name]]`";
    internal const string EventModelingStepDotHint = "; a `gwt` step names an entity without a `.`";
    internal const string EventModelingStatementBlockHint =
        "; inline data after a frame stays on one line; write a multi-line block as `data Name { … }` and refer to it with `[[Name]]`";
    internal const string EventModelingFramePartsHint =
        "; a frame takes its parts in this order: `->>` sources, then `[[data]]`, then inline data";
    internal const string EventModelingDataTypeHint = "; a data type goes right before its data, as in `` `json` { … } ``";
    internal const string EventModelingKeywordCaseHint = "; keywords are written in lower case";

    internal static string EventModelingUnknownSource(ReadOnlySpan<char> frame, ReadOnlySpan<char> source, bool comesLater) =>
        comesLater
            ? $"Frame {frame} names the source frame {source}, which comes after it, so no relation is drawn from it: a source must come first."
            : $"Frame {frame} names the source frame {source}, which no frame has, so no relation is drawn from it.";

    internal static string EventModelingInvalidSource(ReadOnlySpan<char> target, ReadOnlySpan<char> expected, ReadOnlySpan<char> source) =>
        $"A {target} can only receive input from a {expected}, not from '{source}'.";

    internal static string EventModelingUnknownData(ReadOnlySpan<char> frame, ReadOnlySpan<char> data) =>
        $"Frame {frame} refers to the data `{data}`, which no `data` block defines, so it shows no data from it.";

    internal static string EventModelingUnknownFrame(ReadOnlySpan<char> frame, bool scenario) =>
        scenario ? $"This `gwt` is on frame {frame}, which no frame has." : $"This note is on frame {frame}, which no frame has.";

    internal static string Get(DiagnosticCode code) => code switch {
        DiagnosticCode.ControlCharacter => "Control characters are not allowed in diagram source.",
        DiagnosticCode.UnterminatedString => "Unterminated quoted string.",
        DiagnosticCode.UnbalancedBracket => "Unbalanced bracket.",
        DiagnosticCode.ExpectedHeader => "Expected a diagram header such as 'flowchart TD'.",
        DiagnosticCode.InvalidDirection => "Direction must be TD, TB, BT, LR or RL.",
        DiagnosticCode.InvalidIdentifier => "Expected an identifier of 1-512 letters, digits, '_' or '-'.",
        DiagnosticCode.ReservedIdentifier => "A keyword cannot be used as an identifier here.",
        DiagnosticCode.UnexpectedToken => "Unexpected text.",
        DiagnosticCode.InvalidEmbeddedDiagram => "Malformed embedded diagram. " + Parsing.EmbeddedBlocks.Hint,
        DiagnosticCode.UnclosedEmbeddedDiagram => "An embedded diagram has no closing '}'. Add it on its own line.",
        DiagnosticCode.EmbeddedDiagramWithoutType => "An embedded diagram must start with a diagram type, such as 'sequenceDiagram'.",
        DiagnosticCode.EmbeddedDiagramTooDeep => "Embedded diagrams nest more than 4 deep.",
        DiagnosticCode.DuplicateEmbeddedDiagram => "The id of an embedded diagram is already used. Give the block its own id.",
        DiagnosticCode.InvalidStateData => "A state takes only '@{ view: collapsed }', which folds an embedded diagram.",
        DiagnosticCode.EmbeddedConfigurationIgnored => "An embedded diagram can set only diagram sections; the rest comes from its host.",
        DiagnosticCode.TooManyEmbeddedDiagrams => "Too many embedded diagrams; the safety limit is 1000, fewer under a long configuration.",
        DiagnosticCode.ZenUmlDuplicateStarter => "A later starter replaces the previous starter.",
        DiagnosticCode.ZenUmlInvalidWidth => "Participant width must be finite and positive; the default is used.",
        DiagnosticCode.ZenUmlUnclosedBlock => "Unclosed ZenUML block; expected '}'.",
        DiagnosticCode.ZenUmlNestingLimit => "ZenUML syntax exceeds the nesting safety limit.",
        DiagnosticCode.ZenUmlParticipantLimit => "ZenUML syntax exceeds the participant safety limit.",
        DiagnosticCode.ZenUmlUnterminatedComment => "Unclosed ZenUML block comment; the rest of the source is ignored.",
        DiagnosticCode.ZenUmlIncompleteFragment => "This ZenUML fragment has no '{ }' body; an empty frame is shown.",
        DiagnosticCode.ZenUmlIncompleteSection => "This ZenUML section has no '{ }' body; an empty section is shown.",
        DiagnosticCode.ZenUmlNestedGroup => "ZenUML groups cannot nest; the inner group is shown as a separate group.",
        DiagnosticCode.MultilineString => "This string runs over a line break, which stays in its text; close the quote on its own line if that was not meant.",
        DiagnosticCode.InvalidEdge => "Expected an edge such as '-->', '---', '-.->', '==>' or '-- text -->'.",
        DiagnosticCode.InvalidEdgeLabel => "Malformed edge label.",
        DiagnosticCode.UnterminatedShape => "Unterminated node shape.",
        DiagnosticCode.InvalidShapeLabel => "Unquoted node labels cannot contain brackets.",
        DiagnosticCode.InvalidAttributes => "Malformed '@{ }' attribute block.",
        DiagnosticCode.UnknownShape => "Unknown shape name.",
        DiagnosticCode.InvalidSubgraph => "Malformed subgraph header.",
        DiagnosticCode.UnmatchedEnd => "'end' or '}' without an open subgraph, block or composite.",
        DiagnosticCode.UnclosedSubgraph => "Subgraph is not closed with 'end'.",
        DiagnosticCode.DirectionOutsideSubgraph => "'direction' is only valid inside a subgraph.",
        DiagnosticCode.CompositeStateDescriptions => "A composite state can have only one description or alias label.",
        DiagnosticCode.EmptyStateLabel => "A state description or quoted label must not be empty.",
        DiagnosticCode.InvalidStyle => "Malformed or unsupported style statement.",
        DiagnosticCode.InvalidLinkStyle => "Malformed linkStyle statement.",
        DiagnosticCode.InvalidClick => "Malformed click statement.",
        DiagnosticCode.LabelTooLong => "Label exceeds 512 characters.",
        DiagnosticCode.InvalidMessage => "Expected a message such as 'A->>B: text' (arrows: ->, -->, ->>, -->>, -x, --x, -), --), <<->>, <<-->>).",
        DiagnosticCode.InvalidNote => "Expected a note such as 'Note left of A: text', 'Note right of A: text' or 'Note over A[,B]: text' (state notes: left of or right of, optionally a block ending in 'end note').",
        DiagnosticCode.InvalidParticipant => "Expected 'participant Id [as Label]', 'actor Id [as Label]' or 'create participant|actor Id'.",
        DiagnosticCode.MisplacedBranch => "'else' belongs to alt, 'and' to par and 'option' to critical.",
        DiagnosticCode.UnclosedBlock => "Block is not closed with 'end'.",
        DiagnosticCode.InvalidAutonumber => "Expected 'autonumber', 'autonumber off' or 'autonumber start [step]'.",
        DiagnosticCode.InvalidBox => "A box holds only participant declarations and cannot nest or appear inside a block.",
        DiagnosticCode.InvalidState => "Malformed state declaration, or a state redeclared as a composite outside its scope.",
        DiagnosticCode.InvalidRegion => "'--' separates concurrent regions only inside a composite state.",
        DiagnosticCode.InvalidAttribute => "Expected an attribute such as 'type name [PK|FK|UK] [\"comment\"]'.",
        DiagnosticCode.InvalidTask => "Expected a task such as 'name: score[: actors]' (journey) or 'name : [tags,] [id,] start, end|duration' (gantt).",
        DiagnosticCode.InvalidValue => "Expected a finite number.",
        DiagnosticCode.SankeyInvalidValue => "This Sankey value is not a finite number of zero or more; it counts as zero.",
        DiagnosticCode.SankeyValueTrailingText => "Only the numeric prefix of this Sankey value is used; trailing text is ignored.",
        DiagnosticCode.GitCommitReplaced => "This commit replaces the earlier commit with the same id; give commits distinct ids to draw both.",
        DiagnosticCode.GanttUnknownReference => "This Gantt dependency is unknown; known references still apply, or the date of Now is used when none exist.",
        DiagnosticCode.GanttDependencyCycle => "Gantt dependencies form a cycle and cannot be scheduled.",
        DiagnosticCode.GanttScheduleUnresolved => "Gantt task dates cannot be resolved to a valid nondecreasing interval.",
        DiagnosticCode.CellsTooWide => "The drawing is wider than the columns asked for; it is drawn at its own width.",
        DiagnosticCode.DrawingTooLarge => "The drawing is larger than the cell path draws.",
        DiagnosticCode.StraightRoutes => "Some edges are drawn on a straight route: routing them would exceed the layout's budget.",
        DiagnosticCode.LayoutUnknown => "No layout engine has this name; the diagram's own engine draws it.",
        DiagnosticCode.ElkNotInstalled => "The ELK layout is not supported; the diagram's own engine draws it.",
        DiagnosticCode.GridInvalidCoordinate => "A grid.placements coordinate is not a safe integer.",
        DiagnosticCode.GridCellAlignmentConflict => "Items in one grid cell ask for different vertical alignments.",
        DiagnosticCode.GridRouteNotFound => "The grid layout found no route for an edge. Give the boxes more room with grid.rowGap, grid.columnGap or grid.cellGap, or place them in other cells.",
        DiagnosticCode.GridRouteBudgetExhausted => "The grid layout spent its routing budget: some edges are drawn straight between their boxes and may cross other boxes, or some labels may cover a box or another label.",
        DiagnosticCode.GridRouteThroughLabel => "The grid layout found no way around a label: an edge runs through the label of another edge.",
        DiagnosticCode.GridPlacementUnknownId => "grid.placements names an id that is no node or group of this diagram; ignored.",
        DiagnosticCode.GridPlacementExtra => "grid.placements has more entries for an id than it occurs; the extra ones are ignored.",
        DiagnosticCode.CurveUnknown => "Unknown curve: edges are drawn with the default curve (curve: rounded).",
        DiagnosticCode.ConfigUnknownKey => "Unknown config key; ignored.",
        DiagnosticCode.ConfigRemovedKey => "Config key was removed in 13.0.0 and has no effect.",
        DiagnosticCode.ConfigSecureKey => "Config key can only be set by the integrator, not by diagram text; ignored.",
        DiagnosticCode.LookRemoved => "Config key `look` is ignored: `look` was removed in v13.",
        DiagnosticCode.ConfigUnsafeValue => "Config value contains markup or a data URL; ignored.",
        DiagnosticCode.ThemeVariableDropped => "The theme variable's value is not allowed and was dropped.",
        DiagnosticCode.ArchitectureSettingsIgnored => "Ignored architecture settings that Mermaid 13 reads nowhere.",
        DiagnosticCode.UrlRefused => "The image was removed: only http, https, relative and data:image (png, jpeg, gif, webp) sources are allowed.",
        DiagnosticCode.NotInMermaid => "Mermaid 13 refuses this; other Mermaid tools will not draw this diagram.",
        DiagnosticCode.LinkTargetDropped => "Link target was dropped: use _self, _blank, _parent or _top.",
        DiagnosticCode.NestedLink => "Inline label link was flattened inside an enclosing node link.",
        DiagnosticCode.CallbackIgnored => "`click … callback` and `call` run nothing by themselves; the program that draws the diagram gets them if its security settings allow it.",
        DiagnosticCode.MarkdownNotRead => "Markdown is read only in \"`…`\" or with markdownAlwaysOn: true.",
        DiagnosticCode.HtmlNotRendered => "HTML in labels is not drawn (for <img>, set imageLabels: true): tags are shown as written.",
        DiagnosticCode.AsciiDropped => "Text output cannot show this; it is drawn without it.",
        DiagnosticCode.ArchitecturePlacementIgnored => "This layout does not place services on the sides their edges name; the sides only set where lines attach.",
        DiagnosticCode.C4BetaLayoutIgnored => "A c4-beta diagram is laid out with the layered engine; its layout is ignored.",
        DiagnosticCode.SwimlaneLanesNotDrawn => "Layout \"swimlane\" draws lanes only for flowchart; this diagram's groups are placed side by side as plain groups.",
        DiagnosticCode.RasterTooLarge => "The diagram is too large to rasterize: over 16 megapixels at scale 1, or too much painting from very wide lines. Its SVG is drawn.",
        DiagnosticCode.TooManyDiagnostics => "More than 1,000 diagnostics; the rest are not listed.",
        DiagnosticCode.SourceOverSecurityLimit => "The source is longer than the security profile allows; it is not drawn.",
        DiagnosticCode.DiagramTypeNotAllowed => "The security profile does not allow this type of diagram; it is not drawn.",
        DiagnosticCode.DeadlineExceeded => "Arranging took longer than the security profile allows; nothing is drawn.",
        DiagnosticCode.StylePropertyDropped => "This style property is not supported and is ignored.",
        DiagnosticCode.StyleValueDropped => "This value is not one the style property takes, or only a browser can resolve it, so the declaration is ignored.",
        DiagnosticCode.InvalidMenuData => "The menu text is not JSON, so it is ignored: write it as {\"label\": \"url\"} or {\"key\": \"value\"}.",
        DiagnosticCode.TidyTreeConfigIgnored => "tidyTree.orientation is not 'auto', 'two-sided', 'TB', 'BT', 'LR' or 'RL'; 'auto' is used.",
        DiagnosticCode.BlockTruncated => "A span is at most 1000 columns and a space at most 100000 cells; larger ones are cut to that.",
        DiagnosticCode.StatementsOnOneLine => "This starts a second item on its line; it is indented by the blanks before it, so it may nest under the one before. Put each item on its own line.",
        DiagnosticCode.InvalidSection => "Expected a name after the keyword.",
        DiagnosticCode.InvalidEvent => "Expected 'period : event[ : event …]', or ': event' continuing the previous period.",
        DiagnosticCode.InvalidField => "Expected a field such as 'start[-end]: \"label\"' or '+count: \"label\"'.",
        DiagnosticCode.InvalidRange => "Bit ranges must ascend without overlapping.",
        DiagnosticCode.InvalidSlice => "Expected a slice such as '\"label\" : value' with a value of zero or more.",
        DiagnosticCode.InvalidPoint => "Expected a point such as 'name[:::class]: [x, y] [radius: r, color: c, stroke-color: c, stroke-width: w]'.",
        DiagnosticCode.InvalidAxis => "Expected 'x-axis [title] [\"a\", \"b\", …]' or '[title] min --> max' (categories on the x axis only).",
        DiagnosticCode.InvalidLink => "Expected 'source,target,value' with two different names (quote a name with commas, doubling any quote inside).",
        DiagnosticCode.InvalidItem => "Expected '\"label\"' (a section) or '\"label\": value' (a leaf), optionally followed by ':::class'; only sections hold items.",
        DiagnosticCode.DuplicateIdentifier => "This identifier is already declared.",
        DiagnosticCode.InvalidCurve => "Expected 'curve id[\"label\"]{v, …}' or '{axis: v, …}', giving every axis exactly once.",
        DiagnosticCode.InvalidDate => "Expected a date in the diagram's dateFormat, 'after id …', 'until id' or a duration such as '3d'.",
        DiagnosticCode.InvalidSetting => "Unknown setting value, or 'dateFormat' after the first task.",
        DiagnosticCode.InvalidSeries => "Expected 'bar|line [name] [v, …]'; every series needs as many values as the others and as the x-axis categories.",
        DiagnosticCode.InvalidArguments => "Expected 'Macro(arg, …)' with balanced quotes and at least as many as the macro needs.",
        DiagnosticCode.InvalidOperation => "Operation is not possible here, such as merging a branch into itself or with nothing new, or cherry-picking from the current branch.",
        DiagnosticCode.InvalidFrontMatter => "Front matter lines must be 'key: value', an indented continuation of the key above, or a '#' comment; keys appear once.",
        DiagnosticCode.UnclosedFrontMatter => "Front matter is not closed with '---'.",
        DiagnosticCode.InvalidDirective => "Expected a directive such as '%%{init: { … }}%%' or '%%{wrap}%%', closed with '}%%'.",
        DiagnosticCode.UnclosedDescription => "'accDescr {' is not closed with '}'.",
        DiagnosticCode.EventModelingUnknownSource => "Event modeling source frame is missing or appears later.",
        DiagnosticCode.EventModelingUnknownData => "Event modeling data reference is not declared.",
        DiagnosticCode.EventModelingUnknownFrame => "Event modeling note or scenario refers to an unknown frame.",
        DiagnosticCode.EventModelingInvalidSource => "Event modeling frame source has an incompatible kind.",
        DiagnosticCode.AgentflowConnectorReplaced => "The connector replaces an earlier vertex; its previous label, shape and metadata are dropped.",
        DiagnosticCode.AgentflowMetadataDropped => "Metadata written before the flow declaration is discarded; put it on the flow declaration or after its end.",
        DiagnosticCode.AgentflowContainmentViolation => "The flow containment assignment would close a cycle and is dropped.",
        DiagnosticCode.AgentflowViewIgnored => "The vertex view metadata is ignored; only a flow can be collapsed.",
        DiagnosticCode.AgentflowShapeRemoved => "The removed Agentflow shape is drawn as a rounded task.",
        DiagnosticCode.AgentflowShapeUnsupported => "Agentflow draws this unsupported shape as a rounded task.",
        DiagnosticCode.AgentflowNodeDataCoerced => "The non-text Agentflow label is converted to display text; write a quoted string to preserve literal text.",
        DiagnosticCode.AgentflowReservedId => "The reserved connectors node is omitted and its edges have no endpoint there; use another id or declare it as a connector or flow.",
        DiagnosticCode.AgentflowConfigInvalid => "Invalid Agentflow configuration value; the default is used.",
        DiagnosticCode.UnsupportedAttribute => "Attribute is not supported by the renderer.",
        DiagnosticCode.InvalidLabelText => "Label contains characters the renderer does not allow.",
        DiagnosticCode.TooManyEdges => "Too many edges for layout.",
        DiagnosticCode.SubgraphTooDeep => "Subgraphs nest too deeply for layout.",
        DiagnosticCode.EmptyDiagram => "The diagram has no nodes.",
        DiagnosticCode.LayoutFailed => "The diagram could not be laid out.",
        DiagnosticCode.TooManyVertices => "The layout needs more boxes, border crossings and bends than PixelLayoutOptions.MaxVertices allows.",
        DiagnosticCode.CyclicContainment => "Final group membership contains a cycle and cannot be laid out.",
        DiagnosticCode.MissingSeriesValues => "This plot has fewer values than categories; absent points are not drawn.",
        DiagnosticCode.PlotBeforeAxis => "Earlier plots retain their original x coordinates; declare the x-axis before plots to place them on this axis.",
        DiagnosticCode.C4BetaFieldIgnored => "This field does not apply to this C4 beta element kind; it is retained without effect.",
        DiagnosticCode.C4BetaStyleIgnored => "This C4 beta style entry or unreadable line is retained without effect.",
        DiagnosticCode.C4BetaStepIgnored => "Step numbers are drawn only in a dynamic C4 beta diagram.",
        DiagnosticCode.NotRendered => "Statement is parsed but not rendered.",
        DiagnosticCode.MathNotRendered => "Math syntax is not rendered; its source is shown as text.",
        DiagnosticCode.IconNotRendered => "Icon syntax is not rendered; its source is shown as text.",
        DiagnosticCode.SourceTooLarge => "Source is too large to render.",
        DiagnosticCode.TooManyNodes => "Too many nodes for layout.",
        DiagnosticCode.TooManyStatements => "Too many statements for layout.",
        DiagnosticCode.NestingTooDeep => "Blocks nest too deeply for layout.",
        DiagnosticCode.InactiveParticipant => "Cannot deactivate a participant that is not active.",
        DiagnosticCode.MetadataTooLong => "Front matter over 64 lines, or accessibility text over 4096 characters, is too long to render.",
        DiagnosticCode.IdentifierTooLong => "Identifier exceeds the renderer's 512 characters.",
        DiagnosticCode.TextTooLong => "Label exceeds the renderer's text budget.",
        DiagnosticCode.StyleLimitExceeded => "Source styles exceed the host's rendering budget.",
        DiagnosticCode.ValueOutOfRange => "Value is outside the range the renderer draws (block columns and widths 1-64, radar ticks 1-16, packet bits 0-4095, quadrant points 0-1, configuration lengths ±16,384 and font sizes ±1,024).",
        DiagnosticCode.TooManyArguments => "Macro call has more than the renderer's 12 arguments.",
        DiagnosticCode.InvalidJson => "Invalid JSON value or data-diagram statement.",
        DiagnosticCode.InvalidDataPath => "Data path names no eligible value, or cannot collapse the document root.",
        DiagnosticCode.InvalidYaml => "Invalid YAML data document.",
        DiagnosticCode.UnsupportedYaml => "This YAML construct is not yet supported by the data reader.",
        DiagnosticCode.DuplicateDataKey => "Object key is repeated; every member is retained.",
        _ => "Unknown diagnostic.",
    };
}
