#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Railroad.cs [file]   a railroad diagram: how a filter is written
using Diagramma.Mermaid;

string[] operators = ["=", "<", ">"];

var diagram = MermaidDiagram.Railroad()
    .Rule("filter", filter => filter
        .Rule("name")
        .Choice(any => any.Terminals(operators))
        .Choice(value => value.Rules("number", "list")))
    .Rule("number", number => number
        .Optional(sign => sign.Terminal("-"))
        .OneOrMore(digits => digits.Special("0 to 9")))
    .Rule("list", list => list
        .Terminal("[").Rule("number")
        .ZeroOrMore(more => more.Terminal(",").Rule("number"))
        .Terminal("]"));

File.WriteAllText(args.Length > 0 ? args[0] : "railroad.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
