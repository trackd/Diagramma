# Mermaid scenes

These diagrams use the same scene and styles in Text, Spectre, Fullscreen and HTML output.

## Flowchart

```mermaid
flowchart TD
subgraph build [Build]
    A[Read source] --> B[Compile]
end
B -->|artifact| C[Publish]
classDef success fill:#185c37,color:#ffffff,stroke:#26a269
class C success
```

## State

```mermaid
stateDiagram-v2
[*] --> Idle
Idle --> Running: start
Running --> Idle: retry
Running --> [*]: finish
```

## Sequence

```mermaid
sequenceDiagram
autonumber
actor User
participant API
alt ready
    User->>+API: Read
    Note over User,API: Request in progress
    API-->>-User: Result
else waiting
    API-->>User: Retry later
end
```

## Class

```mermaid
classDiagram
class Animal {
    +int age
    +Speak() string
}
Animal <|-- Dog
```

## Entity relationship

```mermaid
erDiagram
Customer ||--o{ Order : places
Customer {
    int id PK
    string name
}
Order {
    int id PK
    int customer FK
}
```

## Mindmap

```mermaid
mindmap
  root((Project))
    Design
      ::icon(fa fa-lightbulb)
      Model
      Layout
    Implementation
      Parsing
      Rendering
```

## Timeline

```mermaid
timeline
title Delivery
section Prototype
2026 : Parse : Render
section Release
2027 : Validate : Ship
```

## Pie

```mermaid
pie showData title Work distribution
"Implementation": 60
"Validation": 30
"Documentation": 10
```

## XY chart

```mermaid
xychart
title Throughput
x-axis [Jan, Feb, Mar]
y-axis "Operations" 0 --> 100
bar "Observed" [40, 65, 90]
line "Target" [50, 70, 95]
```

## Requirements

```mermaid
requirementDiagram
requirement reliable {
  id: 1
  text: Preserve source data
  risk: high
  verifymethod: test
}
element renderer {
  type: software
  docRef: "renderer-help"
}
renderer - satisfies -> reliable
```

## User journey

```mermaid
journey
title Working day
section Work
  Make tea: 5: Me
  Write code: 3: Me
section Home
  Rest: 5: Me, Cat
```

## Packet

```mermaid
packet
title Packet fields
+8: "Version"
+1: "Flag"
+23: "Payload"
```

## Gantt

```mermaid
gantt
title Release schedule
dateFormat YYYY-MM-DD
excludes weekends
section Build
  Compile: done, compile, 2026-11-20, 2d
  Test: crit, test, after compile, 3d
section Ship
  Release: milestone, after test, 0d
```

## Kanban

```mermaid
kanban
  todo[Todo]
    docs[Write documentation]@{assigned: 'Alice', priority: 'High'}
  done[Done]
    tests[Regression tests]
```

## Quadrant

```mermaid
quadrantChart
title Priorities
x-axis Low effort --> High effort
y-axis Low impact --> High impact
quadrant-1 Plan
quadrant-2 Prioritize
quadrant-3 Defer
quadrant-4 Reconsider
Parser: [0.3, 0.8]
Labels: [0.7, 0.6]
```

## Block

```mermaid
block-beta
columns 2
A["Input"] B["Validate"]
space:2
C["Result"]:2
A --> B
B --> C
```

## Git graph

```mermaid
gitGraph
commit id: "start"
branch feature
commit id: "change" type: HIGHLIGHT
checkout main
merge feature tag: "v1"
```

## Architecture

```mermaid
architecture-beta
group api(cloud)[API]
service web(server)[Web] in api
service db(database)[Data] in api
web:R --> L:db
```

## Treemap

```mermaid
treemap-beta
"Budget"
  "Development": 6
  "Testing": 3
  "Documentation": 1
```

## C4

```mermaid
C4Context
Person(user, "User")
System(api, "API")
Rel(user, api, "Uses", "HTTPS")
```

## Radar

```mermaid
radar-beta
title Comparison
axis speed["Speed"], memory["Memory"], usability["Usability"]
curve a["First"]{8,6,9}, b["Second"]{6,9,7}
max 10
graticule polygon
```

## Sankey

```mermaid
sankey-beta
Source,Development,6
Source,Testing,3
Development,Release,6
Testing,Release,3
```
