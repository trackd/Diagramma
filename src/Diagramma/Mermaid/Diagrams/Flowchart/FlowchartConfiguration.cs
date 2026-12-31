using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Flowchart geometry and curve.</summary>
internal static class FlowchartConfiguration {
    internal static CurveSetting FlowchartCurve(MermaidDocument document) {
        Found found = Read(document);
        // Agentflow reads `agentflow.curve`, then the top-level `curve`, and never `flowchart.curve`
        // (Mermaid 13 diagram-agentflow/src/layout/prepare.ts:184-186, D733).
        if (FlowchartDialect.IsAgentflow(document))
            return found.Curve.Kind is CurveKind.Absent or CurveKind.Null && found.RootCurve.Present ? found.RootCurve : found.Curve;
        CurveSetting specific = default;
        foreach (FlowchartDiagram diagram in document.Descendants<FlowchartDiagram>()) {
            if (FlowchartParser.IsSwimlane(diagram.Keyword))
                specific = found.SwimlaneCurve;
            break;
        }
        if (specific.Kind is not (CurveKind.Absent or CurveKind.Null))
            return specific;
        if (found.Curve.Kind is not (CurveKind.Absent or CurveKind.Null))
            return found.Curve;
        if (found.RootCurve.Kind is not (CurveKind.Absent or CurveKind.Null))
            return found.RootCurve;
        return specific.Present ? specific : found.Curve.Present ? found.Curve : found.RootCurve;
    }
    /// <summary>
    /// Whether the top-level <c>markdownAutoWrap</c> is off: a flowchart's markdown label then breaks only where its source
    /// does, whatever <c>flowchart.wrappingWidth</c> says (Mermaid 13 diagram-flowchart/src/render/prepare.ts:233-238). Agentflow
    /// does not read the key.
    /// </summary>
    internal static bool MarkdownUnwrapped(MermaidDocument document) =>
        !FlowchartDialect.IsAgentflow(document) && ConfigFlag(document, Key.RootMarkdownAutoWrap) == false;

    /// <summary>Whether <c>flowchart.stepNumbers</c> is on: edges with a <c>step</c> show their number (render.ts prepareSteps).</summary>
    internal static bool StepNumbers(MermaidDocument document) =>
        Read(document).FlowchartSizes.TryGetValue("stepNumbers", out (string Value, SourceSpan Span, bool IsString) setting) && !setting.IsString && setting.Value == "true";

    /// <summary>
    /// <c>flowchart.inheritDir</c> (Mermaid 13 shared/src/parser/flow-model.ts:199, flow-parser-base.ts:166; off by default): a
    /// subgraph, or an agentflow flow (diagram-agentflow/src/plugin.ts:44), with no <c>direction</c> of its own takes the diagram's.
    /// </summary>
    internal static bool InheritDirection(MermaidDocument document) =>
        Read(document).FlowchartSizes.TryGetValue("inheritDir", out (string Value, SourceSpan Span, bool IsString) setting) && !setting.IsString && setting.Value == "true";

    /// <summary>
    /// <c>flowchart.subGraphTitleMargin</c> in px. A flowchart reads only its <c>top</c> (diagram-flowchart/src/render/prepare.ts:143-162,
    /// D936); agentflow reads both sides (diagram-agentflow/src/layout/prepare.ts:172-177, D466). Each is 0 unless set.
    /// </summary>
    internal static (float Top, float Bottom) SubgraphTitleMargin(MermaidDocument document, bool agentflow) {
        Found found = Read(document);
        // A bare number says no side; Mermaid 13 names it and leaves the margin 0.
        if (found.FlowchartSizes.TryGetValue("subGraphTitleMargin", out (string Value, SourceSpan Span, bool IsString) whole) && whole.Value.Length > 0)
            WarnOnce(document, whole.Span);
        return (Side(Found.SubGraphTitleMarginTop), agentflow ? Side(Found.SubGraphTitleMarginBottom) : 0);

        float Side(string key) {
            if (!found.FlowchartSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return 0;
            // A number written as text is one too, blanks round it or not (JavaScript's Number).
            if (float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) && value is >= 0 and <= 10000) {
                return value;
            }

            WarnOnce(document, setting.Span);
            return 0;
        }
    }

    /// <summary>
    /// Where a group's title sits (Mermaid 13 shared/src/config/group-title-position.ts:72-104): <c>&lt;type&gt;.groupTitlePosition</c>,
    /// then the top-level key, then unset. A value that is not a place the type takes is ignored with a warning and the next level
    /// applies. Agentflow places titles from the top only (diagram-agentflow/src/layout/prepare.ts:438).
    /// </summary>
    internal static GroupTitlePlace GroupTitlePosition(MermaidDocument document, bool agentflow) {
        Found found = Read(document);
        bool own = agentflow ? found.AgentflowOptions.TryGetValue("groupTitlePosition", out (string Value, SourceSpan Span, bool IsString) typed) : found.FlowchartSizes.TryGetValue("groupTitlePosition", out typed);
        GroupTitlePlace place = own ? Place(typed, agentflow) : GroupTitlePlace.Unset;
        if (place == GroupTitlePlace.Unset && found.FlowchartSizes.TryGetValue(Found.RootGroupTitlePosition, out (string Value, SourceSpan Span, bool IsString) root))
            place = Place(root, agentflow);
        return place;

        GroupTitlePlace Place((string Value, SourceSpan Span, bool IsString) setting, bool topOnly) {
            GroupTitlePlace read = ReadPlace(setting.Value, topOnly);
            if (read == GroupTitlePlace.Unset)
                WarnOnce(document, setting.Span);
            return read;
        }
    }

    /// <summary>
    /// Where a class namespace's, an ER group's or a state composite's title sits: <c>class.groupTitlePosition</c>,
    /// <c>er.groupTitlePosition</c> or <c>state.groupTitlePosition</c>, then the top-level key, then unset (Mermaid 13
    /// diagram-class/src/layout/prepare.ts:463, diagram-er/src/layout/prepare.ts:457, diagram-state/src/layout/prepare.ts:222).
    /// None has a value of its own on a group, and state places its titles from the top only.
    /// </summary>
    internal static GroupTitlePlace GroupTitlePosition(MermaidDocument document, string key, bool topOnly) {
        Found found = Read(document);
        GroupTitlePlace place = found.FlowchartSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) typed) ? Place(typed) : GroupTitlePlace.Unset;
        if (place == GroupTitlePlace.Unset && found.FlowchartSizes.TryGetValue(Found.RootGroupTitlePosition, out (string Value, SourceSpan Span, bool IsString) root))
            place = Place(root);
        return place;

        GroupTitlePlace Place((string Value, SourceSpan Span, bool IsString) setting) {
            GroupTitlePlace read = ReadPlace(setting.Value, topOnly);
            if (read == GroupTitlePlace.Unset)
                WarnOnce(document, setting.Span);
            return read;
        }
    }

    /// <summary>A place's name, or <see cref="GroupTitlePlace.Unset"/> for a name that is not one the type takes.</summary>
    internal static GroupTitlePlace ReadPlace(ReadOnlySpan<char> value, bool topOnly) => value switch {
        "top-left" => GroupTitlePlace.TopLeft,
        "top-center" => GroupTitlePlace.TopCenter,
        "top-right" => GroupTitlePlace.TopRight,
        "bottom-left" when !topOnly => GroupTitlePlace.BottomLeft,
        "bottom-center" when !topOnly => GroupTitlePlace.BottomCenter,
        "bottom-right" when !topOnly => GroupTitlePlace.BottomRight,
        "auto" => GroupTitlePlace.Auto,
        _ => GroupTitlePlace.Unset,
    };

    internal static void WarnOnce(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
    }

    internal static (float? WrapWidth, float? MinWidth, float? Padding, float? NodeSpacing, float? RankSpacing,
        float? DiagramPadding, float? TitleMargin, bool? UseMaxWidth) FlowchartGeometry(MermaidDocument document) {
        Found found = Read(document);
        bool? useMaxWidth = null;
        if (found.FlowchartUseMaxWidth is { } responsive) {
            useMaxWidth = responsive.IsString || responsive.Value != "false";
            if (responsive.IsString || responsive.Value is not ("true" or "false"))
                Warn(responsive.Span);
        }
        return (Length("wrappingWidth", 0), Length("minNodeWidth", 0), Length("padding", 0),
            Length("nodeSpacing", 0), Length("rankSpacing", 0), Length("diagramPadding", 0), Length("titleTopMargin", 0), useMaxWidth);

        float? Length(string key, float minimum) {
            if (!found.FlowchartSizes.TryGetValue(key, out (string Value, SourceSpan Span, bool IsString) setting))
                return null;
            // A number written as text is one too, blanks round it or not (JavaScript's Number).
            if (float.TryParse(setting.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) && value >= minimum && value <= 10000) {
                return value;
            }

            Warn(setting.Span);
            return null;
        }

        void Warn(SourceSpan span) {
            WarnOnce(document, span);
        }
    }
}

/// <summary>Where a group's title sits in its frame (Mermaid 13's <c>TitlePosition</c>, or <c>auto</c>); unset leaves it at the top in the middle.</summary>
internal enum GroupTitlePlace : byte { Unset, TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight, Auto }
