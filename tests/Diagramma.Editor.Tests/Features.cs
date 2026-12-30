namespace Diagramma.Editor.Tests;

/// <summary>What the corpus lacks: every feature a type has, whether a builder has a call for it or not.</summary>
internal static class Features {
    public static string[] Of(string type) => type switch {
        "flowchart" => [
            """
            ---
            title: Hi
            config:
              look: neo
              themeVariables:
                primaryColor: "#ff0000"
              flowchart: {curve: linear}
            ---
            flowchart LR
              accTitle: T
              a[<b>x</b>]:::hot --> web-1{{"`**m**`"}}
              subgraph s1 [One]
                direction TB
                b e1@-->|yes| c & d
              end
              a@{shape: doc, label: "Doc"}
              e1@{animate: true}
              classDef hot fill:#f00
              class b,c hot
              style a fill:#fff,stroke-width:2px
              linkStyle 0,1 stroke:red
              linkStyle default stroke:blue
              click a "https://x.y" "tip" _blank
              click b call go("x")
              a:::hot
              g@{ icon: "fa:user", form: square }
            """,
            """
            flowchart TB
              1a[Start] --> a.b{ok?}
              a.b --o|"two words"| c[(Store)]
              c x--x d(["Pill #quot;x#quot;"])
              d ~~~ e>flag]
              e ----> f[["Say 'hi' & go"]]
              f <-.-> 1a
              subgraph g1["`**Bold** title`"]
                subgraph g2
                  f
                end
              end
              g1 ==> c
              linkStyle 1 stroke:red,stroke-width:3px
              linkStyle 2,3 opacity:0.5
              style g1 fill:none,stroke:#0f0
              style c fill:gold,stroke:#333,color:rgb(1,2,3)
              h["line one<br>line two"] --> i["C:\temp\x"] --> j["漢字 #quot;q#quot; 🎉"]
              click h "https://example.com/?a=1&b=2" "See #quot;it#quot;" _blank
              click i href "https://example.com"
            """,
            """
            flowchart LR
              k["fa:fa-car Car"] -->|"<i>go</i>"| l["$$x^2$$"]
              k --> l
              linkStyle 1 stroke:#f00
              linkStyle 0 stroke:#00f
              end1 --> m@{ shape: person, label: "Me" }
            """,
            """
            flowchart LR
            a[Half] --> b
            style a fill:#3366cc80,stroke:#1238,color:#ff0000
            """,
        ],
        "sequence" => [
            """
            sequenceDiagram
              autonumber 5 2
              participant A as Alice
              box Aqua Grp
              actor B
              end
              A->>+B: hi
              link A: Dash @ https://x
              links A: {"a":"b"}
              properties A: {"class":"x"}
              loop x
               B-->>-A: wrap: y
              end
              alt p
               A->>B: x
              else q
               A->>B: y
              end
              create participant C
              A->>C: z
              destroy C
              A-xC: q
              Note over A,B: n
            """,
            """
            sequenceDiagram
              title: Named
              participant 1a as One
              participant X@{ "type": "boundary" }
              1a-)X: async
              1a--)X: dotted async
              X--x1a: lost
              1a->X: line
              1a<<->>X: both
              X-->1a: dotted line
              par one
                1a->>X: a
              and two
                1a->>X: b
              end
              critical c
                1a->>X: a<br/>b
              option o
                1a->>X: #quot;q#quot;#59; done
              end
              break stop
                X->>1a: x
              end
              rect rgb(200, 220, 255)
                rect lightgreen
                  X->>1a: in
                end
              end
              rect rgba(0,0,255,.1)
                Note left of X: l
                Note right of X: r
                Note over X: o
              end
              activate X
              X->>X: self
              deactivate X
              box rgb(1,2,3) Late
                participant Z
              end
              X->>+Z: go
              Z->>-X: back
              opt maybe
                destroy Z
                X-xZ: bye
              end
            """,
            """
            sequenceDiagram
              A->>B: <b>bold</b>
              A->>B: wrap: a long text
              Note over A: <i>x</i>
              box Plain
                participant C
              end
              create actor D as Dee
              A->>D: new
              destroy D
              D->>A: end
              alt
                A->>C: x
              end
            """,
            """
            sequenceDiagram
            box #3366cc80 Shop
            participant a
            end
            a->>a: x
            """,
        ],
        "class" => [
            """
            classDiagram
              direction LR
              class A["Label"]:::hot {
                <<interface>>
                +int x$
                +go(int a) string*
              }
              A <|-- B~T~ : l
              A "1" o--|> "*" B
              class B
              B : +foo
              note "floating"
              note for A "hi"
              namespace N { 
                class C 
              }
              link A "https://x" "t"
              click A call go() "t"
              cssClass "A,B" hot
              classDef hot fill:#f00
              style A fill:#fff
              A ()-- D
            """,
            """
            classDiagram
              class Shape {
                <<abstract>>
                -List~int~ sizes
                #area() double*
                ~name : string
                +Map~string, List~int~~ map(int a, int b) List~string~
                count$
              }
              class Color {
                <<enumeration>>
                Red
                Green
              }
              Shape <|.. Circle
              Shape <|-- Square : is
              Shape "1" *-- "many" Color : has
              Circle --* Square
              Circle --o Square
              Circle <-- Square
              Circle <.. Square
              Circle .. Square
              Circle <--> Square
              Circle ..|> Square
              Circle ..> Square : uses
              namespace Outer {
                namespace Inner {
                  class Deep
                }
                class Flat
              }
              namespace A.B {
                class Named
              }
              class `My-Type` {
                +x: int
              }
              `My-Type` --> Deep
              <<service>> Circle
              style Shape fill:#eee
            """,
            """
            classDiagram
              direction RL
              class Box~T~
              Box~T~ : +T item
              Box --> Item~U~
              click Box href "https://example.com" "tip" _blank
              note for Box "one<br>two"
              class Item:::hot
              classDef hot stroke:#f00
            """,
            """
            classDiagram
            class A
            style A fill:#3366cc80
            """,
        ],
        "state" => [
            """
            stateDiagram-v2
              direction LR
              [*] --> a
              a: Text
              a: more
              state "Long" as b
              state c {
                [*] --> d
                --
                [*] --> e
                e --> [*]
              }
              state f <<fork>>
              note right of a
               xx
              end note
              classDef hot fill:#f00
              class a hot
              b:::hot --> c : go
              style a fill:#fff
              click a "https://x" "t"
              state "desc" as c2 {
              }
            """,
            """
            stateDiagram-v2
              state choice1 <<choice>>
              state join1 <<join>>
              [*] --> Idle : boot
              Idle --> choice1
              choice1 --> Run : ok #amp; go
              choice1 --> [*] : no
              Run : Running: fast
              state Run2 {
                direction LR
                [*] --> In
                In --> Out
                Out --> [*] : done
              }
              Run --> Run2
              Run2 --> join1
              note left of Idle : waits
              note right of Run
                two
                lines
              end note
              state "With words" as W
              W --> W
            """,
            """
            stateDiagram-v2
              A --> B : <b>x</b>
              state A {
                direction TB
                a1 --> a2
                state In {
                  b1 --> b2
                }
              }
              note "free" as N1
              class B warm
              classDef warm fill:#fa0
            """,
        ],
        "er" => [
            """
            erDiagram
              direction LR
              A ||--o{ "B b" : has
              A["Al"] {
                string id PK,FK "c"
                int[] n
              }
              subgraph S [T]
                D
              end
              D }|..|| A : "x y"
              style A fill:#fff
              classDef hot fill:#f00
              class A hot
              E:::hot
            """,
            """
            erDiagram
              CUSTOMER }|..o| "DELIVERY-ADDRESS" : uses
              CUSTOMER ||--o{ ORDER : places
              ORDER }o--|| CUSTOMER : ""
              A }o--o{ B : "many"
              A ||--|| B : "one"
              A ||--|{ B : "one or more"
              CUSTOMER {
                string name
                string custNumber PK "the key"
                decimal(10,2) price "a 'b'"
                int id PK, FK
                int[] nums UK
              }
              ORDER {
                int id PK
                int customer FK
              }
            """,
        ],
        "gantt" => [
            """
            gantt
              title Plan
              dateFormat YYYY-MM-DD
              axisFormat %m/%d
              excludes weekends, 2026-01-05
              tickInterval 1week
              todayMarker off
              weekday monday
              section One
              A task : done, a1, 2026-01-01, 3d
              B : crit, active, after a1, 2d
              M : milestone, m1, 2026-01-10, 0d
              C : 2026-01-01, until m1
              V : vert, v1, 2026-01-04, 0d
              section Two
              D : 5h
              click a1 href "https://x.y"
              click a1 call go()
            """,
            """
            gantt
              dateFormat DD.MM.YYYY HH:mm
              excludes sunday
              section Night: shift
              Build it : b1, 01.03.2026 08:30, 90m
              Build it : after b1, 45m
              Test : crit, 01.03.2026 11:00, 02.03.2026 12:15
              Ship : milestone, after b1 b1, 0d
              Long : after b1, 1.5h
            """,
            """
            gantt
              dateFormat HH:mm
              axisFormat %H:%M
              Start : s, 09:30, 30m
              Next : 1h
              Then : 12:00, 13:00
            """,
        ],
        "pie" => [
            """
            pie showData
              title T
              "a b" : 12.5
              "c" : 3
            """,
            """
            pie
              title "Quoted"
              "a" : 1
              "a" : 2.25
              "x #quot;y#quot;" : 1000000
            """,
        ],
        "xychart" => [
            """
            xychart-beta horizontal
              title "Sales"
              x-axis "Month" [jan, "feb b", mar]
              y-axis "Rev" 0 --> 100
              bar "n" [1, 2.5, 3]
              line [4, 5, -6]
            """,
            """
            xychart
              x-axis 1 --> 5
              line [1,2]
            """,
            """
            xychart
              bar [1 "one", 2, 3]
              line "L" [3, 2, 1]
            """,
            """
            xychart
              x-axis [a, b]
              line [1, 2]
              bar "B" [2 "two", 1]
              line [0.5, 0.25]
            """,
        ],
        "mindmap" => [
            """
            %% How it began
            mindmap
              root((The **big** idea))
                Origins
                  ::icon(fa fa-book)
                  %% two of them
                  Long history
                  q["Quoted (text)"]
                a[Square]
                  b(Round)
                  c))Bang((
                  d)Cloud(
                e{{Hexagon}}
                  :::urgent large
                f["`**bold** and _it_`"]
                  g<br/>h
            """,
        ],
        "timeline" => [
            """
            timeline TD
              title What happened
              2002 : LinkedIn
              section The web
                2004 : Facebook : Google
                     : another
                2005
              %% later on
              section Mobile
                2007 : "iPhone" : a <br> b
            """,
        ],
        "journey" => [
            """
            journey
              title My day
              Wake up: 2
              section Go to work
                Make tea: 5: Me
                %% stairs
                Go up: 3.5: Me, Cat
              section Go home
                Sit down: 5: Me
            """,
        ],
        "kanban" => [
            """
            ---
            config:
              kanban:
                ticketBaseUrl: 'https://example.com/#TICKET#'
            ---
            kanban
              Todo
                [Write **docs**]
                docs[Blog post]@{ assigned: 'Ann', ticket: MC-1, priority: 'Very High' }
              id2[In progress]
                id3[Same]
                id4[Same]@{ priority: 'Low' }
              %% nothing yet
              done[Done]
            """,
        ],
        "treeview" => [
            """
            treeView-beta
              src/
                "index.ts" :::highlight ## where it starts
                app.ts icon(file)
                %% more
                lib/ ## shared
                  a.ts
                  b.ts
              README.md
            """,
        ],
        "treemap" => [
            """
            treemap-beta
            "Budget":::big
                "Salaries": 700.5
                "Events": 100:::hot
                "Tools"
                    "Laptops": 50
            %% the rest
            "Other": 20
            classDef hot fill:#ff0000,color:#fff
            classDef big stroke:#00ff00
            """,
        ],
        "ishikawa" => [
            """
            ishikawa-beta
              Blurry photo
              User
                Shaky hands
                In a hurry
              %% the thing itself
              Camera
                Lens
                  Dirty
            """,
        ],
        "eventmodeling" => [
            """
            eventmodeling
            %% the shop
            tf 01 ui Cart
            tf 02 cmd Shop.AddItem { { id: 42 } }
            tf 03 evt Shop.ItemAdded [[Added]]
            tf 04 cmd Shop.AddItem
            tf 05 evt Shop.ItemAdded ->> 02
            tf 06 rmo Items ->> 03 ->> 05
            rf 07 pcr Mailer
            data Added {
              id: 42
                price: 5
            }
            """,
        ],
        "railroad" => [
            """
            railroad
            %% numbers
            number = sequence(optional(choice(terminal("+"), terminal("-"))), oneOrMore(nonterminal("digit"))) ;
            digit = choice(terminal("0"), sequence(terminal("\\"), special("any \"digit\"")), zeroOrMore(sequence(nonterminal("a"), nonterminal("b")))) ;
            """,
            """
            railroad-peg-beta
            list <- &"[" item ("," item)* !. / word+ ;
            """,
            """
            railroad-ebnf-beta
            word = letter, { letter | "_" }, [ "s" ] ;
            other = letter - "x" ;
            """,
        ],
        "json" => [
            """
            json
            direction TB
            database@{ view: collapsed }
            %% colours
            style regions[0] fill:#ff0000,stroke:#00ff00
            {
              "service": "check \"out\"",
              "regions": ["us-east", "eu-west"],
              "database": { "port": 20, "on": true, "none": null }
            }
            classDef hot fill:#f00
            class service hot
            """,
            "json\n[1, 2]",
        ],
        "zenuml" => [
            """
            zenuml
            title An order
            group "Back end" #ffeedd {
              @Database <<own>> Store as "Order store" #00ff00
              @Queue Mail
            }
            @Actor Client
            Api Log
            // first
            // second
            Client->Api."read all"(id, 5) {
              order = Store.find(id)
              Row row = Store.row()
              if (order == "x (") {
                return order
              } else if (late) {
                while (busy) {
                  Api->Client: wait {now}
                }
              } else {
                return "not found"
              }
              new Entry(id) {
                Log.write()
              }
            }
            == later ==
            try {
              Api-->Client: oops
            } catch (Fault) {
              opt {
                Api.check()
              }
            } finally {
              par "both" {
                Client->Mail: a
                Client->Mail: b
              }
            }
            ref("Shipping", Api, Store)
            """,
            """
            zenuml
            A #3366cc80
            B
            A->B: Hello
            """,
        ],
        "git" => [
            """
            ---
            config:
              gitGraph:
                mainBranchName: trunk
                showCommitLabel: true
            ---
            gitGraph BT:
              commit
              %% goes on beside
              branch develop order: 2
              commit id: "a \"b\" <br> c" tag: "v1" tag: "v2" msg: "why"
              commit tag: "x" type: REVERSE
              branch "feature/x y"
              commit "only a message"
              checkout develop
              commit id: 'one'
              switch trunk
              cherry-pick id: "one" tag: ""
              merge develop type: NORMAL tag: "m"
              checkout "feature/x y"
              commit id: "two" type: HIGHLIGHT
              merge develop id: "both" tag: "q" tag: "r"
              checkout trunk
              cherry-pick id:"both" parent:"two"
              cherry-pick id: "two" tag: "z" tag: "zz"
            """,
            """
            gitGraph:
              branch empty
              checkout main
              commit id: "same"
              commit
            """,
        ],
        "quadrant" => [
            """
            quadrantChart
              title Where to go
              x-axis "Low & slow" --> High
              y-axis Less
              %% what is good
              quadrant-1 "Plan" it
              quadrant-3 Later
              "A: point":::hot: [0.3, 0.8] radius: 9
              Plain: [1, 0] color: #00ff00, stroke-width: 3px, stroke-color: #0000ff
              Other:::hot: [0.25, 0.5]
              classDef hot color: #ff0000, radius: 12, stroke-width: 2px
            """,
            """
            quadrantChart
              x-axis Low --> High
              y-axis Few --> Many
              quadrant-2 One
              quadrant-4 Two
            """,
        ],
        "radar" => [
            """
            radar-beta
              title Teams
              axis a["Speed #quot;x#quot;"], b, c["Two<br>lines"]
              %% ours
              curve one["The first"]{3, 4.5, 2}
              curve two{c: 5, a: 1, b: 2}, three["Third"]{1, 1, 1}
              min 1
              max 6
              ticks 4
              graticule polygon
              showLegend false
            """,
            """
            radar
              axis x, y, z
              curve c{1, 2, 3}
              max 5
            """,
            """
            radar
              axis x, y, z
              curve c{4, 2, 3}
              min 1
              ticks 3
            """,
        ],
        "sankey" => [
            """
            ---
            config:
              sankey:
                showValues: false
            ---
            sankey
            %% the plant
            "Sun, wind","A ""big"" house",12.5
            "Sun, wind",Grid,3

            Grid,"A ""big"" house",0.5
            "A ""big"" house",Heat &amp; light,7
            """,
        ],
        "packet" => [
            """
            packet
              title A header
              0: "Flag"
              1-7: "Kind #quot;x#quot;"
              %% goes on
              +24: "Length"
              32-79: "Data <br> and more"
            """,
        ],
        "venn" => [
            """
            venn-beta
              title Teams
              set A["Design"]:20
                text t1["Colours"]
                text t2["Paper"]
              %% they talk
              set "Two words"
              set C:12
              union A,"Two words"["Both"]:4
                text t3
              union C,A
              union A,"Two words",C["All"]
            text C late["Added late"]
              style A fill:#7777ff, stroke:#4444aa, stroke-width:4px
              style t1 color:#ff0000
              style C color:#112233, fill-opacity:0.5
              style "Two words",A fill:#ffcc00
            """,
            """
            venn-beta
              set A["One"]
              set B
              set A["Two"]
              union A,B
            """,
            """
            venn-beta
              set A
              set B
              union A,B
              style A fill:#3366cc80
            """,
        ],
        "cynefin" => [
            """
            cynefin-beta
              title Problems
              complex
                "Slow \"now\" and then"
                %% often
                "Two<br>lines"
              chaotic
                "Fire"
              confusion
                "What?"
              chaotic --> complex : "calm #amp; down"
              complex --> complicated
            """,
        ],
        "wardley" => [
            """
            wardley-beta
              title Tea shop
              size [900, 500]
              evolution Genesis -> Custom / Product -> Commodity
              anchor Public [0.95, 0.63]
              component Cup of Tea [0.79, 0.61] label [-85, 5]
              component "Power; all" [0.1, 0.7] (buy)
              %% must change
              component Kettle [0.43, 0.35] label [-10, 12] (build) (inertia)
              pipeline Kettle {
                component "Campfire" [0.2]
                component "Electric" [0.63] label [5, 5]
              }
              Public -> Cup of Tea; drinks
              Cup of Tea -.-> Kettle
              Cup of Tea +> Kettle
              Kettle +'heat'<> "Power; all"
              Kettle +< "Power; all"
              Public -> Nobody
              evolve Kettle 0.62
              note "Try \"it\"" [0.3, 0.49]
              annotations [0.72, 0.03]
              annotation 1,[0.43, 0.49] "Standard"
              annotation 5,[0.08, 0.79] "Hot water"
              accelerator Price [0.2, 0.2]
              deaccelerator Law [0.1, 0.3]
            """,
            """
            wardley-beta
              evolution New@0.2 -> Known@0.6 -> Common@1.0
              component A [0.5, 0.5]
              component B [0.2, 0.5]
              component A [0.4, 0.6]
              A -> B
            """,
            """
            wardley-beta
              evolution New@0.2 -> Known -> Common@1.0
              component A [0.5, 0.5]
              component B [0.2, 0.5]
              pipeline B {
                component "A" [0.3]
                component "C" [0.6]
              }
            """,
        ],
        "swimlane" => [
            """
            ---
            config:
              flowchart: {curve: linear}
              swimlane: {curve: step}
            ---
            swimlane-beta LR
              %% who does what
              subgraph sales [Sales team]
                lead([Lead]) --> quote[(Quotes)]
                subgraph inner
                  x
                end
              end
              subgraph finance
                review{Fine?}
              end
              quote -.->|ask| review
              style sales fill:#ff0000
              linkStyle 1 stroke:#00ff00
            """,
        ],
        "block" => [
            """
            block
              columns 3
              a["One"] b:2
              %% the way down
              down<["go"]>(down, x) space:2
              block:g["Two"]:2
                columns 2
                c("`**m**`") d(["a &amp; b"])
                a -- "yes" --> c
              end
              block
                e[/"lean"/]
                f
              end
              c -. "no" x-.-o d
              b <==> e
              b["<b>Late</b>"]
              classDef hot fill:#ff0000
              class a,b hot
              style c fill:#00ff00,opacity:0.5
              style d stroke:#0000ff
            """,
            """
            block-beta
              x --> y
              x{{"Hexagon"}} --> z
              block:y
                columns 1
                x --- z
              end
              z<["`*z*`"]>(y)
            """,
        ],
        "architecture" => [
            """
            architecture-beta
              title Shop
              %% where it runs
              group api(cloud)[API]
              group inner in api
              service db(database)["The &amp; data"] in inner
              service web(server)[Web] in api
              service raw "`**txt**`"[Text] in api
              junction mid in api
              service out(internet)[Out]
              service bare
              db:L -- R:web
              web:T <-["calls"]-> B:mid
              out:R --> L:web{group}
              raw:R -[ plain ]- L:mid
              bare{group}:B --> T:out
              align row web db
              align column out bare
            """,
        ],
        "requirement" => [
            """
            requirementDiagram
              direction LR
              %% what counts
              requirement keep_data {
                id: 1.1
                text: "Keep the &amp; data"
                risk: high
                verifymethod: Test
                risk: low
              }
              performanceRequirement "is fast":::hot {
                text: "`in **1** s`"
              }
              element "the store" {
                type: software
                docref: "docs/store"
              }
              element tests {
              }
              "the store" - satisfies -> keep_data
              keep_data <- verifies - tests
              style "the store" fill:#ff0000,stroke-width:3px
              style tests opacity:1
              classDef hot fill:#00ff00
              class tests hot
            """,
        ],
        "c4" => [
            """
            C4Dynamic
              title Bank
              direction LR
              %% who
              Person(user, "Customer", "Has &amp; uses an account")
              Person_Ext(guest, "guest")
              Enterprise_Boundary(bank, "Bank") {
                direction TB
                System(net, "Net bank", "")
                %% inside
                System_Boundary(core, "Core") {
                  Container(web, "`Web **shop**`", "C#", "Takes orders")
                  ContainerDb_Ext(db, "Data", "", "Keeps #quot;it#quot;")
                  ContainerQueue(q, "Jobs", "SQS")
                }
              }
              Boundary(bank2, "Other", "firm") {
                Component(part, "Part", $descr="Named", $techn="F#")
                ComponentDb(part2, "Part 2")
              }
              Rel(user, web, "Uses", "HTTPS")
              BiRel(web, db, "Reads")
              Rel_Back(q, part, "Takes", "AMQP")
              Rel_U(guest, bank, "Looks at")
              UpdateElementStyle(web, $fontColor="red", $bgColor="#ffeecc", $borderColor="#000")
              UpdateElementStyle(q, $shape="EightSidedShape()")
              UpdateElementStyle(bank2, $borderColor="blue")
              UpdateRelStyle(user, web, $textColor="green", $lineColor="green", $offsetY="-20", $offsetX="5")
              UpdateLayoutConfig($c4ShapeInRow="3", $c4BoundaryInRow="1")
            """,
            """
            C4Deployment
              Deployment_Node(host, "Server", "Ubuntu", "In the cellar") {
                Node(box, "Box") {
                  Container(web, "Web")
                }
              }
              System_Ext(box, "Mail")
              Rel(web, box, "Sends <b>mail</b>")
            """,
            """
            C4Context
            Person(a, "A")
            UpdateElementStyle(a, $bgColor="#3366cc80")
            """,
        ],
        "usecase" => [
            """
            usecase
              direction TB
              %% who
              actor Customer, Guest("A guest")
              actor Boss@{ type: hollow, business: true } <<Human>>:::hot
              actor Robot("Robot &amp; co")@{ icon: "fa:robot" }
              actor Clerk
              Clerk@{ type: awesome }
              systemBoundary Shop["The shop"]@{ type: package }
                %% inside
                Browse("Look around") <<main>>
                Pay[Pay]
                Audit("Audit")@{ business: true }
              end
              systemBoundary "Back office"
                "Send goods"
              end
              json order@{ "id": 7, "lines": ["a", "b"], "to": { "city": "Oslo", "x": [], "deep": [{ "k": null }] } }
              Customer --> Browse
              Customer -- "`pays **now**`" ---> Pay
              Guest e1@--o Browse
              Clerk <-- Audit
              Boss -- sees -- Audit
              Clerk e2@--> "Send goods"
              Browse ..> : include Pay
              Audit ..> : extend Pay
              Guest --|> Customer
              Customer --> order
              note for Pay "By #amp;lt#59;card#amp;gt#59; #35;1 a#amp;#35;92#59;n"
              style Shop fill:#ff0000,stroke-width:3px
              style e2 stroke:#00ff00
              style Clerk opacity:0.5
              classDef hot fill:#00ff00
              class Pay,Guest hot
            """,
        ],
        "agentflow" => [
            """
            agentflow LR
              %% what tools talk to
              connector git["Git host"]
              git@{ protocol: "http", endpoint: "https://git.example/api" }
              global
                guide["Style guide"]@{ shape: refdoc }
              end
              flow review["Review agent"]
                direction TB
                diff["The diff"]@{ shape: input, value: "a &amp; b" }
                %% reads
                read["`Read **it**`"]@{ shape: task, retry: 2, tags: [a, b] }
                lint["Run <i>lint</i>"]@{ shape: tool, params: "path :: String", connectorRef: "git.lint" }
                lint:::hot
                lint@{ params: "file :: String", retry: 1 }
                lint@{ retry: 3 }
                flow inner
                  deep --> deeper
                end
                ok{"Clean?"}
                diff --> read --> lint ---> ok
                read -.- guide
                lint --x|"not #quot;now#quot;"| read
              end
              review@{ model: "claude", instruction: "Be kind: read it all." }
              later
              flow post["Afterwards"]
                later --> send@{ shape: action, label: "Send" }
              end
              post@{ view: collapsed }
              ok -- "`yes, **all**`" --> later
              ok e1@--> git
              e1@{ animate: true }
              click diff href "https://example.org" "Look" _blank
              style review fill:#ff0000,stroke-width:3px
              linkStyle 0 stroke:#00ff00
              classDef hot fill:#00ff00
              class ok hot
            """,
        ],
        _ => [],
    };
}
