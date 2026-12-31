using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// Which engine lays a graph diagram out, from its <c>layout</c> (Mermaid 13's <c>layoutName</c> and <c>Registry.layout</c>
/// in mermaid-base/src/registry.ts, and the warning of <c>warnLayout</c> in draw-context.ts). This library has Mermaid's core
/// engines and the MIT plugin engines <c>tidy-tree</c> and <c>grid</c> built in, as if registered; <c>elk</c> and <c>elk.*</c>
/// are not, and draw as Mermaid's bare bundle draws them: with the diagram's own engine, and a warning.
/// </summary>
internal static class LayoutEngines {
    /// <summary>What a graph type's own engine is (its plugin's <c>layoutEngine</c>), or none for a type that is no graph.</summary>
    internal enum Kind : byte { None, Graph, Mindmap, Architecture }

    /// <summary>What a <c>layout</c> name resolves to: the engine, and the warning when it is not the one asked for.</summary>
    internal readonly record struct Resolution(GraphEngine Engine, DiagnosticCode Warning, string? Message);

    /// <summary>The graph kind of <paramref name="document"/>'s type; only graph types read <c>layout</c>.</summary>
    internal static Kind KindOf(MermaidDocument document) => document.Parser switch {
        MindmapParser => Kind.Mindmap,
        ArchitectureParser => Kind.Architecture,
        FlowchartParser or Diagrams.Agentflow.AgentflowParser or ClassParser or StateParser or EntityParser or RequirementParser or UsecaseParser or Diagrams.Json.JsonParser => Kind.Graph,
        _ => Kind.None,
    };

    /// <summary>
    /// The config sections whose <c>layout</c> sets the engine of <paramref name="document"/> over the top-level key: the
    /// type's own (its plugin's <c>configSection</c> or id, Mermaid 13's <c>sectionOf</c> in mermaid-base/src/analysis-cache.ts),
    /// with a chain's first before it (<c>swimlane-beta</c>: <c>swimlane</c>, then <c>flowchart</c>). None for a type that is no graph,
    /// but for <c>c4-beta</c>, which reads its <c>layout</c> only to warn.
    /// </summary>
    internal static (string? First, string? Second) Sections(MermaidDocument document) => document.Parser switch {
        FlowchartParser => DiagramProfile.Of(document).ThemeSection == "swimlane" ? ("swimlane", "flowchart") : ("flowchart", null),
        Diagrams.Agentflow.AgentflowParser => ("agentflow", null),
        ClassParser => ("class", null),
        StateParser => ("state", null),
        EntityParser => ("er", null),
        RequirementParser => ("requirement", null),
        UsecaseParser => ("usecase", null),
        Diagrams.Json.JsonParser => ("json", null),
        MindmapParser => ("mindmap", null),
        ArchitectureParser => ("architecture", null),
        C4Parser when C4BetaSyntaxParser.IsBeta(document) => ("c4beta", "c4"),
        _ => (null, null),
    };

    /// <summary>The names that <see cref="Resolve"/> knows; <c>tree</c> only for a mindmap.</summary>
    internal static string[] Names => ["layered", "tidy-tree", "grid", "compass", "swimlane", "tree", "dagre"];

    /// <summary>What <see cref="Orientation"/> reads.</summary>
    internal static string[] TidyTreeOrientations => ["auto", "two-sided", "TB", "BT", "LR", "RL"];

    /// <summary>Resolves the engine name <paramref name="asked"/> for a <paramref name="kind"/> diagram.</summary>
    internal static Resolution Resolve(string asked, Kind kind) {
        // layoutName: the diagram's aliases; mindmap maps v12's `cose-bilkent` to its tree.
        string name = kind == Kind.Mindmap && asked == "cose-bilkent" ? "tree" : asked;
        string? own = kind switch { Kind.Mindmap => "tree", Kind.Architecture => "compass", _ => null };
        // #find: `tree` is a lazy first-party engine only the diagram that declares it reaches; `compass` and `swimlane`
        // are peers of `layered` any graph may pick (PEER_LAYOUTS). Architecture's own engine is `compass`.
        switch (name) {
            case "layered" or "dagre":
                return new(own is null ? GraphEngine.Default : GraphEngine.Layered, DiagnosticCode.None, null);
            case "tidy-tree":
                return new(GraphEngine.TidyTree, DiagnosticCode.None, null);
            case "grid":
                return new(GraphEngine.Grid, DiagnosticCode.None, null);
            case "compass" when kind == Kind.Architecture:
                return default;
            case "compass":
                return new(GraphEngine.Compass, DiagnosticCode.None, null);
            case "swimlane":
                return new(GraphEngine.Swimlane, DiagnosticCode.None, null);
            case "tree" when own == "tree":
                return default;
        }
        string using_ = string.Concat("using the built-in ", own ?? "layered", " engine.");
        if (name == "elk" || name.StartsWith("elk.", StringComparison.Ordinal))
            return new(GraphEngine.Default, DiagnosticCode.ElkNotInstalled, string.Concat("Layout \"", name, "\" is not supported; ", using_));
        return new(GraphEngine.Default, DiagnosticCode.LayoutUnknown, string.Concat("Unknown layout \"", name, "\"; ", using_));
    }

    /// <summary>
    /// The options with the engine <paramref name="document"/>'s <c>layout</c> asks for, reporting a name no engine has once.
    /// SVG and PNG only: text output always lays out with the layered engine, as in Mermaid.
    /// </summary>
    internal static LayoutSettings Choose(MermaidDocument document, in LayoutSettings options) {
        Kind kind = KindOf(document);
        if (document.Parser is C4Parser)
            WarnC4Beta(document);
        bool eventModeling = document.Parser is EventModelingParser;
        if ((kind == Kind.None && !eventModeling) || !ThemeReader.HasConfiguration(document))
            return options;
        ThemeReader.Found found = ThemeReader.Read(document);
        if (found.Layout is not { } asked)
            return options;
        // Mermaid 13 has a prototype of this one layout for event modeling (diagram-eventmodeling/src/layout/swimlane.ts).
        if (eventModeling) {
            if (asked != "swimlane")
                return options;
            ThemeReader.Swimlanes(document, out LaneTuning order);
            return options with { Engine = GraphEngine.Swimlane, LaneTuning = order };
        }
        Resolution resolution = Resolve(asked, kind);
        if (resolution.Warning != DiagnosticCode.None)
            Warn(document, found.LayoutSpan, resolution.Warning, resolution.Message!);
        // Mermaid 13's chooseLayout (mermaid-base/src/draw-context.ts): only a type with a lanes part (flowchart's
        // `flowchartLanes`) draws lanes under swimlane; every other graph type says so.
        if (resolution.Engine == GraphEngine.Swimlane && document.Parser is not FlowchartParser) {
            Warn(document, found.LayoutSpan, DiagnosticCode.SwimlaneLanesNotDrawn,
                string.Concat("Layout \"swimlane\" draws lanes only for flowchart; this ", Sections(document).First, " diagram's groups are placed side by side as plain groups."));
        }

        if (kind == Kind.Architecture)
            WarnArchitecture(document, found.LayoutSpan, asked, resolution.Engine);
        if (resolution.Engine == GraphEngine.Grid)
            return options with { Engine = GraphEngine.Grid, Grid = (found.Grid ?? new GridConfig()).Run(document, found.LayoutSpan) };
        // The flowchart reads its own section when it draws its lanes.
        if (resolution.Engine == GraphEngine.Swimlane && document.Parser is not FlowchartParser) {
            ThemeReader.Swimlanes(document, out LaneTuning tuning);
            return options with { Engine = GraphEngine.Swimlane, LaneTuning = tuning };
        }
        if (resolution.Engine != GraphEngine.TidyTree)
            return options with { Engine = resolution.Engine };
        TidyTreeOrientation orientation = TidyTreeOrientation.Auto;
        if (found.TidyTreeOrientation is { } setting) {
            orientation = Orientation(setting.Value, setting.IsString, out bool valid);
            if (!valid) {
                string shown = setting.IsString ? string.Concat("'", setting.Value, "'") : setting.Value;
                Warn(document, setting.Span, DiagnosticCode.TidyTreeConfigIgnored,
                    string.Concat("Ignored tidyTree.orientation (", shown, "): expected 'auto', 'two-sided', 'TB', 'BT', 'LR', or 'RL'; using 'auto'."));
            }
        }
        return options with { Engine = GraphEngine.TidyTree, TidyTreeOrientation = orientation };
    }

    /// <summary>
    /// What an engine other than compass leaves out of an architecture diagram. A flow engine, one that reads no side
    /// (<see cref="GraphEngines.ReadsSides"/>), warns once what it does not honour when the diagram has an edge or an
    /// <c>align</c> (<c>warnPlacementIgnored</c> in diagram-architecture/src/layout/engine.ts). A name no engine has draws
    /// with compass, and warns neither.
    /// </summary>
    private static void WarnArchitecture(MermaidDocument document, SourceSpan span, string asked, GraphEngine engine) {
        if (GraphEngines.ReadsSides(engine))
            return;
        (int edges, bool groupEnds, bool aligns) = ArchitectureLayout.Placement(document);
        string layout = string.Concat("Layout \"", asked, "\"");
        string sides = edges == 0 ? string.Empty
            : string.Concat(layout, " does not place services on the sides their edges name (L, R, T, B); the sides only set where lines attach.");
        string also = (groupEnds, aligns) switch {
            (true, true) => "`{group}` on an edge end (the line meets the service, not the group border) and `align` rows and columns",
            (true, false) => "`{group}` on an edge end (the line meets the service, not the group border)",
            (false, true) => "`align` rows and columns",
            _ => string.Empty,
        };
        if (also.Length > 0)
            sides = sides.Length > 0 ? string.Concat(sides, " It also ignores ", also, ".") : string.Concat(layout, " ignores ", also, ".");
        if (sides.Length > 0)
            Warn(document, span, DiagnosticCode.ArchitecturePlacementIgnored, sides);
    }

    /// <summary>c4-beta is always laid out by <c>layered</c> and says so of any other name (<c>warnLayoutIgnored</c> in diagram-c4/src/beta/layout.ts).</summary>
    private static void WarnC4Beta(MermaidDocument document) {
        if (!C4BetaSyntaxParser.IsBeta(document) || !ThemeReader.HasConfiguration(document))
            return;
        ThemeReader.Found found = ThemeReader.Read(document);
        if (found.Layout is { } asked and not ("layered" or "dagre"))
            Warn(document, found.LayoutSpan, DiagnosticCode.C4BetaLayoutIgnored, string.Concat("c4-beta is laid out with \"layered\"; layout \"", asked, "\" is ignored."));
    }

    /// <summary>
    /// Text output lays out with its own engine whatever <c>layout</c> names: one <see cref="DiagnosticCode.AsciiDropped"/>
    /// warning when the name is another engine's (Mermaid 13's <c>warnLayout</c> in mermaid-base/src/ascii.ts). Mindmap's and
    /// architecture's own engines are their <c>tree</c> and <c>compass</c>; every other graph type's is <c>layered</c>, which
    /// <c>dagre</c> names too.
    /// </summary>
    internal static void WarnText(MermaidDocument document) {
        Kind kind = KindOf(document);
        if (document.Parser is C4Parser)
            WarnC4Beta(document);
        if (kind == Kind.None || !ThemeReader.HasConfiguration(document))
            return;
        ThemeReader.Found found = ThemeReader.Read(document);
        if (found.Layout is not { } asked)
            return;
        if (kind == Kind.Mindmap && asked == "cose-bilkent")
            asked = "tree";
        string engine = kind switch { Kind.Mindmap => "tree", Kind.Architecture => "compass", _ => "layered" };
        if (asked == engine || (engine == "layered" && asked == "dagre"))
            return;
        Warn(document, found.LayoutSpan, DiagnosticCode.AsciiDropped,
            string.Concat("Text output lays out with the built-in ", engine, " engine; layout \"", asked, "\" is not used."));
    }

    /// <summary>A <c>tidyTree.orientation</c> value; an unknown one is <c>auto</c>, and not <paramref name="valid"/>.</summary>
    internal static TidyTreeOrientation Orientation(string value, bool isString, out bool valid) {
        valid = true;
        if (isString) {
            switch (value) {
                case "auto":
                    return TidyTreeOrientation.Auto;
                case "two-sided":
                    return TidyTreeOrientation.TwoSided;
                case "TB":
                    return TidyTreeOrientation.TB;
                case "BT":
                    return TidyTreeOrientation.BT;
                case "LR":
                    return TidyTreeOrientation.LR;
                case "RL":
                    return TidyTreeOrientation.RL;
            }
        }
        valid = false;
        return TidyTreeOrientation.Auto;
    }

    private static void Warn(MermaidDocument document, SourceSpan span, DiagnosticCode code, string message) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span == span)
                return;
        }
        document.Report(DiagnosticSeverity.Warning, span, code, message, default);
    }
}
