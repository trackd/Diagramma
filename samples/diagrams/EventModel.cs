#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/EventModel.cs [file]   an event model: borrowing a book, and the reminder that follows
using Diagramma.Mermaid;

var diagram = MermaidDiagram.EventModeling()
    .Ui("BookPage")
    .Command("Library.BorrowBook", "{ member: 7, book: 42 }")
    .Event("Library.BookBorrowed", "{ due: 2027-01-26 }")
    .ReadModel("MyBooks")
    .Processor("DueDateClock", from: "Library.BookBorrowed")
    .Command("Mail.SendReminder")
    .Event("Mail.ReminderSent");

File.WriteAllText(args.Length > 0 ? args[0] : "event-model.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
