#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/ClassesFromTypes.cs [file]   a class diagram: the types of this program itself
using Diagramma.Mermaid;

var diagram = MermaidDiagram.ClassDiagram()
    .Type<IPayment>().Type<Card>().Type<Invoice>()
    .Type<Order>().Type<OrderLine>().Type<OrderState>()
    .Relation("Order", "IPayment", "paid by");

File.WriteAllText(args.Length > 0 ? args[0] : "classesfromtypes.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());

public interface IPayment { Task<bool> PayAsync(decimal amount); }
public sealed class Card : IPayment { public required string Number { get; init; } public Task<bool> PayAsync(decimal amount) => Task.FromResult(true); }
public sealed class Invoice : IPayment { public DateOnly Due { get; init; } public Task<bool> PayAsync(decimal amount) => Task.FromResult(false); }
public enum OrderState { Open, Paid, Sent }
public sealed record OrderLine(string Product, int Count, decimal Price);
public sealed class Order {
    public int Id { get; init; }
    public OrderState State { get; private set; }
    public List<OrderLine> Lines { get; } = [];
    public decimal Total() => Lines.Sum(line => line.Count * line.Price);
}
