using System.Text;
using Diagramma.Cli;

Encoding? before = null;
if (!Console.IsOutputRedirected) {
    // Windows' consoles start with an old code page, which has no lines and arrows.
    before = Console.OutputEncoding;
    if (before.CodePage != Encoding.UTF8.CodePage)
        Console.OutputEncoding = Encoding.UTF8;
}
try {
    int? columns = null;
    try {
        // The last column stays free, or some terminals start a new line.
        columns = !Console.IsOutputRedirected && Console.WindowWidth > 20 ? Console.WindowWidth - 1 : null;
    }
    catch (IOException) {
        // No window.
    }
    using Stream input = Console.OpenStandardInput(), output = Console.OpenStandardOutput();
    return Tool.Run(args, new Shell(input, output, Console.Error) { IsTerminal = !Console.IsOutputRedirected, HasInput = Console.IsInputRedirected, Columns = columns, Pictures = Terminal.Picture });
}
finally {
    Terminal.TakeLateAnswer();
    if (before is not null && before.CodePage != Encoding.UTF8.CodePage)
        Console.OutputEncoding = before;
}
