using System.Globalization;

namespace Diagramma.Mermaid.Diagrams;

/// <summary>
/// The size limits for untrusted input on the cell path, shared by every diagram type: Mermaid 13's defaults
/// (core/src/limits/index.ts, <c>DEFAULT_LIMITS</c>). A text of any length is read; these bound what a layout lays out, and
/// <see cref="Parsing.SceneParser.MaxCellColumns"/> bounds the drawing. Pixel layouts take theirs from
/// <see cref="Layout.PixelLayoutOptions"/>, which the integrator sets. A type that cannot be drawn within about two seconds
/// and 512 MB at these sizes keeps a tighter cap of its own, recorded in deliberate-differences.json with the measurement.
/// </summary>
internal static class MermaidLimits {
    /// <summary>UTF-16 code units of source the cell path lays out (Mermaid's <c>maxSourceLength</c>).</summary>
    internal const int MaxSourceLength = 50_000;
    /// <summary>Nodes, participants, commits, branches, notes and other boxes a diagram may make (Mermaid's <c>maxNodes</c>).</summary>
    internal const int MaxNodes = 10_000;
    /// <summary>Edges, messages and other links a diagram may make (Mermaid's <c>maxEdges</c>).</summary>
    internal const int MaxEdges = 5_000;
    /// <summary>How deep containers (subgraphs, composite states, frames, boundaries) may nest (Mermaid's <c>maxDepth</c>).</summary>
    internal const int MaxDepth = 100;
    /// <summary>
    /// UTF-16 code units in one label, the default of <see cref="Layout.PixelLayoutOptions.MaxLabelLength"/>: Mermaid has no such
    /// cap (a label is bounded by the source), but a 50,000-character label takes 2 to 6 s to draw as PNG, where one at this
    /// length stays under 2 s. Cells have the same cap, so both outputs read the same labels.
    /// </summary>
    internal const int MaxLabelLength = 16_384;
    /// <summary>
    /// Classes and styled boxes in each style table of a diagram, and classes on one box, in every type: the default of
    /// <see cref="Layout.PixelLayoutOptions.MaxStyleEntries"/>. Mermaid has no such cap (300 <c>classDef</c> lines draw). Past it
    /// the diagram reports <see cref="Syntax.DiagnosticCode.StyleLimitExceeded"/>.
    /// </summary>
    internal const int MaxStyleEntries = 4096;
    /// <summary>
    /// Boxes the layered cell layout places (<see cref="Layout.Cells.LayeredLayout.Rank"/> takes 1,024): the tighter cap of the graph
    /// types (flowchart, class, state, ER, C4, architecture, requirement) on the cell path only.
    /// </summary>
    internal const int MaxLayeredNodes = 1024;
    /// <summary>The most rows and cells of a text drawing. Every check and every margin takes them from here, so that no two can differ.</summary>
    internal const int MaxTextRows = 512, MaxTextCells = 65_536;

    /// <summary>
    /// The most columns of a graph's text drawing, which has the rows and cells of a sequence (<see cref="MaxLongTextRows"/>,
    /// <see cref="MaxLongTextCells"/>). A graph is first laid out within the size limit of the other types, and again within these when
    /// it does not fit (<see cref="t_largeText"/>). A strict profile, one with a <see cref="SecurityProfile.Deadline"/>, keeps the limit
    /// of the other types.
    /// </summary>
    internal const int MaxGraphColumns = 512;

    /// <summary>
    /// Whether this thread lays a graph out that did not fit the size limit of the other types: within the graphs' own limit, and with
    /// room past it for the layout as planned, whose outer label room is trimmed before the drawing is checked.
    /// </summary>
    [ThreadStatic] internal static bool t_largeText;

    /// <summary>Whether a graph's layout gave a drawing or a part of one up for its size in this render, so that more columns may draw it.</summary>
    [ThreadStatic] internal static bool t_refusedSize;

    /// <summary>Whether a link across a subgraph's frame found no way in a layout of this render, which is then given up.</summary>
    [ThreadStatic] internal static bool t_unrouted;

    /// <summary>The smallest drawing past the size limit that a graph's layout refused in this render, for the message: 0 by 0 for none.</summary>
    [ThreadStatic] internal static (int Columns, int Rows) t_refusedText;

    /// <summary>Whether the graph drawn now may take <see cref="MaxGraphColumns"/>: a render under a deadline may not, as it has fewer search steps.</summary>
    private static bool LargeText => t_largeText && Layout.Cells.GraphLayout.Router.t_renderSteps == 0;

    /// <summary>The most columns, rows and cells of the text drawing laid out now.</summary>
    internal static (int Columns, int Rows, int Cells) TextLimits => LargeText ? (MaxGraphColumns, MaxLongTextRows, MaxLongTextCells) : (Parsing.SceneParser.MaxCellColumns, MaxTextRows, MaxTextCells);

    /// <summary>The columns a drawing asked for <paramref name="width"/> may take.</summary>
    internal static int TextColumns(int width) => Math.Min(width, TextLimits.Columns);

    /// <summary>Whether a text drawing of <paramref name="columns"/> and <paramref name="rows"/> is within the size limit.</summary>
    internal static bool FitsText(int columns, int rows) {
        (_, int mostRows, int mostCells) = TextLimits;
        return rows <= mostRows && (long)columns * rows <= mostCells;
    }

    /// <summary>
    /// The columns and rows a graph's layout may plan for a drawing <paramref name="width"/> wide: a quarter more than the drawing when it
    /// is laid out again for its size, since the plan holds room for labels and lines that the drawing trims.
    /// </summary>
    internal static (int Columns, int Rows) PlanLimits(int width) => t_largeText ? ((int)Math.Min(int.MaxValue, width + (width / 4L)), TextLimits.Rows * 5 / 4) : (width, TextLimits.Rows);

    /// <summary>Whether a graph's layout may plan <paramref name="columns"/> by <paramref name="rows"/> for a drawing <paramref name="width"/> wide (<see cref="PlanLimits"/>).</summary>
    internal static bool FitsPlan(int columns, int rows, int width) {
        (int mostColumns, int mostRows) = PlanLimits(width);
        int cells = TextLimits.Cells;
        return columns <= mostColumns && rows <= mostRows && (long)columns * rows <= (t_largeText ? cells * 3L / 2 : cells);
    }

    /// <summary>Whether a graph's drawing fits <paramref name="width"/> and the size limit; one that does not is kept for the message.</summary>
    internal static bool FitsGraph(int columns, int rows, int width) {
        if (columns <= width && FitsText(columns, rows))
            return true;
        Refuse(columns, rows);
        return false;
    }

    /// <summary>What a graph refused for its size says: which limit it is past, and by how much. Null when no size was refused.</summary>
    internal static string? TextRefusal() {
        (int columns, int rows) = t_refusedText;
        (int mostColumns, int mostRows, int mostCells) = TextLimits;
        long cells = (long)columns * rows;
        (string what, long needs, int most) = rows > mostRows ? ("rows", rows, mostRows) : columns > mostColumns ? ("columns", columns, mostColumns) : ("cells", cells, mostCells);
        return needs <= most ? null : string.Create(CultureInfo.InvariantCulture,
            $"The text drawing takes about {columns:N0} columns by {rows:N0} rows, which is {needs - most:N0} over the {most:N0} {what} it may have.");
    }

    /// <summary>Keeps the smallest size refused, which the message names; not one that is only wider than the columns asked for.</summary>
    internal static void Refuse(int columns, int rows) {
        t_refusedSize = true;
        if (columns <= TextLimits.Columns && FitsText(columns, rows))
            return;
        (int width, int height) = t_refusedText;
        if (width == 0 || (long)columns * rows < (long)width * height)
            t_refusedText = (columns, rows);
    }

    /// <summary>Names <paramref name="refused"/>, the size in the direction asked for, for a graph that was turned and refused so too.</summary>
    internal static void KeepRefused((int Columns, int Rows) refused) {
        if (refused.Columns > 0)
            t_refusedText = refused;
    }

    /// <summary>
    /// The same for sequence and ZenUML, which grow by a few rows for each message: Mermaid 13 draws them whatever their length, and
    /// laying one out takes time by its size alone, where a graph searches for its routes.
    /// </summary>
    internal const int MaxLongTextRows = 2_048, MaxLongTextCells = 262_144;

    /// <summary>Whether a sequence or ZenUML text drawing of <paramref name="columns"/> and <paramref name="rows"/> is within its size limit.</summary>
    internal static bool FitsLongText(int columns, int rows) => rows <= MaxLongTextRows && (long)columns * rows <= MaxLongTextCells;

    /// <summary>
    /// The pixel options <paramref name="document"/>'s type draws with: Mermaid 13's node, edge and depth limits in place of the
    /// shared defaults the host did not set, for a type (and engine) whose diagrams at those limits draw within about two seconds
    /// and 512 MB on one core; <paramref name="options"/> as they are for the others.
    /// </summary>
    internal static Layout.LayoutSettings TypeDefaults(MermaidDocument document, in Layout.LayoutSettings options) =>
        Defaults(document, options.Engine) is (int nodes, int edges) ? options.WithTypeDefaults(nodes, edges, MaxDepth) : options;

    /// <summary>
    /// The node and edge budgets <paramref name="document"/>'s type takes under <paramref name="engine"/> when the host sets
    /// none, or null for the shared defaults (2,000, 4,000 and 32). Measured on one core in a Release build with generated
    /// sources at Mermaid's limits (10,000 nodes, 5,000 random or dense edges, 100 levels), within 1.6 s and 410 MB
    /// (deliberate-differences.json, "Size limits"). The others keep the shared defaults: C4 (label placement),
    /// architecture under compass (edge routing), ZenUML (PNG), the swimlane type and the swimlane engine (lanes), and grid on the
    /// graph types (lattice routes).
    /// </summary>
    internal static (int Nodes, int Edges)? Defaults(MermaidDocument document, Layout.Pixels.GraphEngine engine) {
        const Layout.Pixels.GraphEngine Layered = Layout.Pixels.GraphEngine.Default;
        (int, int) mermaid = (MaxNodes, MaxEdges), fewerEdges = (MaxNodes, 4000);
        switch (document.Parser) {
            case FlowchartParser when IsSwimlaneType(document):
                return null;
            case FlowchartParser or Class.ClassParser or StateParser:
                return engine is Layered or Layout.Pixels.GraphEngine.TidyTree or Layout.Pixels.GraphEngine.Compass ? mermaid : null;
            case Usecase.UsecaseParser:
                return engine is Layout.Pixels.GraphEngine.Grid ? null : mermaid;
            case Agentflow.AgentflowParser:
                // 5,000 random edges among 10,000 steps take 1.8 s; 4,000 fit.
                return engine is Layout.Pixels.GraphEngine.Compass ? mermaid : engine is Layered or Layout.Pixels.GraphEngine.TidyTree ? fewerEdges : null;
            case Entity.EntityParser or Requirement.RequirementParser:
                // Their own caps (EntityLayout.Caps, RequirementLayout.Caps) hold the relationships lower.
                return engine is Layout.Pixels.GraphEngine.Compass ? mermaid : engine is Layered or Layout.Pixels.GraphEngine.TidyTree ? fewerEdges : null;
            case Json.JsonParser:
                return mermaid;
            case Mindmap.MindmapParser:
                return engine is Layout.Pixels.GraphEngine.Grid ? null : mermaid;
            case Architecture.ArchitectureParser:
                return Architecture.ArchitectureLayout.Caps(engine) == MaxNodes ? mermaid : null;
            case C4.C4Parser or ZenUml.ZenUmlParser:
                return null;
            case EventModeling.EventModelingParser when engine is Layout.Pixels.GraphEngine.Swimlane:
                return null;
            default:
                return mermaid;
        }
    }

    /// <summary>
    /// Reports that a layout in lanes ran out of its work budget (<see cref="Layout.Pixels.Swimlanes.LaneWork.Budget"/>): too many edges for
    /// the swimlane layout, which orders, spreads and crosses every edge against the others.
    /// </summary>
    internal static void OverLaneWork(MermaidDocument document) {
        var span = new SourceSpan(0, document.SourceText.Length);
        if (!Reported(document, span, DiagnosticCode.TooManyEdges)) {
            document.Report(DiagnosticSeverity.Error, span, DiagnosticCode.TooManyEdges,
                "The swimlane layout ran out of its work budget: this diagram has too many edges for it to lay out in lanes.", default);
        }
    }

    /// <summary>Warns that <paramref name="edges"/> edges took a plain route because the render had no search left for them.</summary>
    internal static void ReportStraightRoutes(MermaidDocument document, int edges) =>
        document.Report(DiagnosticSeverity.Warning, new SourceSpan(0, document.SourceText.Length), DiagnosticCode.StraightRoutes,
            string.Create(CultureInfo.InvariantCulture, $"{edges} edges are drawn on a straight route: the router found no route for them within its search budget."), default);

    /// <summary>
    /// Warns that <paramref name="links"/> links of a graph's text drawing took a plain route: none was found for them, and the render's
    /// search steps, <paramref name="spent"/>, were gone; 0 when they were not.
    /// </summary>
    internal static void ReportPlainLinks(MermaidDocument document, int links, long spent) {
        string reason = spent > 0
            ? string.Create(CultureInfo.InvariantCulture, $"of the {spent:N0} search steps one render takes, none were left for them.")
            : "the router found no other way within its search budget.";
        document.Report(DiagnosticSeverity.Warning, new SourceSpan(0, document.SourceText.Length), DiagnosticCode.StraightRoutes,
            string.Create(CultureInfo.InvariantCulture, $"{links} {(links == 1 ? "link is" : "links are")} drawn on a plain route, which may run behind boxes and along other links: {reason}"), default);
    }

    /// <summary>Warns once a drawing that a layout in lanes stopped tidying, or gave plain lines, says how many links that is.</summary>
    internal static void WarnPlainLanes(MermaidDocument document, (int Plain, int Untidied) links) {
        if (links == default)
            return;
        document.Report(DiagnosticSeverity.Warning, new SourceSpan(0, document.SourceText.Length), DiagnosticCode.StraightRoutes, links.Plain > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{links.Plain} {(links.Plain == 1 ? "link is" : "links are")} drawn on a plain route that may cross boxes and other links: the swimlane layout spent its work budget.")
            : string.Create(CultureInfo.InvariantCulture, $"The routes of {links.Untidied} links are not tidied to the end and may cross more than they need to: the swimlane layout spent its work budget."), default);
    }

    /// <summary>Warns once where a graph layout past its vertex limit drew edges straight (<see cref="Layout.Pixels.Layered.LayeredGraph.Simplified"/>).</summary>
    internal static void ReportSimplified(MermaidDocument document, int edges) {
        if (edges > 0) {
            document.Report(DiagnosticSeverity.Warning, new SourceSpan(0, document.SourceText.Length), DiagnosticCode.StraightRoutes,
                string.Create(CultureInfo.InvariantCulture, $"{edges} edges are drawn straight, the longest first: with a bend for every rank they pass, the layout would exceed its vertex limit."), default);
        }
    }

    /// <summary>
    /// Reports that a pixel layout failed: for the budget the last one was past, which a host can raise, else as <see cref="DiagnosticCode.LayoutFailed"/>. False, for the caller to return.
    /// </summary>
    internal static bool FailLayout(MermaidDocument document, SourceSpan span) =>
        Layout.Pixels.LayoutBudget.Passed switch {
            (0, _, _) => document.FailOnce(span, DiagnosticCode.LayoutFailed),
            (DiagnosticCode.TooManyVertices, int most, long count) => FailVertices(document, span, most, count),
            (DiagnosticCode.TooManyNodes, int most, long count) => document.FailOnce(span, DiagnosticCode.TooManyNodes, Cap.Nodes(most, "boxes and notes", host: true, count)),
            (DiagnosticCode.TooManyEdges, int most, long count) => document.FailOnce(span, DiagnosticCode.TooManyEdges, Cap.Edges(most, "links", host: true, count)),
            (DiagnosticCode code, int most, _) => document.FailOnce(span, code, Cap.Depth(most, "Groups", host: true)),
        };

    /// <summary>Reports a layout past <see cref="PixelLayoutOptions.MaxVertices"/>, <paramref name="most"/>, by what it counted until then. False, for the caller to return.</summary>
    internal static bool FailVertices(MermaidDocument document, SourceSpan span, int most, long count) => FailOnce(document, span, DiagnosticCode.TooManyVertices,
        string.Create(CultureInfo.InvariantCulture, $"The layout needs at least {count:N0} boxes, border crossings and bends, and PixelLayoutOptions.MaxVertices allows {most:N0}; raise it to draw this diagram."));

    /// <summary>Reports that the layout found no way for a link, so that nothing is drawn: a host has no limit to raise for it.</summary>
    internal static bool FailRoute(MermaidDocument document, SourceSpan span) => FailOnce(document, span, DiagnosticCode.LayoutFailed,
        "The layout found no way for this link past the boxes, so the diagram is not drawn.");

    /// <summary>Up to here a float holds every whole pixel; past it lines and text move, and what adds a few pixels may add nothing.</summary>
    private const float MaxPixels = 1 << 23;

    /// <summary>
    /// Whether a drawing is too large for its positions, or not a size at all: for a type whose size doubles as it nests. Others are drawn
    /// past that, when a host or a source asks for such distances.
    /// </summary>
    internal static bool Oversized(System.Numerics.Vector2 size) => !(size.X >= 0 && size.Y >= 0 && size.X <= MaxPixels && size.Y <= MaxPixels);

    /// <summary>Reports a drawing past <see cref="MaxPixels"/> with its size.</summary>
    internal static bool FailSize(MermaidDocument document, SourceSpan span, System.Numerics.Vector2 size) =>
        !float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X < 0 || size.Y < 0 ? FailSize(document, span) : FailOnce(document, span, DiagnosticCode.LayoutFailed,
            string.Create(CultureInfo.InvariantCulture, $"The drawing would be {size.X:N0} by {size.Y:N0} pixels, and its positions are exact up to {MaxPixels:N0}; nest less deeply or put less side by side."));

    /// <summary>Reports a drawing of a size no SVG or image can have.</summary>
    internal static bool FailSize(MermaidDocument document, SourceSpan span) => FailOnce(document, span, DiagnosticCode.LayoutFailed,
        "Image dimensions exceed the supported integer pixel range; reduce font size, padding or content.");

    private static bool FailOnce(MermaidDocument document, SourceSpan span, DiagnosticCode code, string message) {
        if (!Reported(document, span, code))
            document.Report(DiagnosticSeverity.Error, span, code, message, default);
        return false;
    }

    internal static bool IsSwimlaneType(MermaidDocument document) {
        foreach (var header in document.Root.Children<FlowchartDiagram>())
            return FlowchartParser.IsSwimlane(document.Text(header.KeywordSpan));
        return false;
    }

    /// <summary>Whether the layered cell layout can place <paramref name="nodes"/> boxes; else reports <c>TooManyNodes</c> and why.</summary>
    internal static bool FitsCellLayout(MermaidDocument document, int nodes) {
        if (nodes <= MaxLayeredNodes)
            return true;
        var span = new SourceSpan(0, document.SourceText.Length);
        if (!Reported(document, span, DiagnosticCode.TooManyNodes)) {
            document.Report(DiagnosticSeverity.Error, span, DiagnosticCode.TooManyNodes,
                string.Create(CultureInfo.InvariantCulture, $"The cell layout places at most {MaxLayeredNodes:N0} boxes; this diagram has {nodes:N0}. SVG and PNG draw it."), default);
        }
        return false;
    }

    /// <summary>
    /// Whether the pixel graph layout takes <paramref name="nodes"/> boxes and <paramref name="edges"/> edges under
    /// <paramref name="options"/>; else reports <c>TooManyNodes</c> or <c>TooManyEdges</c> at <paramref name="span"/>, a limit
    /// (Mermaid 13's <c>LIMIT</c>), where the layout would only say it failed.
    /// </summary>
    internal static bool FitsPixelGraph(MermaidDocument document, SourceSpan span, int nodes, int edges, in LayoutSettings options) {
        if (nodes > options.MaxNodes)
            return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "boxes", host: true, nodes));
        return edges <= options.MaxEdges || document.Fail(span, DiagnosticCode.TooManyEdges, Cap.Edges(options.MaxEdges, "links", host: true, edges));
    }

    /// <summary>Whether the error is already reported: a retained document arranged again does not repeat it.</summary>
    private static bool Reported(MermaidDocument document, SourceSpan span, DiagnosticCode code) {
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Span == span && diagnostic.Code == code)
                return true;
        return false;
    }
}
