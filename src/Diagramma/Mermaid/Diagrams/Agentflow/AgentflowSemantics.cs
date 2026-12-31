using System.Linq;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>What one opening of a flow mentions, added at its <c>end</c>.</summary>
internal struct AgentflowMember {
    internal int Flow;
    internal int Member;
}

internal struct AgentflowWarning {
    internal SourceSpan Span;
    internal DiagnosticCode Code;
    internal string? Message;
}

/// <summary>Membership, collapse and cycle cuts are independent of the retained source tree.</summary>
internal static class AgentflowSemantics {
    internal static void Warn(MermaidDocument document, DiagnosticCode code, SourceSpan span, string? message = null) =>
        document.Table<AgentflowWarning>().Items.Add(new() { Code = code, Span = span, Message = message });

    internal static void Resolve(MermaidDocument document) {
        if (document.Table<AgentflowMember>().Items.Count > 0 || HasFlow(document))
            ResolveFlows(document);
    }

    private static bool HasFlow(MermaidDocument document) {
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.FlowchartSubgraph)
                return true;
        }
        return false;
    }

    private static void ResolveFlows(MermaidDocument document) {
        var flows = new List<int>();
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.FlowchartSubgraph && Data(row).CloseOrder > 0)
                flows.Add(row);
        }
        flows.Sort((a, b) => Data(a).CloseOrder.CompareTo(Data(b).CloseOrder));
        var members = new Dictionary<int, List<int>>(flows.Count);
        foreach (int flow in flows)
            members[flow] = [];
        // The rows stand in the order of the `end`s, so the opening that ends first claims a node. The reserved id may never be declared.
        var claimed = new HashSet<int>();
        foreach (AgentflowMember member in document.Table<AgentflowMember>().Items.Span) {
            if (member.Member != member.Flow && document.Row(member.Member).Kind != SyntaxKind.None && !Data(member.Member).AgentflowGlobal && claimed.Add(member.Member))
                members[member.Flow].Add(member.Member);
        }
        var hidden = new Dictionary<int, int>();
        var roots = new HashSet<int>();
        var redirects = new Dictionary<int, int>();
        foreach (int flow in flows) {
            if (!Data(flow).AgentflowCollapsed || hidden.ContainsKey(flow))
                continue;
            roots.Add(flow);
            var seen = new HashSet<int>();
            var stack = new Stack<int>();
            stack.Push(flow);
            while (stack.TryPop(out int at)) {
                if (!seen.Add(at))
                    continue;
                if (at != flow && roots.Contains(at)) {
                    redirects[at] = flow;
                    continue;
                }
                foreach (int child in members.GetValueOrDefault(at) ?? []) {
                    if (child == flow || seen.Contains(child))
                        continue;
                    hidden[child] = flow;
                    stack.Push(child);
                }
            }
        }
        foreach ((int row, int owner) in hidden)
            Data(row).AgentflowCollapseOwner = Root(redirects, owner);
        var up = new Dictionary<int, int>();
        for (int index = flows.Count - 1; index >= 0; index--) {
            int flow = flows[index];
            if (Data(flow).AgentflowCollapseOwner != 0)
                continue;
            foreach (int member in members[flow]) {
                int top = Root(up, flow);
                if (top == member) {
                    SourceSpan span = Data(member).AgentflowOpener;
                    if (span.IsEmpty)
                        span = document.Row(member).Span;
                    Warn(document, DiagnosticCode.AgentflowContainmentViolation, span,
                        $"Container '{Id(flow)}' cannot contain '{Id(member)}' because it would close a containment cycle; that assignment is dropped.");
                    continue;
                }
                Data(member).AgentflowParent = flow;
                up[member] = top;
            }
        }

        NumberPalette(document, flows);

        ref FlowchartNodeData Data(int row) {
            return ref document.Table<FlowchartNodeData>().Items[document.Row(row).Payload];
        }

        string Id(int row) {
            return Data(row).GeneratedId ?? document.Text(Data(row).Id).ToString();
        }
    }

    internal static void ReportWarnings(MermaidDocument document) {
        if (document.Table<AgentflowWarning>().Items.Count == 0)
            return;
        var reports = new List<(AgentflowWarning Warning, DiagnosticRelatedInformation[] Related)>();
        foreach (IGrouping<DiagnosticCode, AgentflowWarning> group in document.Table<AgentflowWarning>().Items.Span.ToArray()
            .GroupBy(warning => warning.Code).OrderBy(group => group.Min(warning => warning.Span.Start))) {
            AgentflowWarning[] warnings = group.OrderBy(warning => warning.Span.Start).ToArray();
            if (group.Key is DiagnosticCode.AgentflowContainmentViolation or DiagnosticCode.AgentflowNodeDataCoerced) {
                foreach (AgentflowWarning warning in warnings)
                    reports.Add((warning, []));
                continue;
            }
            string message = warnings[0].Message ?? new Diagnostic(DiagnosticSeverity.Warning, warnings[0].Span, group.Key).Message;
            DiagnosticRelatedInformation[] related = warnings.Skip(1).Select(warning =>
                new DiagnosticRelatedInformation(warning.Span, warning.Message ?? message)).ToArray();
            reports.Add((warnings[0], related));
        }
        foreach ((AgentflowWarning Warning, DiagnosticRelatedInformation[] Related) report in reports.OrderBy(report => report.Warning.Span.Start)) {
            document.Report(DiagnosticSeverity.Warning, report.Warning.Span, report.Warning.Code,
                report.Warning.Message ?? new Diagnostic(DiagnosticSeverity.Warning, report.Warning.Span, report.Warning.Code).Message, report.Related);
        }
    }

    /// <summary>
    /// Numbers the flows for the palette, before their children, in the order of their <c>end</c>s (diagram-agentflow render/slots.ts
    /// <c>flowOrder</c>). It follows the drawn nesting, so a flow in a <c>global</c> block or cut from a cycle starts a tree of its own.
    /// </summary>
    private static void NumberPalette(MermaidDocument document, List<int> flows) {
        Dictionary<int, List<int>>? children = null;
        foreach (int flow in flows) {
            if (Parent(flow) is > 0 and int parent)
                (CollectionsMarshal.GetValueRefOrAddDefault(children ??= [], parent, out _) ??= []).Add(flow);
        }
        int ordinal = 0;
        var stack = new Stack<int>();
        foreach (int root in flows) {
            if (Parent(root) > 0)
                continue;
            stack.Push(root);
            while (stack.TryPop(out int flow)) {
                document.Table<FlowchartNodeData>().Items[document.Row(flow).Payload].AgentflowPaletteOrder = ordinal++;
                if (children is null || !children.TryGetValue(flow, out List<int>? inside))
                    continue;
                for (int child = inside.Count - 1; child >= 0; child--)
                    stack.Push(inside[child]);
            }
        }

        int Parent(int row) {
            return document.Table<FlowchartNodeData>().Items[document.Row(row).Payload].AgentflowParent;
        }
    }

    private static int Root(Dictionary<int, int> links, int id) {
        int root = id;
        while (links.TryGetValue(root, out int parent))
            root = parent;
        while (id != root) {
            int next = links[id];
            links[id] = root;
            id = next;
        }
        return root;
    }
}
