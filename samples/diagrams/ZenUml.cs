#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/ZenUml.cs [file]   ZenUML: a checkout, where each call holds what it leads to
using Diagramma.Mermaid;

var diagram = MermaidDiagram.ZenUml()
    .Actor("Customer").Participants("Shop", "Payment").Database("Orders")
    .Call("Customer", "Shop", "checkout(basket)", shop => shop
        .Call("Shop", "Payment", "charge(total)", returns: "receipt")
        .If("receipt.isPaid", then => then
            .Call("Shop", "Orders", "save(order)")
            .Return("confirmation"))
        .Else(otherwise => otherwise
            .Return("try another card")))
    .Send("Shop", "Customer", "your parcel is on its way");

File.WriteAllText(args.Length > 0 ? args[0] : "zenuml.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
