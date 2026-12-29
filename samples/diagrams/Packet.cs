#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Packet.cs [file]   a packet diagram: the header of a TCP segment
using Diagramma.Mermaid;

string[] flags = ["CWR", "ECE", "URG", "ACK", "PSH", "RST", "SYN", "FIN"];

var diagram = MermaidDiagram.Packet()
    .Title("TCP header")
    .Field("Source port", 16)
    .Field("Destination port", 16)
    .Field("Sequence number", 32)
    .Field("Acknowledgment number", 32)
    .Field("Data offset", 4)
    .Field("Reserved", 4)
    .Fields(flags, flag => flag, _ => 1)
    .Field("Window", 16)
    .Field("Checksum", 16)
    .Field("Urgent pointer", 16);

File.WriteAllText(args.Length > 0 ? args[0] : "packet.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
