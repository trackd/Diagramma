using System.Globalization;
using System.Xml;
using Diagramma.Mermaid.Syntax;
using Diagramma.Projects;

namespace Diagramma.Cli.Commands;

/// <summary>Draws the projects of a solution: <c>diagramma projects My.slnx -o projects.svg</c>.</summary>
internal static class ProjectsCommand {
    private static readonly Option Packages = new("packages", IsFlag: true), Direction = new("direction");

    private static readonly Option[] s_options = [Packages, Direction, .. DrawCommand.Drawing, Option.Help];

    internal static int Run(ReadOnlySpan<string> words, Shell shell) {
        Arguments given = Arguments.Read(words, s_options);
        if (given.Has(Option.Help)) {
            shell.Write(HelpText.Projects);
            return Tool.Good;
        }
        if (given.Operands.Count > 1)
            throw new ToolException($"One solution or folder at a time: '{Names.Clean(given.Operands[1])}' is one too many.");
        DiagramDirection direction = given.OneOf(Direction, "TB", "LR", "BT", "RL") switch {
            "LR" => DiagramDirection.LeftToRight,
            "BT" => DiagramDirection.BottomToTop,
            "RL" => DiagramDirection.RightToLeft,
            _ => DiagramDirection.TopToBottom,
        };
        ProjectGraph graph;
        try {
            graph = ProjectGraph.Read(given.Operands is [var path] ? path : ".");
        }
        catch (XmlException exception) {
            throw new ToolException($"The solution cannot be read: {Names.Clean(exception.Message)}", exception);
        }
        foreach (ProjectProblem problem in graph.Problems)
            shell.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Names.Clean(graph.Relative(problem.File))}({Math.Max(1, problem.Line)},1): warning: {Names.Clean(problem.Text)}"));
        string text = graph.ToFlowchart(given.Has(Packages), direction).ToMermaid();
        return DrawCommand.Write([new("projects", text) { IsGenerated = true }], given, shell);
    }
}
