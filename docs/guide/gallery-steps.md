# Gallery: steps and calls

What happens, in which order, and who does it. Back to [all pictures](gallery.md).

The first picture of each is `Default`, the second is `Dark`. The C# draws the same picture as the Mermaid text.

### Flowchart

Steps, parts or decisions, and the way from one to the next.

![A web app and a phone app call a gateway, which calls four services with their databases](images/gallery/flowchart-light.svg)

![The same, dark](images/gallery/flowchart-dark.svg)

```text
flowchart TB
  web[Web app] --> gateway
  phone[Phone app] --> gateway
  gateway{{API gateway}}
  subgraph services [Services]
    catalog[Catalogue]
    basket[Basket]
    orders[Orders]
    mail[Mail]
  end
  gateway --> catalog & basket & orders
  catalog --> search[(Search index)]
  basket --> cache[(Cache)]
  orders --> db[(Order database)]
  orders -. order placed .-> bus>Event bus]
  bus -.-> mail
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;

var diagram = MermaidDiagram.Flowchart()
    .Node("web", "Web app")
    .Node("gateway", "API gateway", FlowchartNodeShape.Hexagon)
    .Node("phone", "Phone app")
    .Subgraph("services", "Services", services => services
        .Node("catalog", "Catalogue")
        .Node("basket", "Basket")
        .Node("orders", "Orders")
        .Node("mail", "Mail"))
    .Database("search", "Search index")
    .Database("cache", "Cache")
    .Database("db", "Order database")
    .Node("bus", "Event bus", FlowchartNodeShape.Asymmetric)
    .Edge("web", "gateway")
    .Path("phone", "gateway", "catalog")
    .Edge("gateway", "basket")
    .Edge("gateway", "orders")
    .Edge("catalog", "search")
    .Edge("basket", "cache")
    .Edge("orders", "db")
    .Edge("orders", "bus", "order placed", FlowchartArrow.Dotted)
    .Edge("bus", "mail", arrow: FlowchartArrow.Dotted);
```

</details>

### Swimlane

A flowchart in lanes: who does which step.

![Buying a laptop, in the lanes of the employee, the manager and the buyers](images/gallery/swimlane-light.svg)

![The same, dark](images/gallery/swimlane-dark.svg)

```text
swimlane-beta LR
  subgraph Employee
    wish[Ask for a laptop]
    use[Start using it]
  end
  subgraph Manager
    ok{Approve?}
  end
  subgraph Buying
    order[Place the order]
    pay[Pay the bill]
  end
  wish --> ok
  ok -->|Yes| order
  ok -->|No| wish
  order --> pay
  order --> use
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

var diagram = MermaidDiagram.Swimlane(DiagramDirection.LeftToRight)
    .Subgraph("Employee", employee => employee
        .Node("wish", "Ask for a laptop")
        .Node("use", "Start using it"))
    .Subgraph("Manager", manager => manager
        .Decision("ok", "Approve?"))
    .Subgraph("Buying", buying => buying
        .Node("order", "Place the order")
        .Node("pay", "Pay the bill"))
    .Edge("wish", "ok")
    .Edge("ok", "order", "Yes")
    .Edge("ok", "wish", "No")
    .Edge("order", "pay")
    .Edge("order", "use");
```

</details>

### State

The states of one thing, and what moves it to the next.

![An order goes from pending to paid, packed, shipped and delivered, or is cancelled or refunded](images/gallery/state-light.svg)

![The same, dark](images/gallery/state-dark.svg)

```text
stateDiagram-v2
  [*] --> Pending
  Pending --> Paid: payment received
  Pending --> Cancelled: 24 h without payment
  Paid --> Packed: picked
  Packed --> Shipped: handed over
  Shipped --> Delivered: signed for
  Shipped --> Returned: not at home
  Returned --> Shipped: sent again
  Paid --> Refunded: customer cancels
  Delivered --> [*]
  Cancelled --> [*]
  Refunded --> [*]
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.StateDiagram()
    .States("Pending", "Paid", "Cancelled", "Packed", "Shipped", "Delivered", "Returned", "Refunded")
    .Start("Pending")
    .Transition("Pending", "Paid", "payment received")
    .Transition("Pending", "Cancelled", "24 h without payment")
    .Transition("Paid", "Packed", "picked")
    .Transition("Packed", "Shipped", "handed over")
    .Transition("Shipped", "Delivered", "signed for")
    .Transition("Shipped", "Returned", "not at home")
    .Transition("Returned", "Shipped", "sent again")
    .Transition("Paid", "Refunded", "customer cancels")
    .End("Delivered")
    .End("Cancelled")
    .End("Refunded");
```

</details>

### Block

Boxes in a grid that you lay out yourself.

| Light | Dark |
|---|---|
| ![The layers of a program: user interface, three modules, data access, database and files](images/gallery/block-light.svg) | ![The same, dark](images/gallery/block-dark.svg) |

```text
block-beta
  columns 3
  ui["User interface"]:3
  orders["Orders"] stock["Stock"] mail["Mail"]
  data["Data access"]:3
  db[("Database")]:2 files["Files"]
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Block;

var diagram = MermaidDiagram.Block(columns: 3)
    .Block("ui", "User interface", span: 3)
    .Block("orders", "Orders")
    .Block("stock", "Stock")
    .Block("mail", "Mail")
    .Block("data", "Data access", span: 3)
    .Block("db", "Database", BlockShape.Cylinder, span: 2)
    .Block("files", "Files");
```

</details>

### Agent flow

What an AI agent reads, does and decides, and the tools it calls.

![An agent reads a change, runs the tests, looks for mistakes, and approves or comments](images/gallery/agentflow-light.svg)

![The same, dark](images/gallery/agentflow-dark.svg)

```text
agentflow-beta TB
  flow review["Review agent"]
    change["Read the change"]@{ shape: input }
    tests["Run the tests"]@{ shape: tool }
    think["Look for mistakes"]@{ shape: task }
    clean["All good?"]@{ shape: decision }
    change --> tests --> think --> clean
  end
  approve["Approve"]@{ shape: action }
  comment["Write comments"]@{ shape: action }
  rules["Team rules"]@{ shape: refdoc }
  clean -->|Yes| approve
  clean -->|No| comment
  think -.- rules
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Agentflow()
    .Flow("review", "Review agent", review => review
        .Input("change", "Read the change")
        .Tool("tests", "Run the tests")
        .Task("think", "Look for mistakes")
        .Decision("clean", "All good?"))
    .Action("approve", "Approve")
    .Action("comment", "Write comments")
    .Reference("rules", "Team rules")
    .Path("change", "tests", "think", "clean")
    .Edge("clean", "approve", "Yes")
    .Edge("clean", "comment", "No")
    .Consults("think", "rules");
```

</details>

### Use case

Who does what with a system.

| Light | Dark |
|---|---|
| ![A reader and a librarian with the three things they do in a library system](images/gallery/usecase-light.svg) | ![The same, dark](images/gallery/usecase-dark.svg) |

```text
usecase-beta
  direction LR
  actor Reader
  actor Librarian
  systemBoundary "Library system"
    Search("Search for a book")
    Borrow("Borrow a book")
    Register("Add a new book")
  end
  Reader --> Search
  Reader --> Borrow
  Librarian --> Register
  Librarian --> Search
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.UseCase()
    .Actors("Reader", "Librarian")
    .Boundary("Library system", librarySystem => librarySystem
        .UseCase("Search", "Search for a book")
        .UseCase("Borrow", "Borrow a book")
        .UseCase("Register", "Add a new book"))
    .Edge("Reader", "Search")
    .Edge("Reader", "Borrow")
    .Edge("Librarian", "Register")
    .Edge("Librarian", "Search");
```

</details>

### Sequence

Who says what to whom, from top to bottom.

![An app asks a cache, and on a miss reads the database and fills the cache](images/gallery/sequence-light.svg)

![The same, dark](images/gallery/sequence-dark.svg)

```text
sequenceDiagram
  participant App
  participant Cache
  participant DB as Database
  App->>Cache: Get product 42
  alt Hit
    Cache-->>App: Product
  else Miss
    Cache-->>App: Nothing
    App->>DB: Read product 42
    DB-->>App: Product
    App->>Cache: Keep for 5 minutes
  end
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Sequence()
    .Participants("App", "Cache")
    .Participant("DB", "Database")
    .Call("App", "Cache", "Get product 42")
    .Alt("Hit", hit => hit
        .Reply("Cache", "App", "Product"))
    .Else("Miss", miss => miss
        .Reply("Cache", "App", "Nothing")
        .Call("App", "DB", "Read product 42")
        .Reply("DB", "App", "Product")
        .Call("App", "Cache", "Keep for 5 minutes"));
```

</details>

### ZenUML

Calls inside calls, written like code.

| Light | Dark |
|---|---|
| ![A customer checks out; the shop charges the payment service and saves the order](images/gallery/zenuml-light.svg) | ![The same, dark](images/gallery/zenuml-dark.svg) |

```text
zenuml
  title Place an order
  @Actor Customer
  @Database Orders
  Customer->Shop.checkout(basket) {
    Payment.charge(total) {
      return receipt
    }
    Orders.save(order)
    return confirmation
  }
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.ZenUml()
    .Title("Place an order")
    .Actor("Customer")
    .Database("Orders")
    .Call("Customer", "Shop", "checkout(basket)", shop => shop
        .Call("Shop", "Payment", "charge(total)", payment => payment
            .Return("receipt"))
        .Call("Shop", "Orders", "save(order)")
        .Return("confirmation"));
```

</details>

### Event modeling

The screens, commands and events of a system along time.

![Borrowing a book, from the page to the event, and the reminder that follows](images/gallery/eventmodeling-light.svg)

![The same, dark](images/gallery/eventmodeling-dark.svg)

```text
eventmodeling
tf 01 ui BookPage
tf 02 cmd BorrowBook { member: string }
tf 03 evt BookBorrowed { member: string }
tf 04 pcr ReminderClock
tf 05 cmd SendReminder
tf 06 evt ReminderSent
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.EventModeling()
    .Ui("BookPage")
    .Command("BorrowBook", "member: string")
    .Event("BookBorrowed", "member: string")
    .Processor("ReminderClock")
    .Command("SendReminder")
    .Event("ReminderSent");
```

</details>
