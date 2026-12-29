using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid.Syntax;

public sealed class LineTableTests {
    [Fact]
    public void Lines_AreRightForThreadsThatAskFirstAtTheSameTime() {
        const int Lines = 4000;
        string source = "flowchart LR\n" + string.Concat(Enumerable.Repeat("a --> b\n", Lines));
        int last = source.Length - 2;
        for (int round = 0; round < 40; round++) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            var found = new (int Line, int Column)[4];
            // Threads of its own: the pool may have none to spare while other tests run.
            using var start = new Barrier(found.Length);
            var threads = new Thread[found.Length];
            for (int i = 0; i < threads.Length; i++) {
                int at = i;
                threads[i] = new Thread(() => {
                    if (start.SignalAndWait(TimeSpan.FromSeconds(10)))
                        found[at] = document.GetLineColumn(last);
                });
                threads[i].Start();
            }
            foreach (Thread thread in threads)
                Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
            Assert.All(found, at => Assert.Equal((Lines + 1, 7), at));
        }
    }
}
