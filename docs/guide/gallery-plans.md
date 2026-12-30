# Gallery: plans, ideas and maps

What to do and when, and how thoughts belong together. Back to [all pictures](gallery.md).

The first picture of each is `Default`, the second is `Dark`. The C# draws the same picture as the Mermaid text.

### Gantt

Tasks, how long they take, and what waits for what.

![The launch of an app: product, engineering and marketing tasks up to the launch day](images/gallery/gantt-light.svg)

![The same, dark](images/gallery/gantt-dark.svg)

```text
gantt
  title Launch of the new app
  dateFormat YYYY-MM-DD
  axisFormat %d %b
  excludes weekends
  section Product
    Interviews        :done, talk, 2027-01-11, 8d
    Prototype         :done, proto, after talk, 10d
    Decide on scope   :milestone, scope, after proto, 0d
  section Engineering
    Build the core    :active, core, after scope, 20d
    Test with friends :beta, after core, 8d
    Fix what they find :crit, fix, after beta, 6d
  section Marketing
    Write the pages   :pages, after scope, 12d
    Film a short tour :film, after pages, 6d
  section Launch
    Launch day        :milestone, crit, launch, after fix, 0d
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Gantt;

var diagram = MermaidDiagram.Gantt()
    .Title("Launch of the new app")
    .Section("Product", product => product
        .Task("talk", "Interviews", new DateTime(2027, 1, 11), TimeSpan.FromDays(8), GanttTags.Done)
        .Task("proto", "Prototype", GanttStart.After("talk"), TimeSpan.FromDays(10), GanttTags.Done)
        .Milestone("scope", "Decide on scope", GanttStart.After("proto")))
    .Section("Engineering", engineering => engineering
        .Task("core", "Build the core", GanttStart.After("scope"), TimeSpan.FromDays(20), GanttTags.Active)
        .Task("beta", "Test with friends", GanttStart.After("core"), TimeSpan.FromDays(8))
        .Task("fix", "Fix what they find", GanttStart.After("beta"), TimeSpan.FromDays(6), GanttTags.Critical))
    .Section("Marketing", marketing => marketing
        .Task("pages", "Write the pages", GanttStart.After("scope"), TimeSpan.FromDays(12))
        .Task("film", "Film a short tour", GanttStart.After("pages"), TimeSpan.FromDays(6)))
    .Section("Launch", launch => launch
        .Task("launch", "Launch day", GanttStart.After("fix"), TimeSpan.Zero, GanttTags.Critical | GanttTags.Milestone))
    .AxisFormat("%d %b")
    .Exclude(weekends: true);
```

</details>

### Timeline

What happened when.

![Five years of a product in three phases, from the first sketch to working offline](images/gallery/timeline-light.svg)

![The same, dark](images/gallery/timeline-dark.svg)

```text
timeline
  title Five years of the product
  section Finding out
    2022 : First sketch : Ten test users
    2023 : Public beta : First paid plan
  section Growing
    2024 : Phone app : Team of eight
    2025 : Open API : Thousand teams
  section Now
    2026 : Works offline
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Timeline()
    .Title("Five years of the product")
    .Section("Finding out", findingOut => findingOut
        .Period("2022", "First sketch", "Ten test users")
        .Period("2023", "Public beta", "First paid plan"))
    .Section("Growing", growing => growing
        .Period("2024", "Phone app", "Team of eight")
        .Period("2025", "Open API", "Thousand teams"))
    .Section("Now", now => now
        .Period("2026", "Works offline"));
```

</details>

### User journey

How someone feels at each step, from 1 to 5.

![A first order in a shop: making an account is the low point, unpacking the high one](images/gallery/journey-light.svg)

![The same, dark](images/gallery/journey-dark.svg)

```text
journey
  title First order
  section Buy
    Find a lamp: 4: Customer
    Make an account: 1: Customer
    Pay by card: 3: Customer, Payment
  section Receive
    Unpack: 5: Customer, Carrier
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Journey()
    .Title("First order")
    .Section("Buy", buy => buy
        .Task("Find a lamp", 4, "Customer")
        .Task("Make an account", 1, "Customer")
        .Task("Pay by card", 3, "Customer", "Payment"))
    .Section("Receive", receive => receive
        .Task("Unpack", 5, "Customer", "Carrier"));
```

</details>

### Kanban

Cards in columns, with ticket, person and priority.

![A board with the columns ready, in progress, in review and done](images/gallery/kanban-light.svg)

![The same, dark](images/gallery/kanban-dark.svg)

```text
kanban
  ready[Ready]
    search[Search by tag]@{ ticket: WEB-210, priority: 'High' }
    empty[Text for empty lists]@{ ticket: WEB-214, priority: 'Low' }
  doing[In progress]
    export[Export as CSV]@{ ticket: WEB-198, assigned: 'Mira', priority: 'High' }
    login[Stay signed in]@{ ticket: WEB-205, assigned: 'Jon' }
  review[In review]
    slow[Speed up the start page]@{ ticket: WEB-190, assigned: 'Ada', priority: 'Very High' }
  done[Done]
    icons[New icons]@{ ticket: WEB-187, assigned: 'Jon' }
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Kanban()
    .Column("ready", "Ready", ready => ready
        .Card("search", "Search by tag", ticket: "WEB-210", priority: KanbanPriority.High)
        .Card("empty", "Text for empty lists", ticket: "WEB-214", priority: KanbanPriority.Low))
    .Column("doing", "In progress", doing => doing
        .Card("export", "Export as CSV", assigned: "Mira", ticket: "WEB-198", priority: KanbanPriority.High)
        .Card("login", "Stay signed in", assigned: "Jon", ticket: "WEB-205"))
    .Column("review", "In review", review => review
        .Card("slow", "Speed up the start page", assigned: "Ada", ticket: "WEB-190", priority: KanbanPriority.VeryHigh))
    .Column("done", "Done", done => done
        .Card("icons", "New icons", assigned: "Jon", ticket: "WEB-187"));
```

</details>

### Git graph

Commits, branches, merges and tags.

| Light | Dark |
|---|---|
| ![A release branch with two tags, and a fix that is picked into main](images/gallery/git-light.svg) | ![The same, dark](images/gallery/git-dark.svg) |

```text
gitGraph
  commit id: "1.0 work"
  branch release-1.0
  commit id: "docs"
  commit id: "ship" tag: "v1.0"
  checkout main
  commit id: "1.1 work"
  checkout release-1.0
  commit id: "fix crash" type: HIGHLIGHT tag: "v1.0.1"
  checkout main
  cherry-pick id: "fix crash"
  commit id: "more 1.1"
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Git;

var diagram = MermaidDiagram.GitGraph()
    .Commit("1.0 work")
    .Branch("release-1.0", branch => branch
        .Commit("docs")
        .Commit("ship", tag: "v1.0"))
    .Commit("1.1 work")
    .Branch("release-1.0", branch => branch
        .Commit("fix crash", tag: "v1.0.1", kind: GitCommitType.Highlight))
    .CherryPick("fix crash")
    .Commit("more 1.1");
```

</details>

### Mindmap

A thought, and what belongs to it.

![Ideas for a launch: who it is for, the message, the channels and the risks](images/gallery/mindmap-light.svg)

![The same, dark](images/gallery/mindmap-dark.svg)

```text
mindmap
  root((Launch))
    Who for
      Small teams
      Teachers
      Freelancers
    Message
      Saves an hour a day
      Works offline
    Channels
      Newsletter
      Meetups
      Short films
    Risks
      Prices not clear
      Help pages missing
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Mindmap;

var diagram = MermaidDiagram.Mindmap("Launch", MindmapNodeShape.Circle)
    .Topic("Who for", whoFor => whoFor
        .Topics("Small teams", "Teachers", "Freelancers"))
    .Topic("Message", message => message
        .Topics("Saves an hour a day", "Works offline"))
    .Topic("Channels", channels => channels
        .Topics("Newsletter", "Meetups", "Short films"))
    .Topic("Risks", risks => risks
        .Topics("Prices not clear", "Help pages missing"));
```

</details>

### Tree view

Folders and files, with notes.

| Light | Dark |
|---|---|
| ![The files of a small project, with a note beside three of them](images/gallery/treeview-light.svg) | ![The same, dark](images/gallery/treeview-dark.svg) |

```text
treeView-beta
  shop/
    src/
      basket.ts ## prices and lines
      main.ts ## starts the app
    tests/
      basket.test.ts
    package.json
    README.md ## start here
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.TreeView()
    .Folder("shop", shop => shop
        .Folder("src", src => src
            .File("basket.ts", "prices and lines")
            .File("main.ts", "starts the app"))
        .Folder("tests", tests => tests
            .File("basket.test.ts"))
        .File("package.json")
        .File("README.md", "start here"));
```

</details>

### Ishikawa (fishbone)

A problem and its possible causes.

| Light | Dark |
|---|---|
| ![Why parcels are late: people, methods, material and surroundings](images/gallery/ishikawa-light.svg) | ![The same, dark](images/gallery/ishikawa-dark.svg) |

```text
ishikawa-beta
  Parcels are late
  People
    New drivers
    Sick leave
  Methods
    Route planned by hand
  Material
    Labels fall off
    Boxes too large
  Surroundings
    Road works
    Snow
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Ishikawa("Parcels are late")
    .Cause("People", people => people
        .Causes("New drivers", "Sick leave"))
    .Cause("Methods", methods => methods
        .Cause("Route planned by hand"))
    .Cause("Material", material => material
        .Causes("Labels fall off", "Boxes too large"))
    .Cause("Surroundings", surroundings => surroundings
        .Causes("Road works", "Snow"));
```

</details>

### Venn

What sets have in common.

![What is wanted, possible and pays for itself; where all three meet: build it](images/gallery/venn-light.svg)

![The same, dark](images/gallery/venn-dark.svg)

```text
venn-beta
  title "Where good products live"
  set Wanted
  set Possible
  set Paid["Pays for itself"]
  union Wanted,Possible["A toy"]
  union Possible,Paid["Nobody asks"]
  union Wanted,Paid["Only a dream"]
  union Wanted,Possible,Paid["Build it"]
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Venn()
    .Title("Where good products live")
    .Set("Wanted")
    .Set("Possible")
    .Set("Paid", "Pays for itself")
    .Union(["Wanted", "Possible"], "A toy")
    .Union(["Possible", "Paid"], "Nobody asks")
    .Union(["Wanted", "Paid"], "Only a dream")
    .Union(["Wanted", "Possible", "Paid"], "Build it");
```

</details>

### Cynefin

Problems by how well they are understood, and so how to act.

![Seven incidents, sorted into complex, complicated, clear and chaotic](images/gallery/cynefin-light.svg)

![The same, dark](images/gallery/cynefin-dark.svg)

```text
cynefin-beta
  title Which kind of problem is it?
  complex
    "Slow now and then"
    "Users leave the basket"
  complicated
    "Query plan changed"
    "Memory grows"
  clear
    "Disk is full"
    "Certificate ran out"
  chaotic
    "Everything is down"
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;

var diagram = MermaidDiagram.Cynefin()
    .Title("Which kind of problem is it?")
    .Items(CynefinDomainKind.Complex, "Slow now and then", "Users leave the basket")
    .Items(CynefinDomainKind.Complicated, "Query plan changed", "Memory grows")
    .Items(CynefinDomainKind.Clear, "Disk is full", "Certificate ran out")
    .Items(CynefinDomainKind.Chaotic, "Everything is down");
```

</details>

### Wardley map

The parts of a business, by how visible and how common they are.

![The parts of a web shop from the customer down to hosting; search is about to become a product](images/gallery/wardley-light.svg)

![The same, dark](images/gallery/wardley-dark.svg)

```text
wardley-beta
  title Web shop
  anchor Customer [0.95, 0.65]
  component Shop [0.82, 0.55]
  component Advice [0.70, 0.12]
  component Payment [0.62, 0.85]
  component Search [0.55, 0.45]
  component Hosting [0.25, 0.92]
  Customer -> Shop
  Shop -> Advice
  Shop -> Payment
  Shop -> Search
  Search -> Hosting
  evolve Search 0.70
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Wardley()
    .Title("Web shop")
    .Anchor("Customer", visibility: 0.95, evolution: 0.65)
    .Component("Shop", visibility: 0.82, evolution: 0.55)
    .Component("Advice", visibility: 0.7, evolution: 0.12)
    .Component("Payment", visibility: 0.62, evolution: 0.85)
    .Component("Search", visibility: 0.55, evolution: 0.45)
    .Component("Hosting", visibility: 0.25, evolution: 0.92)
    .Depends("Customer", "Shop")
    .Depends("Shop", "Advice")
    .Depends("Shop", "Payment")
    .Depends("Shop", "Search")
    .Depends("Search", "Hosting")
    .Evolve("Search", 0.7);
```

</details>
