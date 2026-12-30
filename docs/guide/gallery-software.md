# Gallery: software and data

What a system is made of, and what its data looks like. Back to [all pictures](gallery.md).

The first picture of each is `Default`, the second is `Dark`. The C# draws the same picture as the Mermaid text.

### Class

Types, their members, and how they relate.

![A basket uses the interface IDiscount, which three discounts implement](images/gallery/class-light.svg)

![The same, dark](images/gallery/class-dark.svg)

```text
classDiagram
  direction LR
  class Basket {
    -IDiscount discount
    +Total() decimal
  }
  class IDiscount {
    <<interface>>
    +Apply(decimal sum) decimal
  }
  class NoDiscount
  class StudentDiscount {
    -int percent
  }
  class SeasonDiscount {
    -DateOnly until
  }
  Basket o-- IDiscount : uses
  IDiscount <|.. NoDiscount
  IDiscount <|.. StudentDiscount
  IDiscount <|.. SeasonDiscount
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Syntax;

var diagram = MermaidDiagram.ClassDiagram(DiagramDirection.LeftToRight)
    .Class("Basket", basket => basket
        .Attribute("IDiscount discount", visibility: ClassMemberVisibility.Private)
        .Method("Total", "decimal"))
    .Interface("IDiscount", iDiscount => iDiscount
        .Method("Apply", "decimal", "decimal sum"))
    .Class("NoDiscount")
    .Class("StudentDiscount", studentDiscount => studentDiscount
        .Attribute("int percent", visibility: ClassMemberVisibility.Private))
    .Class("SeasonDiscount", seasonDiscount => seasonDiscount
        .Attribute("DateOnly until", visibility: ClassMemberVisibility.Private))
    .Relation("Basket", "IDiscount", "uses", ClassRelationKind.Aggregation)
    .Implements("NoDiscount", "IDiscount")
    .Implements("StudentDiscount", "IDiscount")
    .Implements("SeasonDiscount", "IDiscount");
```

</details>

### Entity relationship

Tables, their keys, and how many of one belong to another.

![The tables of a school: teachers, courses, lessons, rooms, pupils and enrolments](images/gallery/er-light.svg)

![The same, dark](images/gallery/er-dark.svg)

```text
erDiagram
  TEACHER ||--o{ COURSE : teaches
  COURSE ||--|{ LESSON : "is held as"
  ROOM ||--o{ LESSON : hosts
  PUPIL ||--o{ ENROLMENT : has
  COURSE ||--o{ ENROLMENT : has
  COURSE {
    int id PK
    string title
    int teacher_id FK
  }
  LESSON {
    int id PK
    int course_id FK
    int room_id FK
    datetime starts
  }
  ENROLMENT {
    int pupil_id PK, FK
    int course_id PK, FK
    date since
  }
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;

var diagram = MermaidDiagram.EntityDiagram()
    .Entity("TEACHER")
    .Entity("COURSE", course => course
        .PrimaryKey("id", "int")
        .Field("title", "string")
        .ForeignKey("teacher_id", "int"))
    .Entity("LESSON", lesson => lesson
        .PrimaryKey("id", "int")
        .ForeignKey("course_id", "int")
        .ForeignKey("room_id", "int")
        .Field("starts", "datetime"))
    .Entity("ROOM")
    .Entity("PUPIL")
    .Entity("ENROLMENT", enrolment => enrolment
        .Field("pupil_id", "int", EntityKeys.Primary | EntityKeys.Foreign)
        .Field("course_id", "int", EntityKeys.Primary | EntityKeys.Foreign)
        .Field("since", "date"))
    .OneToMany("TEACHER", "COURSE", "teaches")
    .Relation("COURSE", EntityCardinality.ExactlyOne, "LESSON", EntityCardinality.OneOrMore, "is held as")
    .OneToMany("ROOM", "LESSON", "hosts")
    .OneToMany("PUPIL", "ENROLMENT", "has")
    .OneToMany("COURSE", "ENROLMENT", "has");
```

</details>

### Architecture

Services with icons, in groups, joined at the sides you name.

| Light | Dark |
|---|---|
| ![Users reach a web server in a cloud, which uses a database and files](images/gallery/architecture-light.svg) | ![The same, dark](images/gallery/architecture-dark.svg) |

```text
architecture-beta
  group cloud(cloud)[Cloud]
  service users(internet)[Users]
  service web(server)[Web server] in cloud
  service db(database)[Database] in cloud
  service files(disk)[Files] in cloud
  users:R --> L:web
  web:R --> L:db
  web:B --> T:files
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;

var diagram = MermaidDiagram.Architecture()
    .Group("cloud", "Cloud", "cloud", cloud => cloud
        .Service("web", "Web server", "server")
        .Service("db", "Database", "database")
        .Service("files", "Files", "disk"))
    .Service("users", "Users", "internet")
    .Edge("users", "web", arrows: ArchitectureArrows.End)
    .Edge("web", "db", arrows: ArchitectureArrows.End)
    .Edge("web", "files", fromPort: ArchitecturePort.Bottom, toPort: ArchitecturePort.Top, arrows: ArchitectureArrows.End);
```

</details>

### C4

People and the systems they use, for readers who do not write code.

![Guests and the front desk use a booking system, which charges a payment service](images/gallery/c4-light.svg)

![The same, dark](images/gallery/c4-dark.svg)

```text
C4Context
  title Booking system, context
  Person(guest, "Guest", "Books a room")
  Person(desk, "Front desk", "Checks people in")
  System(booking, "Booking system", "Rooms, prices, bookings")
  System_Ext(pay, "Payment service", "Takes card payments")
  Rel(guest, booking, "Books")
  Rel(desk, booking, "Looks up")
  Rel(booking, pay, "Charges", "HTTPS")
  UpdateLayoutConfig($c4ShapeInRow="2")
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

var diagram = MermaidDiagram.C4(shapesPerRow: 2)
    .Title("Booking system, context")
    .Person("guest", "Guest", "Books a room")
    .Person("desk", "Front desk", "Checks people in")
    .System("booking", "Booking system", "Rooms, prices, bookings")
    .System("pay", "Payment service", "Takes card payments", external: true)
    .Relation("guest", "booking", "Books")
    .Relation("desk", "booking", "Looks up")
    .Relation("booking", "pay", "Charges", "HTTPS");
```

</details>

### Requirement

What is asked for, and what meets it.

![Three requirements of a bike light, and the lamp that satisfies two of them](images/gallery/requirement-light.svg)

![The same, dark](images/gallery/requirement-dark.svg)

```text
requirementDiagram
  requirement seen {
    id: 1
    text: Riders are seen at night
    risk: high
    verifymethod: demonstration
  }
  physicalRequirement weight {
    id: 2
    text: Weighs less than 80 g
    risk: low
    verifymethod: inspection
  }
  designConstraint battery {
    id: 3
    text: Runs 12 hours on one charge
    risk: medium
    verifymethod: test
  }
  element lamp {
    type: hardware
  }
  lamp - satisfies -> seen
  lamp - satisfies -> weight
  battery - refines -> seen
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Requirement;

var diagram = MermaidDiagram.Requirements()
    .Requirement("seen", "Riders are seen at night", id: "1", risk: RequirementRisk.High, verify: RequirementMethod.Demonstration)
    .Requirement("weight", "Weighs less than 80 g", id: "2", risk: RequirementRisk.Low, verify: RequirementMethod.Inspection, kind: RequirementKind.PhysicalRequirement)
    .Requirement("battery", "Runs 12 hours on one charge", id: "3", risk: RequirementRisk.Medium, verify: RequirementMethod.Test, kind: RequirementKind.DesignConstraint)
    .Element("lamp", "hardware")
    .Relation("lamp", "seen", RequirementRelationKind.Satisfies)
    .Relation("lamp", "weight", RequirementRelationKind.Satisfies)
    .Relation("battery", "seen", RequirementRelationKind.Refines);
```

</details>

### Packet

The fields of a message, bit by bit.

![A message header of 128 bits: version, kind, flags, length, number, sender and payload](images/gallery/packet-light.svg)

![The same, dark](images/gallery/packet-dark.svg)

```text
packet
title Message header
0-3: "Version"
4-7: "Kind"
8-15: "Flags"
16-31: "Length"
32-63: "Message number"
64-95: "Sender"
96-127: "Payload"
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Packet()
    .Title("Message header")
    .Field("Version", 4)
    .Field("Kind", 4)
    .Field("Flags", 8)
    .Field("Length", 16)
    .Field("Message number", 32)
    .Field("Sender", 32)
    .Field("Payload", 32);
```

</details>

### Railroad

The grammar of a language: every way through is allowed.

| Light | Dark |
|---|---|
| ![The grammar of a search: terms joined by AND and OR, with NOT, phrases and brackets](images/gallery/railroad-light.svg) | ![The same, dark](images/gallery/railroad-dark.svg) |

```text
railroad-ebnf-beta
title "Search"
query = term ( ( "AND" | "OR" ) term )* ;
term = "NOT"? ( word | phrase | "(" query ")" ) ;
phrase = "'" word+ "'" ;
word = letter+ ;
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Railroad()
    .Title("Search")
    .Rule("query", query => query
        .Rule("term")
        .ZeroOrMore(some => some
            .Choice(any => any
                .Terminals("AND", "OR"))
            .Rule("term")))
    .Rule("term", term => term
        .Optional(maybe => maybe
            .Terminal("NOT"))
        .Choice(any => any
            .Rules("word", "phrase")
            .Sequence(row => row
                .Terminal("(")
                .Rule("query")
                .Terminal(")"))))
    .Rule("phrase", phrase => phrase
        .Terminal("'")
        .OneOrMore(more => more
            .Rule("word"))
        .Terminal("'"))
    .Rule("word", word => word
        .OneOrMore(more => more
            .Rule("letter")));
```

</details>

### JSON and YAML

Data as linked tables. YAML starts with `yaml-beta` and is drawn the same way.

| Light | Dark |
|---|---|
| ![An order with its customer and two lines, as four linked tables](images/gallery/json-light.svg) | ![The same, dark](images/gallery/json-dark.svg) |

```text
json-beta
direction TB
{
  "id": 1042,
  "state": "paid",
  "customer": { "name": "Robin", "city": "Lund" },
  "lines": [
    { "sku": "LAMP-1", "quantity": 2 },
    { "sku": "BULB-9", "quantity": 4 }
  ]
}
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

var diagram = MermaidDiagram.Json("""
        {
          "id": 1042,
          "state": "paid",
          "customer": { "name": "Robin", "city": "Lund" },
          "lines": [
            { "sku": "LAMP-1", "quantity": 2 },
            { "sku": "BULB-9", "quantity": 4 }
          ]
        }
        """, DiagramDirection.TopToBottom);
```

</details>

### Info

The version of Diagramma, for a bug report.

| Light | Dark |
|---|---|
| ![The version number](images/gallery/info-light.svg) | ![The same, dark](images/gallery/info-dark.svg) |

```text
info
```
